// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's graph of <c>ElkNode</c>, <c>ElkEdge</c> and <c>ElkLabel</c> as mermaid gives it to elkjs, with the layout options
/// mermaid sets, and ELK's result once <see cref="ElkGraphLayoutTransferrer"/> has written it. Each element is an id,
/// its place in the order it was added, and -1 is ELK's null. Node 0 is the root. <see cref="Reset"/> empties the graph
/// and keeps every array.
/// </summary>
/// <remarks>
/// Mermaid gives no ports, no edge sections and no option this class does not hold. An option a node does not set
/// keeps ELK's default, and a node's <see cref="HierarchyHandling"/> is set on every node, as
/// <c>RecursiveGraphLayoutEngine.evaluateHierarchyHandlingInheritance</c> leaves it.
/// </remarks>
internal sealed partial class RrkGraph
{
	private const int FirstLength = 16;

	/// <summary><c>CoreOptions.PADDING</c>'s default on each side.</summary>
	private const double DefaultPadding = 12.0;

	/// <summary><c>ContentAlignment.topLeft()</c>, the default of <c>CoreOptions.CONTENT_ALIGNMENT</c>.</summary>
	private const int TopLeft = (1 << (int)ContentAlignment.VTop) | (1 << (int)ContentAlignment.HLeft);

	/// <summary>The default of <c>randomSeed</c> that ELK Layered declares.</summary>
	public const int DefaultRandomSeed = 1;

	/// <summary><c>LayeredOptions.THOROUGHNESS</c>'s default.</summary>
	public const int DefaultThoroughness = 7;

	private int _nodeCount;
	private int[] _parent = new int[FirstLength];
	private int[] _firstChild = new int[FirstLength];
	private int[] _lastChild = new int[FirstLength];
	private int[] _nextSibling = new int[FirstLength];
	private int[] _hierarchy = new int[FirstLength];
	private int[] _direction = new int[FirstLength];
	private int[] _nodeLabel = new int[FirstLength];
	private int[] _randomSeed = new int[FirstLength];
	private int[] _thoroughness = new int[FirstLength];
	private bool[] _layered = new bool[FirstLength];
	private bool[] _box = new bool[FirstLength];
	private bool[] _paddingSet = new bool[FirstLength];
	private bool[] _aspectRatioSet = new bool[FirstLength];
	private bool[] _expandNodes = new bool[FirstLength];
	private int[] _contentAlignment = new int[FirstLength];
	private bool[] _considerModelOrder = new bool[FirstLength];
	private bool[] _unnecessaryBendpoints = new bool[FirstLength];
	private int[] _fixedAlignment = new int[FirstLength];
	private bool[] _hasSpacingBase = new bool[FirstLength];
	private bool[] _spacingSet = new bool[FirstLength * RrkModel.SpacingOptions];
	private bool[] _minimumSizeConstraint = new bool[FirstLength];
	private bool[] _nodeLabelsConstraint = new bool[FirstLength];
	private bool[] _firstLayer = new bool[FirstLength];
	private bool[] _centerPorts = new bool[FirstLength];
	private double[] _spacingBase = new double[FirstLength];
	private double[] _spacing = new double[FirstLength * RrkModel.SpacingOptions];
	private double[] _portsSurrounding = new double[FirstLength];
	private double[] _aspectRatio = new double[FirstLength];

	private int _runCount;
	private int[] _runs = new int[FirstLength];
	private int[] _queue = new int[FirstLength];

	/// <summary>The node's x relative to its parent: the input's, then ELK's result.</summary>
	public double[] X = new double[FirstLength];

	public double[] Y = new double[FirstLength];
	public double[] Width = new double[FirstLength];
	public double[] Height = new double[FirstLength];

	/// <summary><c>CoreOptions.PADDING</c> of each node, at four times its id in the order of <see cref="RrkModel.Top"/>.</summary>
	public double[] Padding = new double[FirstLength * 4];

	/// <summary><c>CoreOptions.NODE_SIZE_MINIMUM</c> of each node.</summary>
	public double[] MinimumWidth = new double[FirstLength];

	public double[] MinimumHeight = new double[FirstLength];

	public int NodeCount => _nodeCount;

	/// <summary>The number of layout runs <see cref="LayoutRuns"/> found.</summary>
	public int RunCount => _runCount;

