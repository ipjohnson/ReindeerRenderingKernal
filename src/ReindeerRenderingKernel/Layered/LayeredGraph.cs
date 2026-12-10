// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

using SplashTheMusical.Layout.Dagre;

namespace SplashTheMusical.Layout.Layered;

/// <summary>
/// The engine's working graph. Every stage reads and writes it. Nodes are numbered in the input's pre-order, which is
/// their model order, so the root is node 0 and a node's index breaks ties between it and the nodes after it.
/// </summary>
internal sealed class LayeredGraph
{
	private readonly Dictionary<string, int> _index;

	private LayeredGraph(List<LayeredGraphNode> nodes, List<LayeredGraphEdge> edges, Dictionary<string, int> index, DagreScratch? scratch)
	{
		Nodes = nodes;
		Edges = edges;
		_index = index;
		Scratch = scratch;
	}

	public const int Root = 0;

	/// <summary>The caller's buffers, which the stages reuse, or null when the layout keeps none.</summary>
	public DagreScratch? Scratch { get; }

	/// <summary>The stages' working collections: the one the caller's scratch keeps in <see cref="DagreScratch.Engine{T}"/>, or the graph's own when it has none.</summary>
	public LayeredScratch Buffers => _buffers ??= Scratch?.Layered ?? new LayeredScratch();

	private LayeredScratch? _buffers;

	/// <summary>Every node in model order, the root first.</summary>
	public IReadOnlyList<LayeredGraphNode> Nodes { get; }

	/// <summary>Every edge in model order.</summary>
	public IReadOnlyList<LayeredGraphEdge> Edges { get; }

	/// <summary>
	/// The dummy nodes <see cref="Ordering"/> gives a long edge in each layer it crosses. A dummy is the vertex
	/// <c>Nodes.Count + i</c> of <see cref="Layers"/>, for its index <c>i</c> here.
	/// </summary>
	public List<LayeredDummy> Dummies { get; } = [];

	/// <summary>
	/// The vertices of each layer across the layout direction once <see cref="Ordering"/> has run: a leaf by its node
	/// index, a dummy as <see cref="Dummies"/> numbers it.
	/// </summary>
	public List<List<int>> Layers { get; } = [];

	/// <summary>
	/// Whether ties go in model order, as mermaid's <c>considerModelOrder.strategy</c> of <c>NODES_AND_EDGES</c> on the
	/// root asks. A container laid out on its own does not have the option, so when the graph is the run of such a
	/// container, as <see cref="SeparateRuns"/> builds it, parallel edges go in the reverse of their edge order: in each
	/// layout of the probe file <c>separate.txt</c> and in <c>state/parser-statediagram-015</c>.
	/// </summary>
	public bool ModelOrder => Nodes[Root].Options?.Hierarchy != LayeredHierarchy.SeparateChildren;

	/// <summary>Whether the vertex of <see cref="Layers"/> is a dummy.</summary>
	public bool IsDummy(int vertex) => vertex >= Nodes.Count;

	public int IndexOf(string id) => _index[id];

	/// <summary>Whether the node is a leaf: a node other than the root without children.</summary>
	public bool IsLeaf(int node) => node != Root && Nodes[node].Children.Count == 0;

	/// <summary>
	/// The leaf that stands for <paramref name="node"/> as the end of an edge in the layering: the node itself when it
	/// is a leaf, else its first child that is a leaf, or the same of its first child when it has none. S9 of the design
	/// replaces this with the points where an edge crosses a container's border.
	/// </summary>
	public int LeafOf(int node)
	{
		while (Nodes[node].Children.Count > 0)
		{
			var children = Nodes[node].Children;
			var next = children[0];
			foreach (var child in children)
			{
				if (Nodes[child].Children.Count == 0)
				{
					next = child;
					break;
				}
			}

			node = next;
		}

		return node;
	}

