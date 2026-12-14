
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The new engine on every recorded ELK call with an edge and a container laid out on its own, third-party cases
/// included: <see cref="RrkGraph.LayoutRuns"/> orders the runs as <c>RecursiveGraphLayoutEngine</c> does, and each
/// separate run is split by <see cref="ComponentsProcessor"/>, laid out component by component with P3 and the greedy
/// switch, packed by <see cref="SimpleRowGraphPlacer"/> and resized by <c>resizeGraph</c>. The export must equal the
/// recording in every number, the measure "Same numbers", on at least 99% of the calls, of the upstream and
/// hand-written ones alone and with the third-party ones, and every other call is listed in <c>rrk-exact.txt</c> under
/// the issue of its cause.
/// </summary>
/// <remarks>
/// ELK runs the greedy switch on each component of fewer than 40 nodes. On every recorded call it keeps the order P3
/// gives, so the order test holds the switch to ELK's log and the unit tests hold the switches it makes.
/// </remarks>
public sealed class RrkSeparateTests
{
	private const int MaxReported = 20;

	/// <summary>The share of the calls that must have ELK's numbers, the target of the rollout's row 26.</summary>
	private const double Target = 0.99;

	private const string ExactFile = "Fixtures/rrk-exact.txt";

	/// <summary>The issue line of <see cref="ExactFile"/> whose cases this test reads.</summary>
	private static readonly string[] IssueLines = ["bug #725, RrkSeparateTests: "];

