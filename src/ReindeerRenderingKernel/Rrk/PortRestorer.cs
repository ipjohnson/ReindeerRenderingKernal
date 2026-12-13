// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.loops.ordering.PortRestorer</c>: puts the hidden ports of a node's self loops back on the node,
/// each in an area at the start, middle or end of its side by the type of its loop, between the node's other ports.
/// </summary>
/// <remarks>
/// ELK's table of target areas is a list of <see cref="_areas"/> for each side and area, at
/// <c>(side - 1) * 3 + area</c>. Its multimap of loops by type is the holder's loops taken in their order for each type.
/// A port of a north or south dummy, which <c>northSouthPortConnectionSides</c> reads, comes from
/// <c>NorthSouthPortPreprocessor</c>, which mermaid's graphs do not run, so such a port is refused.
/// </remarks>
internal sealed class PortRestorer
{
	private const int FirstLength = 16;
	private const int Start = 0;
	private const int Middle = 1;
	private const int End = 2;
	private const int Areas = 3;

	private const int NorthWithWestConnections = 0;
	private const int AnyNorth = 1;
	private const int AnyEast = 2;
	private const int SouthWithEastConnections = 3;
	private const int AnySouth = 4;
	private const int AnyWest = 5;

	private readonly RrkScratch _scratch;
	private readonly RrkModel _model;
	private readonly RrkLists _areas = new RrkLists();
	private readonly IntComparison _bySLNetFlow;
	private readonly int[] _targetAreas = new int[4 * Areas];
	private readonly int[] _sides = new int[3];
	private int[] _sorted = new int[FirstLength];
	private int[] _hidden = new int[FirstLength];
	private int[] _oldPorts = new int[FirstLength];

	public PortRestorer(RrkScratch scratch)
	{
		_scratch = scratch;
		_model = scratch.Model;
		_bySLNetFlow = CompareBySLNetFlow;
	}

	/// <summary>
	/// Puts every hidden port of the holder back on its node and marks the ports and the holder not hidden, as
	/// <c>restorePorts</c>. The loops of each type are placed in ELK's order of the types.
	/// </summary>
	public void RestorePorts(int holder)
	{
		var model = _model;
		_areas.Reset();
		for (var i = 0; i < _targetAreas.Length; i++)
			_targetAreas[i] = _areas.Create();

		ProcessOneSideLoops(holder, model.NodeSelfLoopOrdering(model.SelfLoopHolders.LNode(holder)));
		ProcessTwoSideLoops(holder, SelfLoopType.TwoSidesCorner);
		ProcessThreeSideLoops(holder);
		ProcessFourSideLoops(holder);
		ProcessTwoSideLoops(holder, SelfLoopType.TwoSidesOpposing);

		RestoreToNode(holder);

		for (var i = 0; i < _targetAreas.Length; i++)
		{
			var area = _targetAreas[i];
			for (var p = 0; p < _areas.Count(area); p++)
				model.SelfLoopPorts.SetHidden(_areas.Get(area, p), false);
		}

		model.SelfLoopHolders.SetPortsHidden(holder, false);
	}

