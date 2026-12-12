// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>p5edges.orthogonal.HyperEdgeSegment</c> and <c>HyperEdgeSegmentDependency</c>, as arrays indexed by the id
/// of each segment and dependency, its place in the order it was made. A segment is the vertical part of the edges that
/// join a set of ports between two layers, with the coordinates where they enter and leave it. A dependency says that
/// one segment wants to lie left of another. <see cref="Reset"/> forgets every segment and dependency and keeps the
/// arrays.
/// </summary>
/// <remarks>
/// A segment's sorted lists of coordinates, ELK's <c>LinkedList&lt;Double&gt;</c>s, are lists of <see cref="Lists"/>
/// whose items index <see cref="Value"/>. ELK compares a coordinate it inserts with the <c>floatValue</c> of those in the
/// list, which GWT does not round, so elkjs compares the doubles themselves, as this does.
/// </remarks>
internal sealed partial class HyperEdgeSegments
{
	private const int FirstLength = 16;

	/// <summary>The lists of the segments' ports, coordinates and dependencies, and the lists of their users.</summary>
	public readonly RrkLists Lists = new RrkLists();

	private double[] _values = new double[FirstLength];
	private int _valueCount;

	private int _segmentCount;
	private int[] _ports = new int[FirstLength];
	private int[] _mark = new int[FirstLength];
	private int[] _routingSlot = new int[FirstLength];
	private double[] _start = new double[FirstLength];
	private double[] _end = new double[FirstLength];
	private int[] _incoming = new int[FirstLength];
	private int[] _outgoing = new int[FirstLength];
	private int[] _outgoingDependencies = new int[FirstLength];
	private int[] _incomingDependencies = new int[FirstLength];
	private int[] _outWeight = new int[FirstLength];
	private int[] _criticalOutWeight = new int[FirstLength];
	private int[] _inWeight = new int[FirstLength];
	private int[] _criticalInWeight = new int[FirstLength];
	private int[] _splitPartner = new int[FirstLength];
	private int[] _splitBy = new int[FirstLength];

	/// <summary>The number of segments made since the last <see cref="Reset"/>.</summary>
	public int SegmentCount => _segmentCount;

	public void Reset()
	{
		Lists.Reset();
		_valueCount = 0;
		_segmentCount = 0;
		_dependencyCount = 0;
	}

	/// <summary>A new segment with no ports, coordinates or dependencies, in routing slot 0, as the constructor makes one.</summary>
	public int Create()
	{
		var segment = _segmentCount;
		if (segment == _mark.Length)
		{
			_ports = RrkScratch.GrowInts(_ports, segment + 1);
			_mark = RrkScratch.GrowInts(_mark, segment + 1);
			_routingSlot = RrkScratch.GrowInts(_routingSlot, segment + 1);
			_start = RrkScratch.GrowDoubles(_start, segment + 1);
			_end = RrkScratch.GrowDoubles(_end, segment + 1);
			_incoming = RrkScratch.GrowInts(_incoming, segment + 1);
			_outgoing = RrkScratch.GrowInts(_outgoing, segment + 1);
			_outgoingDependencies = RrkScratch.GrowInts(_outgoingDependencies, segment + 1);
			_incomingDependencies = RrkScratch.GrowInts(_incomingDependencies, segment + 1);
			_outWeight = RrkScratch.GrowInts(_outWeight, segment + 1);
			_criticalOutWeight = RrkScratch.GrowInts(_criticalOutWeight, segment + 1);
			_inWeight = RrkScratch.GrowInts(_inWeight, segment + 1);
			_criticalInWeight = RrkScratch.GrowInts(_criticalInWeight, segment + 1);
			_splitPartner = RrkScratch.GrowInts(_splitPartner, segment + 1);
			_splitBy = RrkScratch.GrowInts(_splitBy, segment + 1);
		}

		_ports[segment] = Lists.Create();
		_mark[segment] = 0;
		_routingSlot[segment] = 0;
		_start[segment] = double.NaN;
		_end[segment] = double.NaN;
		_incoming[segment] = Lists.Create();
		_outgoing[segment] = Lists.Create();
		_outgoingDependencies[segment] = Lists.Create();
		_incomingDependencies[segment] = Lists.Create();
		_outWeight[segment] = 0;
		_criticalOutWeight[segment] = 0;
		_inWeight[segment] = 0;
		_criticalInWeight[segment] = 0;
		_splitPartner[segment] = -1;
		_splitBy[segment] = -1;
		_segmentCount = segment + 1;
		return segment;
	}

