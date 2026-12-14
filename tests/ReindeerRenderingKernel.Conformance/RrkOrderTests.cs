
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The order of <see cref="LayerSweepCrossingMinimizer"/> on every recorded ELK call that ELK Layered lays out,
/// third-party cases included, against the order <c>BKNodePlacer</c> logs. The driver of <see cref="ElkLayered"/> lays
/// the call out from its input, which gives ELK's layers, and every layer must then hold ELK's nodes in ELK's order: a
/// flat call's after P3, and each graph of a nested call's run as <c>BKNodePlacer</c> reads it. The cases of #418, whose
/// order changes with <c>randomSeed</c>, must also follow ELK at the seeds 2 to 9 of <c>Fixtures/elk-seeds</c>, which
/// SplashTheMusical's <c>mise run elk-seeds</c> writes with <c>elk-probe.mjs --option randomSeed=N</c>.
/// </summary>
/// <remarks>
/// The log names a dummy by its type and its index in its layer. Between P3 and <c>BKNodePlacer</c> only
/// <c>LabelDummySwitcher</c> moves nodes on a flat call: it swaps a label dummy with a long-edge dummy of the same edge.
/// So on a call whose log runs it, a dummy of either type matches a dummy of either type. A nested call is compared after
/// <c>BKNodePlacer</c>, so its dummies match by type. ELK logs a nested graph's nodes as one list in layer order, and the
/// root's by layer. The components of a separate run are held by <see cref="RrkSeparateTests"/>. The test reads no
/// lines of <c>Fixtures/rrk-exact.txt</c>, and fails on any call whose order differs.
/// </remarks>
public sealed class RrkOrderTests
{
	private const int MaxReported = 20;

	private static readonly int[] Seeds = [2, 3, 4, 5, 6, 7, 8, 9];

