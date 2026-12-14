// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Layout.Dagre;
using SplashTheMusical.Layout.Layered;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// The new engine's glue to the layered engine's public shape: it fills <see cref="RrkGraph"/> from a
/// <see cref="LayeredInput"/> as mermaid gives ELK the graph, and reads a <see cref="LayeredLayout"/> from ELK's result
/// in it. The records, lists and dictionaries of that shape are outside the transpiled subset, so this file is outside
/// the folder <c>Rrk</c> that the unit <c>rrk</c> lists.
/// </summary>
internal static class RrkLayered
{
	/// <summary>
	/// Lays out <paramref name="input"/> with the new engine whole: each layout run in <c>RecursiveGraphLayoutEngine</c>'s
	/// order, a run of <c>elk.box</c> by <see cref="BoxLayoutProvider"/> and every other by
	/// <see cref="LayeredLayoutProvider"/>. The result is the same with and without <paramref name="scratch"/> and
	/// <paramref name="check"/>.
	/// </summary>
	/// <param name="scratch">
	/// The caller's buffers, whose <see cref="RrkBuffers"/> the engine reuses, or null for new ones. One instance serves
	/// one layout at a time.
	/// </param>
	/// <param name="check">
	/// Called on every <see cref="RrkScratch.CheckInterval"/>th iteration of the crossing minimiser's loops and between
	/// two processors, so that its callback can stop the layout by throwing. Null for none.
	/// </param>
	/// <exception cref="LayeredException">
	/// A node id or an edge id repeats, a node appears twice in the tree, a size is negative or not finite, the root or a
	/// node with children has no graph options, an edge ends on a node the graph lacks, or the graph needs a part of ELK
	/// the port does not have.
	/// </exception>
	public static LayeredLayout Run(LayeredInput input, DagreScratch? scratch = null, LayoutCheck? check = null)
	{
		var buffers = scratch?.Rrk;
		var rrk = buffers?.Scratch ?? new RrkScratch();
		var nodes = buffers?.Nodes ?? [];
		var index = buffers?.Index ?? new Dictionary<string, int>(StringComparer.Ordinal);
		var graph = rrk.Graph;
		Fill(graph, input, nodes, index, buffers?.Pending ?? []);
		if (check is not null && check != LayoutCheck.None)
			rrk.StartChecking(check.Now);
		try
		{
			var runs = graph.LayoutRuns();
			for (var i = 0; i < runs; i++)
			{
				var run = graph.Run(i);
				if (graph.IsBox(run))
					rrk.Box.Layout(run);
				else
					LayeredLayoutProvider.Layout(rrk, run);
			}
		}
		catch (InvalidOperationException e)
		{
			throw new LayeredException($"The layered engine does not lay out this graph: {e.Message}", e);
		}
		finally
		{
			rrk.StopChecking();
		}

		return Layout(graph, nodes, input);
	}

	/// <summary>
	/// Fills <paramref name="graph"/> with the input's nodes in preorder, the root first, and its edges in order.
	/// <paramref name="nodes"/> gets each node of the input at its id in the graph.
	/// </summary>
	public static void Fill(RrkGraph graph, LayeredInput input, List<LayeredNode> nodes) =>
		Fill(graph, input, nodes, new Dictionary<string, int>(StringComparer.Ordinal), []);

