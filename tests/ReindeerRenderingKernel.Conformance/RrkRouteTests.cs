
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The new engine's routes on every recorded flat ELK call: <see cref="OrthogonalEdgeRouter"/>, with the processors
/// after it, must give every point of every route exactly, with ELK's boxes.
/// </summary>
/// <remarks>
/// <see cref="RrkHeldRoutes"/> holds ELK's state before P5 across the layers, with each label dummy in the layer
/// <see cref="LabelDummySwitcher"/> moves it to. Along the layers the state is the new engine's:
/// <see cref="LabelAndNodeSizeProcessor"/>, <see cref="InnermostNodeMarginCalculator"/> and
/// <see cref="LayerSizeAndGraphHeightCalculator"/> size the nodes, their margins and the layers, with
/// <see cref="EndLabelPreprocessor"/> between the two calculators. Its margins across the layers are not ELK's here,
/// because each node's place across the layers is 0 and its ports' places are absolute, and the graph's height and
/// offset across the layers stay held. Then
/// <see cref="LabelSideSelector"/> places the label dummies' ports, <see cref="OrthogonalEdgeRouter"/> places the layers
/// and routes the edges, <see cref="LongEdgeJoiner"/> joins the long edges with the anchors of their dummies,
/// <see cref="LabelDummyRemover"/> places the centre labels and joins the edges at their label dummies,
/// <see cref="ReversedEdgeRestorer"/> turns the reversed edges back, <see cref="GraphTransformer"/> turns the graph back
/// to its direction, and the export must give every recorded point, every node's place along the layers and the canvas
/// along the layers. Self loops
/// are left out, as <c>SelfLoopRouter</c> routes them. The router draws from the graph's random source as P3 leaves it,
/// as <see cref="RrkTrackTests"/> does, so a call whose tracks follow another random state would be listed under the
/// same issue.
/// </remarks>
public sealed class RrkRouteTests
{
	private const int MaxReported = 20;

	/// <summary>The cases whose routes the new engine does not give, and their issues.</summary>
	private const string ExactFile = "Fixtures/rrk-exact.txt";

	/// <summary>The issue of the calls whose routes follow the random state <c>LayerSweepCrossingMinimizer</c> leaves.</summary>
	internal const string RandomIssue = "#721";

	/// <summary>The issue of the calls where <c>SelfLoopRouter</c> widens a node's margins, which this test does not hold.</summary>
	internal const string SelfLoopIssue = "#724";

