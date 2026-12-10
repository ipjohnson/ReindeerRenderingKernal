// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

using SplashTheMusical.Layout.Dagre;

namespace SplashTheMusical.Layout.Layered;

/// <summary>
/// S2 of <c>docs/layered-layout/design.md</c>: the network simplex ranking of Gansner et al. (1993), section 2, on the
/// leaves and the edges <see cref="CycleBreaking"/> left acyclic. It runs the dagre port's
/// <see cref="NetworkSimplex"/>. An edge has a minimum length of 1, or 2 when it has a sized centre label, whose dummy
/// node later takes the layer between its ends. The ranks are then balanced as the paper's section 2 ends.
/// </summary>
internal static class Layering
{
	/// <summary>
	/// Sets <see cref="LayeredGraphNode.Layer"/> on every leaf of <paramref name="graph"/>. The leaves an edge of
	/// <see cref="CycleBreaking.Ranked"/> joins, by their tails and heads, are ranked together, and each such part starts at layer 0. A leaf with
	/// <see cref="LayeredGraphNode.FirstLayer"/> is put in layer 0 of its part.
	/// </summary>
	/// <exception cref="LayeredException">The edges form a cycle, so <see cref="CycleBreaking"/> has not run.</exception>
	public static void Run(LayeredGraph graph)
	{
		var buffers = graph.Buffers;
		var count = graph.Nodes.Count;
		var parent = LayeredScratch.Sized(ref buffers.UnionParent, count);
		for (var i = 0; i < count; i++)
		{
			parent[i] = i;
		}

		var ranked = buffers.RankedEdges;
		ranked.Clear();
		for (var e = 0; e < graph.Edges.Count; e++)
		{
			var edge = graph.Edges[e];
			if (!CycleBreaking.Ranked(edge))
			{
				continue;
			}

			ranked.Add(edge);
			var (a, b) = (Find(parent, edge.Tail), Find(parent, edge.Head));
			if (a != b)
			{
				parent[Math.Max(a, b)] = Math.Min(a, b);
			}
		}

		// The parts in the order of their first leaf, as a dictionary keyed by their roots keeps them.
		var partOf = LayeredScratch.Sized(ref buffers.PartOf, count);
		Array.Fill(partOf, -1, 0, count);
		var parts = 0;
		for (var node = 0; node < count; node++)
		{
			if (!graph.IsLeaf(node))
			{
				continue;
			}

			var root = Find(parent, node);
			if (partOf[root] < 0)
			{
				partOf[root] = parts;
				LayeredScratch.List(buffers.PartLeaves, parts);
				LayeredScratch.List(buffers.PartEdges, parts);
				parts++;
			}

			buffers.PartLeaves[partOf[root]].Add(node);
		}

		foreach (var edge in ranked)
		{
			buffers.PartEdges[partOf[Find(parent, edge.Tail)]].Add(edge);
		}

		ranked.Clear();
		graph.Scratch?.Start();
		for (var p = 0; p < parts; p++)
		{
			Rank(graph, buffers, buffers.PartLeaves[p], buffers.PartEdges[p]);
			buffers.PartEdges[p].Clear();
		}
	}

	/// <summary>The least number of layers <paramref name="edge"/> spans: 2 when it has a centre label that <see cref="Labels.TakesALayer"/>.</summary>
	public static int MinimumLength(LayeredGraphEdge edge)
	{
		for (var i = 0; i < edge.Labels.Length; i++)
		{
			if (Labels.TakesALayer(edge.Labels[i]))
			{
				return 2;
			}
		}

		return 1;
	}

	private static int Find(int[] parent, int i)
	{
		while (parent[i] != i)
		{
			parent[i] = parent[parent[i]];
			i = parent[i];
		}

		return i;
	}

	private static void Rank(LayeredGraph graph, LayeredScratch buffers, List<int> leaves, List<LayeredGraphEdge> edges)
	{
		if (edges.Count == 0)
		{
			foreach (var leaf in leaves)
			{
				graph.Nodes[leaf].Layer = 0;
			}

			return;
		}

		var local = LayeredScratch.Sized(ref buffers.Local, graph.Nodes.Count);
		for (var i = 0; i < leaves.Count; i++)
		{
			local[leaves[i]] = i;
		}

		var part = buffers.RankEdges;
		part.Clear();
		foreach (var edge in edges)
		{
			part.Add(new RankEdge(local[edge.From], local[edge.To], MinimumLength(edge), 1));
		}

		var rank = RankPart(buffers, graph.Scratch, leaves.Count, part);
		for (var i = 0; i < leaves.Count; i++)
		{
			var node = graph.Nodes[leaves[i]];
			node.Layer = node.FirstLayer ? 0 : rank[i];
		}
	}

	/// <summary>An edge of <see cref="RankPart"/>, between two vertex numbers of the part.</summary>
	/// <param name="Weight">The edge's weight in the network simplex. An edge of weight 0 only constrains the ranks.</param>
	internal readonly record struct RankEdge(int From, int To, int MinLength, int Weight);