	/// <summary>The coordinate a coordinate list's item indexes.</summary>
	public double Value(int item) => _values[item];

	/// <summary>The coordinate at <paramref name="index"/> of a list of coordinates.</summary>
	public double ValueAt(int list, int index) => _values[Lists.Get(list, index)];

	/// <summary>Adds a coordinate at the end of a list of coordinates, as <c>LinkedList.add</c>.</summary>
	public void AddValue(int list, double value) => Lists.Add(list, NewValue(value));

	/// <summary>The segment's ports, in the order <see cref="AddPortPositions"/> met them.</summary>
	public int Ports(int segment) => _ports[segment];

	/// <summary>The mark of <see cref="HyperEdgeCycleDetector"/>, which also orders the segments as <c>compareTo</c> does.</summary>
	public int Mark(int segment) => _mark[segment];

	public void SetMark(int segment, int mark) => _mark[segment] = mark;

	/// <summary>The segment's routing slot, which decides its distance from the layer before.</summary>
	public int RoutingSlot(int segment) => _routingSlot[segment];

	public void SetRoutingSlot(int segment, int slot) => _routingSlot[segment] = slot;

	/// <summary>The least coordinate of the segment, NaN while it has none.</summary>
	public double StartCoordinate(int segment) => _start[segment];

	/// <summary>The greatest coordinate of the segment, NaN while it has none.</summary>
	public double EndCoordinate(int segment) => _end[segment];

	/// <summary>The sorted coordinates where the edges from the source layer enter the segment.</summary>
	public int IncomingCoordinates(int segment) => _incoming[segment];

	/// <summary>The sorted coordinates where the edges to the target layer leave the segment.</summary>
	public int OutgoingCoordinates(int segment) => _outgoing[segment];

	public int OutgoingDependencies(int segment) => _outgoingDependencies[segment];

	public int IncomingDependencies(int segment) => _incomingDependencies[segment];

	public int OutWeight(int segment) => _outWeight[segment];

	public void SetOutWeight(int segment, int weight) => _outWeight[segment] = weight;

	public int CriticalOutWeight(int segment) => _criticalOutWeight[segment];

	public void SetCriticalOutWeight(int segment, int weight) => _criticalOutWeight[segment] = weight;

	public int InWeight(int segment) => _inWeight[segment];

	public void SetInWeight(int segment, int weight) => _inWeight[segment] = weight;

	public int CriticalInWeight(int segment) => _criticalInWeight[segment];

	public void SetCriticalInWeight(int segment, int weight) => _criticalInWeight[segment] = weight;

	/// <summary>The other segment of a split, or -1 when the segment was not split.</summary>
	public int SplitPartner(int segment) => _splitPartner[segment];

	public void SetSplitPartner(int segment, int partner) => _splitPartner[segment] = partner;

	/// <summary>The segment whose conflict made this one split, set on one of the two partners only, or -1.</summary>
	public int SplitBy(int segment) => _splitBy[segment];

	public void SetSplitBy(int segment, int splitBy) => _splitBy[segment] = splitBy;

	/// <summary>The segment's end coordinate less its start coordinate, as <c>getLength</c>.</summary>
	public double Length(int segment) => _end[segment] - _start[segment];

	/// <summary>Whether the segment joins more than two ports, as <c>representsHyperedge</c>.</summary>
	public bool RepresentsHyperedge(int segment) => Lists.Count(_incoming[segment]) + Lists.Count(_outgoing[segment]) > 2;

	/// <summary>Whether a split made the segment as the partner of another, as <c>isDummy</c>.</summary>
	public bool IsDummy(int segment) => _splitPartner[segment] >= 0 && _splitBy[segment] < 0;

