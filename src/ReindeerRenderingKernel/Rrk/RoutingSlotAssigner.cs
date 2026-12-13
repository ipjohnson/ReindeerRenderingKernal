// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.loops.routing.RoutingSlotAssigner</c>: gives each hyper loop of a holder a routing slot on each
/// side it runs along, the slots counted outwards from the node, so that the loops' trunks cross as few of each
/// other's ports as they can and loops whose labels overlap take different slots.
/// </summary>
/// <remarks>
/// Each loop is a segment of <see cref="HyperEdgeSegments"/>, the segment of the same index, with a dependency between
/// every pair of loops that puts the one whose ports the other crosses less often outside it. The cycles are broken with
/// <see cref="OrthogonalRoutingGenerator.BreakNonCriticalCycles"/>, which draws from the graph's random source where it
/// has a choice, and the segments are numbered from the sinks. Each side then moves its loops as close to the node as
/// the ports they pass let them. A loop's activity over the node's ports is a row of <c>_activity</c>, and the matrix of
/// overlapping labels is a row per label, each indexed by the labels' ids.
/// </remarks>
internal sealed class RoutingSlotAssigner
{
	private const int FirstLength = 16;

	private readonly RrkScratch _scratch;
	private readonly RrkModel _model;
	private readonly HyperEdgeSegments _segments = new HyperEdgeSegments();
	private readonly HyperEdgeCycleDetector _cycleDetector = new HyperEdgeCycleDetector();
	private readonly IntComparison _byRoutingSlot;
	private int _portCount;
	private int _labelCount;
	private PortSide _side;
	private int _slLoops;
	private bool[] _activity = new bool[FirstLength];
	private bool[] _labelCrossingMatrix = new bool[FirstLength];
	private int[] _nextFreeRoutingSlotAtPort = new int[FirstLength];
	private int[] _slotAssignedToLabel = new int[FirstLength];
	private int[] _sideLoops = new int[FirstLength];

	public RoutingSlotAssigner(RrkScratch scratch)
	{
		_scratch = scratch;
		_model = scratch.Model;
		_byRoutingSlot = CompareByRoutingSlot;
	}

	/// <summary>Assigns the routing slots of every hyper loop of the holder on each side it occupies, as <c>assignRoutingSlots</c>.</summary>
	public void AssignRoutingSlots(int holder)
	{
		var model = _model;
		ComputeLabelCrossingMatrix(holder);
		var segmentList = CreateCrossingGraph(holder);
		var graph = model.NodeGraph(model.SelfLoopHolders.LNode(holder));
		OrthogonalRoutingGenerator.BreakNonCriticalCycles(_cycleDetector, _segments, segmentList, model.GraphRandom(graph));
		DoAssignRoutingSlots(holder, segmentList);
	}

	/// <summary>Numbers the loops' labels and records which pairs overlap in one slot, as <c>computeLabelCrossingMatrix</c>.</summary>
	private void ComputeLabelCrossingMatrix(int holder)
	{
		var model = _model;
		var lists = model.Lists;
		var hyperLoops = model.SelfHyperLoops;
		var labels = model.SelfLoopLabels;
		var slLoops = model.SelfLoopHolders.SLHyperLoops(holder);
		var labelId = 0;
		for (var l = 0; l < lists.Count(slLoops); l++)
		{
			var slLabels = hyperLoops.SLLabels(lists.Get(slLoops, l));
			if (slLabels >= 0)
			{
				labels.SetId(slLabels, labelId);
				labelId++;
			}
		}

		_labelCount = labelId;
		_labelCrossingMatrix = RrkScratch.GrowBools(_labelCrossingMatrix, labelId * labelId);
		Array.Fill(_labelCrossingMatrix, false, 0, labelId * labelId);
		for (var sl1Idx = 0; sl1Idx < lists.Count(slLoops); sl1Idx++)
		{
			var slLoop1 = lists.Get(slLoops, sl1Idx);
			var slLabels1 = hyperLoops.SLLabels(slLoop1);
			if (slLabels1 < 0)
				continue;
			for (var sl2Idx = sl1Idx + 1; sl2Idx < lists.Count(slLoops); sl2Idx++)
			{
				var slLoop2 = lists.Get(slLoops, sl2Idx);
				var slLabels2 = hyperLoops.SLLabels(slLoop2);
				if (slLabels2 < 0)
					continue;
				var overlap = LabelsOverlap(slLoop1, slLoop2);
				_labelCrossingMatrix[labels.Id(slLabels1) * labelId + labels.Id(slLabels2)] = overlap;
				_labelCrossingMatrix[labels.Id(slLabels2) * labelId + labels.Id(slLabels1)] = overlap;
			}
		}
	}