	[VerifyTest]
	public void EveryPointOfEveryRouteOfEveryFlatCallIsElks()
	{
		var problems = new List<string>();
		var differing = new HashSet<string>(StringComparer.Ordinal);
		var drawing = new HashSet<string>(StringComparer.Ordinal);
		var stats = new Stats();
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!IsFlatWithEdges(call))
				continue;
			stats.Calls++;
			var (found, drew) = Route(call, call.Recorded, stats);
			if (drew)
				drawing.Add(name);
			if (found.Count == 0)
				continue;
			stats.Failed++;
			differing.Add(name);
			problems.Add($"{name} layout {record.Number}: {string.Join("; ", found.Take(3))}");
		}

		var listed = ListedCases(RandomIssue, SelfLoopIssue);
		var unlisted = problems.Where(p => !listed.ContainsKey(p[..p.IndexOf(' ', StringComparison.Ordinal)])).ToList();
		unlisted.AddRange(listed.Keys.Except(differing).Order(StringComparer.Ordinal).Select(c => $"{c} is listed in {ExactFile} under {listed[c]} and has ELK's routes: remove it"));
		unlisted.AddRange(listed.Where(l => l.Value == RandomIssue).Select(l => l.Key).Except(drawing).Order(StringComparer.Ordinal).Select(c => $"{c} is listed in {ExactFile} under {RandomIssue} and draws nothing from the random source"));
		stats.Calls.Should().BeGreaterThan(0);
		stats.Anchors.Should().BeGreaterThan(0);
		unlisted.Should().BeEmpty($"{string.Join('\n', unlisted.Take(MaxReported))}\n{stats.Failed} of {stats.Calls} flat calls differ; {stats}");
		(stats.Failed * 100).Should().BeLessThanOrEqualTo(stats.Calls, $"{stats.Failed} of {stats.Calls} flat calls differ");
	}

	[VerifyTest]
	public void APointOffElksIsReported()
	{
		var (name, record) = RrkCall.Records().First(r => r.Name == "state/docs-stateDiagram-001");
		var call = new RrkCall(record);
		var (id, route) = call.Recorded.Edges.First(e => e.Value.Points.Count > 2);
		var points = route.Points.ToList();
		points[1] = new LayeredPoint(points[1].X + 1, points[1].Y);
		var edges = call.Recorded.Edges.ToDictionary(e => e.Key, e => e.Key == id ? route with { Points = points } : e.Value);
		var (found, _) = Route(call, call.Recorded with { Edges = edges }, new Stats());
		var own = route.Points[1];
		found.Should().Contain($"{id} point 1 of {points.Count} is ({own.X}, {own.Y}), not ({points[1].X}, {points[1].Y})", name);
	}

	internal static bool IsFlatWithEdges(RrkCall call) =>
		!call.Input.Root.Children.Any(n => n.Children.Count > 0) && call.Fill().IsLayered(0) && call.Input.Edges.Count > 0;

	/// <summary>
	/// Drives the call to <see cref="LayerSweepCrossingMinimizer"/>, routes it and compares it with <paramref name="expected"/>.
	/// Returns the differences and whether the cycle detector drew from two segments or more.
	/// </summary>
	private static (List<string> Problems, bool Drew) Route(RrkCall call, LayeredLayout expected, Stats stats)
	{
		var found = new List<string>();
		var routed = false;
		var drew = false;
		call.Drive(LayoutProcessor.LayerSweepCrossingMinimizer, (_, top) =>
		{
			routed = true;
			drew = Score(call, top, expected, stats, found);
		});
		if (!routed)
			found.Add("no run of ELK Layered");
		return (found, drew);
	}

	/// <summary>The cases of <see cref="ExactFile"/> under the issue lines that end with one of <paramref name="issues"/>, with their issue.</summary>
	internal static Dictionary<string, string> ListedCases(params string[] issues)
	{
		var cases = new Dictionary<string, string>(StringComparer.Ordinal);
		string? under = null;
		foreach (var line in File.ReadLines(Path.Combine(CorpusCheck.RepositoryRoot, "tests", "ReindeerRenderingKernel.Conformance", ExactFile)))
		{
			if (line.Length == 0 || line[0] == '#')
				continue;
			if (line.Contains(' ', StringComparison.Ordinal))
				under = issues.FirstOrDefault(i => line.StartsWith("bug " + i + " ", StringComparison.Ordinal));
			else if (under is not null)
				cases[line] = under;
		}

		return cases;
	}

	private sealed class Stats
	{
		public int Calls;
		public int Failed;
		public int Routes;
		public int Points;
		public int Anchors;
		public int Nodes;
		public int Switched;
		public int Canvases;

		public override string ToString() =>
			$"{Routes} routes, {Points} points, {Anchors} anchors of long-edge dummies, {Nodes} node places along the layers, {Canvases} canvases along the layers, {Switched} label dummies moved by LabelDummySwitcher";
	}

	/// <summary>
	/// Holds the call at ELK's state before P5, routes it, runs the processors after P5 and compares the export with
	/// <paramref name="expected"/>. Returns whether the cycle detector drew from two segments or more.
	/// </summary>
	private static bool Score(RrkCall call, int top, LayeredLayout expected, Stats stats, List<string> problems)
	{
		if (Lay(call, top, problems) is not { } laid)
			return false;
		var (held, layout, drew) = laid;
		stats.Switched += held.Switched;
		foreach (var node in call.Nodes.Skip(1))
		{
			var (recorded, own) = (expected.Nodes[node.Id], layout.Nodes[node.Id]);
			stats.Nodes++;
			var (ownAlong, along) = held.Horizontal ? (own.X, recorded.X) : (own.Y, recorded.Y);
			if (ownAlong != along)
				problems.Add($"node {node.Id} lies at {ownAlong} along the layers, not {along}");
		}

		var (ownRoot, recordedRoot) = (layout.Nodes[call.Input.Root.Id], expected.Nodes[call.Input.Root.Id]);
		var (ownCanvas, canvas) = held.Horizontal ? (ownRoot.Width, recordedRoot.Width) : (ownRoot.Height, recordedRoot.Height);
		stats.Canvases++;
		if (ownCanvas != canvas)
			problems.Add($"the canvas is {ownCanvas} along the layers, not {canvas}");

		foreach (var edge in call.Input.Edges)
		{
			if (edge.Source == edge.Target || !expected.Edges.TryGetValue(edge.Id, out var route) || route.Points.Count < 2)
				continue;
			stats.Routes++;
			var points = layout.Edges[edge.Id].Points;
			if (points.Count != route.Points.Count)
			{
				problems.Add($"{edge.Id} has {points.Count} points, not {route.Points.Count}");
				continue;
			}

			for (var i = 0; i < points.Count; i++)
			{
				stats.Points++;
				if (i > 0 && i < points.Count - 1 && SameRun(held, route.Points[i - 1], route.Points[i]) && SameRun(held, route.Points[i + 1], route.Points[i]))
					stats.Anchors++;
				if (points[i].X != route.Points[i].X || points[i].Y != route.Points[i].Y)
				{
					problems.Add($"{edge.Id} point {i} of {points.Count} is ({points[i].X}, {points[i].Y}), not ({route.Points[i].X}, {route.Points[i].Y})");
					break;
				}
			}
		}

		return drew;
	}

	/// <summary>
	/// Holds the call at ELK's state before P5 with <see cref="RrkHeldRoutes"/>, runs the processors from
	/// <see cref="InnermostNodeMarginCalculator"/> to the export, and returns the held state, the export and whether the
	/// cycle detector drew from two segments or more, or null with a problem where the state cannot be held.
	/// </summary>
	/// <remarks>
	/// <see cref="LabelSideSelector"/> places each label dummy's ports in the dummy, and the dummy then takes the place
	/// across the layers that puts its ports where the recording has its edge, as <c>BKNodePlacer</c> places it.
	/// </remarks>
	internal static (RrkHeldRoutes Held, LayeredLayout Layout, bool Drew)? Lay(RrkCall call, int top, List<string> problems)
	{
		var held = RrkHeldRoutes.Hold(call, top, problems);
		if (held is null)
			return null;
		var scratch = call.Scratch;
		var model = held.Model;
		var lists = model.Lists;

		new InnermostNodeMarginCalculator().Process(model, top);
		new EndLabelPreprocessor().Process(scratch, top);
		PlaceLabelDummies(held);
		var (offsetY, height) = (model.GraphOffsetY[top], model.GraphHeight[top]);
		LayerSizeAndGraphHeightCalculator.Process(model, top);
		(model.GraphOffsetY[top], model.GraphHeight[top]) = (offsetY, height);

		var router = new OrthogonalEdgeRouter(scratch);
		router.Process(model, top, model.GraphRandom(top));
		var drew = router.RoutingGenerator.CycleDetector.Choices > 0;
		LongEdgeJoiner.Process(model, top);
		LabelDummyRemover.Process(model, top);
		new ReversedEdgeRestorer().Process(model, top);
		new GraphTransformer().Process(model, top, GraphTransformerMode.ToInternalLtr);

		var layers = model.Layers(top);
		var layerless = model.LayerlessNodes(top);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
				lists.Add(layerless, lists.Get(nodes, n));
			lists.Clear(nodes);
		}

		for (var n = 0; n < lists.Count(layerless); n++)
			model.SetLayer(lists.Get(layerless, n), -1);
		lists.Clear(layers);
		scratch.Transferrer.ApplyLayout(model, scratch.Graph, top);
		return (held, call.Export(), drew);
	}

	/// <summary>
	/// Runs <see cref="LabelSideSelector"/>, then moves each label dummy across the layers so that its ports, at the place
	/// the selector gave them in the dummy, keep the place <see cref="RrkHeldRoutes"/> held for them. Of the places that
	/// do that, the dummy takes the one that also puts its first label at its recorded place, as the one place
	/// <c>BKNodePlacer</c> gives it puts both there.
	/// </summary>
	/// <remarks>
	/// The graph's offset across the layers is <c>BKNodePlacer</c>'s, which ELK does not log, and the held one can leave
	/// no place that gives a dummy both. Then the offset is tried at each whole number from the held one out to
	/// <see cref="OffsetReach"/> either way, as RrkSizeTests tries it, and the first at which every label dummy has such
	/// a place is taken, with every held port moved to keep its place. Where none is, the held offset stays, and each
	/// dummy takes the place of its ports.
	/// </remarks>
	private static void PlaceLabelDummies(RrkHeldRoutes held)
	{
		var model = held.Model;
		var lists = model.Lists;
		var dummies = new List<(int Node, double Place, double? Label)>();
		for (var node = 0; node < model.NodeCount; node++)
		{
			if (model.TypeOf(node) != NodeType.Label || model.Layer(node) < 0)
				continue;
			var port = lists.Get(model.Ports(node), 0);
			dummies.Add((node, 0.0 + model.NodeY[node] + model.PortY[port] + model.PortAnchorY[port] + held.OffAcross, RecordedLabelAcross(held, node)));
		}

		new LabelSideSelector().Process(model, held.Top);
		var places = new Dictionary<int, double>();
		var offAcross = held.OffAcross;
		for (var k = 0; k <= 2 * OffsetReach; k++)
		{
			var shift = k % 2 == 0 ? k / 2 : -(k + 1) / 2;
			if (!LabelPlaces(model, dummies, offAcross + shift, places))
				continue;
			if (shift != 0)
				MoveOffset(held, offAcross + shift);
			foreach (var (node, place) in places)
				model.NodeY[node] = place;
			return;
		}

		foreach (var (node, place, _) in dummies)
		{
			var port = lists.Get(model.Ports(node), 0);
			var (portY, anchorY) = (model.PortY[port], model.PortAnchorY[port]);
			model.NodeY[node] = RrkCall.Solve(y => 0.0 + y + portY + anchorY + offAcross, place, place - offAcross - portY - anchorY);
		}
	}

	/// <summary>How many whole numbers either way of the held offset <see cref="PlaceLabelDummies"/> tries.</summary>
	private const int OffsetReach = 64;

	/// <summary>How many doubles either way of the first guess <see cref="LabelPlaces"/> tries for a dummy's place.</summary>
	private const int PlaceReach = 16;

	/// <summary>
	/// Fills <paramref name="places"/> with a place for each label dummy that gives both its route and, where the
	/// recording has one, its label at <paramref name="offAcross"/>, and says whether every dummy has one.
	/// </summary>
	private static bool LabelPlaces(RrkModel model, List<(int Node, double Place, double? Label)> dummies, double offAcross, Dictionary<int, double> places)
	{
		places.Clear();
		foreach (var (node, place, label) in dummies)
		{
			var port = model.Lists.Get(model.Ports(node), 0);
			var (portY, anchorY) = (model.PortY[port], model.PortAnchorY[port]);
			var withLabel = label is not null && model.NodeLabelSide(node) != LabelSide.Below;
			var guess = withLabel ? label!.Value - offAcross : place - offAcross - portY - anchorY;
			var found = false;
			for (var step = 0; step <= 2 * PlaceReach && !found; step++)
			{
				var y = Nudge(guess, step);
				if (0.0 + y + portY + anchorY + offAcross != place || (withLabel && y + offAcross != label))
					continue;
				places[node] = y;
				found = true;
			}

			if (!found)
				return false;
		}

		return true;
	}

	/// <summary>
	/// Sets the graph's offset across the layers to <paramref name="offAcross"/> and moves every held port but those of
	/// the label dummies, which take their places after, so that its end keeps its place.
	/// </summary>
	private static void MoveOffset(RrkHeldRoutes held, double offAcross)
	{
		var model = held.Model;
		var old = held.OffAcross;
		foreach (var port in held.Key.Keys)
		{
			if (model.TypeOf(model.PortNode(port)) == NodeType.Label)
				continue;
			var anchorY = model.PortAnchorY[port];
			var nodeY = model.NodeY[model.PortNode(port)];
			var place = 0.0 + nodeY + model.PortY[port] + anchorY + old;
			model.PortY[port] = RrkCall.Solve(y => 0.0 + nodeY + y + anchorY + offAcross, place, place - offAcross - nodeY - anchorY);
		}

		model.GraphOffsetY[held.Top] += offAcross - old;
	}

	/// <summary>The value <paramref name="step"/> places from <paramref name="value"/> in the order 0, 1, -1, 2, -2 and so on, in units in the last place.</summary>
	private static double Nudge(double value, int step)
	{
		var x = value;
		var count = (step + 1) / 2;
		for (var i = 0; i < count; i++)
			x = step % 2 == 1 ? Math.BitIncrement(x) : Math.BitDecrement(x);
		return x;
	}

	/// <summary>The recorded place across the layers of the first label of the label dummy, or null where the recording has none.</summary>
	private static double? RecordedLabelAcross(RrkHeldRoutes held, int labelDummy)
	{
		var model = held.Model;
		var labels = model.RepresentedLabels(labelDummy);
		if (model.Lists.Count(labels) == 0)
			return null;
		var origin = model.EdgeOrigin(model.NodeOriginEdge(labelDummy));
		var index = model.LabelOrigin(model.Lists.Get(labels, 0)) - held.Call.Scratch.Graph.EdgeFirstLabel(origin);
		var input = held.Call.Input.Edges[origin];
		if (!held.Call.Recorded.Edges.TryGetValue(input.Id, out var route) || index < 0 || index >= route.Labels.Count)
			return null;
		var box = route.Labels[index];
		return held.Horizontal ? box.Y : box.X;
	}

	private static bool SameRun(RrkHeldRoutes held, LayeredPoint p, LayeredPoint q) =>
		Math.Abs(held.Across(p) - held.Across(q)) <= 1e-9 * Math.Max(1.0, Math.Abs(held.Across(q)));
}