	/// <summary>
	/// Fills <paramref name="graph"/> as <see cref="Fill(RrkGraph, LayeredInput, List{LayeredNode})"/> does, with
	/// <paramref name="index"/>, which it empties first, from each node's id to its id in the graph, and
	/// <paramref name="pending"/>, the nodes it has yet to add, so that a deep tree takes no deep stack.
	/// </summary>
	/// <exception cref="LayeredException">The input is one <see cref="Run"/> refuses.</exception>
	public static void Fill(RrkGraph graph, LayeredInput input, List<LayeredNode> nodes, Dictionary<string, int> index, Stack<(LayeredNode Node, int Parent)> pending)
	{
		graph.Reset();
		nodes.Clear();
		index.Clear();
		pending.Clear();
		pending.Push((input.Root, -1));
		while (pending.Count > 0)
		{
			var (node, parent) = pending.Pop();
			var id = AddNode(graph, node, parent, nodes, index);
			var children = node.Children;
			for (var i = children.Count - 1; i >= 0; i--)
				pending.Push((children[i], id));
		}

		// Mermaid sets considerModelOrder.strategy NODES_AND_EDGES and unnecessaryBendpoints on the root alone.
		graph.SetConsiderModelOrder(0, true);
		graph.SetUnnecessaryBendpoints(0, true);

		foreach (var edge in input.Edges)
		{
			if (!index.TryGetValue(edge.Source, out var source) || !index.TryGetValue(edge.Target, out var target))
				throw new LayeredException($"The edge '{edge.Id}' ends on a node the graph lacks.");
			graph.AddEdge(source, target);
			foreach (var label in edge.Labels)
			{
				var placement = label.Placement switch
				{
					LabelPlacement.Head => EdgeLabelPlacement.Head,
					LabelPlacement.Tail => EdgeLabelPlacement.Tail,
					_ => EdgeLabelPlacement.Center,
				};

				// A label of no size has text only when it is blank, so ELK leaves out the others as empty.
				var text = label.Width > 0 || label.Height > 0 || label.Blank;
				graph.AddEdgeLabel(label.Width, label.Height, placement, label.Inline, text);
			}
		}
	}

	/// <summary>
	/// ELK's result in <paramref name="graph"/> as a <see cref="LayeredLayout"/>: every node's box relative to its parent,
	/// and every edge's section and label boxes relative to the node that contains it. An edge without a section has no
	/// points.
	/// </summary>
	/// <exception cref="LayeredException">Two edges of the input have one id.</exception>
	public static LayeredLayout Layout(RrkGraph graph, IReadOnlyList<LayeredNode> nodes, LayeredInput input)
	{
		var boxes = new Dictionary<string, LayeredBox>(nodes.Count, StringComparer.Ordinal);
		for (var node = 0; node < nodes.Count; node++)
			boxes.TryAdd(nodes[node].Id, new LayeredBox(graph.X[node], graph.Y[node], graph.Width[node], graph.Height[node]));

		var routes = new Dictionary<string, LayeredRoute>(input.Edges.Count, StringComparer.Ordinal);
		for (var edge = 0; edge < input.Edges.Count; edge++)
		{
			var points = new LayeredPoint[Math.Max(graph.SectionPointCount(edge), 0)];
			for (var i = 0; i < points.Length; i++)
			{
				var point = graph.SectionStart(edge) + i;
				points[i] = new LayeredPoint(graph.PointX[point], graph.PointY[point]);
			}

			var labels = new LayeredBox[graph.EdgeLabelCount(edge)];
			for (var i = 0; i < labels.Length; i++)
			{
				var label = graph.EdgeFirstLabel(edge) + i;
				labels[i] = new LayeredBox(graph.LabelX[label], graph.LabelY[label], graph.LabelWidth[label], graph.LabelHeight[label]);
			}

			var container = graph.Container(edge);
			if (!routes.TryAdd(input.Edges[edge].Id, new LayeredRoute(container < 0 ? "" : nodes[container].Id, points, labels)))
				throw new LayeredException($"Two edges have the id '{input.Edges[edge].Id}'.");
		}

		return new LayeredLayout(boxes, routes);
	}

