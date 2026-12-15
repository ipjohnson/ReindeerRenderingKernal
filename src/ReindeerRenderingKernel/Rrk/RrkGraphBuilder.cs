// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace ReindeerRenderingKernel;

/// <summary>
/// RRK's index-based graph: a caller that wants no object graph adds nodes, edges and labels by index, sets their
/// options, calls <see cref="Layout"/> and reads the result by the same indices. Each element is its place in the order
/// it was added. Node 0 is the root. One instance lays out one graph at a time on one thread, and keeps its arrays from
/// one graph to the next, so a layout allocates nothing once they are long enough. <c>docs/api.md</c> gives the options.
/// </summary>
public sealed class RrkGraphBuilder
{
	internal readonly RrkScratch Scratch;

	public RrkGraphBuilder()
	{
		Scratch = new RrkScratch();
	}

	public int NodeCount => Scratch.Graph.NodeCount;

	public int EdgeCount => Scratch.Graph.EdgeCount;

	/// <summary>Empties the graph and keeps its arrays.</summary>
	public void Clear() => Scratch.Graph.Reset();

	/// <summary>
	/// A new node at the end of <paramref name="parent"/>'s children, or the root with -1. A node leaves every option at
	/// ELK's default: <see cref="HierarchyHandling.Inherit"/>, <see cref="Direction.Undefined"/> and ELK Layered.
	/// </summary>
	/// <exception cref="ArgumentException">
	/// The parent is not a node of the graph, the root is added twice or not first, or the size is negative or not finite.
	/// </exception>
	public int AddNode(int parent, double width, double height)
	{
		var graph = Scratch.Graph;
		if (parent < -1 || parent >= graph.NodeCount)
			throw new ArgumentException("The parent is not a node of the graph.");
		if ((parent == -1) != (graph.NodeCount == 0))
			throw new ArgumentException("The root is the first node and the only node without a parent.");
		if (!IsSize(width) || !IsSize(height))
			throw new ArgumentException("A size is negative or not finite.");
		var node = graph.AddNode(parent, width, height);
		graph.SetHierarchy(node, HierarchyHandling.Inherit);
		return node;
	}

	/// <summary>
	/// A new edge from <paramref name="source"/> to <paramref name="target"/>. RRK puts it in the node ELK's
	/// <c>JsonImporter</c> moves it to, the lowest common ancestor of its ends, whose coordinates its section and labels
	/// are in.
	/// </summary>
	/// <exception cref="ArgumentException">An end is not a node of the graph or is the root.</exception>
	public int AddEdge(int source, int target)
	{
		var graph = Scratch.Graph;
		if (source <= 0 || source >= graph.NodeCount || target <= 0 || target >= graph.NodeCount)
			throw new ArgumentException("An end of the edge is not a node of the graph other than the root.");
		return graph.AddEdge(source, target);
	}

	/// <summary>A new label at the end of the last edge's labels.</summary>
	/// <param name="text">Whether the label's text is not empty. ELK leaves out a label whose text is empty.</param>
	/// <exception cref="ArgumentException">The graph has no edge, or the size is negative or not finite.</exception>
	public int AddEdgeLabel(double width, double height, EdgeLabelPlacement placement, bool inline, bool text)
	{
		var graph = Scratch.Graph;
		if (graph.EdgeCount == 0)
			throw new ArgumentException("An edge label goes on the last edge, and the graph has no edge.");
		if (!IsSize(width) || !IsSize(height))
			throw new ArgumentException("A size is negative or not finite.");
		return graph.AddEdgeLabel(width, height, placement, inline, text);
	}

	/// <summary>
	/// Gives the node its one label, inside it at its top and centred, as <c>nodeLabels.placement</c>
	/// <c>[H_CENTER V_TOP, INSIDE]</c> puts it. Node labels come before the first edge.
	/// </summary>
	/// <exception cref="ArgumentException">The node has a label, the graph has an edge, or the size is negative or not finite.</exception>
	public int SetNodeLabel(int node, double width, double height)
	{
		var graph = Scratch.Graph;
		if (graph.NodeLabel(node) >= 0)
			throw new ArgumentException("The node has a label.");
		if (graph.EdgeCount > 0)
			throw new ArgumentException("A node label comes before the first edge.");
		if (!IsSize(width) || !IsSize(height))
			throw new ArgumentException("A size is negative or not finite.");
		graph.SetNodeLabel(node, width, height);
		return graph.NodeLabel(node);
	}

	/// <summary><c>elk.algorithm</c> <c>elk.box</c>: the node's children are laid out in rows rather than by ELK Layered.</summary>
	public void SetBox(int node) => Scratch.Graph.SetBox(node);