	/// <summary>
	/// Builds the graph of <paramref name="input"/>, or throws <see cref="LayeredException"/> when a node id repeats, a
	/// node appears twice in the tree, which a cycle of containment also does, a node with children has no graph
	/// options, a size is negative or not finite, or an edge ends on a node the graph lacks.
	/// </summary>
	/// <param name="scratch">
	/// The caller's buffers, or null for new ones. The graph built with them is valid until the next layout starts with
	/// the same instance.
	/// </param>
	public static LayeredGraph Build(LayeredInput input, DagreScratch? scratch = null)
	{
		var nodes = new List<LayeredGraphNode>();
		var pooled = scratch?.Layered;
		pooled?.Start();
		var index = pooled?.Index ?? new Dictionary<string, int>(StringComparer.Ordinal);
		var seen = pooled?.Seen ?? new HashSet<LayeredNode>(ReferenceEqualityComparer.Instance);
		var stack = pooled?.Pending ?? new Stack<(LayeredNode Node, int Parent)>();
		stack.Push((input.Root, -1));
		while (stack.Count > 0)
		{
			var (node, parent) = stack.Pop();
			if (!seen.Add(node))
			{
				throw new LayeredException($"The node '{node.Id}' appears twice in the tree.");
			}

			if (!index.TryAdd(node.Id, nodes.Count))
			{
				throw new LayeredException($"Two nodes have the id '{node.Id}'.");
			}

			if (!double.IsFinite(node.Width) || !double.IsFinite(node.Height) || node.Width < 0 || node.Height < 0)
			{
				throw new LayeredException($"The node '{node.Id}' has the size {node.Width} x {node.Height}.");
			}

			if ((parent < 0 || node.Children.Count > 0) && node.Graph is null)
			{
				throw new LayeredException($"The node '{node.Id}' is the root or has children, and has no graph options.");
			}

			var number = nodes.Count;
			nodes.Add(new LayeredGraphNode(node.Id, parent, node.Width, node.Height, node.Graph, node.FirstLayer, node.CenterPorts));
			if (parent >= 0)
			{
				nodes[parent].Children.Add(number);
			}

			for (var i = node.Children.Count - 1; i >= 0; i--)
			{
				stack.Push((node.Children[i], number));
			}
		}

		var edges = new List<LayeredGraphEdge>(input.Edges.Count);
		var edgeIds = pooled?.EdgeIds ?? new HashSet<string>(StringComparer.Ordinal);
		foreach (var edge in input.Edges)
		{
			if (!edgeIds.Add(edge.Id))
			{
				throw new LayeredException($"Two edges have the id '{edge.Id}'.");
			}

			if (!index.TryGetValue(edge.Source, out var source) || !index.TryGetValue(edge.Target, out var target))
			{
				throw new LayeredException($"The edge '{edge.Id}' ends on a node the graph lacks.");
			}

			edges.Add(new LayeredGraphEdge(edge.Id, source, target, edge.Labels));
		}

		var graph = new LayeredGraph(nodes, edges, index, scratch);
		foreach (var edge in edges)
		{
			edge.Tail = graph.LeafOf(edge.Source);
			edge.Head = graph.LeafOf(edge.Target);
		}

		return graph;
	}

	/// <summary>
	/// Whether the node's children are laid out on their own: the root, and a node whose children are
	/// <see cref="LayeredHierarchy.SeparateChildren"/>.
	/// </summary>
	public bool IsSeparate(int node) => node == Root || Nodes[node].Options?.Hierarchy == LayeredHierarchy.SeparateChildren;

	/// <summary>The direction of the run the node's children are laid out in: its own when it is separate, else its parent's run's.</summary>
	public LayeredDirection DirectionOf(int node)
	{
		while (!IsSeparate(node))
		{
			node = Nodes[node].Parent;
		}

		return Nodes[node].Options!.Direction;
	}

	/// <summary>The child of <paramref name="container"/> that holds <paramref name="node"/>, or -1 when it is not inside it.</summary>
	public int ChildOf(int container, int node)
	{
		while (node >= 0 && Nodes[node].Parent != container)
		{
			node = Nodes[node].Parent;
		}

		return node;
	}

