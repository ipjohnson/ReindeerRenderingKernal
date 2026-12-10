// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

namespace SplashTheMusical.Layout.Layered;

/// <summary>
/// S1 of <c>docs/layered-layout/design.md</c>: a depth-first search that reverses each edge it meets that points to a
/// node still on its stack, the back edges of Tarjan (1972), as Gansner et al. (1993), section 2.1, break cycles. The
/// search starts from the leaves no edge enters, in model order, then from the remaining leaves in model order, and
/// follows each leaf's outgoing edges in model order. An edge that enters a leaf pinned to the first layer from one
/// that is not is reversed before the search, as ELK does in
/// <c>flowchart/e2e-flowchart-visual-check-should-keep-the-true-entry-on-top-when-a-back-edge-feeds-it-79</c>.
/// </summary>
internal static class CycleBreaking
{
	/// <summary>
	/// Sets <see cref="LayeredGraphEdge.Reversed"/> on the edges of <paramref name="graph"/> whose
	/// <see cref="LayeredGraphEdge.Tail"/> and <see cref="LayeredGraphEdge.Head"/> differ, so that they form no cycle.
	/// Other edges are not reversed.
	/// </summary>
	public static void Run(LayeredGraph graph)
	{
		var buffers = graph.Buffers;
		var edges = LayeredScratch.Sized(ref buffers.CycleEdges, graph.Edges.Count);
		for (var e = 0; e < graph.Edges.Count; e++)
		{
			var edge = graph.Edges[e];
			edges[e] = Ranked(edge) ? (edge.Tail, edge.Head) : (-1, -1);
		}

		var reversed = Reverse(buffers, graph.Nodes.Count, edges.AsSpan(0, graph.Edges.Count), new Leaves(graph));
		for (var e = 0; e < graph.Edges.Count; e++)
		{
			graph.Edges[e].Reversed = reversed[e];
		}
	}

	/// <summary>
	/// The edges to reverse so that <paramref name="edges"/>, between the vertices <c>0</c> to <c>count - 1</c> for which
	/// <paramref name="isVertex"/> holds, form no cycle. An edge whose tail is -1 or equals its head takes no part.
	/// </summary>
	/// <param name="first">Whether a vertex is pinned to the first layer.</param>
	public static bool[] Reverse(int count, Func<int, bool> isVertex, IReadOnlyList<(int Tail, int Head)> edges, Func<int, bool> first) =>
		Reverse(new LayeredScratch(), count, [.. edges], new Rule(isVertex, first))[..edges.Count];

	/// <summary>Which numbers are vertices of the search, and which of them are pinned to the first layer.</summary>
	internal interface IVertexRule
	{
		bool IsVertex(int vertex);

		bool First(int vertex);
	}

	/// <summary>
	/// <see cref="Reverse(int, Func{int, bool}, IReadOnlyList{ValueTuple{int, int}}, Func{int, bool})"/> in the arrays of
	/// <paramref name="buffers"/>. The array it returns may be longer than <paramref name="edges"/>.
	/// </summary>
	internal static bool[] Reverse<TRule>(LayeredScratch buffers, int count, ReadOnlySpan<(int Tail, int Head)> edges, TRule rule)
		where TRule : struct, IVertexRule
	{
		var reversed = LayeredScratch.Cleared(ref buffers.Reversed, edges.Length);
		var entered = LayeredScratch.Cleared(ref buffers.Entered, count);

		// Each vertex's outgoing edges are the range start[v] to start[v + 1] of out, in edge order.
		var start = LayeredScratch.Cleared(ref buffers.CycleOutStart, count + 1);
		for (var e = 0; e < edges.Length; e++)
		{
			var (tail, head) = edges[e];
			if (tail < 0 || tail == head)
			{
				continue;
			}

			if (rule.First(head) && !rule.First(tail))
			{
				reversed[e] = true;
				continue;
			}

			start[tail + 1]++;
			entered[head] = true;
		}

		for (var v = 0; v < count; v++)
		{
			start[v + 1] += start[v];
		}

		var outgoing = LayeredScratch.Sized(ref buffers.CycleOut, start[count]);
		var filled = LayeredScratch.Cleared(ref buffers.CycleFilled, count);
		for (var e = 0; e < edges.Length; e++)
		{
			var (tail, head) = edges[e];
			if (tail >= 0 && tail != head && !reversed[e])
			{
				outgoing[start[tail] + filled[tail]++] = e;
			}
		}

		// 0 unvisited, 1 on the stack, 2 done.
		var state = LayeredScratch.Cleared(ref buffers.State, count);
		for (var pass = 0; pass < 2; pass++)
		{
			for (var node = 0; node < count; node++)
			{
				if (state[node] == 0 && rule.IsVertex(node) && entered[node] == (pass == 1))
				{
					Search(buffers, node, edges, start, outgoing, state, reversed);
				}
			}
		}

		return reversed;
	}

	private static void Search(LayeredScratch buffers, int start, ReadOnlySpan<(int Tail, int Head)> edges, int[] first, int[] outgoing, byte[] state, bool[] reversed)
	{
		var stack = buffers.DfsStack;
		var depth = 0;
		state[start] = 1;
		stack = LayeredScratch.Grown(ref buffers.DfsStack, depth + 1);
		stack[depth++] = (start, 0);
		while (depth > 0)
		{
			var (node, next) = stack[--depth];
			if (next == first[node + 1] - first[node])
			{
				state[node] = 2;
				continue;
			}

			stack[depth++] = (node, next + 1);
			var edge = outgoing[first[node] + next];
			var head = edges[edge].Head;
			switch (state[head])
			{
				case 0:
					state[head] = 1;
					stack = LayeredScratch.Grown(ref buffers.DfsStack, depth + 1);
					stack[depth++] = (head, 0);
					break;
				case 1:
					reversed[edge] = true;
					break;
			}
		}
	}

	/// <summary>Whether the stages that layer the leaves take the edge: its tail and head are different leaves.</summary>
	public static bool Ranked(LayeredGraphEdge edge) =>
		edge.Tail != edge.Head;

	/// <summary>The leaves of a graph, pinned where <see cref="LayeredGraphNode.FirstLayer"/> says.</summary>
	private readonly struct Leaves(LayeredGraph graph) : IVertexRule
	{
		public bool IsVertex(int vertex) => graph.IsLeaf(vertex);

		public bool First(int vertex) => graph.Nodes[vertex].FirstLayer;
	}

	private readonly struct Rule(Func<int, bool> isVertex, Func<int, bool> first) : IVertexRule
	{
		public bool IsVertex(int vertex) => isVertex(vertex);

		public bool First(int vertex) => first(vertex);
	}
}
