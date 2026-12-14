
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The new engine's external port dummies and inverted ports on every recorded ELK call with an edge across a
/// container's border and no separate run, laid out by the driver of <see cref="ElkLayered"/>.
/// </summary>
/// <remarks>
/// ELK logs a nested graph's nodes once, as <see cref="BKNodePlacer"/> reads them: one list in layer order, a dummy by
/// its type and its index in its layer. A graph's external port dummies are each alone with their kind in the first or
/// the last layer, so the list gives each one's side, west in the first layer and east in the last, and its place. The
/// sizes of a graph's dummies count in the sizes of <see cref="BKNodePlacer"/>'s four layouts, which ELK logs. Every
/// node of the graph must be in ELK's place, and the four sizes must then be ELK's. A call whose sizes differ may be
/// listed in <c>rrk-exact.txt</c> under #725, and none is. <see cref="InvertedPortProcessor"/> adds its dummies to the root before
/// <see cref="SortByInputModelProcessor"/>, so the root's layers and port lists after it must be the log's, dummies
/// included.
/// </remarks>
public sealed class RrkHierarchicalPortTests
{
	private const int MaxReported = 20;

	/// <summary>The cases the test cannot hold exactly, under the issue of their cause.</summary>
	private const string ExactFile = "Fixtures/rrk-exact.txt";

	/// <summary>The issue line of <see cref="ExactFile"/> of the calls whose sizes differ through P3's port order.</summary>
	private const string PortOrderLine = "bug #725, RrkHierarchicalPortTests: ";

