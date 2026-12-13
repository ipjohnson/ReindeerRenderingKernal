// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>The edges of ELK's <c>LEdge</c> with their bend points, and the labels of <c>LLabel</c>.</summary>
internal sealed partial class RrkModel
{
	private int _edgeCount;
	private int[] _edgeSource = new int[FirstLength];
	private int[] _edgeTarget = new int[FirstLength];
	private int[] _edgeLabels = new int[FirstLength];
	private int[] _edgeBendPoints = new int[FirstLength];
	private int[] _edgeOrigin = new int[FirstLength];
	private int[] _edgeModelOrder = new int[FirstLength];
	private int[] _edgeCoordinateOrigin = new int[FirstLength];
	private bool[] _edgeHasTargetOffset = new bool[FirstLength];
	private bool[] _edgeReversed = new bool[FirstLength];
	private int[] _edgeOriginalOppositePort = new int[FirstLength];
	private int[] _edgeSegments = new int[FirstLength];
	private int[] _edgeSegmentGraph = new int[FirstLength];
	private int[] _edgeSegmentType = new int[FirstLength];
	public double[] EdgeThickness = new double[FirstLength];
	public double[] EdgeTargetOffsetX = new double[FirstLength];
	public double[] EdgeTargetOffsetY = new double[FirstLength];

	private int _labelCount;
	private int[] _labelOrigin = new int[FirstLength];
	private int[] _labelPlacement = new int[FirstLength];
	private int[] _labelEndLabelEdge = new int[FirstLength];
	private bool[] _labelInline = new bool[FirstLength];
	private int[] _labelSide = new int[FirstLength];
	private int[] _labelOriginalEdge = new int[FirstLength];
	public double[] LabelX = new double[FirstLength];
	public double[] LabelY = new double[FirstLength];
	public double[] LabelWidth = new double[FirstLength];
	public double[] LabelHeight = new double[FirstLength];

	private int _pointCount;
	public double[] PointX = new double[FirstLength];
	public double[] PointY = new double[FirstLength];

	public int EdgeCount => _edgeCount;

	public int LabelCount => _labelCount;

	public int PointCount => _pointCount;

	/// <summary>A new <c>LEdge</c> without ends, labels or bend points.</summary>
	public int AddEdge()
	{
		var edge = _edgeCount;
		if (edge == _edgeSource.Length)
		{
			_edgeSource = RrkScratch.GrowInts(_edgeSource, edge + 1);
			_edgeTarget = RrkScratch.GrowInts(_edgeTarget, edge + 1);
			_edgeLabels = RrkScratch.GrowInts(_edgeLabels, edge + 1);
			_edgeBendPoints = RrkScratch.GrowInts(_edgeBendPoints, edge + 1);
			_edgeOrigin = RrkScratch.GrowInts(_edgeOrigin, edge + 1);
			_edgeModelOrder = RrkScratch.GrowInts(_edgeModelOrder, edge + 1);
			_edgeCoordinateOrigin = RrkScratch.GrowInts(_edgeCoordinateOrigin, edge + 1);
			_edgeHasTargetOffset = RrkScratch.GrowBools(_edgeHasTargetOffset, edge + 1);
			_edgeReversed = RrkScratch.GrowBools(_edgeReversed, edge + 1);
			_edgeOriginalOppositePort = RrkScratch.GrowInts(_edgeOriginalOppositePort, edge + 1);
			_edgeSegments = RrkScratch.GrowInts(_edgeSegments, edge + 1);
			_edgeSegmentGraph = RrkScratch.GrowInts(_edgeSegmentGraph, edge + 1);
			_edgeSegmentType = RrkScratch.GrowInts(_edgeSegmentType, edge + 1);
			EdgeThickness = RrkScratch.GrowDoubles(EdgeThickness, edge + 1);
			EdgeTargetOffsetX = RrkScratch.GrowDoubles(EdgeTargetOffsetX, edge + 1);
			EdgeTargetOffsetY = RrkScratch.GrowDoubles(EdgeTargetOffsetY, edge + 1);
		}

		_edgeSource[edge] = -1;
		_edgeTarget[edge] = -1;
		_edgeLabels[edge] = Lists.Create();
		_edgeBendPoints[edge] = Lists.Create();
		_edgeOrigin[edge] = -1;
		_edgeModelOrder[edge] = -1;
		_edgeCoordinateOrigin[edge] = -1;
		_edgeHasTargetOffset[edge] = false;
		_edgeReversed[edge] = false;
		_edgeOriginalOppositePort[edge] = -1;
		_edgeSegments[edge] = -1;
		_edgeSegmentGraph[edge] = -1;
		_edgeSegmentType[edge] = (int)PortType.Undefined;
		EdgeThickness[edge] = 1.0;
		EdgeTargetOffsetX[edge] = 0.0;
		EdgeTargetOffsetY[edge] = 0.0;
		_edgeCount = edge + 1;
		return edge;
	}