	/// <summary>
	/// Adds the port and every port joined to it by an edge, in the order <c>getConnectedPorts</c> gives them, to the
	/// segment, with their coordinates on its source or target side, as <c>addPortPositions</c>.
	/// <paramref name="portSegment"/> maps each port to its segment, or to -1.
	/// </summary>
	public void AddPortPositions(RoutingDirection direction, RrkModel model, int port, int segment, int[] portSegment)
	{
		portSegment[port] = segment;
		Lists.Add(_ports[segment], port);
		var portPos = BaseRoutingDirectionStrategy.PortPositionOnHyperNode(direction, model, port);
		if (model.Side(port) == BaseRoutingDirectionStrategy.SourcePortSide(direction))
			InsertSorted(_incoming[segment], portPos);
		else
			InsertSorted(_outgoing[segment], portPos);
		RecomputeExtent(segment);

		var lists = model.Lists;
		var incoming = model.Incoming(port);
		for (var i = 0; i < lists.Count(incoming); i++)
		{
			var other = model.Source(lists.Get(incoming, i));
			if (portSegment[other] < 0)
				AddPortPositions(direction, model, other, segment, portSegment);
		}

		var outgoing = model.Outgoing(port);
		for (var i = 0; i < lists.Count(outgoing); i++)
		{
			var other = model.Target(lists.Get(outgoing, i));
			if (portSegment[other] < 0)
				AddPortPositions(direction, model, other, segment, portSegment);
		}
	}

	/// <summary>Inserts the coordinate before the first greater one, unless an equal one is there, as <c>insertSorted</c>.</summary>
	private void InsertSorted(int list, double value)
	{
		var count = Lists.Count(list);
		for (var i = 0; i < count; i++)
		{
			var next = ValueAt(list, i);
			if (next == value)
				return;
			if (next > value)
			{
				Lists.Insert(list, i, NewValue(value));
				return;
			}
		}

		Lists.Add(list, NewValue(value));
	}

	private int NewValue(double value)
	{
		_values = RrkScratch.GrowDoubles(_values, _valueCount + 1);
		_values[_valueCount] = value;
		var item = _valueCount;
		_valueCount++;
		return item;
	}

	/// <summary>Sets the start and end coordinates from the first and last of both coordinate lists, as <c>recomputeExtent</c>.</summary>
	public void RecomputeExtent(int segment)
	{
		_start[segment] = double.NaN;
		_end[segment] = double.NaN;
		RecomputeExtentOf(segment, _incoming[segment]);
		RecomputeExtentOf(segment, _outgoing[segment]);
	}

	private void RecomputeExtentOf(int segment, int positions)
	{
		var count = Lists.Count(positions);
		if (count == 0)
			return;
		var first = ValueAt(positions, 0);
		var last = ValueAt(positions, count - 1);
		_start[segment] = double.IsNaN(_start[segment]) ? first : JavaMath.Min(_start[segment], first);
		_end[segment] = double.IsNaN(_end[segment]) ? last : JavaMath.Max(_end[segment], last);
	}

	/// <summary>
	/// Two new segments that show what a split of the segment would give, as <c>simulateSplit</c>: the returned one with
	/// the segment's incoming coordinates and its split cause, and its <see cref="SplitPartner"/> with the outgoing
	/// coordinates.
	/// </summary>
	public int SimulateSplit(int segment)
	{
		var newSplit = Create();
		var newSplitPartner = Create();
		CopyValues(_incoming[segment], _incoming[newSplit]);
		_splitBy[newSplit] = _splitBy[segment];
		_splitPartner[newSplit] = newSplitPartner;
		RecomputeExtent(newSplit);

		CopyValues(_outgoing[segment], _outgoing[newSplitPartner]);
		_splitPartner[newSplitPartner] = newSplit;
		RecomputeExtent(newSplitPartner);
		return newSplit;
	}

	/// <summary>
	/// Splits the segment at <paramref name="splitPosition"/>, as <c>splitAt</c>: a new partner takes its outgoing
	/// coordinates, the two are joined at the position, and the segment's dependencies are removed. Returns the partner.
	/// </summary>
	public int SplitAt(int segment, double splitPosition)
	{
		var partner = Create();
		_splitPartner[segment] = partner;
		_splitPartner[partner] = segment;

		CopyValues(_outgoing[segment], _outgoing[partner]);
		Lists.Clear(_outgoing[segment]);

		AddValue(_outgoing[segment], splitPosition);
		AddValue(_incoming[partner], splitPosition);

		RecomputeExtent(segment);
		RecomputeExtent(partner);

		while (Lists.Count(_incomingDependencies[segment]) > 0)
			RemoveDependency(Lists.Get(_incomingDependencies[segment], 0));
		while (Lists.Count(_outgoingDependencies[segment]) > 0)
			RemoveDependency(Lists.Get(_outgoingDependencies[segment], 0));
		return partner;
	}

	/// <summary>Adds the coordinates of one list at the end of another, as <c>addAll</c>.</summary>
	private void CopyValues(int from, int to)
	{
		var count = Lists.Count(from);
		for (var i = 0; i < count; i++)
			Lists.Add(to, Lists.Get(from, i));
	}
}