	[VerifyTest]
	public void EveryExternalPortDummyHasElksSideOrderAndSize()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		var problems = new List<string>();
		var sizeProblems = new List<string>();
		var calls = 0;
		var graphs = 0;
		var dummies = 0;
		var sized = 0;
		var portOrder = new HashSet<string>(StringComparer.Ordinal);
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!RrkNestedTests.IsNestedWithoutSeparateRuns(call))
				continue;
			if (!logs.TryGetValue((name, record.Number), out var log))
			{
				problems.Add($"{name} layout {record.Number}: no log");
				continue;
			}

			var model = call.Scratch.Model;
			var placer = call.Scratch.Layered.NodePlacer;
			var own = new Dictionary<int, (List<string> Order, List<string> Sides)>();
			var sizes = new Dictionary<int, double[]>();
			call.Scratch.Layered.Observe((graph, processor) =>
			{
				if (processor == LayoutProcessor.HierarchicalPortDummySizeProcessor)
					own[graph] = (Order(call, graph), Sides(model, graph));
				else if (processor == LayoutProcessor.BKNodePlacer && own.ContainsKey(graph))
					sizes[graph] = [.. Enumerable.Range(0, placer.LayoutCount).Select(i => placer.Layout(i).LayoutSize())];
			});
			try
			{
				call.Drive(null, (_, _) => { });
			}
			finally
			{
				call.Scratch.Layered.StopObserving();
			}

			if (own.Count == 0)
				continue;
			calls++;
			foreach (var (graph, (order, sides)) in own)
			{
				graphs++;
				var container = call.Nodes[model.GraphOrigin(graph)].Id;
				var placement = log.Tasks.Select(t => t.Placement).FirstOrDefault(p => p is not null && p.Graph == container);
				if (placement is null)
				{
					problems.Add($"{name} layout {record.Number}: the log has no placement of the graph of {container}");
					continue;
				}

				var elk = placement.Order.SelectMany(l => l).Select(n => n.ToString()).ToList();
				dummies += sides.Count;
				if (DummyDifference(order, sides, elk) is { } difference)
				{
					problems.Add($"{name} layout {record.Number}: graph of {container}: {difference}");
					continue;
				}

				if (!order.SequenceEqual(elk))
				{
					problems.Add($"{name} layout {record.Number}: graph of {container} holds [{string.Join(' ', order)}], ELK's [{string.Join(' ', elk)}]");
					continue;
				}

				sized++;
				var logged = placement.Sizes.Select(s => s.Size).ToArray();
				if (sizes.TryGetValue(graph, out var mine) && mine.SequenceEqual(logged))
					continue;
				portOrder.Add(name);
				sizeProblems.Add($"{name} layout {record.Number}: graph of {container}: the layouts' sizes are {string.Join(' ', mine ?? [])}, ELK's are {string.Join(' ', logged)}");
			}
		}

		var listedPortOrder = ListedCases(PortOrderLine);
		problems.AddRange(sizeProblems.Where(p => !listedPortOrder.Contains(Case(p))));
		problems.AddRange(listedPortOrder.Except(portOrder).Order(StringComparer.Ordinal).Select(c => $"{c} is listed in {ExactFile} under #725 and has ELK's sizes: remove it"));

		calls.Should().BeGreaterThan(0);
		dummies.Should().BeGreaterThan(0);
		sized.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} problems in {graphs} graphs with external port dummies, {calls} calls; sizes compared on {sized}, {sizeProblems.Count} listed");
	}

	/// <summary>
	/// Each graph where <see cref="InvertedPortProcessor"/> adds a dummy must hold ELK's nodes when
	/// <see cref="BKNodePlacer"/> reads them, in ELK's order.
	/// </summary>
	[VerifyTest]
	public void EveryGraphWithInvertedPortsHasElksNodes()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		var problems = new List<string>();
		var graphs = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!RrkNestedTests.IsNestedWithoutSeparateRuns(call))
				continue;
			var log = logs[(name, record.Number)];
			var model = call.Scratch.Model;
			var before = 0;
			var inverted = new HashSet<int>();
			var kinds = new Dictionary<int, List<string>>();
			call.Scratch.Layered.Observe((graph, processor) =>
			{
				if (processor == LayoutProcessor.PortSideProcessor)
					before = model.NodeCount;
				else if (processor == LayoutProcessor.InvertedPortProcessor && model.NodeCount > before)
					inverted.Add(graph);
				else if (processor == LayoutProcessor.BKNodePlacer && inverted.Contains(graph))
					kinds[graph] = Order(call, graph);
			});
			try
			{
				call.Drive(null, (_, _) => { });
			}
			finally
			{
				call.Scratch.Layered.StopObserving();
			}

			foreach (var (graph, own) in kinds)
			{
				graphs++;
				var container = model.ParentNode(graph) < 0 ? "root" : call.Nodes[model.GraphOrigin(graph)].Id;
				var placement = log.Tasks.Select(t => t.Placement).FirstOrDefault(p => p is not null && p.Graph == container);
				var elk = placement?.Order.SelectMany(l => l).Select(n => n.ToString()).ToList() ?? [];
				if (!own.SequenceEqual(elk))
					problems.Add($"{name} layout {record.Number}: graph of {container} holds [{string.Join(' ', own)}], ELK's [{string.Join(' ', elk)}]");
			}
		}

		graphs.Should().BeGreaterThan(0, "a recorded nested call has an edge into an east port or out of a west port of a container");
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} of {graphs} graphs with inverted ports differ");
	}

	[VerifyTest]
	public void TheRootsLayersAndPortListsAfterSortByInputModelProcessorAreElksOnEveryNestedCall()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		var problems = new List<string>();
		var calls = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!RrkNestedTests.IsNestedWithoutSeparateRuns(call))
				continue;
			calls++;
			if (!logs.TryGetValue((name, record.Number), out var log)
				|| log.Tasks.FirstOrDefault(t => t.Sorted is { Graph: "root" })?.Sorted is not { } sorted)
			{
				problems.Add($"{name} layout {record.Number}: the log has no sorted layers of the root");
				continue;
			}

			var layered = call.Scratch.Layered;
			var model = call.Scratch.Model;
			string? found = null;
			layered.Observe((graph, processor) =>
			{
				if (processor == LayoutProcessor.SortByInputOrderOfModel && model.ParentNode(graph) < 0)
					found = RrkPreOrderTests.LayerDifference(call, sorted, graph) ?? RrkPreOrderTests.PortDifference(call, sorted);
			});
			layered.SortByInputModel.StartTrace();
			try
			{
				call.Drive(LayoutProcessor.SortByInputOrderOfModel, (_, _) => { });
			}
			finally
			{
				layered.SortByInputModel.StopTrace();
				layered.StopObserving();
			}

			if (found is not null)
				problems.Add($"{name} layout {record.Number}: {found}");
		}

		calls.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} of {calls} nested calls differ");
	}

	[VerifyTest]
	public void ALongEdgeDummyOffElksIsReported()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!RrkNestedTests.IsNestedWithoutSeparateRuns(call)
				|| logs[(name, record.Number)].Tasks.FirstOrDefault(t => t.Sorted is { Graph: "root" })?.Sorted is not { } sorted
				|| !sorted.Layers.Any(l => l.Any(n => n.DummyType == "long_edge")))
				continue;

			var layered = call.Scratch.Layered;
			var model = call.Scratch.Model;
			string? found = null;
			layered.Observe((graph, processor) =>
			{
				if (model.ParentNode(graph) >= 0 || processor != LayoutProcessor.SortByInputOrderOfModel)
					return;
				var lists = model.Lists;
				var layers = model.Layers(graph);
				for (var l = 0; l < lists.Count(layers); l++)
				{
					var nodes = model.LayerNodes(lists.Get(layers, l));
					for (var i = 0; i < lists.Count(nodes); i++)
					{
						if (model.TypeOf(lists.Get(nodes, i)) == NodeType.LongEdge)
						{
							lists.RemoveAt(nodes, i);
							found = RrkPreOrderTests.LayerDifference(call, sorted, graph);
							return;
						}
					}
				}
			});
			try
			{
				call.Drive(LayoutProcessor.SortByInputOrderOfModel, (_, _) => { });
			}
			finally
			{
				layered.StopObserving();
			}

			NotNull(found);
			found.Should().Contain("(long_edge)");
			return;
		}

		Fail("no recorded nested call has a long edge dummy in the root's sorted layers");
	}

	private static string Case(string problem) => problem[..problem.IndexOf(' ', StringComparison.Ordinal)];

	/// <summary>The cases of <see cref="ExactFile"/> under <paramref name="issueLine"/>: each line without a leading '#' and without a space.</summary>
	private static HashSet<string> ListedCases(string issueLine)
	{
		var cases = new HashSet<string>(StringComparer.Ordinal);
		var under = false;
		foreach (var line in File.ReadLines(Path.Combine(CorpusCheck.RepositoryRoot, "tests", "ReindeerRenderingKernel.Conformance", ExactFile)))
		{
			if (line.Length == 0 || line[0] == '#')
				continue;
			if (line.Contains(' ', StringComparison.Ordinal))
				under = line.StartsWith(issueLine, StringComparison.Ordinal);
			else if (under)
				cases.Add(line);
		}

		return cases;
	}

	/// <summary>
	/// The first external port dummy whose place in the graph's list, or whose side, differs from ELK's, or null. A dummy
	/// in the first layer stands for a west port and one in the last layer for an east port.
	/// </summary>
	private static string? DummyDifference(List<string> order, List<string> sides, List<string> elk)
	{
		if (order.Count != elk.Count)
			return $"{order.Count} nodes, not {elk.Count}: [{string.Join(' ', order)}], ELK's [{string.Join(' ', elk)}]";
		var first = elk.TakeWhile(IsExternalPort).Count();
		var last = elk.AsEnumerable().Reverse().TakeWhile(IsExternalPort).Count();
		var expected = new List<string>();
		for (var i = 0; i < elk.Count; i++)
		{
			if (IsExternalPort(elk[i]))
				expected.Add($"{i} {elk[i]} {(i < first ? PortSide.West : i >= elk.Count - last ? PortSide.East : PortSide.Undefined)}");
		}

		var found = new List<string>();
		var dummy = 0;
		for (var i = 0; i < order.Count; i++)
		{
			if (IsExternalPort(order[i]))
				found.Add($"{i} {order[i]} {sides[dummy++]}");
		}

		return found.SequenceEqual(expected)
			? null
			: $"its external port dummies are [{string.Join(", ", found)}], ELK's [{string.Join(", ", expected)}]";
	}

	private static bool IsExternalPort(string node) => node.StartsWith("(external_port)", StringComparison.Ordinal);

	/// <summary>The graph's nodes in layer order as ELK logs them: a node by its id, a dummy by its type and its index in its layer.</summary>
	internal static List<string> Order(RrkCall call, int graph)
	{
		var model = call.Scratch.Model;
		var lists = model.Lists;
		var order = new List<string>();
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var i = 0; i < lists.Count(nodes); i++)
			{
				var node = lists.Get(nodes, i);
				order.Add(model.TypeOf(node) switch
				{
					NodeType.Normal => call.Nodes[model.NodeOrigin(node)].Id,
					NodeType.LongEdge => $"(long_edge){i}",
					NodeType.Label => $"(label){i}",
					NodeType.ExternalPort => $"(external_port){i}",
					var other => $"({other}){i}",
				});
			}
		}

		return order;
	}

	/// <summary>The side of each external port dummy of the graph, in layer order.</summary>
	private static List<string> Sides(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var sides = new List<string>();
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var i = 0; i < lists.Count(nodes); i++)
			{
				var node = lists.Get(nodes, i);
				if (model.TypeOf(node) == NodeType.ExternalPort)
					sides.Add($"{model.ExtPortSide(node)}");
			}
		}

		return sides;
	}
}