	/// <summary>The port the edge leaves, or -1.</summary>
	public int Source(int edge) => _edgeSource[edge];

	/// <summary>The port the edge enters, or -1.</summary>
	public int Target(int edge) => _edgeTarget[edge];

	/// <summary>Moves the edge from its source's outgoing edges to the end of <paramref name="port"/>'s, as <c>LEdge.setSource</c>.</summary>
	public void SetSource(int edge, int port)
	{
		var old = _edgeSource[edge];
		if (old >= 0)
			Lists.Remove(_portOutgoing[old], edge);
		_edgeSource[edge] = port;
		if (port >= 0)
			Lists.Add(_portOutgoing[port], edge);
	}

	/// <summary>Moves the edge from its target's incoming edges to the end of <paramref name="port"/>'s, as <c>LEdge.setTarget</c>.</summary>
	public void SetTarget(int edge, int port)
	{
		var old = _edgeTarget[edge];
		if (old >= 0)
			Lists.Remove(_portIncoming[old], edge);
		_edgeTarget[edge] = port;
		if (port >= 0)
			Lists.Add(_portIncoming[port], edge);
	}

	/// <summary>Moves the edge to <paramref name="index"/> of <paramref name="port"/>'s incoming edges, as <c>LEdge.setTargetAndInsertAtIndex</c>.</summary>
	public void SetTargetAndInsertAtIndex(int edge, int port, int index)
	{
		var old = _edgeTarget[edge];
		if (old >= 0)
			Lists.Remove(_portIncoming[old], edge);
		_edgeTarget[edge] = port;
		if (port >= 0)
			Lists.Insert(_portIncoming[port], index, edge);
	}

	public int EdgeLabels(int edge) => _edgeLabels[edge];

	/// <summary>The edge of <see cref="RrkGraph"/> the edge stands for, ELK's <c>ORIGIN</c>, or -1.</summary>
	public int EdgeOrigin(int edge) => _edgeOrigin[edge];

	public void SetEdgeOrigin(int edge, int origin) => _edgeOrigin[edge] = origin;

	/// <summary>The edge's <c>MODEL_ORDER</c>, or -1 where ELK sets none.</summary>
	public int EdgeModelOrder(int edge) => _edgeModelOrder[edge];

	public void SetEdgeModelOrder(int edge, int order) => _edgeModelOrder[edge] = order;

	/// <summary>
	/// The edge's <c>COORDINATE_SYSTEM_ORIGIN</c>: the graph its result is relative to when that is not the graph of its
	/// source, or -1.
	/// </summary>
	public int CoordinateSystemOrigin(int edge) => _edgeCoordinateOrigin[edge];

	public void SetCoordinateSystemOrigin(int edge, int graph) => _edgeCoordinateOrigin[edge] = graph;

	/// <summary>Whether the edge has a <c>TARGET_OFFSET</c>, which <see cref="EdgeTargetOffsetX"/> and <see cref="EdgeTargetOffsetY"/> hold.</summary>
	public bool HasTargetOffset(int edge) => _edgeHasTargetOffset[edge];

	public void SetTargetOffset(int edge, double x, double y)
	{
		_edgeHasTargetOffset[edge] = true;
		EdgeTargetOffsetX[edge] = x;
		EdgeTargetOffsetY[edge] = y;
	}

	/// <summary>Whether a processor reversed the edge, ELK's <c>REVERSED</c>.</summary>
	public bool IsReversed(int edge) => _edgeReversed[edge];

	/// <summary>
	/// Gives <paramref name="target"/> the properties of <paramref name="source"/>, as <c>LEdge.copyProperties</c> does:
	/// its origin, model order, coordinate system origin, target offset, thickness, whether it is reversed and its original
	/// opposite port.
	/// </summary>
	public void CopyEdgeProperties(int source, int target)
	{
		_edgeOrigin[target] = _edgeOrigin[source];
		_edgeModelOrder[target] = _edgeModelOrder[source];
		_edgeCoordinateOrigin[target] = _edgeCoordinateOrigin[source];
		_edgeHasTargetOffset[target] = _edgeHasTargetOffset[source];
		EdgeTargetOffsetX[target] = EdgeTargetOffsetX[source];
		EdgeTargetOffsetY[target] = EdgeTargetOffsetY[source];
		EdgeThickness[target] = EdgeThickness[source];
		_edgeReversed[target] = _edgeReversed[source];
		_edgeOriginalOppositePort[target] = _edgeOriginalOppositePort[source];
	}

