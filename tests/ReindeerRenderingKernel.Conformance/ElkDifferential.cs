using System.Globalization;
using System.Text;

namespace ReindeerRenderingKernel.Conformance;

/// <param name="Parent">The root, <c>root</c>, or the id of the container that holds the node.</param>
internal sealed record ProbeNode(string Id, double Width, double Height, string Parent = ProbeGraph.Root);

/// <param name="Source">A leaf, or a container that does not hold <paramref name="Target"/>.</param>
/// <param name="LabelWidth">The width of the edge's label, 0 for an edge without text.</param>
internal sealed record ProbeEdge(string Id, string Source, string Target, double LabelWidth, double LabelHeight);

/// <summary>A flowchart subgraph, with the options mermaid.js gives it.</summary>
/// <param name="Parent">The root, <c>root</c>, or the id of the container that holds it.</param>
/// <param name="LabelWidth">The width of its title. Its height is 19, as mermaid measures a one-line title.</param>
/// <param name="Direction">The <c>elk.direction</c> of a subgraph with a <c>direction</c> line, laid out with <c>SEPARATE_CHILDREN</c>, or null.</param>
/// <param name="Titled">Whether its shape paints its title, which sets <c>nodeSize.minimum</c>.</param>
internal sealed record ProbeContainer(string Id, string Parent, double LabelWidth, string? Direction, bool Titled);

/// <summary>
/// A graph the differential run writes for SplashTheMusical's <c>tools/oracle/elk-probe.mjs</c>. Its text sets no <c>elk.algorithm</c>,
/// so the probe gives it the options mermaid.js gives a flowchart. Its containers get the options mermaid gives a
/// subgraph, and every edge is held by the root, as in every recording.
/// </summary>
internal sealed record ProbeGraph(string Direction, IReadOnlyList<ProbeNode> Nodes, IReadOnlyList<ProbeEdge> Edges, IReadOnlyList<ProbeContainer> Containers)
{
	public const string Root = "root";

	/// <summary>The padding mermaid adds to a subgraph's title width for its <c>nodeSize.minimum</c>.</summary>
	public const double TitlePadding = 8;

	public const double TitleHeight = 19;

	public ProbeGraph(string direction, IReadOnlyList<ProbeNode> nodes, IReadOnlyList<ProbeEdge> edges)
		: this(direction, nodes, edges, [])
	{
	}

	public bool Nested => Containers.Count > 0;