	/// <summary>
	/// Whether the two loops' labels would overlap in one slot: both on the north side or both on the south side, and
	/// overlapping along it, as <c>labelsOverlap</c> of two loops.
	/// </summary>
	private bool LabelsOverlap(int slLoop1, int slLoop2)
	{
		var model = _model;
		var labels = model.SelfLoopLabels;
		var slLabels1 = model.SelfHyperLoops.SLLabels(slLoop1);
		var slLabels2 = model.SelfHyperLoops.SLLabels(slLoop2);
		if (slLabels1 < 0 || slLabels2 < 0)
			return false;

		var side1 = labels.Side(slLabels1);
		if (side1 != labels.Side(slLabels2) || side1 == PortSide.East || side1 == PortSide.West)
			return false;

		var start1 = labels.PositionX[slLabels1];
		var end1 = start1 + labels.SizeX[slLabels1];
		var start2 = labels.PositionX[slLabels2];
		var end2 = start2 + labels.SizeX[slLabels2];
		return start1 <= end2 && end1 >= start2;
	}

	/// <summary>
	/// Makes a segment per loop and the dependencies between every pair of loops, and returns the list of the segments,
	/// as <c>createCrossingGraph</c>.
	/// </summary>
	private int CreateCrossingGraph(int holder)
	{
		var model = _model;
		var lists = model.Lists;
		var segments = _segments;
		segments.Reset();
		var slLoops = model.SelfLoopHolders.SLHyperLoops(holder);
		var count = lists.Count(slLoops);
		var segmentList = segments.Lists.Create();
		for (var l = 0; l < count; l++)
			segments.Lists.Add(segmentList, segments.Create());

		ComputeLoopActivity(holder);
		for (var firstIdx = 0; firstIdx < count - 1; firstIdx++)
		{
			for (var secondIdx = firstIdx + 1; secondIdx < count; secondIdx++)
				CreateDependencies(holder, firstIdx, secondIdx);
		}

		return segmentList;
	}

	/// <summary>Marks for each loop the ports from its leftmost clockwise to its rightmost, as <c>computeLoopActivity</c>.</summary>
	private void ComputeLoopActivity(int holder)
	{
		var model = _model;
		var lists = model.Lists;
		var hyperLoops = model.SelfHyperLoops;
		var slPorts = model.SelfLoopPorts;
		var slLoops = model.SelfLoopHolders.SLHyperLoops(holder);
		var portCount = lists.Count(model.Ports(model.SelfLoopHolders.LNode(holder)));
		_portCount = portCount;
		var count = lists.Count(slLoops);
		_activity = RrkScratch.GrowBools(_activity, count * portCount);
		Array.Fill(_activity, false, 0, count * portCount);
		for (var l = 0; l < count; l++)
		{
			var slLoop = lists.Get(slLoops, l);
			var lPortIdx = model.PortId[slPorts.LPort(hyperLoops.LeftmostPort(slLoop))] - 1;
			var lPortTargetIdx = model.PortId[slPorts.LPort(hyperLoops.RightmostPort(slLoop))];
			while (lPortIdx != lPortTargetIdx)
			{
				lPortIdx = (lPortIdx + 1) % portCount;
				_activity[l * portCount + lPortIdx] = true;
			}
		}
	}

	/// <summary>
	/// Puts the loop that crosses fewer of the other's ports outside it, weighted by the difference, or makes both depend
	/// on each other when they tie at a crossing or more or their labels overlap, as <c>createDependencies</c>.
	/// </summary>
	private void CreateDependencies(int holder, int index1, int index2)
	{
		var model = _model;
		var slLoops = model.SelfLoopHolders.SLHyperLoops(holder);
		var slLoop1 = model.Lists.Get(slLoops, index1);
		var slLoop2 = model.Lists.Get(slLoops, index2);
		var firstAboveSecondCrossings = CountCrossings(slLoop1, index2);
		var secondAboveFirstCrossings = CountCrossings(slLoop2, index1);
		var segment1 = index1;
		var segment2 = index2;
		if (firstAboveSecondCrossings < secondAboveFirstCrossings)
		{
			_segments.CreateRegular(segment1, segment2, secondAboveFirstCrossings - firstAboveSecondCrossings);
		}
		else if (secondAboveFirstCrossings < firstAboveSecondCrossings)
		{
			_segments.CreateRegular(segment2, segment1, firstAboveSecondCrossings - secondAboveFirstCrossings);
		}
		else if (firstAboveSecondCrossings != 0 || LabelsOverlapInMatrix(slLoop1, slLoop2))
		{
			_segments.CreateRegular(segment1, segment2, 0);
			_segments.CreateRegular(segment2, segment1, 0);
		}
	}

