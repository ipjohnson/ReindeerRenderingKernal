using System.Globalization;

namespace ReindeerRenderingKernel.Tests.Layout;

/// <summary>
/// Seeded graphs of a given size, shaped like a flowchart, with the options mermaid.js gives ELK for a flowchart laid
/// out top to bottom. <c>graph-N</c> has N nodes: each node after the first has an edge from one of the 8 nodes before
/// it, about a third of the nodes have a second edge from one of the 16 nodes before them, and a tenth of the edges have
/// a label. <c>nodes-N</c> is its nodes without its edges. Every edge has a centre label, of no size where the edge has
/// none, as mermaid.js gives ELK one for every edge. The same name always gives the same graph.
/// </summary>
internal static class LayeredGraphs
{
	public static readonly IReadOnlyList<int> Sizes = [2, 3, 4, 5, 10, 100];

	public static IReadOnlyList<string> Names { get; } =
	[
		.. Sizes.Select(n => "graph-" + n.ToString(CultureInfo.InvariantCulture)),
		.. Sizes.Select(n => "nodes-" + n.ToString(CultureInfo.InvariantCulture)),
	];

	/// <summary>A new graph of the name each call, as a layout writes into the graph it lays out.</summary>
	public static ElkNode Get(string name)
	{
		var dash = name.IndexOf('-', StringComparison.Ordinal);
		var size = int.Parse(name[(dash + 1)..], CultureInfo.InvariantCulture);
		var input = Flowchart(size);
		return name[..dash] switch
		{
			"graph" => input,
			"nodes" => WithoutEdges(input),
			_ => throw new ArgumentException($"No graph {name}. Use one of {string.Join(", ", Names)}.", nameof(name)),
		};
	}

	private static ElkNode WithoutEdges(ElkNode graph)
	{
		graph.Edges = [];
		return graph;
	}

	private static ElkNode Flowchart(int count)
	{
		var random = new Xorshift((uint)count);
		var nodes = new List<ElkNode>(count);
		var edges = new List<ElkEdge>(count * 4 / 3);
		for (var i = 0; i < count; i++)
		{
			nodes.Add(ElkTestGraphs.Leaf(Id(i), 60 + random.Next(80), 40));
			if (i == 0)
			{
				continue;
			}

			var first = i - 1 - random.Next(Math.Min(i, 8));
			edges.Add(Edge(edges.Count, Id(first), Id(i), random));
			var second = i - 1 - random.Next(Math.Min(i, 16));
			if (second != first && random.Next(3) == 0)
			{
				edges.Add(Edge(edges.Count, Id(second), Id(i), random));
			}
		}

		var root = ElkTestGraphs.Node("root", 0, 0, ElkTestGraphs.MermaidRoot(), [.. nodes]);
		root.Edges = edges;
		return root;
	}

	private static string Id(int i) => "n" + i.ToString(CultureInfo.InvariantCulture);

	private static ElkEdge Edge(int index, string source, string target, Xorshift random)
	{
		var id = "e" + index.ToString(CultureInfo.InvariantCulture);
		return random.Next(10) == 0 ? ElkTestGraphs.Edge(id, source, target, 40, 20) : ElkTestGraphs.Edge(id, source, target);
	}

	/// <summary>Marsaglia's xorshift32, so the graphs do not depend on <see cref="Random"/>'s algorithm.</summary>
	private sealed class Xorshift(uint seed)
	{
		private uint _state = unchecked(seed * 2654435761u) | 1;

		public int Next(int bound)
		{
			_state ^= _state << 13;
			_state ^= _state >> 17;
			_state ^= _state << 5;
			return (int)(_state % (uint)bound);
		}
	}
}
