using System.Globalization;

namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The new engine's import and export on every recorded ELK call. Each layout run of the call is imported into the
/// model, the model takes every node's box, every route and every label box from the recording, and the export gives
/// the call's <see cref="LayeredLayout"/>, which must equal the recording in every number. The import is checked
/// against the input walked on its own, and the port lists of the flat calls against ELK's log.
/// </summary>
// A test running beside a measurement can start a background collection that the thread's byte count includes.
[ScheduleGroup("Alone", Exclusive = true, MaxParallel = 1)]
public sealed class RrkImportTests
{
	private const int MaxReported = 20;

	/// <summary>
	/// ELK's value of each <see cref="SpacingOption"/> for each set of spacing options mermaid gives a graph, as
	/// <c>LayeredSpacings</c> derives it: elkjs's <c>(default / 20) * base</c>, worked out in JavaScript.
	/// </summary>
	private static readonly Dictionary<(double Base, double? NodeNode, double? EdgeEdge, double? EdgeNodeBetweenLayers), double[]> Expected = new()
	{
		[(20, null, null, null)] = [20, 20, 10, 2, 10, 0, 5, 1, 1, 10, 10, 10, 10, 20],
		[(40, null, null, null)] = [40, 40, 20, 4, 20, 0, 10, 2, 2, 20, 20, 20, 20, 40],
		[(24, 50, 20, 30)] = [50, 24, 20, 2.4000000000000004, 12, 0, 6, 1.2000000000000002, 1.2000000000000002, 12, 12, 12, 30, 24],
		[(15, 15, null, null)] = [15, 15, 7.5, 1.5, 7.5, 0, 3.75, 0.75, 0.75, 7.5, 7.5, 7.5, 7.5, 15],
		[(15, 15, 20, 30)] = [15, 15, 20, 1.5, 7.5, 0, 3.75, 0.75, 0.75, 7.5, 7.5, 7.5, 30, 15],
	};

	[VerifyTest]
	public void TheExportOfEveryRecordedCallWithItsNodesAndRoutesSetFromTheRecordingEqualsTheRecordingInEveryNumber()
	{
		var problems = new List<string>();
		var calls = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			calls++;
			var call = new RrkCall(record);
			call.Run(setFromRecording: true);
			if (FirstDifference(call.Export(), call.Recorded) is { } difference)
				problems.Add($"{name} layout {record.Number}: {difference}");
		}