	/// <summary>The layout of the nodes' boxes and the edges' routes as the stages left them.</summary>
	public LayeredLayout ToLayout()
	{
		var boxes = new Dictionary<string, LayeredBox>(Nodes.Count, StringComparer.Ordinal);
		foreach (var node in Nodes)
		{
			boxes[node.Id] = new LayeredBox(node.X, node.Y, node.Width, node.Height);
		}

		var routes = new Dictionary<string, LayeredRoute>(Edges.Count, StringComparer.Ordinal);
		foreach (var edge in Edges)
		{
			if (edge.Route is { } route)
			{
				routes[edge.Id] = route;
			}
		}

		return new LayeredLayout(boxes, routes);
	}
}

/// <summary>What <see cref="LayeredGraphNode.Port"/> a node is.</summary>
internal enum LayeredPort
{
	None,

	/// <summary>Where an edge from outside the container enters its run, before the run's first layer.</summary>
	In,

	/// <summary>Where an edge to outside the container leaves its run, after the run's last layer.</summary>
	Out,
}

/// <summary>A node of <see cref="LayeredGraph"/>.</summary>
/// <param name="parent">The index of the node's parent, or -1 for the root.</param>
internal sealed class LayeredGraphNode(string id, int parent, double width, double height, LayeredGraphOptions? options, bool firstLayer, bool centerPorts)
{
	public string Id { get; } = id;

	public int Parent { get; } = parent;

	/// <summary>The indexes of the node's children in model order.</summary>
	public List<int> Children { get; } = [];

	/// <summary>The node's width: given for a leaf, and set by placement for a node with children.</summary>
	public double Width { get; set; } = width;

	public double Height { get; set; } = height;

	public LayeredGraphOptions? Options { get; } = options;

	public bool FirstLayer { get; } = firstLayer;

	/// <summary>The node's <see cref="LayeredNode.CenterPorts"/>.</summary>
	public bool CenterPorts { get; } = centerPorts;

	/// <summary>The node's left edge, relative to its parent.</summary>
	public double X { get; set; }

	/// <summary>The node's top edge, relative to its parent.</summary>
	public double Y { get; set; }

	/// <summary>The node's layer in its parent's run.</summary>
	public int Layer { get; set; }

	/// <summary>The node's place in its layer, across the layout direction.</summary>
	public int Order { get; set; }

	/// <summary>
	/// Whether an edge from outside the graph enters the node from the side before its layer, as an edge enters a child
	/// of an <see cref="LayeredHierarchy.IncludeChildren"/> container that <see cref="SeparateRuns"/> lays out as a run of
	/// its own. <see cref="Placement"/> puts the node against that side of its layer.
	/// </summary>
	public bool EnteredFromOutside { get; set; }

	/// <summary>Whether an edge to a node outside the graph leaves the node from the side after its layer.</summary>
	public bool LeftToOutside { get; set; }

	/// <summary>
	/// The least space between the node and a track of the jogs beside its layer, when it is more than the graph's
	/// <see cref="Placement.Spacing.EdgeNodeBetweenLayers"/>: that of an <see cref="LayeredHierarchy.IncludeChildren"/>
	/// container, which <see cref="SeparateRuns"/> lays out as one node, as in
	/// <c>flowchart/e2e-conf-and-directives-pr-check-no-config-use-default</c>. 0 otherwise.
	/// </summary>
	public double TrackSpacing { get; set; }

	/// <summary>
	/// How far the node's header reaches past its box on its left and on its right: half of what the header is wider
	/// than a container that <see cref="SeparateRuns"/> lays out as one node, which keeps that room free beside the box.
	/// In <c>state/parser-state-parser-014</c> the note's group is 198 wide under a header 325.34 wide, and sits 63.67
	/// from the canvas's edge and from <c>State2</c>'s node spacing. 0 otherwise.
	/// </summary>
	public double LabelMargin { get; set; }

