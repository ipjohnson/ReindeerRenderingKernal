
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The new engine's layering on every flat recorded ELK call. Each call is laid out by the driver of
/// <see cref="ElkLayered"/> up to <see cref="LayerConstraintPostprocessor"/>, with the edges its own cycle breaker
/// reverses. <see cref="LabelDummyInserter"/> gives each centre label its dummy. Every node, label dummies included, must
/// then be in the layer ELK's log puts it in after <c>SortByInputModelProcessor</c>, which no processor of a flat graph
/// between them moves.
/// </summary>
// A test running beside a measurement can start a background collection that the thread's byte count includes.
[ScheduleGroup("Alone", Exclusive = true, MaxParallel = 1)]
public sealed class RrkLayeringTests
{
	private const int MaxReported = 20;

	[VerifyTest]
	public void EveryNodeOfEveryFlatCallIsInElksLayerThroughTheDriver()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		var problems = new List<string>();
		var flat = 0;
		var labelled = 0;
		var reversing = 0;
		var first = 0;
		var allocating = new List<string>();
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!IsFlat(call))
				continue;
			flat++;
			if (!logs.TryGetValue((name, record.Number), out var log) || SortedLayers(log) is not { } expected)
			{
				problems.Add($"{name} layout {record.Number}: no layers in the log");
				continue;
			}

			var layering = new Layering(call, expected);
			var found = layering.Run();
			if (found is null)
			{
				labelled += layering.LabelDummies > 0 ? 1 : 0;
				reversing += layering.Reversed > 0 ? 1 : 0;
				first += layering.First ? 1 : 0;
				if (layering.Run() is null && layering.Allocated != 0)
					allocating.Add($"{name} layout {record.Number}: {layering.Allocated} B");
			}

			if (found is not null)
				problems.Add($"{name} layout {record.Number}: {found}");
		}

		flat.Should().BeGreaterThan(0);
		labelled.Should().BeGreaterThan(0);
		reversing.Should().BeGreaterThan(0);
		first.Should().BeGreaterThan(0, "a recorded flat call with a FIRST node runs the layer constraint postprocessor");
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} of {flat} flat calls differ");
		allocating.Should().BeEmpty($"a second layout of a call on the same scratch allocates nothing\n{string.Join('\n', allocating)}");
	}

	[VerifyTest]
	public void ACallWhoseLayersDifferFromTheLogIsReported()
	{
		var (name, record) = RrkCall.Records().First(r => IsFlat(new RrkCall(r.Record)) && r.Record.Input.Edges.Count > 0);
		var log = ElkLogs.All().First(l => l.Case == name && l.Number == record.Number);
		var expected = SortedLayers(log)!;
		expected.Add([new ElkLogNode("no-such-node", null, 0)]);
		var found = new Layering(new RrkCall(record), expected).Run();
		found.Should().Be($"layer {expected.Count - 1} holds  and 0 label dummies, not no-such-node and 0");
	}

	private static bool IsFlat(RrkCall call) =>
		!call.Input.Root.Children.Any(n => n.Children.Count > 0);

	/// <summary>
	/// The root's layers after <c>SortByInputModelProcessor</c> in the log, none when ELK ran no network simplex, as for a
	/// root without children or of another algorithm, or null when it ran one and logged no layers.
	/// </summary>
	private static List<IReadOnlyList<ElkLogNode>>? SortedLayers(ElkLog log)
	{
		if (!log.Tasks.Any(t => t.Name == "Network simplex layering"))
			return [];
		return log.Tasks.FirstOrDefault(t => t.Sorted is { Graph: "root" })?.Sorted is { } sorted ? [.. sorted.Layers] : null;
	}

	/// <summary>One flat call's layering by the new engine's driver, compared with ELK's layers from its log.</summary>
	private sealed class Layering(RrkCall call, IReadOnlyList<IReadOnlyList<ElkLogNode>> expected)
	{
		public int Reversed { get; private set; }

		public int LabelDummies { get; private set; }

		/// <summary>Whether the call has a node with the layer constraint <c>FIRST</c>.</summary>
		public bool First { get; private set; }

		/// <summary>The bytes the driver allocated in the last <see cref="Run"/>.</summary>
		public long Allocated { get; private set; }

		/// <summary>Lays out the call's layered run up to P2 and returns the first difference from ELK's layers, or null.</summary>
		public string? Run()
		{
			string? found = null;
			var layered = false;
			Reversed = 0;
			First = false;
			Allocated = call.Drive(LayoutProcessor.LayerConstraintPostprocessor, (_, top) =>
			{
				layered = true;
				var model = call.Scratch.Model;
				for (var edge = 0; edge < model.EdgeCount; edge++)
					Reversed += model.IsReversed(edge) ? 1 : 0;
				for (var node = 0; node < model.NodeCount; node++)
					First |= model.NodeLayerConstraint(node) == LayerConstraint.First;
				found ??= Difference(model, top);
			});
			if (!layered && expected.Count > 0)
				found = $"no run of ELK Layered, where ELK made {expected.Count} layers";
			return found;
		}

		private string Id(RrkModel model, int node) => call.Nodes[model.NodeOrigin(node)].Id;

		/// <summary>The first layer whose nodes of the input or whose number of label dummies differ from the log's, or null.</summary>
		private string? Difference(RrkModel model, int top)
		{
			var lists = model.Lists;
			var layers = model.Layers(top);
			LabelDummies = 0;
			var count = Math.Max(lists.Count(layers), expected.Count);
			for (var l = 0; l < count; l++)
			{
				var own = new List<string>();
				var ownLabels = 0;
				if (l < lists.Count(layers))
				{
					var nodes = model.LayerNodes(lists.Get(layers, l));
					for (var n = 0; n < lists.Count(nodes); n++)
					{
						var node = lists.Get(nodes, n);
						if (model.TypeOf(node) == NodeType.Label)
							ownLabels++;
						else if (model.NodeOrigin(node) >= 0)
							own.Add(Id(model, node));
						else
							own.Add($"({model.TypeOf(node)})");
					}
				}

				LabelDummies += ownLabels;
				var logged = l < expected.Count ? expected[l] : [];
				var elk = logged.Where(n => n.Id is not null).Select(n => n.Id!).ToList();
				var elkLabels = logged.Count(n => n.DummyType == "label");
				own.Sort(StringComparer.Ordinal);
				elk.Sort(StringComparer.Ordinal);
				if (!own.SequenceEqual(elk) || ownLabels != elkLabels)
				{
					return $"layer {l} holds {string.Join(' ', own)} and {ownLabels} label dummies, not {string.Join(' ', elk)} and {elkLabels}";
				}
			}

			return null;
		}
	}
}