	/// <summary>Empties the graph and keeps its arrays.</summary>
	public void Reset()
	{
		_nodeCount = 0;
		_runCount = 0;
		_edgeCount = 0;
		_labelCount = 0;
		_pointCount = 0;
	}

	/// <summary>
	/// A new node at the end of <paramref name="parent"/>'s children, or the root with -1, with ELK's defaults: no
	/// options set, <see cref="HierarchyHandling.IncludeChildren"/>, <see cref="Direction.Undefined"/>, laid out by ELK
	/// Layered, and the padding of 12 on each side, ELK Layered's default.
	/// </summary>
	public int AddNode(int parent, double width, double height)
	{
		var node = _nodeCount;
		if (node == _parent.Length)
			GrowNodes(node + 1);
		_parent[node] = parent;
		_firstChild[node] = -1;
		_lastChild[node] = -1;
		_nextSibling[node] = -1;
		_hierarchy[node] = (int)HierarchyHandling.IncludeChildren;
		_direction[node] = (int)Direction.Undefined;
		_nodeLabel[node] = -1;
		_randomSeed[node] = DefaultRandomSeed;
		_thoroughness[node] = DefaultThoroughness;
		_layered[node] = true;
		_box[node] = false;
		_paddingSet[node] = false;
		_aspectRatioSet[node] = false;
		_expandNodes[node] = false;
		_contentAlignment[node] = TopLeft;
		_aspectRatio[node] = 0.0;
		_considerModelOrder[node] = false;
		_unnecessaryBendpoints[node] = false;
		_fixedAlignment[node] = (int)FixedAlignment.None;
		_hasSpacingBase[node] = false;
		_minimumSizeConstraint[node] = false;
		_nodeLabelsConstraint[node] = false;
		_firstLayer[node] = false;
		_centerPorts[node] = false;
		_spacingBase[node] = 0.0;
		_portsSurrounding[node] = 0.0;
		for (var option = 0; option < RrkModel.SpacingOptions; option++)
		{
			_spacing[node * RrkModel.SpacingOptions + option] = 0.0;
			_spacingSet[node * RrkModel.SpacingOptions + option] = false;
		}

		X[node] = 0.0;
		Y[node] = 0.0;
		Width[node] = width;
		Height[node] = height;
		Array.Fill(Padding, DefaultPadding, node * 4, 4);
		MinimumWidth[node] = 0.0;
		MinimumHeight[node] = 0.0;
		_firstContainedEdge[node] = -1;
		_lastContainedEdge[node] = -1;
		if (parent >= 0)
		{
			if (_lastChild[parent] < 0)
				_firstChild[parent] = node;
			else
				_nextSibling[_lastChild[parent]] = node;
			_lastChild[parent] = node;
		}

		_nodeCount = node + 1;
		return node;
	}

	/// <summary>The node's parent, or -1 for the root.</summary>
	public int Parent(int node) => _parent[node];

	/// <summary>The node's first child, or -1. The others follow by <see cref="NextSibling"/>.</summary>
	public int FirstChild(int node) => _firstChild[node];

	/// <summary>The child after <paramref name="node"/> in its parent's children, or -1.</summary>
	public int NextSibling(int node) => _nextSibling[node];

	public bool HasChildren(int node) => _firstChild[node] >= 0;

	public HierarchyHandling Hierarchy(int node) => (HierarchyHandling)_hierarchy[node];

	public void SetHierarchy(int node, HierarchyHandling hierarchy) => _hierarchy[node] = (int)hierarchy;

	public Direction DirectionOf(int node) => (Direction)_direction[node];

	public void SetDirection(int node, Direction direction) => _direction[node] = (int)direction;

	/// <summary>Whether ELK Layered lays out the node's children, which another <c>CoreOptions.ALGORITHM</c> stops.</summary>
	public bool IsLayered(int node) => _layered[node];

	public void SetLayered(int node, bool layered) => _layered[node] = layered;

	/// <summary>Whether <c>CoreOptions.ALGORITHM</c> is <c>elk.box</c>, whose <see cref="BoxLayoutProvider"/> lays out the node's children.</summary>
	public bool IsBox(int node) => _box[node];

	/// <summary>Sets <c>CoreOptions.ALGORITHM</c> to <c>elk.box</c>, so ELK Layered does not lay out the node's children.</summary>
	public void SetBox(int node)
	{
		_box[node] = true;
		_layered[node] = false;
	}

