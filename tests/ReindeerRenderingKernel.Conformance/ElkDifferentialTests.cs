using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace ReindeerRenderingKernel.Conformance;

public class ElkDifferentialTests
{
	/// <summary>
	/// The path of <c>tools/oracle/elk-probe.mjs</c> in a SplashTheMusical checkout whose <c>tools/oracle</c> has its
	/// packages installed. Without it the tests that run elkjs do nothing.
	/// </summary>
	public const string ProbeVariable = "RRK_ELK_PROBE";

	/// <summary>The random graphs of a differential run. Without it <see cref="RunsWhenAsked"/> does nothing.</summary>
	public const string GraphsVariable = "RRK_ELK_DIFF_GRAPHS";

	/// <summary>The seed of a run, 1 when it is not set.</summary>
	public const string SeedVariable = "RRK_ELK_DIFF_SEED";

	/// <summary>The share of a run's graphs that get containers, from 0 to 1, 0.5 when it is not set.</summary>
	public const string NestedVariable = "RRK_ELK_DIFF_NESTED";

	/// <summary>What a run compares with ELK, as <see cref="ElkDiffTarget.Parse"/> reads it, <c>layered</c> when it is not set.</summary>
	public const string EngineVariable = "RRK_ELK_DIFF_ENGINE";

	/// <summary>A comma-separated list of the measures a find may fail, every one of the target's when it is not set.</summary>
	public const string MeasuresVariable = "RRK_ELK_DIFF_MEASURES";

	/// <summary>The most graphs the shrinking of one find lays out, 400 when it is not set.</summary>
	public const string TestsVariable = "RRK_ELK_DIFF_TESTS";

	/// <summary>The folder a run writes its report and finds to, <c>.artifacts/elk-diff</c> when it is not set.</summary>
	public const string FolderVariable = "RRK_ELK_DIFF_DIR";

	/// <summary>
	/// The SHA-256 of the text of graphs 0 to 499 of seeds 1 and 7, as <see cref="ElkDifferential.Generate"/> made them
	/// before it made nested graphs.
	/// </summary>
	private const string FlatSeed1 = "49FC978342DC22DEF9019A0CA04484CB1D1A3AC7FFC579AA7D9AFFB4BD5B0333";

	private const string FlatSeed7 = "A3463CB62FC2A9E2A7CC3306EC15D0BFC7334613D35E315B86B2CDFA1E1C11E8";

	/// <summary>The layered engine scored by the comparer's measures, as the fake ELKs below are.</summary>
	private static readonly ElkDiffTarget Engine = ElkDiffTarget.Comparer("layered engine", ElkBaseline.Engine);

	private static string? Probe => Environment.GetEnvironmentVariable(ProbeVariable) is { Length: > 0 } path && File.Exists(path) ? path : null;

	[VerifyTest]
	public void RunsWhenAsked()
	{
		if (Environment.GetEnvironmentVariable(GraphsVariable) is not { Length: > 0 } graphs || Probe is not { } path)
		{
			return;
		}

		var seed = Environment.GetEnvironmentVariable(SeedVariable) is { Length: > 0 } s ? long.Parse(s, CultureInfo.InvariantCulture) : 1;
		var nested = Environment.GetEnvironmentVariable(NestedVariable) is { Length: > 0 } n ? double.Parse(n, CultureInfo.InvariantCulture) : 0.5;
		var target = ElkDiffTarget.Parse(Environment.GetEnvironmentVariable(EngineVariable) is { Length: > 0 } e ? e : "layered");
		var measures = Environment.GetEnvironmentVariable(MeasuresVariable) is { Length: > 0 } m
			? m.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
			: [.. target.Measures];
		var maxTests = Environment.GetEnvironmentVariable(TestsVariable) is { Length: > 0 } t ? int.Parse(t, CultureInfo.InvariantCulture) : 400;
		var folder = Environment.GetEnvironmentVariable(FolderVariable) is { Length: > 0 } f ? f : Path.Combine(CorpusCheck.RepositoryRoot, ".artifacts", "elk-diff");

		using var probe = new ElkProbeProcess(path, TimeSpan.FromSeconds(30));
		var run = ElkDifferential.Run(int.Parse(graphs, CultureInfo.InvariantCulture), seed, nested, text => probe.Layout(text, out _), target, measures, maxTests);
		if (Directory.Exists(folder))
		{
			Directory.Delete(folder, recursive: true);
		}

		ElkDifferentialReport.Write(folder, run, target);
		foreach (var group in run.Finds.GroupBy(x => x.Measure + "\n" + x.Smallest.Text(), StringComparer.Ordinal))
		{
			var find = group.First();
			Console.WriteLine($"{find.Measure}, graph {string.Join(", ", group.Select(x => x.Index))}: {find.Failure}");
			Console.Write(find.Smallest.Text());
			Console.WriteLine();
		}

		Console.WriteLine($"{run.Compared} of {run.Graphs} graphs compared with seed {seed}, {run.NestedCompared} of them nested, {run.Finds.Count} finds, {run.Finds.Count(x => x.Original.Nested)} on nested graphs, {run.Finds.Count(x => x.Smallest.Nested)} still nested when shrunk. Wrote {Path.Combine(folder, ElkDifferentialReport.ReportFile)}");
		run.Compared.Should().BeGreaterThan(0);
	}

