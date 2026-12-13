// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Layout.Dagre;
using SplashTheMusical.Layout.Layered;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// Lays out a graph with a node whose algorithm is <c>elk.box</c>, bottom up as <c>RecursiveGraphLayoutEngine</c>
/// does: the children of a box node with the new engine's <see cref="BoxLayoutProvider"/>, and each part that ELK
/// Layered lays out with <see cref="LayeredEngine"/>, with every box node in it a leaf of the size its children gave
/// it. A box node routes no edge, so an edge it holds has no points.
/// </summary>
/// <remarks>
/// The records of <see cref="LayeredInput"/> and <see cref="LayeredLayout"/> are outside the transpiled subset, so this
/// file is outside the folder <c>Rrk</c>. Mermaid gives a container with an algorithm of its own no edge across its
/// border, as <c>setIncludeChildrenPolicy</c> clears the algorithm of such a container, so an edge with an end inside a
/// box node and the other outside it is left out of the layered part and gets no points.
/// </remarks>
internal static class RrkBoxRuns
{
	/// <summary>Whether a node with children asks for <c>elk.box</c>.</summary>
	public static bool Applies(LayeredInput input) => HasBox(input.Root);

	/// <summary>Lays out the input, whose nodes <see cref="Applies"/> finds a box node among.</summary>
	/// <exception cref="LayeredException">The layered engine refuses a part of the graph.</exception>
	public static LayeredLayout Run(LayeredInput input, DagreScratch? scratch, LayoutCheck? check)
	{
		var buffers = scratch?.Layered;
		var rrk = buffers?.Rrk ?? new RrkScratch();
		var graph = rrk.Graph;
		var nodes = buffers?.RrkNodes ?? [];
		RrkLayered.Fill(graph, input, nodes);
		var index = new Dictionary<string, int>(nodes.Count, StringComparer.Ordinal);
		for (var node = 0; node < nodes.Count; node++)
			index.TryAdd(nodes[node].Id, node);

		var routes = new Dictionary<string, LayeredRoute>(StringComparer.Ordinal);
		LayOut(0);

		var layout = RrkLayered.Layout(graph, nodes, input);
		var edges = new Dictionary<string, LayeredRoute>(layout.Edges, StringComparer.Ordinal);
		foreach (var (id, route) in routes)
			edges[id] = route;
		return new LayeredLayout(layout.Nodes, edges);

		void LayOut(int node)
		{
			if (!graph.HasChildren(node))
				return;
			if (graph.IsBox(node))
			{
				for (var child = graph.FirstChild(node); child >= 0; child = graph.NextSibling(child))
					LayOut(child);
				rrk.Box.Layout(node);
				return;
			}

			LayOutBoxesWithin(node);
			var members = new HashSet<int>();
			var root = Part(node, node, members);
			var part = new LayeredInput(root, [.. input.Edges.Where(e => members.Contains(index[e.Source]) && members.Contains(index[e.Target]))]);
			var laid = LayeredEngine.Run(part, scratch, check);

			var own = laid.Nodes[root.Id];
			if (node == 0)
			{
				graph.X[node] = own.X;
				graph.Y[node] = own.Y;
			}

			graph.Width[node] = own.Width;
			graph.Height[node] = own.Height;
			foreach (var member in members)
			{
				var box = laid.Nodes[nodes[member].Id];
				graph.X[member] = box.X;
				graph.Y[member] = box.Y;
				if (!graph.IsBox(member))
				{
					graph.Width[member] = box.Width;
					graph.Height[member] = box.Height;
				}
			}

			foreach (var edge in part.Edges)
			{
				if (laid.Edges.TryGetValue(edge.Id, out var route))
					routes[edge.Id] = route;
			}
		}

		// The box nodes of the layered part under the node, each laid out before the part.
		void LayOutBoxesWithin(int node)
		{
			for (var child = graph.FirstChild(node); child >= 0; child = graph.NextSibling(child))
			{
				if (graph.IsBox(child))
					LayOut(child);
				else
					LayOutBoxesWithin(child);
			}
		}

		// The layered part under the node as the root of an input, with each box node a leaf of its size.
		LayeredNode Part(int node, int top, HashSet<int> members)
		{
			var source = nodes[node];
			if (node != top && graph.IsBox(node))
				return new LayeredNode(source.Id, graph.Width[node], graph.Height[node], [], null, source.FirstLayer, source.CenterPorts);
			var children = new List<LayeredNode>();
			for (var child = graph.FirstChild(node); child >= 0; child = graph.NextSibling(child))
			{
				members.Add(child);
				children.Add(Part(child, top, members));
			}

			return source with { Children = children };
		}
	}

	private static bool HasBox(LayeredNode node)
	{
		if (node.Graph is LayeredBoxOptions && node.Children.Count > 0)
			return true;
		var children = node.Children;
		for (var i = 0; i < children.Count; i++)
		{
			if (HasBox(children[i]))
				return true;
		}

		return false;
	}
}