	/// <summary>The bits of <see cref="RrkGraph.ContentAlignmentBits"/> for <paramref name="alignment"/>.</summary>
	private static int ContentAlignmentBits(LayeredContentAlignment alignment)
	{
		var bits = 0;
		if (alignment.HasFlag(LayeredContentAlignment.VTop))
			bits |= 1 << (int)ContentAlignment.VTop;
		if (alignment.HasFlag(LayeredContentAlignment.VCenter))
			bits |= 1 << (int)ContentAlignment.VCenter;
		if (alignment.HasFlag(LayeredContentAlignment.VBottom))
			bits |= 1 << (int)ContentAlignment.VBottom;
		if (alignment.HasFlag(LayeredContentAlignment.HLeft))
			bits |= 1 << (int)ContentAlignment.HLeft;
		if (alignment.HasFlag(LayeredContentAlignment.HCenter))
			bits |= 1 << (int)ContentAlignment.HCenter;
		if (alignment.HasFlag(LayeredContentAlignment.HRight))
			bits |= 1 << (int)ContentAlignment.HRight;
		return bits;
	}

	private static int AddNode(RrkGraph graph, LayeredNode node, int parent, List<LayeredNode> nodes, Dictionary<string, int> index)
	{
		if (index.TryGetValue(node.Id, out var other))
		{
			throw new LayeredException(ReferenceEquals(nodes[other], node)
				? $"The node '{node.Id}' appears twice in the tree."
				: $"Two nodes have the id '{node.Id}'.");
		}

		if (!double.IsFinite(node.Width) || !double.IsFinite(node.Height) || node.Width < 0 || node.Height < 0)
			throw new LayeredException($"The node '{node.Id}' has the size {node.Width} x {node.Height}.");
		if ((parent < 0 || node.Children.Count > 0) && node.Graph is null)
			throw new LayeredException($"The node '{node.Id}' is the root or has children, and has no graph options.");

		var id = graph.AddNode(parent, node.Width, node.Height);
		nodes.Add(node);
		index.Add(node.Id, id);
		graph.SetFirstLayer(id, node.FirstLayer);
		graph.SetCenterPorts(id, node.CenterPorts);
		if (node.Graph is { } options)
		{
			graph.SetHierarchy(id, options.Hierarchy == LayeredHierarchy.SeparateChildren ? HierarchyHandling.SeparateChildren : HierarchyHandling.IncludeChildren);
			graph.SetDirection(id, options.Direction switch
			{
				LayeredDirection.Up => Direction.Up,
				LayeredDirection.Right => Direction.Right,
				LayeredDirection.Left => Direction.Left,
				_ => Direction.Down,
			});
			graph.SetSpacingBase(id, options.SpacingBase);

			// Mermaid's default preset sets nodePlacement.bk.fixedAlignment BALANCED on the root and on every container.
			graph.SetFixedAlignment(id, FixedAlignment.Balanced);
			if (options.NodeNode is { } nodeNode)
				graph.SetSpacing(id, SpacingOption.NodeNode, nodeNode);
			if (options.EdgeEdge is { } edgeEdge)
				graph.SetSpacing(id, SpacingOption.EdgeEdge, edgeEdge);
			if (options.EdgeNodeBetweenLayers is { } edgeNode)
				graph.SetSpacing(id, SpacingOption.EdgeNodeBetweenLayers, edgeNode);
			if (options.Padding is { } padding)
				graph.SetPadding(id, padding.Top, padding.Left, padding.Bottom, padding.Right);

			graph.SetPortsSurrounding(id, options.PortsSurrounding);
			if (options.MinimumSize is { } minimum)
				graph.SetMinimumSize(id, minimum.Width, minimum.Height);
			if (options.Header is { } header)
				graph.SetNodeLabel(id, header.Width, header.Height);
			if (options is LayeredBoxOptions box)
			{
				graph.SetBox(id);
				if (box.AspectRatio is { } ratio)
					graph.SetAspectRatio(id, ratio);
				graph.SetExpandNodes(id, box.ExpandNodes);
				graph.SetContentAlignmentBits(id, ContentAlignmentBits(box.ContentAlignment));
			}
		}

		return id;
	}
}