	/// <summary><c>elk.aspectRatio</c> of a node of <see cref="SetBox"/>.</summary>
	public void SetAspectRatio(int node, double ratio) => Scratch.Graph.SetAspectRatio(node, ratio);

	/// <summary><c>elk.expandNodes</c> of a node of <see cref="SetBox"/>.</summary>
	public void SetExpandNodes(int node, bool expand) => Scratch.Graph.SetExpandNodes(node, expand);

	/// <summary><c>elk.contentAlignment</c> of a node of <see cref="SetBox"/>, one vertical and one horizontal alignment.</summary>
	public void SetContentAlignment(int node, ContentAlignment vertical, ContentAlignment horizontal) =>
		Scratch.Graph.SetContentAlignmentBits(node, (1 << (int)vertical) | (1 << (int)horizontal));

	/// <summary>
	/// <c>elk.hierarchyHandling</c>. <see cref="Layout"/> gives a node of <see cref="HierarchyHandling.Inherit"/> its
	/// parent's, and the root <see cref="HierarchyHandling.SeparateChildren"/>, as ELK does.
	/// </summary>
	public void SetHierarchy(int node, HierarchyHandling hierarchy) => Scratch.Graph.SetHierarchy(node, hierarchy);

	/// <summary>
	/// <c>elk.direction</c>. <see cref="Layout"/> gives a node with children of <see cref="Direction.Undefined"/> its
	/// parent's, and ELK Layered lays out a graph whose direction stays undefined to the right.
	/// </summary>
	public void SetDirection(int node, Direction direction) => Scratch.Graph.SetDirection(node, direction);

	/// <summary><c>elk.layered.spacing.baseValue</c>, which the spacings the node does not set are taken from.</summary>
	public void SetSpacingBase(int node, double value) => Scratch.Graph.SetSpacingBase(node, value);

	/// <summary><c>elk.spacing.nodeNode</c>.</summary>
	public void SetNodeNodeSpacing(int node, double value) => Scratch.Graph.SetSpacing(node, SpacingOption.NodeNode, value);

	/// <summary><c>elk.spacing.edgeEdge</c>.</summary>
	public void SetEdgeEdgeSpacing(int node, double value) => Scratch.Graph.SetSpacing(node, SpacingOption.EdgeEdge, value);

	/// <summary><c>elk.layered.spacing.edgeNodeBetweenLayers</c>.</summary>
	public void SetEdgeNodeBetweenLayersSpacing(int node, double value) =>
		Scratch.Graph.SetSpacing(node, SpacingOption.EdgeNodeBetweenLayers, value);

	/// <summary><c>elk.padding</c>.</summary>
	public void SetPadding(int node, double top, double left, double bottom, double right) =>
		Scratch.Graph.SetPadding(node, top, left, bottom, right);

	/// <summary><c>elk.spacing.portsSurrounding</c>, the same on every side.</summary>
	public void SetPortsSurrounding(int node, double value) => Scratch.Graph.SetPortsSurrounding(node, value);

	/// <summary><c>nodeSize.minimum</c> with <c>nodeSize.constraints</c> <c>[MINIMUM_SIZE, NODE_LABELS]</c>.</summary>
	public void SetMinimumSize(int node, double width, double height) => Scratch.Graph.SetMinimumSize(node, width, height);

	/// <summary><c>elk.layered.layering.layerConstraint</c> <c>FIRST</c>.</summary>
	public void SetFirstLayer(int node, bool first) => Scratch.Graph.SetFirstLayer(node, first);

	/// <summary><c>elk.portAlignment.default</c> <c>CENTER</c>.</summary>
	public void SetCenterPorts(int node, bool center) => Scratch.Graph.SetCenterPorts(node, center);

	/// <summary><c>elk.layered.considerModelOrder.strategy</c> <c>NODES_AND_EDGES</c>, or <c>NONE</c> with false.</summary>
	public void SetConsiderModelOrder(int node, bool consider) => Scratch.Graph.SetConsiderModelOrder(node, consider);

	/// <summary><c>elk.layered.unnecessaryBendpoints</c>.</summary>
	public void SetUnnecessaryBendpoints(int node, bool add) => Scratch.Graph.SetUnnecessaryBendpoints(node, add);

	/// <summary><c>elk.layered.nodePlacement.bk.fixedAlignment</c>.</summary>
	public void SetFixedAlignment(int node, FixedAlignment alignment) => Scratch.Graph.SetFixedAlignment(node, alignment);