	/// <summary>
	/// Places the ports of each loop of one side, sorted by their self loops' net flow, in the middle of the side: all
	/// appended under <c>SEQUENCED</c>, and otherwise the first group prepended and the rest appended, as
	/// <c>processOneSideLoops</c>. <c>REVERSE_STACKED</c> takes the loops in reverse.
	/// </summary>
	private void ProcessOneSideLoops(int holder, SelfLoopOrderingStrategy ordering)
	{
		var model = _model;
		var lists = model.Lists;
		var hyperLoops = model.SelfHyperLoops;
		var loops = model.SelfLoopHolders.SLHyperLoops(holder);
		var count = lists.Count(loops);
		for (var k = 0; k < count; k++)
		{
			var slLoop = lists.Get(loops, ordering == SelfLoopOrderingStrategy.ReverseStacked ? count - 1 - k : k);
			if (hyperLoops.SelfLoopTypeOf(slLoop) != SelfLoopType.OneSide)
				continue;
			var slPorts = hyperLoops.SLPorts(slLoop);
			var side = model.Side(model.SelfLoopPorts.LPort(lists.Get(slPorts, 0)));
			var n = lists.Count(slPorts);
			_sorted = RrkScratch.GrowInts(_sorted, n);
			for (var i = 0; i < n; i++)
				_sorted[i] = lists.Get(slPorts, i);
			_scratch.Sort(_sorted.AsSpan(0, n), _bySLNetFlow);

			if (ordering == SelfLoopOrderingStrategy.Sequenced)
			{
				AddToTargetArea(_sorted.AsSpan(0, n), side, Middle, false);
			}
			else
			{
				var splitIndex = ComputePortListSplitIndex(n);
				AddToTargetArea(_sorted.AsSpan(0, splitIndex), side, Middle, true);
				AddToTargetArea(_sorted.AsSpan(splitIndex, n - splitIndex), side, Middle, false);
			}
		}
	}

	/// <summary>
	/// The index of the first port of the second group of <see cref="_sorted"/>, as <c>computePortListSplitIndex</c>,
	/// whose second search and test repeat the first's.
	/// </summary>
	private int ComputePortListSplitIndex(int count)
	{
		var selfLoopPorts = _model.SelfLoopPorts;
		var positiveNetFlowIndex = 0;
		for (; positiveNetFlowIndex < count; positiveNetFlowIndex++)
		{
			if (selfLoopPorts.SLNetFlow(_sorted[positiveNetFlowIndex]) > 0)
				break;
		}

		if (positiveNetFlowIndex > 0 && positiveNetFlowIndex < count - 1)
			return positiveNetFlowIndex;

		var nonNegativeNetFlowIndex = 0;
		for (; nonNegativeNetFlowIndex < count; nonNegativeNetFlowIndex++)
		{
			if (selfLoopPorts.SLNetFlow(_sorted[nonNegativeNetFlowIndex]) > 0)
				break;
		}

		if (nonNegativeNetFlowIndex > 0 && positiveNetFlowIndex < count - 1)
			return nonNegativeNetFlowIndex;

		return count / 2;
	}

	/// <summary>
	/// Prepends each loop's ports on its first side clockwise to the end of that side and appends those on its second side
	/// to the start of the other, as <c>processTwoSideCornerLoops</c> and <c>processTwoSideOpposingLoops</c>.
	/// </summary>
	private void ProcessTwoSideLoops(int holder, SelfLoopType type)
	{
		var model = _model;
		var lists = model.Lists;
		var loops = model.SelfLoopHolders.SLHyperLoops(holder);
		for (var l = 0; l < lists.Count(loops); l++)
		{
			var slLoop = lists.Get(loops, l);
			if (model.SelfHyperLoops.SelfLoopTypeOf(slLoop) != type)
				continue;
			SortedTwoSideLoopPortSides(model.SelfHyperLoops, slLoop, _sides);
			AddLoopToTargetArea(slLoop, (PortSide)_sides[0], End, true);
			AddLoopToTargetArea(slLoop, (PortSide)_sides[1], Start, false);
		}
	}

	/// <summary>
	/// Puts the two sides of the loop's ports in <paramref name="sides"/> clockwise, as <c>sortedTwoSideLoopPortSides</c>:
	/// in the order of <see cref="PortSide"/>, but west before north.
	/// </summary>
	public static void SortedTwoSideLoopPortSides(SelfHyperLoop hyperLoops, int slLoop, int[] sides)
	{
		var found = 0;
		for (var side = (int)PortSide.North; side <= (int)PortSide.West; side++)
		{
			if (hyperLoops.HasSLPortsOnSide(slLoop, (PortSide)side))
			{
				sides[found] = side;
				found++;
			}
		}

		if (sides[0] == (int)PortSide.North && sides[1] == (int)PortSide.West)
		{
			sides[0] = (int)PortSide.West;
			sides[1] = (int)PortSide.North;
		}
	}

