
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The new engine's processors before crossing minimisation on every flat recorded ELK call that ELK Layered lays out,
/// with ELK's state before <see cref="LongEdgeSplitter"/>: self loops out of the graph, each edge that runs back against
/// the logged layers reversed, a label dummy on each edge with a centre label and the layers of
/// <see cref="NetworkSimplexLayerer"/>. The splitter,
/// <see cref="PortSideProcessor"/>, <see cref="PortListSorter"/> and <see cref="SortByInputModelProcessor"/> then run,
/// and each layer and each port list ELK logs must be the log's, the indices of nodes and ports at the moment ELK
/// logged them included.
/// </summary>
public sealed class RrkPreOrderTests
{
	private const int MaxReported = 20;

	[VerifyTest]
	public void EachLayerAndEachPortListAfterSortByInputModelProcessorIsElksOnEveryFlatCall()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		var problems = new List<string>();
		var flat = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (call.Input.Root.Children.Any(n => n.Children.Count > 0))
				continue;
			var graph = call.Fill();
			if (graph.LayoutRuns() == 0 || !graph.IsLayered(graph.Run(0)))
				continue;
			flat++;
			if (!logs.TryGetValue((name, record.Number), out var log)
				|| log.Tasks.FirstOrDefault(t => t.Sorted is not null)?.Sorted is not { } sorted)
			{
				problems.Add($"{name} layout {record.Number}: the log has no sorted layers");
				continue;
			}

