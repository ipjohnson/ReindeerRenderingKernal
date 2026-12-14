
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The new engine's P1 on every recorded ELK call whose runs are flat, as its driver runs it:
/// <see cref="EdgeAndLayerConstraintEdgeReverser"/> and <see cref="DepthFirstCycleBreaker"/> must reverse the edges ELK
/// reversed, scored by S1 "Same reversed edges" of <see cref="ElkStageComparer"/> from the recordings, and
/// <see cref="ReversedEdgeRestorer"/> must turn every one back. In a run with a nested graph the edges across a border
/// are cut into segments by <see cref="CompoundGraphPreprocessor"/>, and each segment carries its edge's origin, so an
/// edge counts as reversed where one of its segments is.
/// </summary>
public sealed class RrkCycleBreakingTests
{
	private const int MaxReported = 20;

	[VerifyTest]
	public void TheDriverReversesTheEdgesElkReversesOnEveryCallWithAReversedEdge()
	{
		var problems = new List<string>();
		var scored = 0;
		var nestedScored = 0;
		var first = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			var reversed = new HashSet<string>(StringComparer.Ordinal);
			var nested = false;
			call.Drive(LayoutProcessor.LayerConstraintPostprocessor, (_, _) =>
			{
				var model = call.Scratch.Model;
				nested |= HasNestedGraph(model);
				for (var edge = 0; edge < model.EdgeCount; edge++)
				{
					if (model.IsReversed(edge) && model.EdgeOrigin(edge) >= 0)
						reversed.Add(call.Input.Edges[model.EdgeOrigin(edge)].Id);
				}
			});

			var c = new ElkStageCase(record);
			if (ElkStageComparer.CycleBreaking(c, reversed) is not { } passed)
				continue;
			scored++;
			nestedScored += nested ? 1 : 0;
			first += record.Input.Options.Any(o => o.Key == "elk.layered.layering.layerConstraint") ? 1 : 0;
			if (!passed)
			{
				var elk = c.ElkReversed.Where(p => p.Value).Select(p => p.Key).Order(StringComparer.Ordinal);
				problems.Add($"{name} layout {record.Number}: reverses {string.Join(' ', reversed.Order(StringComparer.Ordinal))}, ELK {string.Join(' ', elk)}");
			}
		}

		scored.Should().BeGreaterThan(0);
		nestedScored.Should().BeGreaterThan(0, "a recorded call with a reversed edge has a run with a nested graph");
		first.Should().BeGreaterThan(0, "a recorded call with a FIRST node runs the edge and layer constraint edge reverser");
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} of {scored} calls with a reversed edge differ");
	}

	[VerifyTest]
	public void TheRestorerTurnsEveryReversedEdgeBackWithItsLabels()
	{
		var problems = new List<string>();
		var restored = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			var reversedBefore = 0;
			call.Drive(LayoutProcessor.NetworkSimplexLayerer, (_, _) =>
			{
				var model = call.Scratch.Model;
				reversedBefore += Enumerable.Range(0, model.EdgeCount).Count(model.IsReversed);
			});
			if (reversedBefore == 0)
				continue;

			restored++;
			call.Drive(null, (_, _) =>
			{
				if (FirstUnrestored(call) is { } found)
					problems.Add($"{name} layout {record.Number}: {found}");
			});
		}

		restored.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} of {restored} calls with a reversed edge are not restored");
	}

	private static bool HasNestedGraph(RrkModel model) =>
		Enumerable.Range(0, model.NodeCount).Any(node => model.NestedGraph(node) >= 0);

	/// <summary>
	/// The first edge of the graph left reversed, or that runs against its input edge between two nodes of the input, or
	/// whose label has another placement than the input's, or null. An edge <see cref="LongEdgeJoiner"/> dropped is out of
	/// the graph.
	/// </summary>
	private static string? FirstUnrestored(RrkCall call)
	{
		var model = call.Scratch.Model;
		var graph = call.Scratch.Graph;
		for (var edge = 0; edge < model.EdgeCount; edge++)
		{
			var origin = model.EdgeOrigin(edge);
			if (origin < 0 || model.Source(edge) < 0)
				continue;
			var id = call.Input.Edges[origin].Id;
			if (model.IsReversed(edge))
				return $"edge {id} is still reversed";
			var source = model.NodeOrigin(model.PortNode(model.Source(edge)));
			var target = model.NodeOrigin(model.PortNode(model.Target(edge)));
			if ((source >= 0 && source == graph.Target(origin) && source != graph.Source(origin))
				|| (target >= 0 && target == graph.Source(origin) && target != graph.Target(origin)))
				return $"edge {id} runs from {source} to {target}";
			var labels = model.EdgeLabels(edge);
			for (var i = 0; i < model.Lists.Count(labels); i++)
			{
				var label = model.Lists.Get(labels, i);
				if (model.LabelPlacement(label) != graph.Placement(model.LabelOrigin(label)))
					return $"a label of edge {id} is {model.LabelPlacement(label)}, not {graph.Placement(model.LabelOrigin(label))}";
			}
		}

		return null;
	}
}
