// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>The edges of ELK's <c>ElkEdge</c>, each with its labels and the section ELK's result gives it.</summary>
internal sealed partial class RrkGraph
{
	private int[] _firstContainedEdge = new int[FirstLength];
	private int[] _lastContainedEdge = new int[FirstLength];

	private int _edgeCount;
	private int[] _edgeSource = new int[FirstLength];
	private int[] _edgeTarget = new int[FirstLength];
	private int[] _edgeContainer = new int[FirstLength];
	private int[] _nextContainedEdge = new int[FirstLength];
	private int[] _edgeFirstLabel = new int[FirstLength];
	private int[] _edgeLabelCount = new int[FirstLength];
	private int[] _edgePointStart = new int[FirstLength];
	private int[] _edgePointCount = new int[FirstLength];

	private int _labelCount;
	private int[] _labelPlacement = new int[FirstLength];
	private bool[] _labelInline = new bool[FirstLength];
	private bool[] _labelText = new bool[FirstLength];

	private int _pointCount;

	/// <summary>The label's box: the input's size, then ELK's result, relative to its edge's <see cref="Container"/>.</summary>
	public double[] LabelX = new double[FirstLength];

	public double[] LabelY = new double[FirstLength];
	public double[] LabelWidth = new double[FirstLength];
	public double[] LabelHeight = new double[FirstLength];

	/// <summary>The points of every edge's section, each edge's a run of <see cref="SectionPointCount"/> from <see cref="SectionStart"/>.</summary>
	public double[] PointX = new double[FirstLength];

	public double[] PointY = new double[FirstLength];

	public int EdgeCount => _edgeCount;

	public int LabelCount => _labelCount;

	/// <summary>
	/// A new edge from <paramref name="source"/> to <paramref name="target"/>, without labels or a section. It is
	/// contained in the node <c>ElkGraphUtil.findBestEdgeContainment</c> gives, at the end of its edges, as
	/// <c>JsonImporter</c> moves each edge as it reads it.
	/// </summary>
	public int AddEdge(int source, int target)
	{
		var edge = _edgeCount;
		if (edge == _edgeSource.Length)
		{
			_edgeSource = RrkScratch.GrowInts(_edgeSource, edge + 1);
			_edgeTarget = RrkScratch.GrowInts(_edgeTarget, edge + 1);
			_edgeContainer = RrkScratch.GrowInts(_edgeContainer, edge + 1);
			_nextContainedEdge = RrkScratch.GrowInts(_nextContainedEdge, edge + 1);
			_edgeFirstLabel = RrkScratch.GrowInts(_edgeFirstLabel, edge + 1);
			_edgeLabelCount = RrkScratch.GrowInts(_edgeLabelCount, edge + 1);
			_edgePointStart = RrkScratch.GrowInts(_edgePointStart, edge + 1);
			_edgePointCount = RrkScratch.GrowInts(_edgePointCount, edge + 1);
		}

		var container = BestEdgeContainment(source, target);
		_edgeSource[edge] = source;
		_edgeTarget[edge] = target;
		_edgeContainer[edge] = container;
		_nextContainedEdge[edge] = -1;
		_edgeFirstLabel[edge] = _labelCount;
		_edgeLabelCount[edge] = 0;
		_edgePointStart[edge] = 0;
		_edgePointCount[edge] = -1;
		if (container >= 0)
		{
			if (_lastContainedEdge[container] < 0)
				_firstContainedEdge[container] = edge;
			else
				_nextContainedEdge[_lastContainedEdge[container]] = edge;
			_lastContainedEdge[container] = edge;
		}

		_edgeCount = edge + 1;
		return edge;
	}

	public int Source(int edge) => _edgeSource[edge];

	public int Target(int edge) => _edgeTarget[edge];

	/// <summary>The node that contains the edge, whose coordinates the edge's section and labels are in.</summary>
	public int Container(int edge) => _edgeContainer[edge];

	/// <summary>The first edge the node contains, or -1. The others follow by <see cref="NextContainedEdge"/>.</summary>
	public int FirstContainedEdge(int node) => _firstContainedEdge[node];