	/// <summary>Whether the node sets <c>CoreOptions.PADDING</c>, which an algorithm's own default stands in for otherwise.</summary>
	public bool HasPadding(int node) => _paddingSet[node];

	public void SetPadding(int node, double top, double left, double bottom, double right)
	{
		Padding[node * 4 + RrkModel.Top] = top;
		Padding[node * 4 + RrkModel.Bottom] = bottom;
		Padding[node * 4 + RrkModel.Left] = left;
		Padding[node * 4 + RrkModel.Right] = right;
		_paddingSet[node] = true;
	}

	/// <summary>Whether the node sets <c>CoreOptions.ASPECT_RATIO</c>.</summary>
	public bool HasAspectRatio(int node) => _aspectRatioSet[node];

	public double AspectRatio(int node) => _aspectRatio[node];

	public void SetAspectRatio(int node, double ratio)
	{
		_aspectRatio[node] = ratio;
		_aspectRatioSet[node] = true;
	}

	/// <summary>The node's <c>CoreOptions.EXPAND_NODES</c>, false unless set.</summary>
	public bool ExpandsNodes(int node) => _expandNodes[node];

	public void SetExpandNodes(int node, bool expand) => _expandNodes[node] = expand;

	/// <summary>
	/// The node's <c>CoreOptions.CONTENT_ALIGNMENT</c> as the bits <c>1 &lt;&lt; alignment</c> of
	/// <see cref="ContentAlignment"/>, <c>ContentAlignment.topLeft()</c> unless set.
	/// </summary>
	public int ContentAlignmentBits(int node) => _contentAlignment[node];

	public void SetContentAlignmentBits(int node, int bits) => _contentAlignment[node] = bits;

	/// <summary>Whether the node sets <c>considerModelOrder.strategy</c> to other than <c>NONE</c>.</summary>
	public bool ConsidersModelOrder(int node) => _considerModelOrder[node];

	public void SetConsiderModelOrder(int node, bool consider) => _considerModelOrder[node] = consider;

	/// <summary>The node's <c>randomSeed</c>, which mermaid leaves at its default, 1.</summary>
	public int RandomSeed(int node) => _randomSeed[node];

	public void SetRandomSeed(int node, int seed) => _randomSeed[node] = seed;

	/// <summary>The node's <c>layered.thoroughness</c>, which mermaid leaves at its default, 7.</summary>
	public int Thoroughness(int node) => _thoroughness[node];

	public void SetThoroughness(int node, int thoroughness) => _thoroughness[node] = thoroughness;

	/// <summary>Whether the node sets <c>layered.unnecessaryBendpoints</c>.</summary>
	public bool UnnecessaryBendpoints(int node) => _unnecessaryBendpoints[node];

	public void SetUnnecessaryBendpoints(int node, bool add) => _unnecessaryBendpoints[node] = add;

	/// <summary>The node's <c>layered.nodePlacement.bk.fixedAlignment</c>, ELK's default <c>NONE</c> unless set.</summary>
	public FixedAlignment FixedAlignmentOf(int node) => (FixedAlignment)_fixedAlignment[node];

	public void SetFixedAlignment(int node, FixedAlignment alignment) => _fixedAlignment[node] = (int)alignment;

	/// <summary>Whether the node sets <c>spacing.baseValue</c>.</summary>
	public bool HasSpacingBase(int node) => _hasSpacingBase[node];

	public double SpacingBase(int node) => _spacingBase[node];

	public void SetSpacingBase(int node, double value)
	{
		_spacingBase[node] = value;
		_hasSpacingBase[node] = true;
	}

	/// <summary>Whether the node sets the spacing option itself.</summary>
	public bool HasSpacing(int node, SpacingOption option) => _spacingSet[node * RrkModel.SpacingOptions + (int)option];

	public double Spacing(int node, SpacingOption option) => _spacing[node * RrkModel.SpacingOptions + (int)option];

	public void SetSpacing(int node, SpacingOption option, double value)
	{
		_spacing[node * RrkModel.SpacingOptions + (int)option] = value;
		_spacingSet[node * RrkModel.SpacingOptions + (int)option] = true;
	}