	[VerifyTest]
	public void EveryLayerOfEveryFlatCallIsInElksOrder()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		var problems = new List<string>();
		var flat = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!IsFlat(call))
				continue;
			flat++;
			if (Difference(call, logs.GetValueOrDefault((name, record.Number))) is { } difference)
				problems.Add($"{name} layout {record.Number}: {difference}");
		}

		flat.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} of {flat} flat calls differ");
	}

	[VerifyTest]
	public void EveryLayerOfEveryGraphOfEveryNestedCallIsInElksOrder()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		var problems = new List<string>();
		var nested = 0;
		var graphs = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!IsNested(call))
				continue;
			nested++;
			var (compared, difference) = NestedDifference(call, logs.GetValueOrDefault((name, record.Number)));
			graphs += compared;
			if (difference is not null)
				problems.Add($"{name} layout {record.Number}: {difference}");
		}

		nested.Should().BeGreaterThan(0);
		graphs.Should().BeGreaterThan(nested);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} of {nested} nested calls differ, {graphs} graphs compared");
	}

	[VerifyTest]
	public void TheCasesOf418FollowElkAtSeeds2To9()
	{
		var records = RrkCall.Records().ToLookup(r => r.Name);
		var problems = new List<string>();
		var calls = 0;
		var nested = 0;
		HashSet<string>? cases = null;
		foreach (var seed in Seeds)
		{
			var logs = ElkLogs.Read(Path.Combine(SeedsFolder, $"{seed}.txt"));
			var named = logs.Select(l => l.Case).ToHashSet(StringComparer.Ordinal);
			cases ??= named;
			named.SetEquals(cases).Should().BeTrue($"seed {seed} holds other cases than seed {Seeds[0]}");
			foreach (var log in logs)
			{
				var record = records[log.Case].Single(r => r.Record.Number == log.Number).Record;
				var call = new RrkCall(record) { RandomSeed = seed };
				calls++;
				string? difference;
				if (IsNested(call))
				{
					nested++;
					difference = NestedDifference(call, log).Difference;
				}
				else
				{
					IsFlat(call).Should().BeTrue($"{log.Case} is neither flat nor nested");
					difference = Difference(call, log);
				}

				if (difference is not null)
					problems.Add($"{log.Case} layout {log.Number} at seed {seed}: {difference}");
			}
		}

		calls.Should().BeGreaterThan(0);
		nested.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} of {calls} calls differ");
	}

	[VerifyTest]
	public void ANestedOrderOffElksIsReported()
	{
		var (name, record) = RrkCall.Records().First(r => r.Name == "flowchart/parser-subgraph-037");
		var log = ElkLogs.All().First(l => l.Case == name && l.Number == record.Number);
		var call = new RrkCall(record) { RandomSeed = 2 };
		var seed2 = ElkLogs.Read(Path.Combine(SeedsFolder, "2.txt")).First(l => l.Case == name && l.Number == record.Number);
		var own = NestedDifference(call, seed2);
		own.Difference.Should().BeNull();

		var (_, difference) = NestedDifference(new RrkCall(record) { RandomSeed = 2 }, log);
		NotNull(difference);
		difference.Should().Contain("graph of myTitle");
	}

	private static string SeedsFolder => Path.Combine(CorpusCheck.RepositoryRoot, "tests", "ReindeerRenderingKernel.Conformance", "Fixtures", "elk-seeds");

	/// <summary>Whether the call has a container, as the design counts nested calls.</summary>
	private static bool IsNested(RrkCall call) => call.Input.Root.Children.Any(n => n.Children.Count > 0);

	private static bool IsFlat(RrkCall call)
	{
		if (call.Input.Root.Children.Any(n => n.Children.Count > 0))
			return false;
		var graph = call.Fill();
		return graph.LayoutRuns() == 1 && graph.IsLayered(graph.Run(0));
	}

	/// <summary>Lays the call out up to P3 and returns the first layer that differs from the log's order, or null.</summary>
	private static string? Difference(RrkCall call, ElkLog? log)
	{
		var rootId = call.Input.Root.Id;
		var placement = log?.Tasks.Select(t => t.Placement).FirstOrDefault(p => p is not null && p.Graph == rootId && p.IsSplit);
		if (log is null || placement is null)
			return "the log has no layers of BKNodePlacer";
		var switched = log.Tasks.Any(t => t.Name == "Label dummy switching");
		string? difference = null;
		call.Drive(LayoutProcessor.LayerSweepCrossingMinimizer, (_, top) =>
		{
			var model = call.Scratch.Model;
			var lists = model.Lists;
			var layers = model.Layers(top);
			if (lists.Count(layers) != placement.Order.Count)
			{
				difference = $"{lists.Count(layers)} layers, not {placement.Order.Count}";
				return;
			}

			for (var l = 0; l < lists.Count(layers) && difference is null; l++)
			{
				var nodes = model.LayerNodes(lists.Get(layers, l));
				var own = Enumerable.Range(0, lists.Count(nodes)).Select(i => Name(call, lists.Get(nodes, i), switched)).ToList();
				var logged = placement.Order[l].Select(n => n.Id ?? Dummy(n.DummyType!, switched)).ToList();
				if (!own.SequenceEqual(logged))
					difference = $"layer {l} is [{string.Join(' ', own)}], not [{string.Join(' ', logged)}]";
			}
		});
		return difference;
	}

	/// <summary>
	/// Lays the call out up to <c>BKNodePlacer</c> and compares each graph of each run that includes its children, as
	/// <c>BKNodePlacer</c> reads it, with the order the log places for that graph. Returns the number of graphs compared
	/// and the first difference, or null.
	/// </summary>
	private static (int Compared, string? Difference) NestedDifference(RrkCall call, ElkLog? log)
	{
		if (log is null)
			return (0, "no log");
		var model = call.Scratch.Model;
		var layered = call.Scratch.Layered;
		var placements = log.Tasks.Select(t => t.Placement).OfType<ElkLogPlacement>().ToList();
		var seen = new Dictionary<int, List<List<string>>>();
		var compared = 0;
		string? difference = null;
		layered.Observe((graph, processor) =>
		{
			if (processor == LayoutProcessor.BKNodePlacer)
				seen[graph] = Layers(call, graph);
		});
		try
		{
			call.Drive(LayoutProcessor.BKNodePlacer, (run, top) =>
			{
				if (call.Scratch.Graph.Hierarchy(run) == HierarchyHandling.SeparateChildren)
				{
					seen.Clear();
					return;
				}

				foreach (var (graph, own) in seen.OrderBy(g => g.Key))
				{
					if (difference is not null)
						break;
					var id = model.ParentNode(graph) < 0 ? (run == 0 ? call.Input.Root.Id : call.Nodes[run].Id) : call.Nodes[model.GraphOrigin(graph)].Id;
					var logged = placements.Where(p => p.Graph == id).ToList();
					if (logged.Count != 1)
					{
						difference = $"the log places the graph of {id} {logged.Count} times";
						break;
					}

					compared++;
					var placement = logged[0];
					var elk = placement.IsSplit
						? placement.Order.Select(l => l.Select(n => n.ToString()).ToList()).ToList()
						: [placement.Order.SelectMany(l => l).Select(n => n.ToString()).ToList()];
					var mine = placement.IsSplit ? own : [own.SelectMany(l => l).ToList()];
					if (mine.Count != elk.Count)
						difference = $"graph of {id} has {mine.Count} layers, not {elk.Count}";
					for (var l = 0; l < mine.Count && difference is null; l++)
					{
						if (!mine[l].SequenceEqual(elk[l]))
							difference = $"graph of {id}{(placement.IsSplit ? $" layer {l}" : "")} is [{string.Join(' ', mine[l])}], not [{string.Join(' ', elk[l])}]";
					}
				}

				seen.Clear();
			});
		}
		finally
		{
			layered.StopObserving();
		}

		return (compared, difference);
	}

	/// <summary>The graph's layers as ELK logs them: a node by its id, a dummy by its type and its index in its layer.</summary>
	private static List<List<string>> Layers(RrkCall call, int graph)
	{
		var model = call.Scratch.Model;
		var lists = model.Lists;
		var layers = model.Layers(graph);
		var order = new List<List<string>>();
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			var layer = new List<string>();
			for (var i = 0; i < lists.Count(nodes); i++)
			{
				var node = lists.Get(nodes, i);
				layer.Add(model.TypeOf(node) switch
				{
					NodeType.Normal => call.Nodes[model.NodeOrigin(node)].Id,
					NodeType.LongEdge => $"(long_edge){i}",
					NodeType.Label => $"(label){i}",
					NodeType.ExternalPort => $"(external_port){i}",
					var other => $"({other}){i}",
				});
			}

			order.Add(layer);
		}

		return order;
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
}
