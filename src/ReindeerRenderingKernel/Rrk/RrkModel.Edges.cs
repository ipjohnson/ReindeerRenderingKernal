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

	private int _labelCount;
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
		}

		_edgeSource[edge] = -1;
		_edgeTarget[edge] = -1;
		_edgeLabels[edge] = Lists.Create();
		_edgeBendPoints[edge] = Lists.Create();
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
		}

		LabelX[label] = 0.0;
		LabelY[label] = 0.0;
		LabelWidth[label] = 0.0;
		LabelHeight[label] = 0.0;
		_labelCount = label + 1;
		return label;
	}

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