	/// <summary><c>spacing.portsSurrounding</c>, which mermaid sets to one value on every side.</summary>
	public double PortsSurrounding(int node) => _portsSurrounding[node];

	public void SetPortsSurrounding(int node, double value) => _portsSurrounding[node] = value;

	/// <summary>Whether <c>nodeSize.constraints</c> holds <c>MINIMUM_SIZE</c>.</summary>
	public bool HasMinimumSizeConstraint(int node) => _minimumSizeConstraint[node];

	/// <summary>Whether <c>nodeSize.constraints</c> holds <c>NODE_LABELS</c>.</summary>
	public bool HasNodeLabelsConstraint(int node) => _nodeLabelsConstraint[node];

	/// <summary>Whether <c>nodeSize.constraints</c> is not empty.</summary>
	public bool HasSizeConstraints(int node) => _minimumSizeConstraint[node] || _nodeLabelsConstraint[node];

	/// <summary>
	/// Sets <c>nodeSize.minimum</c> and <c>nodeSize.constraints</c> to <c>[MINIMUM_SIZE, NODE_LABELS]</c>, which mermaid
	/// sets together.
	/// </summary>
	public void SetMinimumSize(int node, double width, double height)
	{
		MinimumWidth[node] = width;
		MinimumHeight[node] = height;
		_minimumSizeConstraint[node] = true;
		_nodeLabelsConstraint[node] = true;
	}

	/// <summary>Sets <c>nodeSize.constraints</c> to <c>SizeConstraint.fixed()</c>, the empty set.</summary>
	public void FixSize(int node)
	{
		_minimumSizeConstraint[node] = false;
		_nodeLabelsConstraint[node] = false;
	}

	/// <summary>Whether <c>layering.layerConstraint</c> is <c>FIRST</c>.</summary>
	public bool IsFirstLayer(int node) => _firstLayer[node];

	public void SetFirstLayer(int node, bool first) => _firstLayer[node] = first;

	/// <summary>Whether <c>portAlignment.default</c> is <c>CENTER</c>.</summary>
	public bool CentersPorts(int node) => _centerPorts[node];

	public void SetCenterPorts(int node, bool center) => _centerPorts[node] = center;

	/// <summary>
	/// The node's label, or -1: its first label, inside the node at its top and centred, as mermaid's
	/// <c>nodeLabels.placement</c> <c>[H_CENTER V_TOP, INSIDE]</c> puts it, and the only node label mermaid gives.
	/// </summary>
	public int NodeLabel(int node) => _nodeLabel[node];

	/// <summary>Sets the node's label. Node labels come before the first edge, so each edge's labels stay together.</summary>
	public void SetNodeLabel(int node, double width, double height)
	{
		if (_edgeCount > 0)
			throw new InvalidOperationException("A node label comes before the first edge.");
		var label = AddLabel(width, height, EdgeLabelPlacement.Center, false, width > 0 || height > 0);
		_nodeLabel[node] = label;
	}

	/// <summary>Whether <paramref name="node"/> is a strict descendant of <paramref name="ancestor"/>, as <c>ElkGraphUtil.isDescendant</c>.</summary>
	public bool IsDescendant(int node, int ancestor)
	{
		var current = node;
		while (_parent[current] >= 0)
		{
			current = _parent[current];
			if (current == ancestor)
				return true;
		}

		return false;
	}

	/// <summary>The root of the run at <paramref name="index"/> of <see cref="LayoutRuns"/>.</summary>
	public int Run(int index) => _runs[index];

	/// <summary>
	/// Lists the nodes whose children a layout run lays out, in the order <c>RecursiveGraphLayoutEngine.layoutRecursively</c>
	/// runs them from the root: a node with <see cref="HierarchyHandling.IncludeChildren"/> takes in its descendants
	/// down to a node with <see cref="HierarchyHandling.SeparateChildren"/> or another algorithm, which runs first, in
	/// breadth-first order. Returns the number of runs.
	/// </summary>
	public int LayoutRuns()
	{
		_runCount = 0;
		if (_nodeCount > 0)
			LayoutRecursively(0, 0);
		return _runCount;
	}