	/// <summary>
	/// Whether the node is a port of a container's run that <see cref="SeparateRuns"/> adds, where an edge from outside
	/// the container enters it or an edge to outside leaves it. A port has no size, takes a layer of its own before the
	/// run's first or after its last, and is placed as an edge's dummy.
	/// </summary>
	public LayeredPort Port { get; set; }

	/// <summary>
	/// The space between the ends on a side of the node that <see cref="Ports"/> does not spread, past a fixed end on the
	/// same side: half the base value of an <see cref="LayeredHierarchy.IncludeChildren"/> container that
	/// <see cref="SeparateRuns"/> lays out as one node. 0 otherwise.
	/// </summary>
	public double PortSpacing { get; set; }
}

/// <summary>An edge of <see cref="LayeredGraph"/>, between the indexes of two nodes.</summary>
internal sealed class LayeredGraphEdge(string id, int source, int target, LayeredLabel[] labels)
{
	public string Id { get; } = id;

	public int Source { get; } = source;

	public int Target { get; } = target;

	public LayeredLabel[] Labels { get; } = labels;

	/// <summary>The leaf that stands for <see cref="Source"/> in the layering, from <see cref="LayeredGraph.LeafOf"/>.</summary>
	public int Tail { get; set; } = source;

	/// <summary>The leaf that stands for <see cref="Target"/> in the layering.</summary>
	public int Head { get; set; } = target;

	/// <summary>Whether <see cref="CycleBreaking"/> turned the edge, so that it runs from its target to its source.</summary>
	public bool Reversed { get; set; }

	/// <summary>The leaf the edge leaves in the layering once cycles are broken: its head's when it is reversed.</summary>
	public int From => Reversed ? Head : Tail;

	/// <summary>The leaf the edge enters in the layering once cycles are broken.</summary>
	public int To => Reversed ? Tail : Head;

	/// <summary>The vertices of the edge's dummies, from <see cref="From"/>'s layer on, once <see cref="Ordering"/> has run.</summary>
	public List<int> Dummies { get; } = [];

	/// <summary>The edge's route once a stage has routed it.</summary>
	public LayeredRoute? Route { get; set; }

	/// <summary>
	/// Where the edge ends on its source, from the centre of the source across the layout direction, when the end is
	/// fixed: where the edge leaves an <see cref="LayeredHierarchy.IncludeChildren"/> container the source stands for in
	/// <see cref="SeparateRuns"/>, or where a self loop that runs round its container leaves it, as
	/// <see cref="SelfLoops.Rounds"/> says. Null when <see cref="Ports"/> spreads the end over the side.
	/// </summary>
	public double? SourceOffset { get; set; }

	/// <summary>Where the edge ends on its target, as <see cref="SourceOffset"/> on its source.</summary>
	public double? TargetOffset { get; set; }

	/// <summary>
	/// Whether the node inside the container that <see cref="SourceOffset"/> fixes the end for is a leaf, so that
	/// <see cref="Ports"/> orders the edge by that end among edges to the same node.
	/// </summary>
	public bool SourceOnLeaf { get; set; }

	/// <summary>Whether the node inside the container that <see cref="TargetOffset"/> fixes the end for is a leaf.</summary>
	public bool TargetOnLeaf { get; set; }

	/// <summary>
	/// Whether <see cref="SourceOffset"/> fixes where the edge ends on its source's border, from a port of the source's
	/// run that no edge inside joins, so that the edge does not run on inside the source.
	/// </summary>
	public bool SourceOnBorder { get; set; }

	/// <summary>Whether <see cref="TargetOffset"/> fixes where the edge ends on its target's border, as <see cref="SourceOnBorder"/> says.</summary>
	public bool TargetOnBorder { get; set; }

}

/// <summary>A dummy node of <see cref="LayeredGraph.Dummies"/>: where a long edge crosses a layer.</summary>
internal sealed class LayeredDummy(LayeredGraphEdge edge, int layer)
{
	public LayeredGraphEdge Edge { get; } = edge;

	public int Layer { get; } = layer;

	/// <summary>The dummy's place in its layer, across the layout direction.</summary>
	public int Order { get; set; }
}
