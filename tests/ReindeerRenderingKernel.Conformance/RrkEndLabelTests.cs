
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The new engine's end labels on every recorded flat ELK call with one: <see cref="EndLabelPreprocessor"/>,
/// <see cref="EndLabelSorter"/> and <see cref="EndLabelPostprocessor"/> must give every end label's box and the canvas
/// across the layers exactly.
/// </summary>
/// <remarks>
/// The state round the processors is <see cref="RrkSizeTests"/>'s: ELK's layers and order from the log, the new
/// engine's node sizes, ports and margins, and each node's place solved from the recording. Where no offset of the
/// graph holds the route ends across the layers exactly, the calls of #720 in <c>rrk-exact.txt</c>, the places across
/// the layers are ELK's only to their rounding, and so the label boxes and the canvas are compared across the layers to
/// within <see cref="RrkSizeTests.RoundingUnits"/> units in the last place, as the ends are. The canvas along the layers
/// comes from <see cref="OrthogonalEdgeRouter"/>, which <see cref="RrkRouteTests"/> holds. The canvas across the layers
/// counts each layer's first and last node, so the dummies are held at their places across the layers from the
/// recording too, and a node with a self loop has the margins <c>SelfLoopRouter</c> gives it held from its loops'
/// recorded bends and labels. The labels of a self loop are not end labels to these processors, because
/// <c>SelfLoopPreProcessor</c> takes the loop out of the graph before them and <c>SelfLoopRouter</c> places its labels,
/// so they are not compared.
/// </remarks>
public sealed class RrkEndLabelTests
{
	private const int MaxReported = 20;

	/// <summary>The two canvas cases of #584, whose canvas misses the cardinality beside the last edge in the current engine.</summary>
	private static readonly string[] CanvasCases =
	[
		"class/mermaider-i88-cardinality",
		"class/mermaider-spec-class-cardinality-beside-relation-label",
	];

	[VerifyTest]
	public void EveryFlatCallWithEndLabelsHasElksEndLabelBoxesAndCanvas()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		var score = new RrkEndLabelScore();
		var problems = new List<string>();
		var calls = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!IsFlatWithEndLabels(call))
				continue;
			calls++;
			if (!logs.TryGetValue((name, record.Number), out var log))
			{
				problems.Add($"{name} layout {record.Number}: no log");
				continue;
			}

			var before = score.Problems.Count;
			RrkSizeTests.Score(call, log, new RrkSizeTests.Stats(), [], score);
			if (score.Problems.Count > before)
				problems.Add($"{name} layout {record.Number}: {string.Join("; ", score.Problems.Skip(before).Take(3))}");
		}

		calls.Should().BeGreaterThan(0);
		score.Labels.Should().BeGreaterThan(0);
		score.Canvases.Should().Be(calls);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} of {calls} flat calls with end labels differ; {score}");
	}

	[VerifyTest]
	[Row("class/mermaider-i88-cardinality")]
	[Row("class/mermaider-spec-class-cardinality-beside-relation-label")]
	public void TheCanvasOfACardinalityBesideTheLastEdgeIsElks(string name)
	{
		CanvasCases.Should().Contain(name);
		var log = ElkLogs.All().First(l => l.Case == name);
		var record = RrkCall.Records().First(r => r.Name == name).Record;
		var call = new RrkCall(record);
		call.Fill();
		var score = new RrkEndLabelScore();
		RrkSizeTests.Score(call, log, new RrkSizeTests.Stats(), [], score);
		score.Problems.Should().BeEmpty($"{string.Join('\n', score.Problems)}");
		score.Canvases.Should().Be(1);
		score.Rounded.Should().Be(0);
		score.Labels.Should().Be(2);
	}

	[VerifyTest]
	public void AnEndLabelOffElksIsReported()
	{
		var name = CanvasCases[0];
		var log = ElkLogs.All().First(l => l.Case == name);
		var record = RrkCall.Records().First(r => r.Name == name).Record;
		var call = new RrkCall(record);
		var (id, route) = call.Recorded.Edges.First(e => e.Value.Labels.Count > 1);
		var labels = route.Labels.ToList();
		var own = labels[1];
		labels[1] = own with { X = own.X + 1 };
		var edges = call.Recorded.Edges.ToDictionary(e => e.Key, e => e.Key == id ? route with { Labels = labels } : e.Value);
		var moved = new RrkCall(record, call.Recorded with { Edges = edges });
		moved.Fill();
		var score = new RrkEndLabelScore();
		RrkSizeTests.Score(moved, log, new RrkSizeTests.Stats(), [], score);
		score.Problems.Should().Contain($"{id} label 1 is ({own.X}, {own.Y}, {own.Width}, {own.Height}), not ({labels[1].X}, {labels[1].Y}, {labels[1].Width}, {labels[1].Height})", name);
	}

	private static bool IsFlatWithEndLabels(RrkCall call) =>
		!call.Input.Root.Children.Any(n => n.Children.Count > 0)
		&& call.Fill().IsLayered(0)
		&& call.Input.Edges.Any(e => e.Labels.Any(l => l.Placement != LabelPlacement.Center));
}