	/// <summary>
	/// The port a hidden edge was attached to at the end <see cref="LayerConstraintPreprocessor"/> took off it, ELK's
	/// <c>ORIGINAL_OPPOSITE_PORT</c>, or -1.
	/// </summary>
	public int OriginalOppositePort(int edge) => _edgeOriginalOppositePort[edge];

	public void SetOriginalOppositePort(int edge, int port) => _edgeOriginalOppositePort[edge] = port;

	/// <summary>
	/// The list of the segments <see cref="CompoundGraphPreprocessor"/> cut the edge across a container's border into,
	/// its values of <c>CROSS_HIERARCHY_MAP</c> in the order they were made, or -1 for an edge it did not cut.
	/// </summary>
	public int Segments(int edge) => _edgeSegments[edge];

	public void SetSegments(int edge, int list) => _edgeSegments[edge] = list;

	/// <summary>The graph of a segment's <c>CrossHierarchyEdge</c>, or -1 for an edge that is no segment.</summary>
	public int SegmentGraph(int edge) => _edgeSegmentGraph[edge];

	/// <summary>The type of a segment's <c>CrossHierarchyEdge</c>: <see cref="PortType.Output"/> on the way out of the source's containers.</summary>
	public PortType SegmentType(int edge) => (PortType)_edgeSegmentType[edge];

	public void SetSegment(int edge, int graph, PortType type)
	{
		_edgeSegmentGraph[edge] = graph;
		_edgeSegmentType[edge] = (int)type;
	}

	/// <summary>
	/// Turns the edge round, as <c>LEdge.reverse</c> does: its source becomes its target and the other way round, head
	/// and tail labels swap, <see cref="IsReversed"/> flips and the bend points run backwards. Mermaid's input makes no
	/// collector ports, so the ports are never adapted.
	/// </summary>
	public void Reverse(int edge)
	{
		var oldSource = _edgeSource[edge];
		var oldTarget = _edgeTarget[edge];
		SetSource(edge, -1);
		SetTarget(edge, -1);
		SetSource(edge, oldTarget);
		SetTarget(edge, oldSource);

		var labels = _edgeLabels[edge];
		for (var i = 0; i < Lists.Count(labels); i++)
		{
			var label = Lists.Get(labels, i);
			var placement = LabelPlacement(label);
			if (placement == EdgeLabelPlacement.Tail)
				SetLabelPlacement(label, EdgeLabelPlacement.Head);
			else if (placement == EdgeLabelPlacement.Head)
				SetLabelPlacement(label, EdgeLabelPlacement.Tail);
		}

		_edgeReversed[edge] = !_edgeReversed[edge];

		var points = _edgeBendPoints[edge];
		var count = Lists.Count(points);
		for (var low = 0; low < count / 2; low++)
		{
			var high = count - 1 - low;
			var held = Lists.Get(points, low);
			Lists.Set(points, low, Lists.Get(points, high));
			Lists.Set(points, high, held);
		}
	}

	/// <summary>The list of the edge's bend points, each an id of <see cref="PointX"/> and <see cref="PointY"/>.</summary>
	public int BendPoints(int edge) => _edgeBendPoints[edge];

	/// <summary>Whether both ends are ports of one node, as <c>LEdge.isSelfLoop</c>.</summary>
	public bool IsSelfLoop(int edge)
	{
		var source = _edgeSource[edge];
		var target = _edgeTarget[edge];
		if (source < 0 || target < 0)
			return false;
		return _portNode[source] >= 0 && _portNode[source] == _portNode[target];
	}

	/// <summary>Whether the edge joins two nodes of one layer and is not a self loop, as <c>LEdge.isInLayerEdge</c>.</summary>
	public bool IsInLayerEdge(int edge) => !IsSelfLoop(edge) && _nodeLayer[_portNode[_edgeSource[edge]]] == _nodeLayer[_portNode[_edgeTarget[edge]]];

