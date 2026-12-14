
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The new engine's <see cref="BKNodePlacer"/> on every recorded flat ELK call with a node, with the stages before it
/// held at ELK's state as <see cref="RrkAlignmentTests"/> holds them: after the placer and
/// <see cref="LayerSizeAndGraphHeightCalculator"/>, every node's box and every route's end must be at ELK's numbers
/// across the layers, and the graph must be as wide across them as ELK's.
/// </summary>
/// <remarks>
/// The placer sets each node's place across its layer, and the calculator the graph's offset and size across the
/// layers. The place along the layers is <c>OrthogonalEdgeRouter</c>'s, which is not ported yet, so the test compares
/// each number across the layers with <c>==</c> and leaves the numbers along them out. A node's box and a route's end
/// are each found with the sums <see cref="ElkGraphLayoutTransferrer"/> exports them with, after the graph is turned
/// back to its direction.
/// </remarks>
public sealed class RrkPlacementTests
{
	private const int MaxReported = 20;

	/// <summary>The cases the test cannot hold exactly, under the issue of their cause.</summary>
	private const string ExactFile = "Fixtures/rrk-exact.txt";

	/// <summary>The issue line of <see cref="ExactFile"/> whose cases this test reads.</summary>
	private const string IssueLine = "bug #724, RrkPlacementTests: ";

	/// <summary>The flat cases of #602 and #584, whose boxes the current engine misses by a few units.</summary>
	private static readonly string[] HeldCases =
	[
		"flowchart/e2e-flowchart-nightly-check-handdrawn-should-render-a-flowchart-full-of-icons",
		"flowchart/e2e-flowchart-nightly-check-shape-themes-10-connect-all-shapes-with-each-other",
		"flowchart/e2e-flowchart-nightly-check-shape-themes-20-connect-all-shapes-with-each-other",
		"flowchart/e2e-flowchart-nightly-check-shape-themes-30-connect-all-shapes-with-each-other",
		"flowchart/e2e-flowchart-nightly-check-shape-themes-40-connect-all-shapes-with-each-other",
		"flowchart/e2e-flowchart-visual-check-7-should-render-a-flowchart-full-of-icons",
		"state/mermaider-agentdriver-ledger-5",
		"class/e2e-class-diagram-visual-check-dark-theme",
		"class/e2e-class-diagram-visual-check-default-theme",
		"class/e2e-class-diagram-visual-check-forest-theme",
		"class/e2e-class-diagram-visual-check-neutral-theme",
		"class/mermaider-i88-cardinality",
		"class/mermaider-spec-class-cardinality-beside-relation-label",
		"er/e2e-er-diagram-nightly-check-should-render-entities-with-aliases",
		"er/e2e-er-diagram-visual-check-entities-with-aliases-elk-layout",
		"er/e2e-er-diagram-visual-check-entities-with-aliases-handdrawn-look",
		"er/mermaider-db-erd-15-api-search",
	];