	/// <summary>
	/// The nodes of a call's queue are at <paramref name="start"/> of <c>_queue</c> and on. A call it makes queues its
	/// own past them and leaves them as they are.
	/// </summary>
	private void LayoutRecursively(int node, int start)
	{
		if (!HasChildren(node))
			return;
		if (Hierarchy(node) == HierarchyHandling.IncludeChildren && _layered[node])
		{
			var head = start;
			var tail = Enqueue(node, start);
			while (head < tail)
			{
				var next = _queue[head];
				head++;
				if (Hierarchy(next) == HierarchyHandling.SeparateChildren || !_layered[next])
					LayoutRecursively(next, tail);
				else
					tail = Enqueue(next, tail);
			}
		}
		else
		{
			for (var child = _firstChild[node]; child >= 0; child = _nextSibling[child])
				LayoutRecursively(child, start);
		}

		if (_runCount == _runs.Length)
			_runs = RrkScratch.GrowInts(_runs, _runCount + 1);
		_runs[_runCount] = node;
		_runCount++;
	}

	/// <summary>Puts the node's children at <paramref name="tail"/> of the queue and returns the new tail.</summary>
	private int Enqueue(int node, int tail)
	{
		var end = tail;
		for (var child = _firstChild[node]; child >= 0; child = _nextSibling[child])
		{
			if (end == _queue.Length)
				_queue = RrkScratch.GrowInts(_queue, end + 1);
			_queue[end] = child;
			end++;
		}

		return end;
	}

	private void GrowNodes(int length)
	{
		_parent = RrkScratch.GrowInts(_parent, length);
		_firstChild = RrkScratch.GrowInts(_firstChild, length);
		_lastChild = RrkScratch.GrowInts(_lastChild, length);
		_nextSibling = RrkScratch.GrowInts(_nextSibling, length);
		_hierarchy = RrkScratch.GrowInts(_hierarchy, length);
		_direction = RrkScratch.GrowInts(_direction, length);
		_nodeLabel = RrkScratch.GrowInts(_nodeLabel, length);
		_randomSeed = RrkScratch.GrowInts(_randomSeed, length);
		_thoroughness = RrkScratch.GrowInts(_thoroughness, length);
		_firstContainedEdge = RrkScratch.GrowInts(_firstContainedEdge, length);
		_lastContainedEdge = RrkScratch.GrowInts(_lastContainedEdge, length);
		_layered = RrkScratch.GrowBools(_layered, length);
		_box = RrkScratch.GrowBools(_box, length);
		_paddingSet = RrkScratch.GrowBools(_paddingSet, length);
		_aspectRatioSet = RrkScratch.GrowBools(_aspectRatioSet, length);
		_expandNodes = RrkScratch.GrowBools(_expandNodes, length);
		_contentAlignment = RrkScratch.GrowInts(_contentAlignment, length);
		_considerModelOrder = RrkScratch.GrowBools(_considerModelOrder, length);
		_unnecessaryBendpoints = RrkScratch.GrowBools(_unnecessaryBendpoints, length);
		_fixedAlignment = RrkScratch.GrowInts(_fixedAlignment, length);
		_hasSpacingBase = RrkScratch.GrowBools(_hasSpacingBase, length);
		_spacingSet = RrkScratch.GrowBools(_spacingSet, length * RrkModel.SpacingOptions);
		_minimumSizeConstraint = RrkScratch.GrowBools(_minimumSizeConstraint, length);
		_nodeLabelsConstraint = RrkScratch.GrowBools(_nodeLabelsConstraint, length);
		_firstLayer = RrkScratch.GrowBools(_firstLayer, length);
		_centerPorts = RrkScratch.GrowBools(_centerPorts, length);
		_spacingBase = RrkScratch.GrowDoubles(_spacingBase, length);
		_spacing = RrkScratch.GrowDoubles(_spacing, length * RrkModel.SpacingOptions);
		_portsSurrounding = RrkScratch.GrowDoubles(_portsSurrounding, length);
		_aspectRatio = RrkScratch.GrowDoubles(_aspectRatio, length);
		X = RrkScratch.GrowDoubles(X, length);
		Y = RrkScratch.GrowDoubles(Y, length);
		Width = RrkScratch.GrowDoubles(Width, length);
		Height = RrkScratch.GrowDoubles(Height, length);
		Padding = RrkScratch.GrowDoubles(Padding, length * 4);
		MinimumWidth = RrkScratch.GrowDoubles(MinimumWidth, length);
		MinimumHeight = RrkScratch.GrowDoubles(MinimumHeight, length);
	}
}