	/// <summary>The node at the other end of the edge from <paramref name="node"/>, as <c>LEdge.getOther(LNode)</c>.</summary>
	public int OtherNode(int edge, int node)
	{
		var source = _portNode[_edgeSource[edge]];
		var target = _portNode[_edgeTarget[edge]];
		if (node == source)
			return target;
		if (node == target)
			return source;
		throw new ArgumentException("'node' must either be the source node or target node of the edge.");
	}

	/// <summary>A new <c>LLabel</c>. The caller adds it to the list of its node, port or edge.</summary>
	public int AddLabel()
	{
		var label = _labelCount;
		if (label == LabelX.Length)
		{
			LabelX = RrkScratch.GrowDoubles(LabelX, label + 1);
			LabelY = RrkScratch.GrowDoubles(LabelY, label + 1);
			LabelWidth = RrkScratch.GrowDoubles(LabelWidth, label + 1);
			LabelHeight = RrkScratch.GrowDoubles(LabelHeight, label + 1);
			_labelOrigin = RrkScratch.GrowInts(_labelOrigin, label + 1);
			_labelPlacement = RrkScratch.GrowInts(_labelPlacement, label + 1);
			_labelEndLabelEdge = RrkScratch.GrowInts(_labelEndLabelEdge, label + 1);
			_labelInline = RrkScratch.GrowBools(_labelInline, label + 1);
			_labelSide = RrkScratch.GrowInts(_labelSide, label + 1);
			_labelOriginalEdge = RrkScratch.GrowInts(_labelOriginalEdge, label + 1);
		}

		_labelOrigin[label] = -1;
		_labelPlacement[label] = (int)EdgeLabelPlacement.Center;
		_labelEndLabelEdge[label] = -1;
		_labelInline[label] = false;
		_labelSide[label] = (int)LabelSide.Unknown;
		_labelOriginalEdge[label] = -1;
		LabelX[label] = 0.0;
		LabelY[label] = 0.0;
		LabelWidth[label] = 0.0;
		LabelHeight[label] = 0.0;
		_labelCount = label + 1;
		return label;
	}

	/// <summary>The label of <see cref="RrkGraph"/> the label stands for, ELK's <c>ORIGIN</c>, or -1.</summary>
	public int LabelOrigin(int label) => _labelOrigin[label];

	public void SetLabelOrigin(int label, int origin) => _labelOrigin[label] = origin;

	/// <summary>The label's <c>edgeLabels.placement</c>, ELK's default <see cref="EdgeLabelPlacement.Center"/> for a node label.</summary>
	public EdgeLabelPlacement LabelPlacement(int label) => (EdgeLabelPlacement)_labelPlacement[label];

	public void SetLabelPlacement(int label, EdgeLabelPlacement placement) => _labelPlacement[label] = (int)placement;

	/// <summary>The edge an end label belonged to before a processor moved it, ELK's <c>END_LABEL_EDGE</c>, or -1.</summary>
	public int EndLabelEdge(int label) => _labelEndLabelEdge[label];

	public void SetEndLabelEdge(int label, int edge) => _labelEndLabelEdge[label] = edge;

	/// <summary>The label's <c>edgeLabels.inline</c>.</summary>
	public bool IsInline(int label) => _labelInline[label];

	public void SetInline(int label, bool inline) => _labelInline[label] = inline;

	/// <summary>The side of its edge the label goes on, ELK's <c>LABEL_SIDE</c> of a label, which <see cref="LabelSideSelector"/> sets.</summary>
	public LabelSide LabelSideOf(int label) => (LabelSide)_labelSide[label];

	public void SetLabelSide(int label, LabelSide side) => _labelSide[label] = (int)side;

	/// <summary>The edge across a border whose label moved to one of its segments, ELK's <c>ORIGINAL_LABEL_EDGE</c>, or -1.</summary>
	public int OriginalLabelEdge(int label) => _labelOriginalEdge[label];

	public void SetOriginalLabelEdge(int label, int edge) => _labelOriginalEdge[label] = edge;

	/// <summary>A new point of a <c>KVectorChain</c>, such as an edge's bend point.</summary>
	public int AddPoint(double x, double y)
	{
		var point = _pointCount;
		if (point == PointX.Length)
		{
			PointX = RrkScratch.GrowDoubles(PointX, point + 1);
			PointY = RrkScratch.GrowDoubles(PointY, point + 1);
		}

		PointX[point] = x;
		PointY[point] = y;
		_pointCount = point + 1;
		return point;
	}
}