	/// <summary>The graph as the input lines of an <c>.elk.txt</c> file, which the probe reads as a graph file.</summary>
	public string Text()
	{
		var text = new StringBuilder("node\troot\n");
		if (Direction != "DOWN")
		{
			text.Append(CultureInfo.InvariantCulture, $"option\tnode\troot\t\telk.direction\t{Direction}\n");
		}

		var included = IncludeChildren();
		void Children(string parent)
		{
			foreach (var container in Containers.Where(c => c.Parent == parent))
			{
				var id = container.Id;
				text.Append(CultureInfo.InvariantCulture, $"node\t{id}\t{parent}\n");
				void Option(string key, string value) => text.Append(CultureInfo.InvariantCulture, $"option\tnode\t{id}\t\t{key}\t{value}\n");
				if (container.Titled)
				{
					Option("nodeSize.constraints", "[MINIMUM_SIZE, NODE_LABELS]");
					Option("nodeSize.minimum", string.Create(CultureInfo.InvariantCulture, $"({container.LabelWidth + TitlePadding}, 0)"));
				}

				Option("spacing.baseValue", "24");
				Option("elk.layered.spacing.edgeNodeBetweenLayers", "30");
				Option("elk.spacing.edgeEdge", "20");
				Option("spacing.nodeNode", "50");
				Option("elk.padding", "[top=24,left=24,bottom=24,right=24]");
				Option("nodeLabels.placement", "[H_CENTER V_TOP, INSIDE]");
				Option("elk.layered.mergeEdges", "false");
				Option("elk.layered.nodePlacement.bk.fixedAlignment", "BALANCED");
				Option("elk.layered.nodePlacement.strategy", "BRANDES_KOEPF");
				Option("elk.layered.cycleBreaking.strategy", "DEPTH_FIRST");
				Option("elk.layered.nodePlacement.networkSimplex.nodeFlexibility", "PORT_POSITION");
				Option("elk.spacing.portsSurrounding", "[top=12,left=12,bottom=12,right=12]");
				if (container.Direction is { } direction)
				{
					Option("elk.algorithm", "elk.layered");
					Option("elk.direction", direction);
					Option("elk.hierarchyHandling", included.Contains(id) ? "INCLUDE_CHILDREN" : "SEPARATE_CHILDREN");
				}
				else if (included.Contains(id))
				{
					Option("elk.hierarchyHandling", "INCLUDE_CHILDREN");
				}

				text.Append(CultureInfo.InvariantCulture, $"label\tnode\t{id}\t0\t{id}\t{container.LabelWidth}\t{TitleHeight}\n");
				Children(id);
			}

			foreach (var node in Nodes.Where(n => n.Parent == parent))
			{
				text.Append(CultureInfo.InvariantCulture, $"node\t{node.Id}\t{parent}\t{node.Width}\t{node.Height}\n");
				if (included.Contains(node.Id))
				{
					text.Append(CultureInfo.InvariantCulture, $"option\tnode\t{node.Id}\t\telk.hierarchyHandling\tINCLUDE_CHILDREN\n");
				}
			}
		}

		Children(Root);
		foreach (var edge in Edges)
		{
			text.Append(CultureInfo.InvariantCulture, $"edge\t{edge.Id}\troot\t{edge.Source}\t{edge.Target}\n");
			if (edge.LabelWidth > 0)
			{
				text.Append(CultureInfo.InvariantCulture, $"label\tedge\t{edge.Id}\t0\tlabel\t{edge.LabelWidth}\t{edge.LabelHeight}\n");
			}
		}

		return text.ToString();
	}

	/// <summary>The parent of a node or a container.</summary>
	public string ParentOf(string id) =>
		Nodes.FirstOrDefault(n => n.Id == id)?.Parent ?? Containers.FirstOrDefault(c => c.Id == id)?.Parent ?? Root;