	public int NextContainedEdge(int edge) => _nextContainedEdge[edge];

	/// <summary>Whether both ends are one node, as <c>ElkEdge.isSelfloop</c>.</summary>
	public bool IsSelfLoop(int edge) => _edgeSource[edge] == _edgeTarget[edge];

	/// <summary>A new label at the end of the last edge's labels.</summary>
	/// <param name="text">Whether the label's text is not empty. ELK leaves out a label whose text is empty.</param>
	public int AddEdgeLabel(double width, double height, EdgeLabelPlacement placement, bool inline, bool text)
	{
		var label = AddLabel(width, height, placement, inline, text);
		_edgeLabelCount[_edgeCount - 1]++;
		return label;
	}

	/// <summary>The edge's first label. Its labels are the ids from it on, <see cref="EdgeLabelCount"/> of them.</summary>
	public int EdgeFirstLabel(int edge) => _edgeFirstLabel[edge];

	public int EdgeLabelCount(int edge) => _edgeLabelCount[edge];

	/// <summary>Whether the label's text is not empty.</summary>
	public bool HasText(int label) => _labelText[label];

	/// <summary><c>edgeLabels.placement</c>.</summary>
	public EdgeLabelPlacement Placement(int label) => (EdgeLabelPlacement)_labelPlacement[label];

	/// <summary><c>edgeLabels.inline</c>.</summary>
	public bool IsInline(int label) => _labelInline[label];

	/// <summary>Whether ELK gave the edge a section.</summary>
	public bool HasSection(int edge) => _edgePointCount[edge] >= 0;

	/// <summary>The id of the section's start in <see cref="PointX"/>. Its bend points and its end follow it.</summary>
	public int SectionStart(int edge) => _edgePointStart[edge];

	/// <summary>The number of the section's points, its start and end included, or -1 without a section.</summary>
	public int SectionPointCount(int edge) => _edgePointCount[edge];

	/// <summary>Starts the edge's section, whose points <see cref="AddSectionPoint"/> adds next.</summary>
	public void StartSection(int edge)
	{
		_edgePointStart[edge] = _pointCount;
		_edgePointCount[edge] = 0;
	}

	public void AddSectionPoint(int edge, double x, double y)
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
		_edgePointCount[edge]++;
	}

	/// <summary>
	/// The node <c>ElkGraphUtil.findBestEdgeContainment</c> gives an edge between two nodes: their parent when they are
	/// siblings, and otherwise their lowest common ancestor, where a node counts as its own.
	/// </summary>
	private int BestEdgeContainment(int source, int target)
	{
		if (_parent[source] == _parent[target])
			return _parent[source];
		if (source == _parent[target])
			return source;
		if (target == _parent[source])
			return target;
		var ancestor = source;
		while (ancestor >= 0 && ancestor != target && !IsDescendant(target, ancestor))
			ancestor = _parent[ancestor];
		return ancestor;
	}

	private int AddLabel(double width, double height, EdgeLabelPlacement placement, bool inline, bool text)
	{
		var label = _labelCount;
		if (label == LabelX.Length)
		{
			LabelX = RrkScratch.GrowDoubles(LabelX, label + 1);
			LabelY = RrkScratch.GrowDoubles(LabelY, label + 1);
			LabelWidth = RrkScratch.GrowDoubles(LabelWidth, label + 1);
			LabelHeight = RrkScratch.GrowDoubles(LabelHeight, label + 1);
			_labelPlacement = RrkScratch.GrowInts(_labelPlacement, label + 1);
			_labelInline = RrkScratch.GrowBools(_labelInline, label + 1);
			_labelText = RrkScratch.GrowBools(_labelText, label + 1);
		}

		LabelX[label] = 0.0;
		LabelY[label] = 0.0;
		LabelWidth[label] = width;
		LabelHeight[label] = height;
		_labelPlacement[label] = (int)placement;
		_labelInline[label] = inline;
		_labelText[label] = text;
		_labelCount = label + 1;
		return label;
	}
}