/// <summary>The end label boxes and the canvas across the layers that <see cref="RrkSizeTests.Score"/> compares for <see cref="RrkEndLabelTests"/>.</summary>
internal sealed class RrkEndLabelScore
{
	public readonly List<string> Problems = [];
	public int Labels;
	public int Canvases;
	public int Rounded;
	public int SelfLoopCanvases;

	/// <summary>
	/// Compares each end label's box and the canvas across the layers with the recording: along the layers exactly, and
	/// across them exactly where <paramref name="exact"/>, else to within <see cref="RrkSizeTests.RoundingUnits"/>. A
	/// canvas of NaN is one whose dummies could not be held, and the reason is in <see cref="Problems"/> already.
	/// </summary>
	public void Compare(RrkCall call, LayeredLayout layout, bool horizontal, bool exact, double canvasAcross, double recordedAcross)
	{
		Rounded += exact ? 0 : 1;
		if (!double.IsNaN(canvasAcross))
		{
			Canvases++;
			SelfLoopCanvases += call.Input.Edges.Any(e => e.Source == e.Target) ? 1 : 0;
			if (!Same(canvasAcross, recordedAcross, exact))
				Problems.Add($"the canvas is {canvasAcross} across the layers, not {recordedAcross}");
		}

		foreach (var edge in call.Input.Edges)
		{
			if (edge.Source == edge.Target || !call.Recorded.Edges.TryGetValue(edge.Id, out var route) || route.Labels.Count != edge.Labels.Length)
				continue;
			var own = layout.Edges[edge.Id].Labels;
			for (var i = 0; i < edge.Labels.Length; i++)
			{
				if (edge.Labels[i].Placement == LabelPlacement.Center)
					continue;
				Labels++;
				var (box, recorded) = (own[i], route.Labels[i]);
				var (along, recordedAlong) = horizontal ? (box.X, recorded.X) : (box.Y, recorded.Y);
				var (across, recordedAcrossLabel) = horizontal ? (box.Y, recorded.Y) : (box.X, recorded.X);
				if (along != recordedAlong || !Same(across, recordedAcrossLabel, exact) || box.Width != recorded.Width || box.Height != recorded.Height)
					Problems.Add($"{edge.Id} label {i} is ({box.X}, {box.Y}, {box.Width}, {box.Height}), not ({recorded.X}, {recorded.Y}, {recorded.Width}, {recorded.Height})");
			}
		}
	}

	private static bool Same(double own, double recorded, bool exact) =>
		RrkSizeTests.SameEnd(new LayeredPoint(0, own), new LayeredPoint(0, recorded), true, exact);

	public override string ToString() =>
		$"{Labels} end labels, {Canvases} canvases, {SelfLoopCanvases} of them of calls with a self loop, {Rounded} calls held across the layers to their rounding";
}