	[VerifyTest]
	public void EveryCallWithASeparateContainerHasElksNumbersButTheListedOnes()
	{
		var problems = new List<string>();
		var differing = new HashSet<string>(StringComparer.Ordinal);
		var calls = 0;
		var upstream = 0;
		var upstreamExact = 0;
		var split = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!HasSeparateRun(call))
				continue;
			calls++;
			var thirdParty = ElkRecords.IsThirdParty(name);
			upstream += thirdParty ? 0 : 1;
			var components = 0;
			call.Drive(null, (run, top) =>
			{
				if (call.Scratch.Graph.Hierarchy(run) == HierarchyHandling.SeparateChildren)
					components = Math.Max(components, call.Scratch.Model.GraphCount - 1 - top);
			});
			split += components > 1 ? 1 : 0;
			if (RrkImportTests.FirstDifference(call.Export(), call.Recorded) is { } difference)
			{
				differing.Add(name);
				problems.Add($"{name} layout {record.Number}: {difference}");
			}
			else if (!thirdParty)
			{
				upstreamExact++;
			}
		}

		var listed = ListedCases();
		var unlisted = problems.Where(p => !listed.Contains(p[..p.IndexOf(' ', StringComparison.Ordinal)])).ToList();
		unlisted.AddRange(listed.Except(differing).Order(StringComparer.Ordinal).Select(c => $"{c} is listed in {ExactFile} and has ELK's numbers: remove it"));

		var counts = $"{upstreamExact} of {upstream} upstream and hand-written calls with a separate container have ELK's numbers, and {calls - problems.Count} of {calls} with the third-party ones";
		Console.WriteLine(counts);
		calls.Should().BeGreaterThan(0);
		split.Should().BeGreaterThan(0, "a recorded separate run has more than one component");
		unlisted.Should().BeEmpty($"{string.Join('\n', unlisted.Take(MaxReported))}\n{counts}");
		upstreamExact.Should().BeGreaterThanOrEqualTo((int)Math.Ceiling(Target * upstream), counts);
		(calls - problems.Count).Should().BeGreaterThanOrEqualTo((int)Math.Ceiling(Target * calls), counts);
	}

	[VerifyTest]
	public void EveryComponentOfEverySeparateRunHasElksOrderAfterTheGreedySwitch()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		var problems = new List<string>();
		var compared = 0;
		var switched = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!HasSeparateRun(call))
				continue;
			var log = logs[(name, record.Number)];
			switched += log.Tasks.Any(t => t.Name == "Minimize Crossings TWO_SIDED_GREEDY_SWITCH") ? 1 : 0;
			var found = new List<string>();
			call.Drive(LayoutProcessor.InLayerConstraintProcessor, (run, top) =>
			{
				if (call.Scratch.Graph.Hierarchy(run) == HierarchyHandling.SeparateChildren)
					compared += OrderDifferences(call, log, run, top, found);
			});
			problems.AddRange(found.Select(f => $"{name} layout {record.Number}: {f}"));
		}

		compared.Should().BeGreaterThan(0);
		switched.Should().BeGreaterThan(0, "a recorded separate run runs the greedy switch");
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} of {compared} components differ");
	}

	[VerifyTest]
	public void ANumberOffElksIsReported()
	{
		var name = "flowchart/e2e-flowchart-visual-check-3258-should-render-subgraphs-with-main-graph-nodespacing-and-rankspacing";
		var (_, record) = RrkCall.Records().First(r => r.Name == name);
		var call = new RrkCall(record);
		HasSeparateRun(call).Should().BeTrue(name);
		var own = call.Recorded.Nodes["X"];
		var nodes = call.Recorded.Nodes.ToDictionary(n => n.Key, n => n.Key == "X" ? own with { Width = own.Width + 1 } : n.Value);

		call.Drive(null, (_, _) => { });
		RrkImportTests.FirstDifference(call.Export(), call.Recorded with { Nodes = nodes })
			.Should().Be($"X: ({own.X}, {own.Y}, {own.Width}, {own.Height}), not ({own.X}, {own.Y}, {own.Width + 1}, {own.Height})");
	}

	/// <summary>
	/// Whether the call has an edge and a container that ELK Layered lays out in a run of its own, and every node is laid
	/// out by ELK Layered, as the design counts these calls.
	/// </summary>
	internal static bool HasSeparateRun(RrkCall call)
	{
		if (call.Input.Edges.Count == 0)
			return false;
		var graph = call.Fill();
		for (var node = 0; node < graph.NodeCount; node++)
		{
			if (!graph.IsLayered(node))
				return false;
		}

		var runs = graph.LayoutRuns();
		for (var i = 0; i < runs; i++)
		{
			if (graph.Hierarchy(graph.Run(i)) == HierarchyHandling.SeparateChildren)
				return true;
		}

		return false;
	}

	/// <summary>
	/// Compares each component of the separate run, as P3, the greedy switch and <c>InLayerConstraintProcessor</c> leave
	/// it, with the order <c>BKNodePlacer</c> logs for the container, the components in turn. A separate run is not sorted
	/// by model order, so the log has each component's nodes as one list in layer order. Before <c>BKNodePlacer</c>,
	/// <c>LabelDummySwitcher</c> swaps a label dummy with a long-edge dummy of its edge, so on a call whose log runs it the
	/// two types match each other. Returns the number of components compared.
	/// </summary>
	private static int OrderDifferences(RrkCall call, ElkLog log, int run, int top, List<string> found)
	{
		var model = call.Scratch.Model;
		var lists = model.Lists;
		var id = call.Nodes[run].Id;
		var switched = log.Tasks.Any(t => t.Name == "Label dummy switching");
		var placements = log.Tasks.Select(t => t.Placement).OfType<ElkLogPlacement>().Where(p => p.Graph == id).ToList();
		var components = Enumerable.Range(top + 1, model.GraphCount - top - 1).Where(g => model.ParentNode(g) < 0).ToList();
		if (components.Count != placements.Count)
		{
			found.Add($"{id} has {components.Count} components, and the log places {placements.Count}");
			return components.Count;
		}

		for (var c = 0; c < components.Count; c++)
		{
			var own = new List<string>();
			var layers = model.Layers(components[c]);
			for (var l = 0; l < lists.Count(layers); l++)
			{
				var nodes = model.LayerNodes(lists.Get(layers, l));
				for (var i = 0; i < lists.Count(nodes); i++)
					own.Add(Name(call, lists.Get(nodes, i), switched));
			}

			var logged = placements[c].Order.SelectMany(o => o).Select(n => n.Id ?? Dummy(n.DummyType!, switched)).ToList();
			if (!own.SequenceEqual(logged))
				found.Add($"{id} component {c} is [{string.Join(' ', own)}], not [{string.Join(' ', logged)}]");
		}

		return components.Count;
	}

	private static string Name(RrkCall call, int node, bool switched)
	{
		var model = call.Scratch.Model;
		return model.TypeOf(node) switch
		{
			NodeType.Normal => call.Nodes[model.NodeOrigin(node)].Id,
			NodeType.LongEdge => Dummy("long_edge", switched),
			NodeType.Label => Dummy("label", switched),
			var other => $"({other})",
		};
	}

	private static string Dummy(string type, bool switched) =>
		switched && type is "long_edge" or "label" ? "(dummy)" : $"({type})";

	/// <summary>The cases of <see cref="ExactFile"/> under <see cref="IssueLines"/>: each line without a leading '#' and without a space.</summary>
	private static HashSet<string> ListedCases()
	{
		var cases = new HashSet<string>(StringComparer.Ordinal);
		var under = false;
		foreach (var line in File.ReadLines(Path.Combine(CorpusCheck.RepositoryRoot, "tests", "ReindeerRenderingKernel.Conformance", ExactFile)))
		{
			if (line.Length == 0 || line[0] == '#')
				continue;
			if (line.Contains(' ', StringComparison.Ordinal))
				under = IssueLines.Any(i => line.StartsWith(i, StringComparison.Ordinal));
			else if (under)
				cases.Add(line);
		}

		return cases;
	}
}