	[VerifyTest]
	public void AGraphIsTheSameForTheSameSeedAndIndex()
	{
		var first = ElkDifferential.Generate(7, 3).Text();
		var nested = ElkDifferential.Generate(7, 3, 1).Text();

		ElkDifferential.Generate(7, 3).Text().Should().Be(first);
		ElkDifferential.Generate(7, 3, 1).Text().Should().Be(nested);
		Enumerable.Range(0, 20).Select(i => ElkDifferential.Generate(7, i).Text()).Distinct().Count().Should().BeGreaterThan(15);
		Enumerable.Range(0, 20).Select(i => ElkDifferential.Generate(7, i, 1).Text()).Distinct().Count().Should().BeGreaterThan(15);
	}

	[VerifyTest]
	public void AGraphThatStaysFlatIsTheOneTheSeedGaveBeforeNestedGraphs()
	{
		Hash(1, 0).Should().Be(FlatSeed1);
		Hash(7, 0).Should().Be(FlatSeed7);
		foreach (var share in new[] { 0.25, 0.5, 0.9 })
		{
			var changed = Enumerable.Range(0, 500)
				.Select(i => (Flat: ElkDifferential.Generate(1, i), Graph: ElkDifferential.Generate(1, i, share)))
				.Where(p => !p.Graph.Nested && p.Graph.Text() != p.Flat.Text())
				.ToList();
			changed.Should().BeEmpty();
		}

		static string Hash(long seed, double nested) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
			string.Concat(Enumerable.Range(0, 500).Select(i => ElkDifferential.Generate(seed, i, nested).Text())))));
	}

	[VerifyTest]
	public void TheNestedShareIsTheOneAsked()
	{
		int Nested(double share) => Enumerable.Range(0, 1000).Count(i => ElkDifferential.Generate(3, i, share).Nested);

		Nested(0).Should().Be(0);
		Nested(1).Should().Be(1000);
		(Nested(0.5) is > 450 and < 550).Should().BeTrue();
		(Nested(0.2) is > 160 and < 240).Should().BeTrue();
	}

	[VerifyTest]
	public void NestedGraphsHaveContainersCrossBorderEdgesAndEdgesThatEndOnAContainer()
	{
		var graphs = Enumerable.Range(0, 400).Select(i => ElkDifferential.Generate(1, i, 1)).ToList();
		var texts = graphs.Select(g => g.Text()).ToList();
		bool IsContainer(ProbeGraph g, string id) => g.Containers.Any(c => c.Id == id);

		graphs.All(g => g.Containers.All(c => g.Nodes.Any(n => g.Holds(c.Id, n.Id)))).Should().BeTrue();
		graphs.All(g => g.Edges.All(e => !g.Holds(e.Source, e.Target) && !g.Holds(e.Target, e.Source))).Should().BeTrue();
		graphs.Count(g => g.Edges.Any(e => !IsContainer(g, e.Source) && !IsContainer(g, e.Target) && g.ParentOf(e.Source) != g.ParentOf(e.Target))).Should().BeGreaterThan(100);
		graphs.Count(g => g.Edges.Any(e => g.Edges.Count > 0 && !IsContainer(g, e.Source) && g.ParentOf(e.Source) == g.ParentOf(e.Target) && g.ParentOf(e.Source) != ProbeGraph.Root)).Should().BeGreaterThan(50);
		graphs.Count(g => g.Edges.Any(e => IsContainer(g, e.Source) || IsContainer(g, e.Target))).Should().BeGreaterThan(100);
		graphs.Count(g => g.Containers.Any(c => c.Parent != ProbeGraph.Root && g.ParentOf(c.Parent) != ProbeGraph.Root)).Should().BeGreaterThan(20);
		texts.Count(t => t.Contains("\telk.hierarchyHandling\tSEPARATE_CHILDREN\n", StringComparison.Ordinal)).Should().BeGreaterThan(40);
		texts.Count(t => t.Contains("\telk.hierarchyHandling\tINCLUDE_CHILDREN\n", StringComparison.Ordinal)).Should().BeGreaterThan(100);
		texts.Count(t => t.Contains("\tnodeSize.minimum\t", StringComparison.Ordinal)).Should().BeGreaterThan(300);
		graphs.Count(g => g.Containers.Any(c => !c.Titled)).Should().BeGreaterThan(20);
		foreach (var text in texts)
		{
			var input = Input(text);
			var graph = new ElkInputGraph(input);
			graph.Clusters.Count.Should().BeGreaterThan(0, text);
			var buffers = new RrkBuffers();
			ElkGraphReader.Fill(buffers.Builder, ElkGraphs.From(input), buffers);
		}
	}

	[VerifyTest]
	public void EveryGraphIsOneTheProbeAccepts()
	{
		if (Probe is not { } path)
		{
			return;
		}

		using var probe = new ElkProbeProcess(path, TimeSpan.FromSeconds(30));
		var refused = new List<string>();
		foreach (var (index, share) in Enumerable.Range(0, 300).Select(i => (i, 1.0)).Concat(Enumerable.Range(0, 100).Select(i => (i, 0.0))))
		{
			var text = ElkDifferential.Generate(5, index, share).Text();
			if (probe.Layout(text, out var error) is null)
			{
				refused.Add($"graph {index} at {share}: {error}\n{text}");
			}
		}

		refused.Should().BeEmpty($"{string.Join('\n', refused)}");
	}

	[VerifyTest]
	public void ANestedGraphsTextHasTheOptionsMermaidGivesASubgraph()
	{
		var graph = new ProbeGraph(
			"RIGHT",
			[new ProbeNode("top2", 152, 45, "g2"), new ProbeNode("top1", 152, 45, "g1"), new ProbeNode("outside", 152, 45)],
			[new ProbeEdge("e0", "outside", "g1", 0, 0), new ProbeEdge("e1", "outside", "top2", 0, 0)],
			[new ProbeContainer("g2", ProbeGraph.Root, 66.171875, "DOWN", true), new ProbeContainer("g1", ProbeGraph.Root, 66.171875, "DOWN", true)]);

		var lines = graph.Text().Split('\n');
		var input = new ElkInputGraph(Input(graph.Text()));

		lines.Should().Contain("node\tg2\troot", $"{string.Join('\n', lines)}");
		lines.Should().Contain("option\tnode\tg2\t\tnodeSize.minimum\t(74.171875, 0)", $"{string.Join('\n', lines)}");
		lines.Should().Contain("option\tnode\tg2\t\telk.padding\t[top=24,left=24,bottom=24,right=24]", $"{string.Join('\n', lines)}");
		lines.Should().Contain("option\tnode\tg2\t\telk.hierarchyHandling\tINCLUDE_CHILDREN", $"{string.Join('\n', lines)}");
		lines.Should().Contain("option\tnode\tg1\t\telk.hierarchyHandling\tSEPARATE_CHILDREN", $"{string.Join('\n', lines)}");
		lines.Should().Contain("option\tnode\ttop2\t\telk.hierarchyHandling\tINCLUDE_CHILDREN", $"{string.Join('\n', lines)}");
		lines.Should().Contain("option\tnode\toutside\t\telk.hierarchyHandling\tINCLUDE_CHILDREN", $"{string.Join('\n', lines)}");
		lines.Any(l => l.StartsWith("option\tnode\ttop1\t", StringComparison.Ordinal)).Should().BeFalse($"{string.Join('\n', lines)}");
		lines.Should().Contain("label\tnode\tg1\t0\tg1\t66.171875\t19", $"{string.Join('\n', lines)}");
		string.Join(' ', input.Clusters).Should().Be("g2 g1");
		string.Join(' ', input.Leaves).Should().Be("top2 top1 outside");
		input.Edges[0].TargetCluster.Should().Be("g1");
	}

	[VerifyTest]
	public void AGraphsTextIsAGraphTheRecordsRead()
	{
		var graph = new ProbeGraph(
			"RIGHT",
			[new ProbeNode("a", 60, 45), new ProbeNode("b", 80, 54)],
			[new ProbeEdge("e0", "a", "b", 30, 24), new ProbeEdge("e1", "b", "b", 0, 0)]);

		var input = new ElkInputGraph(Input(graph.Text()));

		input.Direction.Should().Be("RIGHT");
		string.Join(' ', input.Leaves).Should().Be("a b");
		input.Edges.Should().HaveCount(2);
		input.Edges[0].LabelWidth.Should().Be(30);
		input.Edges[1].LabelWidth.Should().Be(0);
	}

	[VerifyTest]
	public void WithNodesDropsTheEdgesOfARemovedNode()
	{
		var graph = new ProbeGraph(
			"DOWN",
			[new ProbeNode("a", 60, 45), new ProbeNode("b", 60, 45), new ProbeNode("c", 60, 45)],
			[new ProbeEdge("e0", "a", "b", 0, 0), new ProbeEdge("e1", "b", "c", 0, 0)]);

		var smaller = graph.WithNodes([graph.Nodes[0], graph.Nodes[1]]);

		smaller.Nodes.Should().HaveCount(2);
		smaller.Edges.Should().HaveCount(1);
		smaller.Edges[0].Id.Should().Be("e0");
	}

	[VerifyTest]
	public void WithNodesDropsAContainerItLeavesEmptyAndItsEdges()
	{
		var graph = Nested();

		var smaller = graph.WithNodes([graph.Nodes[0], graph.Nodes[2]]);

		string.Join(' ', smaller.Containers.Select(c => c.Id)).Should().Be("g0");
		string.Join(' ', smaller.Edges.Select(e => e.Id)).Should().Be("e0 e2");
	}

	[VerifyTest]
	public void WithContainersMovesTheChildrenOfARemovedContainerToItsParent()
	{
		var graph = Nested();

		var smaller = graph.WithContainers([graph.Containers[1]]);

		smaller.Containers.Should().HaveCount(1);
		smaller.Containers[0].Parent.Should().Be(ProbeGraph.Root);
		smaller.ParentOf("a").Should().Be(ProbeGraph.Root);
		smaller.ParentOf("b").Should().Be("g1");
		string.Join(' ', smaller.Edges.Select(e => e.Id)).Should().Be("e0 e1");
	}

	[VerifyTest]
	public void ARunShrinksEachDifferenceToTheSmallestGraphThatStillDiffers()
	{
		var run = ElkDifferential.Run(40, 1, 0, BendsIntoAJoin, Engine, [.. ElkDiffTarget.ComparerMeasures], 400);

		run.Compared.Should().Be(40);
		run.NestedCompared.Should().Be(0);
		run.Finds.Count.Should().BeGreaterThan(0);
		foreach (var find in run.Finds)
		{
			find.Measure.Should().Be("bends");
			find.Smallest.Edges.Should().HaveCount(2);
			find.Smallest.Edges[0].Target.Should().Be(find.Smallest.Edges[1].Target);
			find.Smallest.Nodes.Count.Should().BeLessThanOrEqualTo(3);
			find.Smallest.Edges.All(e => e.LabelWidth == 0).Should().BeTrue();
			find.Smallest.Direction.Should().Be("DOWN");
			find.Tests.Should().BeGreaterThan(0);
		}
	}

	[VerifyTest]
	public void AShrunkGraphKeepsAContainerTheDifferenceNeeds()
	{
		var run = ElkDifferential.Run(30, 1, 1, WiderWhenNested, Engine, ["boxes"], 400);

		run.NestedCompared.Should().Be(30);
		run.Finds.Count.Should().BeGreaterThan(20);
		foreach (var find in run.Finds)
		{
			find.Smallest.Containers.Should().HaveCount(1, find.Smallest.Text());
			find.Smallest.Nodes.Should().HaveCount(1, find.Smallest.Text());
			find.Smallest.Edges.Should().BeEmpty(find.Smallest.Text());
			find.Smallest.Containers[0].Direction.Should().BeNull(find.Smallest.Text());
		}
	}

	[VerifyTest]
	public void AFlatGraphTheNestedDifferenceNeedsAContainerForIsNoFind()
	{
		var run = ElkDifferential.Run(30, 1, 0, WiderWhenNested, Engine, ["boxes"], 400);

		run.Compared.Should().Be(30);
		run.Finds.Should().BeEmpty();
	}

	[VerifyTest]
	public void AGraphTheFakeElkAgreesOnIsNoFind()
	{
		var run = ElkDifferential.Run(20, 1, 0, Agreeing, Engine, [.. ElkDiffTarget.ComparerMeasures], 400);

		run.Compared.Should().Be(20);
		run.Finds.Should().BeEmpty();
	}

	[VerifyTest]
	public void AGraphElkRefusesIsCountedAndNotCompared()
	{
		var run = ElkDifferential.Run(5, 1, 0.5, _ => null, Engine, [.. ElkDiffTarget.ComparerMeasures], 400);

		run.Refused.Should().Be(5);
		run.Compared.Should().Be(0);
	}

	[VerifyTest]
	public void AMeasureOutsideTheRunsIsNoFind()
	{
		var run = ElkDifferential.Run(40, 1, 0, BendsIntoAJoin, Engine, ["layers", "order"], 400);

		run.Finds.Should().BeEmpty();
	}

	[VerifyTest]
	public void AnEngineThatThrowsIsAnErrorFind()
	{
		var target = ElkDiffTarget.Comparer("thrower", _ => throw new InvalidOperationException("no layout"));

		var run = ElkDifferential.Run(3, 1, 0, Agreeing, target, [ElkDifferential.Error], 50);

		run.Finds.Should().HaveCount(3);
		run.Finds.All(f => f.Measure == ElkDifferential.Error && f.Failure == "InvalidOperationException: no layout").Should().BeTrue();
		run.Finds.All(f => f.Smallest.Nodes.Count == 1 && f.Smallest.Edges.Count == 0).Should().BeTrue();
	}

	[VerifyTest]
	public void TheCommandLineNamesTheLayeredEngine()
	{
		ElkDiffTarget.Parse("layered").Measures.Should().Equal(["layers", "order", "boxes", "bends", ElkDifferential.Error]);
		ElkDiffTarget.Parse("layered").Name.Should().Be("layered engine");
		Throws<ArgumentException>(() => ElkDiffTarget.Parse("dagre"));
		Throws<ArgumentException>(() => ElkDiffTarget.Parse("S5"));
		Throws<ArgumentException>(() => ElkDiffTarget.Parse("elk"));
	}

	/// <summary>The layered engine is held to ELK's numbers: a box one unit off fails the boxes measure.</summary>
	[VerifyTest]
	public void TheLayeredEngineTargetFailsABoxOffElksNumbers()
	{
		var record = Agreeing(ElkDifferential.Generate(1, 0).Text())!;
		var graph = new ElkInputGraph(record.Input);
		var elk = ElkLayoutComparer.ElkLayout(record, graph);
		var recorded = ElkDrawing.Result(record);
		var (id, box) = recorded.Nodes.First(p => p.Key != graph.Root);
		var moved = recorded with { Nodes = recorded.Nodes.ToDictionary(p => p.Key, p => p.Key == id ? box with { X = box.X + 1 } : p.Value) };

		ElkLayoutComparer.ScoreExact(graph, elk, recorded, recorded).SameNumbers.Should().BeTrue();
		var score = ElkLayoutComparer.ScoreExact(graph, elk, recorded, moved);
		score.SameNumbers.Should().BeFalse();
		(score.BoxFailure ?? "").Should().StartWith($"{id}: ");
		score.SameBends.Should().BeTrue();
	}

	[VerifyTest]
	public void TheLayeredEngineIsComparedOnNestedGraphs()
	{
		if (Probe is not { } path)
		{
			return;
		}

		using var probe = new ElkProbeProcess(path, TimeSpan.FromSeconds(30));
		var target = ElkDiffTarget.Layered;

		var run = ElkDifferential.Run(10, 2, 1, text => probe.Layout(text, out _), target, target.Measures, 60);

		run.Compared.Should().Be(10);
		run.NestedCompared.Should().Be(10);
		run.Finds.All(f => target.Measures.Contains(f.Measure)).Should().BeTrue();
	}

	[VerifyTest]
	public void TheReportListsEachDistinctSmallestGraphOnce()
	{
		var smallest = new ProbeGraph("DOWN", [new ProbeNode("n0", 60, 45)], []);
		var original = new ProbeGraph("DOWN", [new ProbeNode("n0", 60, 45), new ProbeNode("n1", 60, 45)], []);
		var nested = new ProbeGraph("DOWN", [new ProbeNode("n0", 60, 45, "g0")], [], [new ProbeContainer("g0", ProbeGraph.Root, 30, null, true)]);
		var run = new ElkDifferentialRun(9, 0.5, 10, 9, 4, 1, [
			new ElkFind(2, "boxes", "the canvas is 1 x 1, ELK's is 2 x 2", original, smallest, 5),
			new ElkFind(4, "boxes", "the canvas is 1 x 1, ELK's is 2 x 2", original, smallest, 6),
			new ElkFind(5, "boxes", "the canvas is 3 x 3, ELK's is 2 x 2", nested, nested, 7),
		]);

		var text = ElkDifferentialReport.Render(run, Engine);
		var lines = text.Split('\n');

		lines.Should().Contain("Seed 9, nested share 0.5: 10 random graphs, 9 laid out by ELK and 1 refused by elkjs. The layered engine differs from ELK on 3 of them, which shrink to 2 distinct graphs.", text);
		lines.Should().Contain("Of the compared graphs 4 have a container. The layered engine differs on 1 of those, and 1 finds shrink to a graph that still has one.", text);
		lines.Should().Contain("## boxes", text);
		lines.Should().Contain("the canvas is 1 x 1, ELK's is 2 x 2. From graph 2, 4, shrunk from 2 nodes, 0 edges and 0 containers to 1 nodes, 0 edges and 0 containers in 5 tests, `finds/boxes/2.txt`:", text);
		text.IndexOf("graph 5", StringComparison.Ordinal).Should().BeLessThan(text.IndexOf("graph 2, 4", StringComparison.Ordinal));
		lines.Count(l => l == "node\tn0\troot\t60\t45").Should().Be(1);
		ElkDifferentialReport.FindText(run, run.Finds[0]).Should().StartWith("# elk-diff seed 9 nested 0.5 graph 2: boxes: ");
	}

	[VerifyTest]
	public void TheProbeLaysOutARecordedGraphAsELKDid()
	{
		if (Probe is not { } probePath)
		{
			return;
		}

		var path = Path.Combine(CorpusCheck.CorpusRoot, "flowchart", "docs-flowchart-007.elk.txt");
		var recorded = ElkRecords.Read(path)[0];
		using var probe = new ElkProbeProcess(probePath, TimeSpan.FromSeconds(30));

		var record = probe.Layout(File.ReadAllText(path), out var error);
		var refused = probe.Layout("node\troot\nedge\te\troot\ta\tb\n", out var refusal);

		error.Should().BeNull();
		NotNull(record);
		record!.Output.Places.Should().Equal(recorded.Output.Places);
		record!.Output.Routes.Should().HaveCount(recorded.Output.Routes.Count);
		refused.Should().BeNull();
		NotNull(refusal);
	}

	/// <summary>g0 in the root holds a and g1, which holds b. c is in the root, with an edge from a and edges to and from the containers.</summary>
	private static ProbeGraph Nested() => new(
		"DOWN",
		[new ProbeNode("a", 60, 45, "g0"), new ProbeNode("b", 60, 45, "g1"), new ProbeNode("c", 60, 45)],
		[new ProbeEdge("e0", "a", "c", 0, 0), new ProbeEdge("e1", "c", "g1", 0, 0), new ProbeEdge("e2", "g0", "c", 0, 0)],
		[new ProbeContainer("g0", ProbeGraph.Root, 30, "RIGHT", true), new ProbeContainer("g1", "g0", 30, null, true)]);

	/// <summary>
	/// A fake ELK that lays a graph out as the layered engine does, except that each edge into a node with two incoming edges
	/// gets one more bend.
	/// </summary>
	private static ElkRecord? BendsIntoAJoin(string text) => Fake(text, 1, 0);

	/// <summary>A fake ELK that lays a graph out as the layered engine does.</summary>
	private static ElkRecord? Agreeing(string text) => Fake(text, 0, 0);

	/// <summary>A fake ELK that lays a graph out as the layered engine does, on a canvas 50 wider when the graph has a container.</summary>
	private static ElkRecord? WiderWhenNested(string text) => Fake(text, 0, 50);

	/// <summary>
	/// The input of a graph's text, as the records read it, with the root options the probe gives a graph whose text sets
	/// no <c>elk.algorithm</c>: mermaid's for a flowchart, and <c>DOWN</c> when the text sets no direction.
	/// </summary>
	private static ElkInput Input(string text)
	{
		var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
		var root = new Dictionary<string, string>(ElkGraphs.MermaidRootOptions, StringComparer.Ordinal) { ["elk.direction"] = "DOWN" };
		foreach (var line in lines.Where(l => l.StartsWith("option\tnode\troot\t\t", StringComparison.Ordinal)))
			root.Remove(line.Split('\t')[4]);
		return ElkRecords.Parse(["layout\t1", .. lines, .. root.Select(o => $"option\tnode\troot\t\t{o.Key}\t{o.Value}"), "result"], "fake")[0].Input;
	}

	/// <summary>
	/// A record of the graph's text with the layered engine's layout as ELK's result. Each edge into a node with two or
	/// more incoming edges is drawn as a staircase with <paramref name="extra"/> more bends than the engine's route, and a graph
	/// with a container gets a canvas <paramref name="wider"/> wider.
	/// </summary>
	private static ElkRecord Fake(string text, int extra, double wider)
	{
		var input = Input(text);
		var graph = new ElkInputGraph(input);
		var layout = ElkBaseline.Engine(graph);
		var incoming = graph.Edges.GroupBy(e => e.Target, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
		var width = layout.Width + (graph.Clusters.Count > 0 ? wider : 0);
		var places = new List<ElkPlace> { new("root", null, 0, 0, width, layout.Height) };
		places.AddRange(graph.Nodes.Where(n => layout.Boxes.ContainsKey(n.Id)).Select(n => new ElkPlace(n.Id, "root", layout.Boxes[n.Id].X, layout.Boxes[n.Id].Y, layout.Boxes[n.Id].Width, layout.Boxes[n.Id].Height)));
		var routes = graph.Edges
			.Where(e => layout.Edges.ContainsKey(e.Id))
			.Select(e => Route(e.Id, layout.Edges[e.Id], incoming[e.Target] >= 2 ? extra : 0))
			.ToList();
		return new ElkRecord(1, input, new ElkOutput(places, [], [], routes));
	}

	private static ElkRoute Route(string id, IReadOnlyList<(double X, double Y)> points, int extra)
	{
		var drawn = points;
		if (extra > 0)
		{
			var bends = ElkLayoutComparer.Bends(points) + extra;
			var staircase = new List<(double X, double Y)>();
			for (var i = 0; i < bends + 2; i++)
			{
				staircase.Add(((i + 1) / 2 * 10, i / 2 * 10));
			}

			drawn = staircase;
		}

		var section = drawn.Count < 2
			? new ElkSection(id + "_s0", null, null, [], [], [], [], [])
			: new ElkSection(id + "_s0", drawn[0], drawn[^1], [.. drawn.Skip(1).Take(drawn.Count - 2)], [], [], [], []);
		return new ElkRoute(id, "root", "root", [], [section]);
	}
}