		calls.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} of {calls} calls differ");
	}

	[VerifyTest]
	public void EachRunImportsItsNodesPortsEdgesLabelsSpacingsAndModelOrdersAndASecondImportAndExportAllocateNothing()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		var problems = new List<string>();
		var calls = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			calls++;
			var call = new RrkCall(record);
			var found = new List<string>();
			call.Run(setFromRecording: false, (run, graph) => CheckImport(call, run, graph, found));
			var runs = Enumerable.Range(0, call.Scratch.Graph.RunCount).Select(call.Scratch.Graph.Run).Select(run =>
				!call.Scratch.Graph.IsLayered(run) ? "other" : call.Scratch.Graph.Hierarchy(run) == HierarchyHandling.IncludeChildren ? "compound" : "flat");
			if (!logs.TryGetValue((name, record.Number), out var log))
				found.Add("no log");
			else if (!runs.SequenceEqual(LoggedRuns(log)))
				found.Add($"the runs are {string.Join(' ', runs)}, not {string.Join(' ', LoggedRuns(log))}");
			var allocated = call.Run(setFromRecording: false);
			if (allocated != 0)
				found.Add($"the second import and export allocated {allocated} bytes");
			problems.AddRange(found.Select(p => $"{name} layout {record.Number}: {p}"));
		}

		calls.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} problems");
	}

	[VerifyTest]
	public void ThePortListsAndNodeModelOrdersOfEveryFlatCallAgreeWithElksLog()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		var problems = new List<string>();
		var flat = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (call.Root.Children.Any(n => n.Children.Count > 0))
				continue;
			flat++;
			if (!logs.TryGetValue((name, record.Number), out var log))
			{
				problems.Add($"{name} layout {record.Number}: no log");
				continue;
			}

			var found = new List<string>();
			call.Run(setFromRecording: false, (_, graph) => CheckAgainstLog(call, log, graph, found));
			problems.AddRange(found.Select(p => $"{name} layout {record.Number}: {p}"));
		}

		flat.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} problems in {flat} flat calls");
	}

	[VerifyTest]
	public void SolveFindsTheDoubleWhoseSumIsTheTarget()
	{
		var x = RrkCall.Solve(v => v + 24, 99.99999999999999, 99.99999999999999 - 24);
		(x + 24).Should().Be(99.99999999999999);
		var y = RrkCall.Solve(v => 0.1 + v, 0.30000000000000004, 0.30000000000000004 - 0.1);
		(0.1 + y).Should().Be(0.30000000000000004);
	}

	/// <summary>
	/// The kind of each layout run of ELK's log, in its order: <c>compound</c> for a run of ELK Layered that runs the
	/// compound graph preprocessor, <c>flat</c> for one that does not, and <c>other</c> for another algorithm.
	/// </summary>
	private static List<string> LoggedRuns(ElkLog log)
	{
		var runs = new List<string>();
		foreach (var task in log.Tasks)
		{
			if (task.Depth == 1)
				runs.Add(task.Name == "Layered layout" ? "flat" : "other");
			else if (task.Depth == 2 && task.Name == "Compound graph preprocessor" && runs.Count > 0)
				runs[^1] = "compound";
		}

		return runs;
	}

	/// <summary>The first number in which two layouts differ, with both values, or null when they are equal in every number.</summary>
	internal static string? FirstDifference(LayeredLayout actual, LayeredLayout recorded) => ElkLayoutComparer.Exact(actual, recorded);

	private static List<int> Items(RrkModel model, int list) =>
		[.. Enumerable.Range(0, model.Lists.Count(list)).Select(index => model.Lists.Get(list, index))];

	/// <summary>
	/// Checks a run's model against the input: each graph holds its container's children in order with their sizes,
	/// spacings and padding; each node has one port per end of the edges the run takes, on the sides of the direction;
	/// each edge has the labels ELK imports; the model orders count the root's children and the root run's edges; and
	/// each graph has the properties its edges give it.
	/// </summary>
	private static void CheckImport(RrkCall call, int run, int top, List<string> problems)
	{
		var model = call.Scratch.Model;
		var graph = call.Scratch.Graph;
		var root = run == 0;
		for (var g = top; g < model.GraphCount; g++)
		{
			var origin = model.GraphOrigin(g);
			var owner = call.Nodes[origin];
			var key = (graph.HasSpacingBase(origin) ? graph.SpacingBase(origin) : 20, Spacing(graph, origin, SpacingOption.NodeNode), Spacing(graph, origin, SpacingOption.EdgeEdge), Spacing(graph, origin, SpacingOption.EdgeNodeBetweenLayers));
			model.NodeTypeSpacings.Prepare(g);
			var spacings = Enumerable.Range(0, RrkModel.SpacingOptions).Select(o => model.Spacing(g, (SpacingOption)o)).ToList();
			if (!Expected.TryGetValue(key, out var expected))
				problems.Add($"no expected spacings for {key}");
			else if (!spacings.SequenceEqual(expected))
				problems.Add($"the spacings of {owner.Id} are {string.Join(' ', spacings)}");

			var header = graph.NodeLabel(origin);
			var label = header >= 0 && graph.LabelHeight[header] > 0 ? graph.LabelHeight[header] + 5 : 0;
			double[] pads = [graph.Padding[origin * 4 + RrkModel.Top] + label, graph.Padding[origin * 4 + RrkModel.Bottom], graph.Padding[origin * 4 + RrkModel.Left], graph.Padding[origin * 4 + RrkModel.Right]];
			if (!Enumerable.Range(0, 4).Select(i => model.GraphPadding[g * 4 + i]).SequenceEqual(pads))
				problems.Add($"the padding of {owner.Id} is not {string.Join(' ', pads)}");
			if (model.GraphDirection(g) != Direction(graph.DirectionOf(run)))
				problems.Add($"the graph of {owner.Id} is {model.GraphDirection(g)}");

			var members = Items(model, model.LayerlessNodes(g));
			if (!members.Select(n => call.Nodes[model.NodeOrigin(n)].Id).SequenceEqual(owner.Children.Select(c => c.Id)))
			{
				problems.Add($"{owner.Id}'s graph does not hold its children in order");
				continue;
			}

			foreach (var node in members)
			{
				var nodeOrigin = model.NodeOrigin(node);
				var id = call.Nodes[nodeOrigin].Id;
				if (model.NodeWidth[node] != graph.Width[nodeOrigin] || model.NodeHeight[node] != graph.Height[nodeOrigin])
					problems.Add($"{id} is not {graph.Width[nodeOrigin]} by {graph.Height[nodeOrigin]}");
				var order = root && model.NodeGraph(node) == top ? members.IndexOf(node) : -1;
				if (model.NodeModelOrder(node) != order)
					problems.Add($"{id} has the model order {model.NodeModelOrder(node)}, not {order}");
				var nested = model.NestedGraph(node);
				var included = graph.HasChildren(nodeOrigin) && graph.Hierarchy(nodeOrigin) == HierarchyHandling.IncludeChildren && graph.IsLayered(nodeOrigin);
				if ((nested >= 0) != included || model.IsCompound(node) != call.Nodes[nodeOrigin].Children.Count > 0)
					problems.Add($"{id} has the nested graph {nested}");
			}

			if (root && g == top && model.MaxModelOrderNodes(g) != members.Count)
				problems.Add($"the root graph's MAX_MODEL_ORDER_NODES is {model.MaxModelOrderNodes(g)}, not {members.Count}");
		}

		var properties = new int[model.GraphCount];
		for (var edge = 0; edge < model.EdgeCount; edge++)
		{
			var origin = model.EdgeOrigin(edge);
			var id = call.Edges[origin].Id;
			var (source, target) = (model.Source(edge), model.Target(edge));
			if (call.Nodes[model.NodeOrigin(model.PortNode(source))].Id != call.Edges[origin].Source
				|| call.Nodes[model.NodeOrigin(model.PortNode(target))].Id != call.Edges[origin].Target
				|| !Items(model, model.Outgoing(source)).SequenceEqual([edge]) || !Items(model, model.Incoming(target)).SequenceEqual([edge])
				|| Items(model, model.Incoming(source)).Count != 0 || Items(model, model.Outgoing(target)).Count != 0)
				problems.Add($"the edge {id} does not join its ends through ports of its own");
			if (model.EdgeModelOrder(edge) != (root ? edge : -1))
				problems.Add($"the edge {id} has the model order {model.EdgeModelOrder(edge)}");

			var side = Direction(graph.DirectionOf(run)) switch
			{
				ReindeerRenderingKernel.Direction.Up => PortSide.North,
				ReindeerRenderingKernel.Direction.Right => PortSide.East,
				ReindeerRenderingKernel.Direction.Left => PortSide.West,
				_ => PortSide.South,
			};
			if (model.Side(source) != side || model.Side(target) != Opposed(side))
				problems.Add($"the ports of {id} are on {model.Side(source)} and {model.Side(target)}");

			var (from, to) = (graph.Source(origin), graph.Target(origin));
			var holder = graph.IsDescendant(to, from) ? from : graph.IsDescendant(from, to) ? to : graph.Container(origin);
			var lgraph = holder == run ? top : model.NestedGraph(call.Scratch.Importer.LNodeOf(holder));
			if (model.PortNode(source) == model.PortNode(target))
				properties[lgraph] |= 1 << (int)GraphProperties.SelfLoops;

			var imported = call.Edges[origin].Labels.Where(l => l.Width > 0 || l.Height > 0 || l.Blank).ToList();
			var labels = Items(model, model.EdgeLabels(edge));
			if (!labels.Select(l => (model.LabelWidth[l], model.LabelHeight[l])).SequenceEqual(imported.Select(l => (l.Width, l.Height))))
				problems.Add($"the labels of {id} differ");
			foreach (var l in imported)
				properties[lgraph] |= 1 << (int)(l.Placement == EdgeLabelPlacement.Center ? GraphProperties.CenterLabels : GraphProperties.EndLabels);
		}

		for (var g = top; g < model.GraphCount; g++)
		{
			if (model.GraphPropertyBits(g) != properties[g])
				problems.Add($"the graph of {call.Nodes[model.GraphOrigin(g)].Id} has the properties {model.GraphPropertyBits(g)}, not {properties[g]}");
		}
	}

	/// <summary>
	/// Checks a flat call's root graph against ELK's log after <c>SortByInputModelProcessor</c>. Each node's ports, as
	/// pairs of a direction and the node at the other end, equal the import's, with the edge of each port pointing to the
	/// later of the logged layers of its ends, and its other end a dummy unless the edge spans one layer without a centre
	/// label. Self loops have left the graph by then. In each logged layer without a dummy, where
	/// <c>ModelOrderNodeComparator</c> compares model orders alone, the nodes are in the order of their model orders.
	/// </summary>
	private static void CheckAgainstLog(RrkCall call, ElkLog log, int top, List<string> problems)
	{
		if (log.Tasks.FirstOrDefault(t => t.Sorted is not null)?.Sorted is not { } sorted)
		{
			problems.Add("the log has no sorted layers");
			return;
		}

		var model = call.Scratch.Model;
		var layerOf = new Dictionary<string, int>(StringComparer.Ordinal);
		for (var layer = 0; layer < sorted.Layers.Count; layer++)
		{
			var real = sorted.Layers[layer].Where(n => n.Id is not null).Select(n => n.Id!).ToList();
			foreach (var node in real)
				layerOf[node] = layer;
			var lnodes = real.Select(id => call.Nodes.FindIndex(m => m.Id == id)).Select(n => n < 0 ? -1 : call.Scratch.Importer.LNodeOf(n)).ToList();
			if (lnodes.Contains(-1))
			{
				problems.Add($"layer {layer} holds {string.Join(' ', real)}, not all of them nodes of the run");
				continue;
			}

			var orders = lnodes.Select(model.NodeModelOrder).ToList();
			if (real.Count == sorted.Layers[layer].Count && !orders.SequenceEqual(orders.Order()))
				problems.Add($"layer {layer} holds the model orders {string.Join(' ', orders)}");
		}

		var logged = sorted.Ports.Where(p => p.Node.Id is not null).ToDictionary(p => p.Node.Id!, StringComparer.Ordinal);
		foreach (var lnode in Items(model, model.LayerlessNodes(top)))
		{
			var id = call.Nodes[model.NodeOrigin(lnode)].Id;
			if (!logged.TryGetValue(id, out var ports))
			{
				problems.Add($"the log has no ports of {id}");
				continue;
			}

			var expected = new List<string>();
			foreach (var port in Items(model, model.Ports(lnode)))
			{
				var edge = model.Lists.Count(model.Outgoing(port)) > 0 ? model.Lists.Get(model.Outgoing(port), 0) : model.Lists.Get(model.Incoming(port), 0);
				var (source, target) = (model.PortNode(model.Source(edge)), model.PortNode(model.Target(edge)));
				if (source == target)
					continue;
				var other = call.Nodes[model.NodeOrigin(source == lnode ? target : source)].Id;
				if (!layerOf.TryGetValue(id, out var here) || !layerOf.TryGetValue(other, out var there))
				{
					problems.Add($"the log has no layer of {id} or {other}");
					continue;
				}

				var centre = Items(model, model.EdgeLabels(edge)).Any(l =>
					call.Scratch.Graph.Placement(model.LabelOrigin(l)) == EdgeLabelPlacement.Center);
				var neighbour = Math.Abs(here - there) == 1 && !centre ? other : "dummy";
				expected.Add($"{(here < there ? ">>" : "<<")} {neighbour}");
			}

			var actual = ports.Ports.Select(p => $"{p.Arrow} {p.OtherNode?.Id ?? "dummy"}").ToList();
			if (!expected.Order(StringComparer.Ordinal).SequenceEqual(actual.Order(StringComparer.Ordinal)))
				problems.Add($"the ports of {id} are [{string.Join(", ", actual)}], not [{string.Join(", ", expected)}]");
		}
	}

	/// <summary>The direction ELK Layered lays out a graph of <paramref name="direction"/> in, which is right when it is undefined.</summary>
	private static ReindeerRenderingKernel.Direction Direction(ReindeerRenderingKernel.Direction direction) =>
		direction == ReindeerRenderingKernel.Direction.Undefined ? ReindeerRenderingKernel.Direction.Right : direction;

	/// <summary>The spacing the node sets, or null.</summary>
	private static double? Spacing(RrkGraph graph, int node, SpacingOption option) =>
		graph.HasSpacing(node, option) ? graph.Spacing(node, option) : null;

	private static PortSide Opposed(PortSide side) => side switch
	{
		PortSide.North => PortSide.South,
		PortSide.South => PortSide.North,
		PortSide.East => PortSide.West,
		_ => PortSide.East,
	};
}