	/// <summary>
	/// Prepends each loop's ports on its start side to that side's end, and appends those on its middle and end sides to
	/// their middle and start, as <c>processThreeSideLoops</c>.
	/// </summary>
	private void ProcessThreeSideLoops(int holder)
	{
		var model = _model;
		var lists = model.Lists;
		var loops = model.SelfLoopHolders.SLHyperLoops(holder);
		for (var l = 0; l < lists.Count(loops); l++)
		{
			var slLoop = lists.Get(loops, l);
			if (model.SelfHyperLoops.SelfLoopTypeOf(slLoop) != SelfLoopType.ThreeSides)
				continue;
			DetermineLoopConstellation(slLoop);
			AddLoopToTargetArea(slLoop, (PortSide)_sides[0], End, true);
			AddLoopToTargetArea(slLoop, (PortSide)_sides[1], Middle, false);
			AddLoopToTargetArea(slLoop, (PortSide)_sides[2], Start, false);
		}
	}

	/// <summary>Puts the loop's start, middle and end sides in <see cref="_sides"/>, clockwise from the side after the one it misses, as <c>determineLoopConstellation</c>.</summary>
	private void DetermineLoopConstellation(int slLoop)
	{
		var hyperLoops = _model.SelfHyperLoops;
		var first = PortSide.North;
		if (!hyperLoops.HasSLPortsOnSide(slLoop, PortSide.North))
			first = PortSide.East;
		else if (!hyperLoops.HasSLPortsOnSide(slLoop, PortSide.East))
			first = PortSide.South;
		else if (!hyperLoops.HasSLPortsOnSide(slLoop, PortSide.South))
			first = PortSide.West;
		for (var i = 0; i < 3; i++)
			_sides[i] = ((int)first + i - 1) % 4 + 1;
	}

	/// <summary>Appends each loop's ports on every side to that side's middle, as <c>processFourSideLoops</c>.</summary>
	private void ProcessFourSideLoops(int holder)
	{
		var model = _model;
		var lists = model.Lists;
		var loops = model.SelfLoopHolders.SLHyperLoops(holder);
		for (var l = 0; l < lists.Count(loops); l++)
		{
			var slLoop = lists.Get(loops, l);
			if (model.SelfHyperLoops.SelfLoopTypeOf(slLoop) != SelfLoopType.FourSides)
				continue;
			for (var side = (int)PortSide.North; side <= (int)PortSide.West; side++)
				AddLoopToTargetArea(slLoop, (PortSide)side, Middle, false);
		}
	}

	private void AddLoopToTargetArea(int slLoop, PortSide side, int area, bool prepend)
	{
		var lists = _model.Lists;
		var ports = _model.SelfHyperLoops.SLPortsBySide(slLoop, side);
		var start = lists.Start(ports);
		var count = lists.Count(ports);
		AddToTargetArea(lists.Items.AsSpan(start, count), side, area, prepend);
	}

	/// <summary>
	/// Adds the hidden ones of the ports, in reverse, to the start or the end of the side's area, as
	/// <c>addToTargetArea</c>.
	/// </summary>
	private void AddToTargetArea(Span<int> slPorts, PortSide side, int area, bool prepend)
	{
		var selfLoopPorts = _model.SelfLoopPorts;
		_hidden = RrkScratch.GrowInts(_hidden, slPorts.Length);
		var count = 0;
		for (var i = slPorts.Length - 1; i >= 0; i--)
		{
			if (selfLoopPorts.IsHidden(slPorts[i]))
			{
				_hidden[count] = slPorts[i];
				count++;
			}
		}

		var targetArea = TargetArea(side, area);
		for (var i = 0; i < count; i++)
		{
			if (prepend)
				_areas.Insert(targetArea, i, _hidden[i]);
			else
				_areas.Add(targetArea, _hidden[i]);
		}
	}

	private int TargetArea(PortSide side, int area) => _targetAreas[((int)side - 1) * Areas + area];