	/// <summary>The upper loop's ports at which the lower loop, of the index <paramref name="lowerIndex"/>, is active, as <c>countCrossings</c>.</summary>
	private int CountCrossings(int slUpperLoop, int lowerIndex)
	{
		var model = _model;
		var lists = model.Lists;
		var slPorts = model.SelfHyperLoops.SLPorts(slUpperLoop);
		var crossings = 0;
		for (var i = 0; i < lists.Count(slPorts); i++)
		{
			if (_activity[lowerIndex * _portCount + model.PortId[model.SelfLoopPorts.LPort(lists.Get(slPorts, i))]])
				crossings++;
		}

		return crossings;
	}

	/// <summary>Whether the matrix records the two loops' labels as overlapping, as <c>labelsOverlap</c> of the matrix.</summary>
	private bool LabelsOverlapInMatrix(int slLoop1, int slLoop2)
	{
		var model = _model;
		var slLabels1 = model.SelfHyperLoops.SLLabels(slLoop1);
		var slLabels2 = model.SelfHyperLoops.SLLabels(slLoop2);
		if (slLabels1 < 0 || slLabels2 < 0)
			return false;
		var labels = model.SelfLoopLabels;
		return _labelCrossingMatrix[labels.Id(slLabels1) * _labelCount + labels.Id(slLabels2)];
	}

	private void DoAssignRoutingSlots(int holder, int segmentList)
	{
		AssignRawRoutingSlotsToSegments(segmentList);
		AssignRawRoutingSlotsToLoops(holder);
		ShiftTowardsNode(holder);
	}

	/// <summary>
	/// Numbers the segments from the sinks, which take slot 0, each source a slot past every segment it depends on, as
	/// <c>assignRawRoutingSlotsToSegments</c>.
	/// </summary>
	private void AssignRawRoutingSlotsToSegments(int segmentList)
	{
		var segments = _segments;
		var lists = segments.Lists;
		var sinks = lists.Create();
		var sinksHead = 0;
		for (var i = 0; i < lists.Count(segmentList); i++)
		{
			var segment = lists.Get(segmentList, i);
			segments.SetInWeight(segment, lists.Count(segments.IncomingDependencies(segment)));
			segments.SetOutWeight(segment, lists.Count(segments.OutgoingDependencies(segment)));
			if (segments.OutWeight(segment) == 0)
			{
				segments.SetRoutingSlot(segment, 0);
				lists.Add(sinks, segment);
			}
		}

		while (sinksHead < lists.Count(sinks))
		{
			var segment = lists.Get(sinks, sinksHead);
			sinksHead++;
			var nextRoutingSlot = segments.RoutingSlot(segment) + 1;
			var incoming = segments.IncomingDependencies(segment);
			for (var d = 0; d < lists.Count(incoming); d++)
			{
				var sourceSegment = segments.DependencySource(lists.Get(incoming, d));
				segments.SetRoutingSlot(sourceSegment, JavaMath.MaxInt(segments.RoutingSlot(sourceSegment), nextRoutingSlot));
				segments.SetOutWeight(sourceSegment, segments.OutWeight(sourceSegment) - 1);
				if (segments.OutWeight(sourceSegment) == 0)
					lists.Add(sinks, sourceSegment);
			}
		}
	}

	/// <summary>Gives each loop its segment's slot on every side it occupies, as <c>assignRawRoutingSlotsToLoops</c>.</summary>
	private void AssignRawRoutingSlotsToLoops(int holder)
	{
		var model = _model;
		var lists = model.Lists;
		var hyperLoops = model.SelfHyperLoops;
		var slLoops = model.SelfLoopHolders.SLHyperLoops(holder);
		for (var l = 0; l < lists.Count(slLoops); l++)
		{
			var slLoop = lists.Get(slLoops, l);
			var slot = _segments.RoutingSlot(l);
			for (var side = (int)PortSide.North; side <= (int)PortSide.West; side++)
			{
				if (hyperLoops.OccupiesPortSide(slLoop, (PortSide)side))
					hyperLoops.SetRoutingSlot(slLoop, (PortSide)side, slot);
			}
		}
	}

	/// <summary>Moves the loops towards the node on each side in turn, the next free slot of each port kept across the sides, as <c>shiftTowardsNode</c>.</summary>
	private void ShiftTowardsNode(int holder)
	{
		_nextFreeRoutingSlotAtPort = RrkScratch.GrowInts(_nextFreeRoutingSlotAtPort, _portCount);
		Array.Fill(_nextFreeRoutingSlotAtPort, 0, 0, _portCount);
		ShiftTowardsNodeOnSide(holder, PortSide.North);
		ShiftTowardsNodeOnSide(holder, PortSide.East);
		ShiftTowardsNodeOnSide(holder, PortSide.South);
		ShiftTowardsNodeOnSide(holder, PortSide.West);
	}