	[VerifyTest]
	public void EveryFlatCallHasElksNumbersAcrossTheLayers()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		var problems = new List<string>();
		var differing = new HashSet<string>(StringComparer.Ordinal);
		var stats = new Stats();
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!IsFlatWithANode(call))
				continue;
			stats.Calls++;
			if (!logs.TryGetValue((name, record.Number), out var log))
			{
				problems.Add($"{name} layout {record.Number}: no log");
				continue;
			}

			var found = new List<string>();
			Score(call, log, stats, found);
			if (found.Count > 0)
			{
				stats.Missed++;
				differing.Add(name);
				problems.Add($"{name} layout {record.Number}: {string.Join("; ", found.Take(3))}");
			}
		}

		var listed = ListedCases();
		var unlisted = problems.Where(p => !listed.Contains(p[..p.IndexOf(' ', StringComparison.Ordinal)])).ToList();
		unlisted.AddRange(listed.Except(differing).Order(StringComparer.Ordinal).Select(c => $"{c} is listed in {ExactFile} and has ELK's numbers: remove it"));
		stats.Calls.Should().BeGreaterThan(0);
		stats.Boxes.Should().BeGreaterThan(0);
		stats.Ends.Should().BeGreaterThan(0);
		(stats.Missed * 100).Should().BeLessThanOrEqualTo(stats.Calls, $"{stats.Missed} of {stats.Calls} flat calls miss ELK's numbers, more than 1%");
		unlisted.Should().BeEmpty($"{string.Join('\n', unlisted.Take(MaxReported))}\n{stats.Missed} of {stats.Calls} flat calls miss ELK's numbers; {stats}");
	}

	/// <summary>The cases of <see cref="ExactFile"/> under <see cref="IssueLine"/>: each line without a leading '#' and without a space.</summary>
	private static HashSet<string> ListedCases()
	{
		var cases = new HashSet<string>(StringComparer.Ordinal);
		var under = false;
		foreach (var line in File.ReadLines(Path.Combine(CorpusCheck.RepositoryRoot, "tests", "ReindeerRenderingKernel.Conformance", ExactFile)))
		{
			if (line.Length == 0 || line[0] == '#')
				continue;
			if (line.Contains(' ', StringComparison.Ordinal))
				under = line.StartsWith(IssueLine, StringComparison.Ordinal);
			else if (under)
				cases.Add(line);
		}

		return cases;
	}

	[VerifyTest]
	[Row("flowchart/e2e-flowchart-nightly-check-handdrawn-should-render-a-flowchart-full-of-icons")]
	[Row("flowchart/e2e-flowchart-nightly-check-shape-themes-10-connect-all-shapes-with-each-other")]
	[Row("flowchart/e2e-flowchart-nightly-check-shape-themes-20-connect-all-shapes-with-each-other")]
	[Row("flowchart/e2e-flowchart-nightly-check-shape-themes-30-connect-all-shapes-with-each-other")]
	[Row("flowchart/e2e-flowchart-nightly-check-shape-themes-40-connect-all-shapes-with-each-other")]
	[Row("flowchart/e2e-flowchart-visual-check-7-should-render-a-flowchart-full-of-icons")]
	[Row("state/mermaider-agentdriver-ledger-5")]
	[Row("class/e2e-class-diagram-visual-check-dark-theme")]
	[Row("class/e2e-class-diagram-visual-check-default-theme")]
	[Row("class/e2e-class-diagram-visual-check-forest-theme")]
	[Row("class/e2e-class-diagram-visual-check-neutral-theme")]
	[Row("class/mermaider-i88-cardinality")]
	[Row("class/mermaider-spec-class-cardinality-beside-relation-label")]
	[Row("er/e2e-er-diagram-nightly-check-should-render-entities-with-aliases")]
	[Row("er/e2e-er-diagram-visual-check-entities-with-aliases-elk-layout")]
	[Row("er/e2e-er-diagram-visual-check-entities-with-aliases-handdrawn-look")]
	[Row("er/mermaider-db-erd-15-api-search")]
	public void TheFlatCasesOf602And584HaveElksNumbers(string name)
	{
		HeldCases.Should().Contain(name);
		var type = name[..name.IndexOf('/', StringComparison.Ordinal)];
		var logs = ElkLogs.Read(Path.Combine(ElkLogs.Folder, type + ".txt")).Where(l => l.Case == name).ToDictionary(l => l.Number);
		var records = ElkRecords.ReadLayered(Path.Combine(CorpusCheck.CorpusRoot, name + ".elk.txt"));
		records.Should().NotBeEmpty();
		var problems = new List<string>();
		var stats = new Stats();
		foreach (var record in records)
		{
			var call = new RrkCall(record);
			IsFlatWithANode(call).Should().BeTrue($"{name} layout {record.Number} is flat");
			Score(call, logs[record.Number], stats, problems);
		}

		stats.Boxes.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}");
	}

	private static bool IsFlatWithANode(RrkCall call)
	{
		if (call.Input.Root.Children.Count == 0 || call.Input.Root.Children.Any(n => n.Children.Count > 0))
			return false;
		return call.Fill().IsLayered(0);
	}

	private sealed class Stats
	{
		public readonly RrkAlignmentTests.Stats Held = new();
		public int Calls;
		public int Missed;
		public int Boxes;
		public int Ends;
		public int Balanced;

		public override string ToString() =>
			$"{Boxes} boxes, {Ends} route ends, {Balanced} calls placed by the balanced layout, {Held.LongEdgeDummies} long edge dummies, {Held.LabelDummies} label dummies, {Held.HeldMargins} nodes with margins held for self loops or end labels";
	}

	/// <summary>Holds the call at ELK's state before <c>BKNodePlacer</c>, places it and compares each number across the layers with the recording.</summary>
	private static void Score(RrkCall call, ElkLog log, Stats stats, List<string> problems)
	{
		var scratch = call.Scratch;
		var model = scratch.Model;
		var top = RrkAlignmentTests.Hold(call, log, stats.Held, problems);
		if (top < 0)
			return;

		var placer = scratch.Layered.NodePlacer;
		placer.Process(model, top);
		if (ReferenceEquals(placer.Chosen, placer.Balanced))
			stats.Balanced++;
		LayerSizeAndGraphHeightCalculator.Process(model, top);
		new GraphTransformer().Process(model, top, GraphTransformerMode.ToInternalLtr);

		var direction = model.GraphDirection(top);
		var horizontal = direction is ReindeerRenderingKernel.Direction.Right or ReindeerRenderingKernel.Direction.Left;
		var offset = horizontal ? ElkGraphLayoutTransferrer.OffsetY(model, top) : ElkGraphLayoutTransferrer.OffsetX(model, top);
		var rootBox = call.Recorded.Nodes[call.Input.Root.Id];
		var size = horizontal ? model.ActualHeight(top) : model.ActualWidth(top);
		var recordedSize = horizontal ? rootBox.Height : rootBox.Width;
		if (size != recordedSize)
			problems.Add($"the graph is {size} across the layers, not {recordedSize}");

		foreach (var layer in RrkSizeTests.Items(model, model.Layers(top)))
		{
			foreach (var lnode in RrkSizeTests.Items(model, model.LayerNodes(layer)))
			{
				if (model.NodeOrigin(lnode) < 0)
					continue;
				stats.Boxes++;
				var id = call.Nodes[model.NodeOrigin(lnode)].Id;
				var box = call.Recorded.Nodes[id];
				var across = (horizontal ? model.NodeY[lnode] : model.NodeX[lnode]) + offset;
				var recorded = horizontal ? box.Y : box.X;
				if (across != recorded)
					problems.Add($"{id} is at {across} across the layers, not {recorded}");
				if (model.NodeWidth[lnode] != box.Width || model.NodeHeight[lnode] != box.Height)
					problems.Add($"{id} is {model.NodeWidth[lnode]} by {model.NodeHeight[lnode]}, not {box.Width} by {box.Height}");
				ScoreEnds(call, model, lnode, horizontal, stats, problems);
			}
		}
	}

	/// <summary>Compares the end of each edge at the node's ports across the layers with the recorded end.</summary>
	private static void ScoreEnds(RrkCall call, RrkModel model, int lnode, bool horizontal, Stats stats, List<string> problems)
	{
		var transferrer = call.Scratch.Transferrer;
		foreach (var port in RrkSizeTests.Items(model, model.Ports(lnode)))
		{
			var edge = RrkSizeTests.EdgeOf(model, port);
			var origin = model.EdgeOrigin(edge);
			if (origin < 0 || !call.Recorded.Edges.TryGetValue(call.Input.Edges[origin].Id, out var route) || route.Points.Count < 2)
				continue;
			var atSource = model.Source(edge) == port;
			var point = atSource != model.IsReversed(edge) ? route.Points[0] : route.Points[^1];
			var graph = ElkGraphLayoutTransferrer.CollectingGraph(model, edge);
			double own;
			if (horizontal)
			{
				own = atSource
					? ElkGraphLayoutTransferrer.SourcePointY(model, edge, ElkGraphLayoutTransferrer.OffsetY(model, graph)) + transferrer.EdgeOffsetY(model, edge)
					: ElkGraphLayoutTransferrer.TargetPointY(model, edge) + transferrer.EdgeOffsetY(model, edge);
			}
			else
			{
				own = atSource
					? ElkGraphLayoutTransferrer.SourcePointX(model, edge, ElkGraphLayoutTransferrer.OffsetX(model, graph)) + transferrer.EdgeOffsetX(model, edge)
					: ElkGraphLayoutTransferrer.TargetPointX(model, edge) + transferrer.EdgeOffsetX(model, edge);
			}

			stats.Ends++;
			var recorded = horizontal ? point.Y : point.X;
			if (own != recorded)
				problems.Add($"{call.Input.Edges[origin].Id} has its end at {own} across the layers, not {recorded}");
		}
	}
}