	/// <summary>
	/// <c>elk.layered.cycleBreaking.strategy</c> of a node with children. A node that leaves it unset breaks cycles
	/// depth first, not with ELK's default <see cref="CycleBreakingStrategy.Greedy"/>.
	/// </summary>
	public void SetCycleBreaking(int node, CycleBreakingStrategy strategy) => Scratch.Graph.SetCycleBreaking(node, strategy);

	/// <summary>
	/// Lays out the graph: each layout run in the order of ELK's <c>RecursiveGraphLayoutEngine</c>, a run of
	/// <c>elk.box</c> by <see cref="BoxLayoutProvider"/> and every other by <see cref="LayeredLayoutProvider"/>. A graph
	/// is laid out once. Fill it again after <see cref="Clear"/> to lay it out again.
	/// </summary>
	/// <param name="check">
	/// Called on every <see cref="RrkScratch.CheckInterval"/>th iteration of the engine's loops and between its
	/// processors, so that it can stop the layout by throwing. It changes no number of the layout. Null for none.
	/// </param>
	/// <exception cref="InvalidOperationException">The graph needs a part of ELK that RRK does not have.</exception>
	public void Layout(RrkCheck? check)
	{
		var rrk = Scratch;
		var graph = rrk.Graph;
		Resolve();
		if (check == null)
			rrk.StopChecking();
		else
			rrk.StartChecking(check);
		var runs = graph.LayoutRuns();
		for (var i = 0; i < runs; i++)
		{
			var run = graph.Run(i);
			if (graph.IsBox(run))
				rrk.Box.Layout(run);
			else
				LayeredLayoutProvider.Layout(rrk, run);
		}

		rrk.StopChecking();
	}

	/// <summary>The node's x relative to its parent.</summary>
	public double X(int node) => Scratch.Graph.X[node];

	/// <summary>The node's y relative to its parent.</summary>
	public double Y(int node) => Scratch.Graph.Y[node];

	public double Width(int node) => Scratch.Graph.Width[node];

	public double Height(int node) => Scratch.Graph.Height[node];

	/// <summary>The node's label of <see cref="SetNodeLabel"/>, or -1.</summary>
	public int NodeLabel(int node) => Scratch.Graph.NodeLabel(node);

	/// <summary>The node whose coordinates the edge's section and labels are in, or -1.</summary>
	public int Container(int edge) => Scratch.Graph.Container(edge);

	/// <summary>The number of points of the edge's section, its start and end included, or -1 when it has no section.</summary>
	public int SectionPointCount(int edge) => Scratch.Graph.SectionPointCount(edge);

	/// <summary>The x of the point at <paramref name="index"/> of the edge's section: its start, its bend points, then its end.</summary>
	public double SectionX(int edge, int index) => Scratch.Graph.PointX[Scratch.Graph.SectionStart(edge) + index];

	public double SectionY(int edge, int index) => Scratch.Graph.PointY[Scratch.Graph.SectionStart(edge) + index];

	/// <summary>The edge's first label. Its labels are the ids from it on, <see cref="EdgeLabelCount"/> of them.</summary>
	public int EdgeFirstLabel(int edge) => Scratch.Graph.EdgeFirstLabel(edge);

	public int EdgeLabelCount(int edge) => Scratch.Graph.EdgeLabelCount(edge);

	/// <summary>The label's x: relative to its node for a node label, and to its edge's <see cref="Container"/> for an edge label.</summary>
	public double LabelX(int label) => Scratch.Graph.LabelX[label];

	public double LabelY(int label) => Scratch.Graph.LabelY[label];

	public double LabelWidth(int label) => Scratch.Graph.LabelWidth[label];

	public double LabelHeight(int label) => Scratch.Graph.LabelHeight[label];

	/// <summary>
	/// Gives each node of <see cref="HierarchyHandling.Inherit"/> its parent's handling and the root
	/// <see cref="HierarchyHandling.SeparateChildren"/>, as <c>evaluateHierarchyHandlingInheritance</c> does, and each
	/// node with children of <see cref="Direction.Undefined"/> its parent's direction. A parent comes before its children.
	/// A second call changes nothing.
	/// </summary>
	internal void Resolve()
	{
		var graph = Scratch.Graph;
		for (var node = 0; node < graph.NodeCount; node++)
		{
			var parent = graph.Parent(node);
			if (graph.Hierarchy(node) == HierarchyHandling.Inherit)
				graph.SetHierarchy(node, parent < 0 ? HierarchyHandling.SeparateChildren : graph.Hierarchy(parent));
			if (parent >= 0 && graph.HasChildren(node) && graph.DirectionOf(node) == Direction.Undefined)
				graph.SetDirection(node, graph.DirectionOf(parent));
		}
	}

	private static bool IsSize(double value) => value >= 0 && value != double.PositiveInfinity;
}