	/// <summary>
	/// Takes the loops of the side by their slots there and gives each the lowest slot free at every port of the side it
	/// passes, past the slots of the labels its labels overlap, as <c>shiftTowardsNodeOnSide</c>. Without a port on the
	/// side, the loops take the slots from 0 in turn.
	/// </summary>
	private void ShiftTowardsNodeOnSide(int holder, PortSide side)
	{
		var model = _model;
		var lists = model.Lists;
		var hyperLoops = model.SelfHyperLoops;
		var labels = model.SelfLoopLabels;
		var slLoops = model.SelfLoopHolders.SLHyperLoops(holder);
		var count = 0;
		_sideLoops = RrkScratch.GrowInts(_sideLoops, lists.Count(slLoops));
		for (var l = 0; l < lists.Count(slLoops); l++)
		{
			var slLoop = lists.Get(slLoops, l);
			if (hyperLoops.OccupiesPortSide(slLoop, side))
			{
				_sideLoops[count] = l;
				count++;
			}
		}

		_side = side;
		_slLoops = slLoops;
		_scratch.Sort(_sideLoops.AsSpan(0, count), _byRoutingSlot);

		var minLPortIndex = int.MaxValue;
		var maxLPortIndex = int.MinValue;
		var ports = model.Ports(model.SelfLoopHolders.LNode(holder));
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var lPort = lists.Get(ports, p);
			if (model.Side(lPort) == side)
			{
				minLPortIndex = JavaMath.MinInt(minLPortIndex, model.PortId[lPort]);
				maxLPortIndex = JavaMath.MaxInt(maxLPortIndex, model.PortId[lPort]);
			}
		}

		if (minLPortIndex == int.MaxValue)
		{
			for (var i = 0; i < count; i++)
				hyperLoops.SetRoutingSlot(lists.Get(slLoops, _sideLoops[i]), side, i);
			return;
		}

		_slotAssignedToLabel = RrkScratch.GrowInts(_slotAssignedToLabel, _labelCount);
		Array.Fill(_slotAssignedToLabel, -1, 0, _labelCount);
		for (var i = 0; i < count; i++)
		{
			var index = _sideLoops[i];
			var slLoop = lists.Get(slLoops, index);
			var lowestAvailableSlot = 0;
			for (var portIndex = minLPortIndex; portIndex <= maxLPortIndex; portIndex++)
			{
				if (_activity[index * _portCount + portIndex])
					lowestAvailableSlot = JavaMath.MaxInt(lowestAvailableSlot, _nextFreeRoutingSlotAtPort[portIndex]);
			}

			var slLabels = hyperLoops.SLLabels(slLoop);
			if (slLabels >= 0)
			{
				var ourLabelIdx = labels.Id(slLabels);
				while (SlotHasLabelConflict(ourLabelIdx, lowestAvailableSlot))
					lowestAvailableSlot++;
			}

			hyperLoops.SetRoutingSlot(slLoop, side, lowestAvailableSlot);
			for (var portIndex = minLPortIndex; portIndex <= maxLPortIndex; portIndex++)
			{
				if (_activity[index * _portCount + portIndex])
					_nextFreeRoutingSlotAtPort[portIndex] = lowestAvailableSlot + 1;
			}

			if (slLabels >= 0)
				_slotAssignedToLabel[labels.Id(slLabels)] = lowestAvailableSlot;
		}
	}

	/// <summary>Whether a label that overlaps the label <paramref name="ourLabelIdx"/> has the slot, a member of ELK's <c>slotsWithLabelConflicts</c>.</summary>
	private bool SlotHasLabelConflict(int ourLabelIdx, int slot)
	{
		for (var otherLabelIdx = 0; otherLabelIdx < _labelCount; otherLabelIdx++)
		{
			if (_labelCrossingMatrix[ourLabelIdx * _labelCount + otherLabelIdx] && _slotAssignedToLabel[otherLabelIdx] == slot)
				return true;
		}

		return false;
	}

	/// <summary>Compares two loops, by their index in the holder's list, by their slots on <c>_side</c>.</summary>
	private int CompareByRoutingSlot(int index1, int index2)
	{
		var model = _model;
		var lists = model.Lists;
		var hyperLoops = model.SelfHyperLoops;
		return JavaMath.CompareInt(hyperLoops.RoutingSlot(lists.Get(_slLoops, index1), _side), hyperLoops.RoutingSlot(lists.Get(_slLoops, index2), _side));
	}
}