	/// <summary>
	/// The ranks of the vertices <c>0</c> to <c>count - 1</c> of one connected part by the dagre port's
	/// <see cref="NetworkSimplex"/>, the least rank 0, then balanced. The vertex numbers are the model order. The array is
	/// one of <paramref name="buffers"/>, which the next call fills again, and may be longer than <paramref name="count"/>.
	/// </summary>
	/// <exception cref="LayeredException">The edges form a cycle.</exception>
	internal static int[] RankPart(LayeredScratch buffers, DagreScratch? scratch, int count, List<RankEdge> edges)
	{
		// The nodes are named by their place in the part, so graphlib's key order is the model order.
		var g = scratch is not null
			? scratch.LayoutGraph(new GraphLabel(), scratch.Ids(), multigraph: true, compound: false, buffers.Check)
			: new LayoutGraph(new GraphLabel(), new UniqueIds(), multigraph: true, compound: false) { Check = buffers.Check };
		var handles = LayeredScratch.Sized(ref buffers.Handles, count);
		for (var i = 0; i < count; i++)
		{
			handles[i] = g.AddNode(buffers.Name(i), i, new LayoutNode());
		}

		for (var i = 0; i < edges.Count; i++)
		{
			var edge = edges[i];
			g.SetEdge(handles[edge.From], handles[edge.To], new LayoutEdge { MinLen = edge.MinLength, Weight = edge.Weight }, buffers.Name(i));
		}

		ThrowOnCycle(buffers, count, edges);
		NetworkSimplex.Run(g);
		var least = double.PositiveInfinity;
		for (var i = 0; i < count; i++)
		{
			least = Math.Min(least, g.Node(handles[i]).Rank);
		}

		var rank = LayeredScratch.Sized(ref buffers.Ranks, count);
		for (var i = 0; i < count; i++)
		{
			rank[i] = (int)(g.Node(handles[i]).Rank - least);
		}

		Balance(buffers, rank, count, edges);
		return rank;
	}

	/// <summary>
	/// The balance step that ends the ranking of Gansner et al. (1993), section 2: each node, in model order, whose
	/// incoming and outgoing edges of a weight above 0 are as many and that has more than one feasible rank moves to the
	/// feasible rank that holds the fewest nodes. On a tie it keeps its rank. Ranks hold leaves only, not the dummies of
	/// long edges or labels. The rule fits <c>state/mermaider-spec-state-order-workflow</c>,
	/// <c>er/mermaider-db-erd-21-navigation</c> and <c>er/mermaider-db-erd-25-release-notes</c>, and changes no other
	/// flat case's layers.
	/// </summary>
	private static void Balance(LayeredScratch buffers, int[] rank, int count, List<RankEdge> edges)
	{
		// The count of each node's weighted edges in and out.
		var incoming = LayeredScratch.Cleared(ref buffers.Incoming, count);
		var outgoing = LayeredScratch.Cleared(ref buffers.Outgoing, count);
		var height = 0;
		for (var v = 0; v < count; v++)
		{
			height = Math.Max(height, rank[v] + 1);
		}

		foreach (var edge in edges)
		{
			if (edge.Weight > 0)
			{
				incoming[edge.To]++;
				outgoing[edge.From]++;
			}
		}

		var size = LayeredScratch.Cleared(ref buffers.RankSizes, height);
		for (var v = 0; v < count; v++)
		{
			size[rank[v]]++;
		}

		for (var v = 0; v < count; v++)
		{
			if (incoming[v] == 0 || outgoing[v] == 0 || incoming[v] != outgoing[v])
			{
				continue;
			}

			// The bounds come from the ranks the nodes before this one already moved to.
			var (lowest, highest) = (0, height - 1);
			foreach (var edge in edges)
			{
				if (edge.To == v)
				{
					lowest = Math.Max(lowest, rank[edge.From] + edge.MinLength);
				}

				if (edge.From == v)
				{
					highest = Math.Min(highest, rank[edge.To] - edge.MinLength);
				}
			}

			size[rank[v]]--;
			var best = rank[v];
			for (var r = lowest; r <= highest; r++)
			{
				if (size[r] < size[best])
				{
					best = r;
				}
			}

			rank[v] = best;
			size[best]++;
		}
	}

	/// <summary>Kahn's topological sort of the part, which leaves a node unsorted when the edges form a cycle.</summary>
	private static void ThrowOnCycle(LayeredScratch buffers, int count, List<RankEdge> edges)
	{
		// Each node's outgoing edges are the range OutStart[v] to OutStart[v + 1] of OutEdges, in edge order.
		var incoming = LayeredScratch.Cleared(ref buffers.Incoming, count);
		var start = LayeredScratch.Cleared(ref buffers.OutStart, count + 1);
		foreach (var edge in edges)
		{
			incoming[edge.To]++;
			start[edge.From + 1]++;
		}

		for (var v = 0; v < count; v++)
		{
			start[v + 1] += start[v];
		}

		var heads = LayeredScratch.Sized(ref buffers.OutEdges, edges.Count);
		var filled = LayeredScratch.Cleared(ref buffers.Outgoing, count);
		foreach (var edge in edges)
		{
			heads[start[edge.From] + filled[edge.From]++] = edge.To;
		}

		var ready = LayeredScratch.Sized(ref buffers.Ready, count);
		var pending = 0;
		for (var i = 0; i < count; i++)
		{
			if (incoming[i] == 0)
			{
				ready[pending++] = i;
			}
		}

		var sorted = 0;
		while (pending > 0)
		{
			var node = ready[--pending];
			sorted++;
			for (var e = start[node]; e < start[node + 1]; e++)
			{
				if (--incoming[heads[e]] == 0)
				{
					ready[pending++] = heads[e];
				}
			}
		}

		if (sorted < count)
		{
			throw new LayeredException($"The edges between {count - sorted} leaves form a cycle, so cycles were not broken before layering.");
		}
	}
}