			if (FirstDifference(call, sorted) is { } difference)
				problems.Add($"{name} layout {record.Number}: {difference}");
		}

		flat.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} of {flat} flat calls differ");
	}

	/// <summary>Runs the processors on the call's held state and returns the first place that differs from the log, or null.</summary>
	private static string? FirstDifference(RrkCall call, ElkLogSorted sorted)
	{
		var graph = call.Fill();
		var scratch = call.Scratch;
		var model = scratch.Model;
		var root = graph.Run(0);
		if (graph.LayoutRuns() != 1 || !graph.IsLayered(root))
			return "the call is not one layered run";
		model.Reset();
		var top = scratch.Importer.ImportGraph(graph, model, root);
		if (model.GraphDirection(top) != Direction.Right)
			new GraphTransformer().Process(model, top, GraphTransformerMode.ToInputDirection);

		if (Hold(call, sorted, top) is { } held)
			return held;

		var sorter = scratch.Layered.SortByInputModel;
		LongEdgeSplitter.Process(model, top);
		PortSideProcessor.Process(model, top);
		new PortListSorter(scratch).Process(top);
		sorter.StartTrace();
		sorter.Process(top);
		sorter.StopTrace();
		return LayerDifference(call, sorted, top) ?? PortDifference(call, sorted);
	}

	/// <summary>
	/// Puts the graph in ELK's state before <see cref="LongEdgeSplitter"/>, or says why it cannot. Self loops leave the
	/// graph with their ports. An edge whose source is in a later logged layer than its target is reversed, which holds
	/// the cycle breaker at ELK's result. <see cref="LabelDummyInserter"/> and <see cref="NetworkSimplexLayerer"/> then run.
	/// </summary>
	private static string? Hold(RrkCall call, ElkLogSorted sorted, int top)
	{
		var model = call.Scratch.Model;
		var layerOf = new Dictionary<string, int>(StringComparer.Ordinal);
		for (var layer = 0; layer < sorted.Layers.Count; layer++)
		{
			foreach (var node in sorted.Layers[layer].Where(n => n.Id is not null))
				layerOf[node.Id!] = layer;
		}

		var nodeLayer = new Dictionary<int, int>();
		foreach (var lnode in Items(model, model.LayerlessNodes(top)))
		{
			var id = call.Nodes[model.NodeOrigin(lnode)].Id;
			if (!layerOf.TryGetValue(id, out var layer))
				return $"the log has no layer of {id}";
			nodeLayer[lnode] = layer;
		}

		for (var edge = 0; edge < model.EdgeCount; edge++)
		{
			var (source, target) = (model.Source(edge), model.Target(edge));
			if (model.PortNode(source) != model.PortNode(target))
				continue;
			model.SetSource(edge, -1);
			model.SetTarget(edge, -1);
			model.SetNode(source, -1);
			model.SetNode(target, -1);
		}

		for (var edge = 0; edge < model.EdgeCount; edge++)
		{
			if (model.Source(edge) < 0)
				continue;
			var (from, to) = (nodeLayer[model.PortNode(model.Source(edge))], nodeLayer[model.PortNode(model.Target(edge))]);
			if (from == to)
				return $"the edge {call.Input.Edges[model.EdgeOrigin(edge)].Id} has both ends in layer {from}";
			if (from > to)
				model.Reverse(edge);
		}

		new LabelDummyInserter().Process(model, top);
		new NetworkSimplexLayerer().Process(model, top);
		return null;
	}

	/// <summary>The first layer whose nodes differ from the log's, by id for a real node and by type for a dummy, or null.</summary>
	internal static string? LayerDifference(RrkCall call, ElkLogSorted sorted, int top)
	{
		var model = call.Scratch.Model;
		var layers = Items(model, model.Layers(top));
		if (layers.Count != sorted.Layers.Count)
			return $"{layers.Count} layers, not {sorted.Layers.Count}";
		for (var layer = 0; layer < layers.Count; layer++)
		{
			var own = Items(model, model.LayerNodes(layers[layer])).Select(n => Name(call, n)).ToList();
			var logged = sorted.Layers[layer].Select(n => n.Id ?? $"({n.DummyType})").ToList();
			if (!own.SequenceEqual(logged))
				return $"layer {layer} is [{string.Join(' ', own)}], not [{string.Join(' ', logged)}]";
		}

		return null;
	}

	/// <summary>The first node whose ports, as ELK logs them when it sorts them, differ from the log's, or null.</summary>
	internal static string? PortDifference(RrkCall call, ElkLogSorted sorted)
	{
		var model = call.Scratch.Model;
		var sorter = call.Scratch.Layered.SortByInputModel;
		var logged = sorted.Ports.Select(p => (p.Node.ToString(), string.Join('\t', p.Ports.Select(Port)))).ToList();
		var own = new List<(string Node, string Ports)>();
		for (var t = 0; t < sorter.TraceNodeCount; t++)
		{
			var ports = new List<string>();
			for (var p = sorter.TraceFirstPort(t); p < sorter.TraceFirstPort(t) + sorter.TracePortCount(t); p++)
			{
				var index = p - sorter.TraceFirstPort(t);
				var other = sorter.TraceOtherPort(p);
				if (other < 0)
				{
					ports.Add($"{index}");
					continue;
				}

				var port = sorter.TracePort(p);
				var arrow = model.Lists.Count(model.Outgoing(port)) > 0 ? ">>" : "<<";
				var node = model.PortNode(other);
				var name = model.TypeOf(node) == NodeType.Normal ? Name(call, node) : $"{Name(call, node)}{sorter.TraceOtherNodeIndex(p)}";
				ports.Add($"{index} {arrow} {sorter.TraceOtherPortIndex(p)} {name}");
			}

			own.Add((Name(call, sorter.TraceNode(t)), string.Join('\t', ports)));
		}

		for (var i = 0; i < Math.Max(own.Count, logged.Count); i++)
		{
			var mine = i < own.Count ? $"{own[i].Node}: {own[i].Ports}" : "nothing";
			var theirs = i < logged.Count ? $"{logged[i].Item1}: {logged[i].Item2}" : "nothing";
			if (mine != theirs)
				return $"ports {i} are '{mine}', not '{theirs}'";
		}

		return null;
	}

	private static string Port(ElkLogPort port) =>
		port.Arrow is null ? port.Port : $"{port.Port} {port.Arrow} {port.OtherPort} {port.OtherNode}";

	/// <summary>A node as the log names it: a real node by its id, a dummy by its type in brackets.</summary>
	private static string Name(RrkCall call, int node)
	{
		var model = call.Scratch.Model;
		return model.TypeOf(node) switch
		{
			NodeType.Normal => call.Nodes[model.NodeOrigin(node)].Id,
			NodeType.LongEdge => "(long_edge)",
			NodeType.Label => "(label)",
			var other => $"({other})",
		};
	}

	private static List<int> Items(RrkModel model, int list) =>
		[.. Enumerable.Range(0, model.Lists.Count(list)).Select(index => model.Lists.Get(list, index))];
}