	/// <summary>Whether <paramref name="ancestor"/> holds <paramref name="id"/> at any depth.</summary>
	public bool Holds(string ancestor, string id)
	{
		for (var current = id; current != Root; current = ParentOf(current))
		{
			if (ParentOf(current) == ancestor)
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// The graph with only the leaves of <paramref name="nodes"/>, the containers that still hold one of them, and the
	/// edges whose ends are left.
	/// </summary>
	public ProbeGraph WithNodes(List<ProbeNode> nodes)
	{
		var containers = Containers.Where(c => nodes.Any(n => n.Parent == c.Id || Holds(c.Id, n.Id))).ToList();
		var kept = nodes.Select(n => n.Id).Concat(containers.Select(c => c.Id)).ToHashSet(StringComparer.Ordinal);
		return this with { Nodes = nodes, Containers = containers, Edges = [.. Edges.Where(e => kept.Contains(e.Source) && kept.Contains(e.Target))] };
	}

	/// <summary>
	/// The graph with only the containers of <paramref name="kept"/>. The children of another container move to its
	/// nearest kept ancestor, and an edge that ends on it is removed.
	/// </summary>
	public ProbeGraph WithContainers(List<ProbeContainer> kept)
	{
		var ids = kept.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
		string Kept(string parent)
		{
			while (parent != Root && !ids.Contains(parent))
			{
				parent = ParentOf(parent);
			}

			return parent;
		}

		return this with
		{
			Nodes = [.. Nodes.Select(n => n with { Parent = Kept(n.Parent) })],
			Containers = [.. kept.Select(c => c with { Parent = Kept(c.Parent) })],
			Edges = [.. Edges.Where(e => !IsRemoved(e.Source) && !IsRemoved(e.Target))],
		};

		bool IsRemoved(string id) => Containers.Any(c => c.Id == id) && !ids.Contains(id);
	}

	/// <summary>
	/// mermaid's <c>configureCrossHierarchyEdges</c>: for each edge whose ends have different parents, each end and its
	/// ancestors up to the ends' common ancestor include their children.
	/// </summary>
	private HashSet<string> IncludeChildren()
	{
		var included = new HashSet<string>(StringComparer.Ordinal);
		foreach (var edge in Edges)
		{
			if (ParentOf(edge.Source) == ParentOf(edge.Target))
			{
				continue;
			}

			var ancestor = CommonAncestor(edge.Source, edge.Target);
			foreach (var end in new[] { edge.Source, edge.Target })
			{
				for (var current = end; current != Root; current = ParentOf(current))
				{
					included.Add(current);
					if (current == ancestor)
					{
						break;
					}
				}
			}
		}

		return included;
	}

	/// <summary>mermaid's <c>findCommonAncestor</c>.</summary>
	private string CommonAncestor(string a, string b)
	{
		var visited = new HashSet<string>(StringComparer.Ordinal);
		for (var current = a; current != Root; current = ParentOf(current))
		{
			visited.Add(current);
			if (current == b)
			{
				return current;
			}
		}

		for (var current = b; current != Root; current = ParentOf(current))
		{
			if (visited.Contains(current))
			{
				return current;
			}
		}

		return Root;
	}
}

/// <summary>A random graph on which a target and ELK differ, and the smallest graph it shrank to that still differs.</summary>
/// <param name="Index">The graph's index in the run, which with the seed and the nested share makes it again.</param>
/// <param name="Measure">The first of the target's measures it fails on the original graph.</param>
/// <param name="Failure">The failure on the smallest graph.</param>
/// <param name="Tests">The graphs the shrinking laid out.</param>
internal sealed record ElkFind(long Index, string Measure, string Failure, ProbeGraph Original, ProbeGraph Smallest, int Tests);

/// <param name="Nested">The share of graphs the run gave containers.</param>
/// <param name="NestedCompared">The compared graphs that have a container.</param>
internal sealed record ElkDifferentialRun(long Seed, double Nested, int Graphs, int Compared, int NestedCompared, int Refused, IReadOnlyList<ElkFind> Finds);

/// <summary>What a differential run compares with ELK, and how it names a difference.</summary>
/// <param name="Name">The name the report gives it, such as <c>layered engine</c>.</param>
/// <param name="Measures">Its measures, in the order a find is named by, with <see cref="ElkDifferential.Error"/> last.</param>
/// <param name="Difference">The first of the given measures it fails on ELK's record, with its failure, or null.</param>
internal sealed record ElkDiffTarget(string Name, IReadOnlyList<string> Measures, Func<ElkRecord, IReadOnlyCollection<string>, (string Measure, string Failure)?> Difference)
{
	/// <summary>The comparer's measures, in the order a find is named by.</summary>
	public static readonly IReadOnlyList<string> ComparerMeasures = ["layers", "order", "boxes", "bends"];

	/// <summary>A layout of ELK's input graph, scored with <see cref="ElkLayoutComparer"/>.</summary>
	public static ElkDiffTarget Comparer(string name, Func<ElkInputGraph, CandidateLayout> layout) =>
		new(name, [.. ComparerMeasures, ElkDifferential.Error], (record, measures) => ComparerDifference(record, layout, measures));

	/// <summary>
	/// The layered engine on ELK's input graph, scored as <see cref="ElkLayoutComparer.ScoreExact"/> scores it: its layers
	/// and order read from its boxes, and its boxes and bends as "Same numbers".
	/// </summary>
	public static ElkDiffTarget Layered { get; } = new(
		"layered engine",
		[.. ComparerMeasures, ElkDifferential.Error],
		(record, measures) => Scored(record, measures, graph =>
			ElkLayoutComparer.ScoreExact(graph, ElkLayoutComparer.ElkLayout(record, graph), ElkDrawing.Result(record), LayeredEngine.Run(ElkLayeredInput.From(record.Input)))));

	/// <summary>The target a command line names: <c>layered</c>.</summary>
	public static ElkDiffTarget Parse(string name) => name switch
	{
		"layered" => Layered,
		_ => throw new ArgumentException($"'{name}' is not layered.", nameof(name)),
	};

	private static (string Measure, string Failure)? ComparerDifference(ElkRecord record, Func<ElkInputGraph, CandidateLayout> engine, IReadOnlyCollection<string> measures) =>
		Scored(record, measures, graph => ElkLayoutComparer.Score(graph, ElkLayoutComparer.ElkLayout(record, graph), engine(graph)));

	/// <summary>The first of the given measures the score fails, with its failure, or an error when the layout throws.</summary>
	private static (string Measure, string Failure)? Scored(ElkRecord record, IReadOnlyCollection<string> measures, Func<ElkInputGraph, ElkLayoutScore> score)
	{
		var graph = new ElkInputGraph(record.Input);
		ElkLayoutScore result;
		try
		{
			result = score(graph);
		}
		catch (Exception e) when (e is not OutOfMemoryException)
		{
			return measures.Contains(ElkDifferential.Error) ? (ElkDifferential.Error, e.GetType().Name + ": " + e.Message) : null;
		}

		string?[] failures = [result.LayerFailure, result.OrderFailure, result.BoxFailure, result.BendFailure];
		for (var i = 0; i < ComparerMeasures.Count; i++)
		{
			if (failures[i] is { } failure && measures.Contains(ComparerMeasures[i]))
			{
				return (ComparerMeasures[i], failure);
			}
		}

		return null;
	}
}
/// <summary>
/// The differential run of ipjohnson/SplashTheMusical#204: seeded random graphs go to ELK through the probe and to a
/// <see cref="ElkDiffTarget"/>, and each graph they differ on is shrunk with <see cref="Minimizer.DeltaDebug"/> to the
/// smallest that fails the same measure.
/// </summary>
internal static class ElkDifferential
{
	/// <summary>The measure of a target that throws.</summary>
	public const string Error = "error";

	private static readonly double[] Widths = [60, 80, 100, 120, 152];

	private static readonly double[] Heights = [45, 54, 70];

	private static readonly double[] LabelWidths = [30, 50, 80];

	private static readonly double[] TitleWidths = [26.6875, 66.171875, 120.5];

	private static readonly string[] Directions = ["DOWN", "RIGHT", "LEFT", "UP"];

	/// <summary>
	/// Graph <paramref name="index"/> of a run with <paramref name="seed"/>: 2 to 8 nodes of flowchart sizes, up to two
	/// more edges than nodes with an occasional self loop or label, laid out down or, one time in four, right. A share
	/// <paramref name="nested"/> of the graphs then gets <see cref="Nest">containers</see>. The flat graph is drawn
	/// first, so a graph that stays flat is the same at every share.
	/// </summary>
	public static ProbeGraph Generate(long seed, long index, double nested = 0)
	{
		var random = FuzzRandom.For(seed, index);
		var direction = random.Next(4) == 0 ? "RIGHT" : "DOWN";
		var count = random.Between(2, 8);
		var nodes = new List<ProbeNode>(count);
		for (var i = 0; i < count; i++)
		{
			nodes.Add(new ProbeNode("n" + i.ToString(CultureInfo.InvariantCulture), random.Pick(Widths), random.Pick(Heights)));
		}

		var edgeCount = random.Between(1, count + 2);
		var edges = new List<ProbeEdge>(edgeCount);
		for (var i = 0; i < edgeCount; i++)
		{
			var source = random.Next(count);
			var target = random.Next(count);
			if (source == target && random.Next(4) != 0)
			{
				target = (source + 1) % count;
			}

			var labelled = random.Next(4) == 0;
			edges.Add(new ProbeEdge(
				"e" + i.ToString(CultureInfo.InvariantCulture),
				nodes[source].Id,
				nodes[target].Id,
				labelled ? random.Pick(LabelWidths) : 0,
				labelled ? 24 : 0));
		}

		var graph = new ProbeGraph(direction, nodes, edges);
		return nested > 0 && random.Next(1000) < nested * 1000 ? Nest(graph, random) : graph;
	}

	/// <summary>
	/// The flat graph with 1 to 3 containers. After the first, each is in the container before it one time in two, in
	/// another earlier one one time in four and in the root otherwise, so up to three deep. Each holds a leaf
	/// of its own, and each other leaf goes to the root or a container. One container in two has a direction of its
	/// own and so <c>SEPARATE_CHILDREN</c>, unless a cross-border edge makes it include its children, and one in eight paints no title. One end in five of an edge moves to a
	/// container that does not hold its other end. An edge between leaves of different parents crosses a border.
	/// </summary>
	private static ProbeGraph Nest(ProbeGraph graph, FuzzRandom random)
	{
		var count = graph.Nodes.Count;
		var containers = new List<ProbeContainer>();
		var groups = Math.Min(random.Between(1, 3), count);
		for (var j = 0; j < groups; j++)
		{
			var parent = j == 0 ? ProbeGraph.Root : random.Next(4) switch
			{
				0 => ProbeGraph.Root,
				1 => containers[random.Next(j)].Id,
				_ => containers[j - 1].Id,
			};
			containers.Add(new ProbeContainer(
				"g" + j.ToString(CultureInfo.InvariantCulture),
				parent,
				random.Pick(TitleWidths),
				random.Next(2) == 0 ? random.Pick(Directions) : null,
				random.Next(8) != 0));
		}

		var parents = new string?[count];
		foreach (var container in containers)
		{
			var leaf = random.Next(count);
			while (parents[leaf] is not null)
			{
				leaf = (leaf + 1) % count;
			}

			parents[leaf] = container.Id;
		}

		var nodes = graph.Nodes.Select((n, i) => n with { Parent = parents[i] ?? (random.Next(groups + 1) is var k && k == groups ? ProbeGraph.Root : containers[k].Id) }).ToList();
		var nested = graph with { Nodes = nodes, Containers = containers };
		var edges = graph.Edges.Select(e =>
		{
			if (random.Next(5) != 0)
			{
				return e;
			}

			var container = random.Pick(containers).Id;
			var moveSource = random.Next(2) == 0;
			var other = moveSource ? e.Target : e.Source;
			if (other == container || nested.Holds(container, other))
			{
				return e;
			}

			return moveSource ? e with { Source = container } : e with { Target = container };
		}).ToList();
		return nested with { Edges = edges };
	}

	/// <param name="nested">The share of graphs that get containers.</param>
	/// <param name="elk">ELK's layout of a graph's text, or null when elkjs refuses it.</param>
	/// <param name="target">What is compared with ELK on the input graph the probe gave ELK.</param>
	/// <param name="measures">The measures a find may fail. A graph that fails only others is not a find.</param>
	/// <param name="maxTests">The most graphs the shrinking of one find lays out.</param>
	public static ElkDifferentialRun Run(
		int graphs,
		long seed,
		double nested,
		Func<string, ElkRecord?> elk,
		ElkDiffTarget target,
		IReadOnlyCollection<string> measures,
		int maxTests)
	{
		var compared = 0;
		var nestedCompared = 0;
		var refused = 0;
		var finds = new List<ElkFind>();
		for (long index = 0; index < graphs; index++)
		{
			var graph = Generate(seed, index, nested);
			if (elk(graph.Text()) is not { } record)
			{
				refused++;
				continue;
			}

			compared++;
			nestedCompared += graph.Nested ? 1 : 0;
			if (target.Difference(record, measures) is not { } difference)
			{
				continue;
			}

			var smallest = Shrink(graph, difference.Measure, elk, target, maxTests, out var tests);
			var failure = elk(smallest.Text()) is { } last && target.Difference(last, [difference.Measure]) is { } d ? d.Failure : difference.Failure;
			finds.Add(new ElkFind(index, difference.Measure, failure, graph, smallest, tests));
		}

		return new ElkDifferentialRun(seed, nested, graphs, compared, nestedCompared, refused, finds);
	}

	/// <summary>
	/// The smallest graph that still fails <paramref name="measure"/>: edges, then containers, whose children move to
	/// their parent, then leaves with their edges and the containers they leave empty, then labels and container
	/// directions are removed, and a right layout is tried down, until a round removes nothing or the tests run out. A
	/// container stays only when the difference needs it.
	/// </summary>
	public static ProbeGraph Shrink(
		ProbeGraph graph,
		string measure,
		Func<string, ElkRecord?> elk,
		ElkDiffTarget target,
		int maxTests,
		out int tests)
	{
		var used = 0;
		bool Keeps(ProbeGraph candidate) =>
			candidate.Nodes.Count > 0 && elk(candidate.Text()) is { } record && target.Difference(record, [measure])?.Measure == measure;

		List<T> Reduce<T>(List<T> units, Func<List<T>, ProbeGraph> make)
		{
			units = Minimizer.DeltaDebug(units, u => Keeps(make(u)), maxTests - used, out var t);
			used += t;
			if (units.Count == 1 && used < maxTests)
			{
				used++;
				if (Keeps(make([])))
				{
					units = [];
				}
			}

			return units;
		}

		while (used < maxTests)
		{
			var before = graph.Text();
			var current = graph;
			var edges = Reduce([.. current.Edges], e => current with { Edges = e });
			graph = current = current with { Edges = edges };
			var containers = Reduce([.. current.Containers], current.WithContainers);
			graph = current = current.WithContainers(containers);
			var nodes = Reduce([.. current.Nodes], current.WithNodes);
			graph = current = current.WithNodes(nodes);
			var labelled = Reduce([.. current.Edges.Where(e => e.LabelWidth > 0).Select(e => e.Id)], ids => Unlabelled(current, ids));
			graph = current = Unlabelled(current, labelled);
			var directed = Reduce([.. current.Containers.Where(c => c.Direction is not null).Select(c => c.Id)], ids => Undirected(current, ids));
			graph = current = Undirected(current, directed);
			if (current.Direction != "DOWN" && used < maxTests)
			{
				used++;
				if (Keeps(current with { Direction = "DOWN" }))
				{
					graph = current with { Direction = "DOWN" };
				}
			}

			if (graph.Text() == before)
			{
				break;
			}
		}

		tests = used;
		return graph;
	}

	/// <summary>The graph with a label only on the edges of <paramref name="labelled"/>.</summary>
	private static ProbeGraph Unlabelled(ProbeGraph graph, List<string> labelled) => graph with
	{
		Edges = [.. graph.Edges.Select(e => e.LabelWidth > 0 && !labelled.Contains(e.Id) ? e with { LabelWidth = 0, LabelHeight = 0 } : e)],
	};

	/// <summary>The graph with a direction only on the containers of <paramref name="directed"/>.</summary>
	private static ProbeGraph Undirected(ProbeGraph graph, List<string> directed) => graph with
	{
		Containers = [.. graph.Containers.Select(c => c.Direction is not null && !directed.Contains(c.Id) ? c with { Direction = null } : c)],
	};
}

/// <summary>Writes a differential run's report and the smallest graph of each find.</summary>
internal static class ElkDifferentialReport
{
	public const string ReportFile = "report.md";

	/// <summary>A find's graph file, relative to the run's folder.</summary>
	public static string FindFile(ElkFind find) =>
		Path.Combine("finds", find.Measure, find.Index.ToString(CultureInfo.InvariantCulture) + ".txt");

	/// <summary>The text of a find's graph file: a comment that says where it came from, and the graph.</summary>
	public static string FindText(ElkDifferentialRun run, ElkFind find) =>
		string.Create(CultureInfo.InvariantCulture, $"# elk-diff seed {run.Seed} nested {run.Nested} graph {find.Index}: {find.Measure}: {find.Failure}\n") + find.Smallest.Text();

	public static void Write(string folder, ElkDifferentialRun run, ElkDiffTarget target)
	{
		Directory.CreateDirectory(folder);
		foreach (var find in run.Finds)
		{
			var path = Path.Combine(folder, FindFile(find));
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllText(path, FindText(run, find));
		}

		File.WriteAllText(Path.Combine(folder, ReportFile), Render(run, target));
	}

	/// <summary>
	/// The report: the run's counts, then each distinct smallest graph once with the graphs it came from, by measure,
	/// the nested ones first and the smallest first.
	/// </summary>
	public static string Render(ElkDifferentialRun run, ElkDiffTarget target)
	{
		var text = new StringBuilder();
		var nestedFinds = run.Finds.Count(f => f.Original.Nested);
		var keptNested = run.Finds.Count(f => f.Smallest.Nested);
		text.Append("# ELK differential run\n\n");
		text.Append(CultureInfo.InvariantCulture, $"Seed {run.Seed}, nested share {run.Nested}: {run.Graphs} random graphs, {run.Compared} laid out by ELK and {run.Refused} refused by elkjs. ");
		text.Append(CultureInfo.InvariantCulture, $"The {target.Name} differs from ELK on {run.Finds.Count} of them, which shrink to {Distinct(run).Count()} distinct graphs.\n");
		text.Append(CultureInfo.InvariantCulture, $"Of the compared graphs {run.NestedCompared} have a container. The {target.Name} differs on {nestedFinds} of those, and {keptNested} finds shrink to a graph that still has one.\n");
		text.Append("Each graph below is a graph file of SplashTheMusical's `node tools/oracle/elk-probe.mjs`.\n");
		foreach (var measure in target.Measures)
		{
			var groups = Distinct(run)
				.Where(g => g.First().Measure == measure)
				.OrderBy(g => g.First().Smallest.Nested ? 0 : 1)
				.ThenBy(g => g.First().Smallest.Nodes.Count + g.First().Smallest.Edges.Count + g.First().Smallest.Containers.Count)
				.ToList();
			if (groups.Count == 0)
			{
				continue;
			}

			text.Append(CultureInfo.InvariantCulture, $"\n## {measure}\n");
			foreach (var group in groups)
			{
				var first = group.First();
				var indexes = string.Join(", ", group.Select(f => f.Index.ToString(CultureInfo.InvariantCulture)));
				text.Append(CultureInfo.InvariantCulture, $"\n{first.Failure}. From graph {indexes}, shrunk from {Size(first.Original)} ");
				text.Append(CultureInfo.InvariantCulture, $"to {Size(first.Smallest)} in {first.Tests} tests, `{FindFile(first).Replace('\\', '/')}`:\n\n");
				text.Append("```text\n").Append(first.Smallest.Text()).Append("```\n");
			}
		}

		return text.ToString();
	}

	private static string Size(ProbeGraph graph) => string.Create(
		CultureInfo.InvariantCulture,
		$"{graph.Nodes.Count} nodes, {graph.Edges.Count} edges and {graph.Containers.Count} containers");

	private static IEnumerable<IGrouping<string, ElkFind>> Distinct(ElkDifferentialRun run) =>
		run.Finds.GroupBy(f => f.Measure + "\n" + f.Smallest.Text(), StringComparer.Ordinal);
}
