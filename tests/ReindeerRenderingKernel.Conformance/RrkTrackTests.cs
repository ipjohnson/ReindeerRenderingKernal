
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The new engine's tracks on every recorded flat ELK call: <see cref="OrthogonalRoutingGenerator"/> must put each
/// edge's vertical segments in ELK's routing slots, and a split segment's horizontal part at ELK's place, with ELK's
/// boxes.
/// </summary>
/// <remarks>
/// The call is laid out by the driver of <see cref="ElkLayered"/> up to <see cref="LayerSweepCrossingMinimizer"/>, which
/// leaves the graph's random source as ELK's P3 does, and <see cref="RrkHeldRoutes"/> holds ELK's state before P5 across
/// the layers. The router runs from the first layer to the last on that random source, as <c>OrthogonalEdgeRouter</c>
/// does, with each layer gap's first routing slot at 0. The x of that slot is solved from the recording, and every
/// vertical segment of the gap must then lie at ELK's x in every bit. Each bend must lie at ELK's y in every bit, a split
/// segment's horizontal part included. <see cref="RrkRouteTests"/> holds the x of the slots to
/// <see cref="OrthogonalEdgeRouter"/>'s. ELK's <c>SelfLoopRouter</c>, which may draw from the source before P5 on a graph
/// with self loops, is not ported. A call whose tracks follow another random state would be listed under the issue of
/// the crossing minimiser, and none is.
/// </remarks>
public sealed class RrkTrackTests
{
	private const int MaxReported = 20;

	/// <summary>The cases whose tracks the router does not give, and their issue.</summary>
	private const string ExactFile = "Fixtures/rrk-exact.txt";

	/// <summary>The issue under which <see cref="ExactFile"/> lists the calls whose tracks follow the random state P3 leaves.</summary>
	private const string TrackIssue = "#721";

	[VerifyTest]
	public void EveryEdgeOfEveryFlatCallRunsInElksTrack()
	{
		var problems = new List<string>();
		var differing = new HashSet<string>(StringComparer.Ordinal);
		var drawing = new HashSet<string>(StringComparer.Ordinal);
		var stats = new Stats();
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (call.Input.Root.Children.Any(n => n.Children.Count > 0))
				continue;
			var graph = call.Fill();
			if (!graph.IsLayered(0) || call.Input.Edges.Count == 0)
				continue;
			stats.Calls++;
			var found = new List<string>();
			var routed = false;
			call.Drive(LayoutProcessor.LayerSweepCrossingMinimizer, (_, top) =>
			{
				routed = true;
				if (Score(call, top, stats, found))
					drawing.Add(name);
			});
			if (!routed)
				found.Add("no run of ELK Layered");
			if (found.Count > 0)
			{
				stats.Failed++;
				differing.Add(name);
				problems.Add($"{name} layout {record.Number}: {string.Join("; ", found.Take(3))}");
			}
		}