	/// <summary>
	/// Rebuilds the node's port list from the target areas and runs of its old ports, clockwise from the start of the
	/// north side, as <c>restorePorts</c> of a holder. Each run of old ports ends at the first port that does not belong
	/// to it.
	/// </summary>
	private void RestoreToNode(int holder)
	{
		var model = _model;
		var lists = model.Lists;
		var node = model.SelfLoopHolders.LNode(holder);
		var ports = model.Ports(node);
		var oldCount = lists.Count(ports);
		_oldPorts = RrkScratch.GrowInts(_oldPorts, oldCount);
		for (var i = 0; i < oldCount; i++)
			_oldPorts[i] = lists.Get(ports, i);
		lists.Clear(ports);

		var next = 0;
		AddAll(PortSide.North, Start, node);
		next = AddAllThat(node, oldCount, next, NorthWithWestConnections);
		AddAll(PortSide.North, Middle, node);
		next = AddAllThat(node, oldCount, next, AnyNorth);
		AddAll(PortSide.North, End, node);

		AddAll(PortSide.East, Start, node);
		AddAll(PortSide.East, Middle, node);
		next = AddAllThat(node, oldCount, next, AnyEast);
		AddAll(PortSide.East, End, node);

		AddAll(PortSide.South, Start, node);
		next = AddAllThat(node, oldCount, next, SouthWithEastConnections);
		AddAll(PortSide.South, Middle, node);
		next = AddAllThat(node, oldCount, next, AnySouth);
		AddAll(PortSide.South, End, node);

		AddAll(PortSide.West, Start, node);
		AddAllThat(node, oldCount, next, AnyWest);
		AddAll(PortSide.West, Middle, node);
		AddAll(PortSide.West, End, node);
	}

	/// <summary>Puts the port of each self loop port of the area on the node, at the end of its list, as <c>addAll</c>.</summary>
	private void AddAll(PortSide side, int area, int node)
	{
		var model = _model;
		var targetArea = TargetArea(side, area);
		for (var i = 0; i < _areas.Count(targetArea); i++)
			model.SetNode(model.SelfLoopPorts.LPort(_areas.Get(targetArea, i)), node);
	}

	/// <summary>
	/// Appends the old ports from <paramref name="fromIndex"/> while they meet the condition, and returns the index of
	/// the first that does not, as <c>addAllThat</c>.
	/// </summary>
	private int AddAllThat(int node, int oldCount, int fromIndex, int condition)
	{
		var model = _model;
		var ports = model.Ports(node);
		for (var i = fromIndex; i < oldCount; i++)
		{
			var lPort = _oldPorts[i];
			if (!Meets(lPort, condition))
				return i;
			model.Lists.Add(ports, lPort);
		}

		return oldCount;
	}

	private bool Meets(int lPort, int condition)
	{
		var side = _model.Side(lPort);
		switch (condition)
		{
			case NorthWithWestConnections:
				return side == PortSide.North && HasNorthSouthPortConnection(lPort, PortSide.West);
			case AnyNorth:
				return side == PortSide.North;
			case AnyEast:
				return side == PortSide.East;
			case SouthWithEastConnections:
				return side == PortSide.South && HasNorthSouthPortConnection(lPort, PortSide.East);
			case AnySouth:
				return side == PortSide.South;
			default:
				return side == PortSide.West;
		}
	}

	/// <summary>
	/// Whether the side is among <c>northSouthPortConnectionSides</c> of the port: none for a port without a port dummy.
	/// </summary>
	private bool HasNorthSouthPortConnection(int lPort, PortSide side)
	{
		if (_model.PortDummy(lPort) < 0)
			return false;
		throw new InvalidOperationException("A north or south port with a port dummy is not ported.");
	}

	private int CompareBySLNetFlow(int slPort1, int slPort2)
	{
		var selfLoopPorts = _model.SelfLoopPorts;
		return JavaMath.CompareInt(selfLoopPorts.SLNetFlow(slPort1), selfLoopPorts.SLNetFlow(slPort2));
	}
}