		var listed = ListedCases(TrackIssue);
		var unlisted = problems.Where(p => !listed.Contains(p[..p.IndexOf(' ', StringComparison.Ordinal)])).ToList();
		unlisted.AddRange(listed.Except(differing).Order(StringComparer.Ordinal).Select(c => $"{c} is listed in {ExactFile} under {TrackIssue} and runs in ELK's tracks: remove it"));
		unlisted.AddRange(listed.Except(drawing).Order(StringComparer.Ordinal).Select(c => $"{c} is listed in {ExactFile} under {TrackIssue} and draws nothing from the random source"));
		stats.Calls.Should().BeGreaterThan(0);
		stats.Tracks.Should().BeGreaterThan(0);
		stats.Splits.Should().BeGreaterThan(0);
		unlisted.Should().BeEmpty($"{string.Join('\n', unlisted.Take(MaxReported))}\n{stats.Failed} of {stats.Calls} flat calls differ; {stats}");
		(stats.Failed * 100).Should().BeLessThanOrEqualTo(stats.Calls, $"{stats.Failed} of {stats.Calls} flat calls differ");
	}

	/// <summary>The cases of <see cref="ExactFile"/> under the issue line that ends with <paramref name="issue"/>.</summary>
	private static HashSet<string> ListedCases(string issue)
	{
		var cases = new HashSet<string>(StringComparer.Ordinal);
		var under = false;
		foreach (var line in File.ReadLines(Path.Combine(CorpusCheck.RepositoryRoot, "tests", "ReindeerRenderingKernel.Conformance", ExactFile)))
		{
			if (line.Length == 0 || line[0] == '#')
				continue;
			if (line.Contains(' ', StringComparison.Ordinal))
				under = line.StartsWith("bug " + issue + " ", StringComparison.Ordinal);
			else if (under)
				cases.Add(line);
		}

		return cases;
	}

	private sealed class Stats
	{
		public int Calls;
		public int Failed;
		public int Gaps;
		public int Tracks;
		public int Splits;
		public int Random;
		public int Crammed;

		public override string ToString() =>
			$"{Gaps} layer gaps with a track, {Tracks} vertical segments, {Splits} split segments, {Random} calls that drew a segment from several, {Crammed} nodes with a crammed side";
	}

	/// <summary>
	/// Holds the call at ELK's state before P5, routes every layer gap and compares the tracks with the recording.
	/// Returns whether the cycle detector drew from two segments or more.
	/// </summary>
	private static bool Score(RrkCall call, int top, Stats stats, List<string> problems)
	{
		var held = RrkHeldRoutes.Hold(call, top, problems);
		if (held is null)
			return false;
		stats.Crammed += held.Crammed;
		var model = held.Model;
		var lists = model.Lists;
		var horizontal = held.Horizontal;
		var mirrored = held.Mirrored;
		var padding = top * 4;
		var offAcross = held.OffAcross;
		var offAlong = model.GraphOffsetX[top] + model.GraphPadding[padding + (mirrored ? RrkModel.Right : RrkModel.Left)] + 0.0;
		var rootBox = call.Recorded.Nodes[call.Input.Root.Id];
		var alongSize = horizontal ? rootBox.Width : rootBox.Height;
		model.GraphWidth[top] = Solve(
			w => { model.GraphWidth[top] = w; return model.ActualWidth(top); },
			alongSize,
			alongSize - model.GraphPadding[padding + RrkModel.Left] - model.GraphPadding[padding + RrkModel.Right],
			false);
		var mirror = model.GraphWidth[top] - model.GraphOffsetX[top] - model.GraphOffsetX[top];
		double AlongOut(double x) => (mirrored ? mirror - x : x) + offAlong;
		var layerCount = held.LayerCount;

		var generator = new OrthogonalRoutingGenerator(call.Scratch);
		var spacing = model.Spacing(top, SpacingOption.EdgeEdgeBetweenLayers);
		generator.Configure(RoutingDirection.WestToEast, spacing);
		var random = model.GraphRandom(top);
		for (var l = -1; l < layerCount; l++)
		{
			var left = l < 0 ? -1 : held.LayerAt(l);
			var right = l + 1 < layerCount ? held.LayerAt(l + 1) : -1;
			generator.RouteEdges(model, left, right, random, 0.0);
		}

		var drew = generator.CycleDetector.Choices > 0;
		stats.Random += drew ? 1 : 0;

		// Every vertical segment of a gap at the gap's first slot's x plus its slot, and the split parts at ELK's y.
		var tracks = new List<(int Gap, int Slot, double Recorded, string Edge)>();
		foreach (var (origin, list) in held.Pieces)
		{
			var id = call.Input.Edges[origin].Id;
			var points = held.Routes[origin];
			var own = new List<(int Gap, double X, double Y)>();
			foreach (var piece in list)
			{
				var bends = model.BendPoints(piece);
				for (var b = 0; b < lists.Count(bends); b++)
				{
					var point = lists.Get(bends, b);
					own.Add((held.LayerOf(piece), model.PointX[point], model.PointY[point]));
				}

				if (lists.Count(bends) == 4)
					stats.Splits++;
			}

			if (own.Count != points.Count - 2)
			{
				problems.Add($"{id} has {own.Count} bends, not {points.Count - 2}");
				continue;
			}

			for (var b = 0; b < own.Count; b++)
			{
				var recorded = points[b + 1];
				if (own[b].Y + offAcross != held.Across(recorded))
					problems.Add($"{id} bends at {own[b].Y + offAcross} across, not {held.Across(recorded)}");
				if (b % 2 == 0)
					tracks.Add((own[b].Gap, (int)Math.Round(own[b].X / spacing), held.Along(recorded), id));
			}
		}

		foreach (var gap in tracks.GroupBy(t => t.Gap))
		{
			stats.Gaps++;
			var first = gap.First();
			var solved = Solve(s => AlongOut(s + first.Slot * spacing), first.Recorded, mirrored ? mirror - (first.Recorded - offAlong) - first.Slot * spacing : first.Recorded - offAlong - first.Slot * spacing, mirrored);
			var fits = false;
			for (var step = 0; step < 33 && !fits && !double.IsNaN(solved); step++)
			{
				var startPos = Nudge(solved, step);
				fits = gap.All(t => AlongOut(startPos + t.Slot * spacing) == t.Recorded);
			}

			stats.Tracks += gap.Count();
			if (!fits)
			{
				var slots = string.Join(", ", gap.Select(t => $"{t.Edge} in slot {t.Slot} at {t.Recorded}"));
				problems.Add($"the gap after layer {gap.Key} has no first slot that gives {slots}");
			}
		}

		return drew;
	}

	/// <summary>
	/// The double near <paramref name="guess"/> for which <paramref name="f"/>, rising or falling, gives
	/// <paramref name="target"/>, found a step of one unit in the last place at a time, or NaN when there is none.
	/// </summary>
	private static double Solve(Func<double, double> f, double target, double guess, bool decreasing)
	{
		var x = guess;
		for (var step = 0; step < 64; step++)
		{
			var y = f(x);
			if (y == target)
				return x;
			x = (y < target) != decreasing ? Math.BitIncrement(x) : Math.BitDecrement(x);
		}

		return double.NaN;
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
}
