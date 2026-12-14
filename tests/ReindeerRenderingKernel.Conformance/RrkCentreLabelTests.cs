
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The new engine's centre labels on every recorded flat ELK call with one: <see cref="LabelDummySwitcher"/>,
/// <see cref="LabelSideSelector"/> and <see cref="LabelDummyRemover"/> must give every centre label's box exactly, with
/// ELK's routes.
/// </summary>
/// <remarks>
/// The state before P5 is held as <see cref="RrkRouteTests"/> holds it, and <see cref="RrkRouteTests.Lay"/> runs the
/// processors from <see cref="InnermostNodeMarginCalculator"/> to the export. <see cref="LabelDummySwitcher"/> picks
/// each label dummy's layer from the driver's layers, and the test fails where the recorded label does not lie in it.
/// <see cref="LabelSideSelector"/> sizes the dummy and places its ports, the router places it along the layers, and
/// <see cref="LabelDummyRemover"/> places its labels from its box. The calls whose routes RrkRouteTests lists in
/// <see cref="ExactFile"/> do not have ELK's routes, and are left out: a processor that is not built yet widens a
/// node's margins along the layers there, or ELK's random state splits another segment, and the labels follow.
/// </remarks>
public sealed class RrkCentreLabelTests
{
	private const int MaxReported = 20;

	private const string ExactFile = "Fixtures/rrk-exact.txt";

	/// <summary>
	/// The issue line of <see cref="ExactFile"/> above the calls whose label dummy no offset of the graph gives one place
	/// for both its route and its label, as <see cref="RrkRouteTests.Lay"/> tries them.
	/// </summary>
	private const string RoundedLine = "bug #720 a centre label across the layers ";

	/// <summary>How far a listed call's label may be from the recorded one across the layers, in units in the last place.</summary>
	private const int RoundingUlps = 16;

	[VerifyTest]
	public void EveryCentreLabelBoxOfEveryFlatCallIsElks()
	{
		var problems = new List<string>();
		var rounded = new HashSet<string>(StringComparer.Ordinal);
		var failed = new HashSet<string>(StringComparer.Ordinal);
		var stats = new Stats();
		var withoutElksRoutes = RrkRouteTests.ListedCases(RrkRouteTests.RandomIssue, RrkRouteTests.SelfLoopIssue);
		var listed = ListedRoundedCases();
		foreach (var (name, record) in RrkCall.Records())
		{
			if (withoutElksRoutes.ContainsKey(name))
				continue;
			var call = new RrkCall(record);
			if (!RrkRouteTests.IsFlatWithEdges(call) || !HasCentreLabel(call))
				continue;
			stats.Calls++;
			var (found, roundedLabels) = Check(call, call.Recorded, stats, listed.Contains(name));
			if (roundedLabels > 0)
				rounded.Add(name);
			if (found.Count == 0)
				continue;
			stats.Failed++;
			failed.Add(name);
			problems.Add($"{name} layout {record.Number}: {string.Join("; ", found.Take(3))}");
		}

		problems.AddRange(listed.Except(rounded).Except(failed).Order(StringComparer.Ordinal).Select(c => $"{c} is listed in {ExactFile} under \"{RoundedLine}\" and has every centre label exactly: remove it"));
		stats.Calls.Should().BeGreaterThan(0);
		stats.Switched.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{stats.Failed} of {stats.Calls} flat calls with a centre label differ, {rounded.Count} held to their rounding; {stats}");
	}

	[VerifyTest]
	public void ALabelOffElksIsReported()
	{
		var name = "flowchart/e2e-flowchart-nightly-check-8292-elk-edge-label-jog";
		var (_, record) = RrkCall.Records().First(r => r.Name == name);
		var call = new RrkCall(record);
		var edge = call.Input.Edges.First(e => e.Labels.Any(l => l.Placement == LabelPlacement.Center && l.Width > 0));
		var index = Array.FindIndex(edge.Labels, l => l.Placement == LabelPlacement.Center && l.Width > 0);
		var route = call.Recorded.Edges[edge.Id];
		var labels = route.Labels.ToList();
		var own = labels[index];
		labels[index] = own with { Y = own.Y + 5 };
		var edges = call.Recorded.Edges.ToDictionary(e => e.Key, e => e.Key == edge.Id ? route with { Labels = labels } : e.Value);
		var (found, _) = Check(call, call.Recorded with { Edges = edges }, new Stats(), false);
		found.Should().Contain($"{edge.Id} label {index} is ({own.X}, {own.Y}, {own.Width}, {own.Height}), not ({own.X}, {own.Y + 5}, {own.Width}, {own.Height})", name);
	}

	private static bool HasCentreLabel(RrkCall call) =>
		call.Input.Edges.Any(e => e.Source != e.Target && e.Labels.Any(l => l.Placement == LabelPlacement.Center));

	/// <summary>
	/// Drives the call to <see cref="LayerSweepCrossingMinimizer"/>, holds and lays it out, and compares its centre label boxes
	/// with <paramref name="expected"/>. Returns the differences and the number of labels held only to their rounding.
	/// </summary>
	private static (List<string> Problems, int Rounded) Check(RrkCall call, LayeredLayout expected, Stats stats, bool listed)
	{
		var found = new List<string>();
		var rounded = 0;
		var routed = false;
		call.Drive(LayoutProcessor.LayerSweepCrossingMinimizer, (_, top) =>
		{
			routed = true;
			if (RrkRouteTests.Lay(call, top, found) is not { } laid)
				return;
			stats.Switched += laid.Held.Switched;
			rounded += Compare(call, expected, laid.Layout, laid.Held.Horizontal, listed, stats, found);
		});
		if (!routed)
			found.Add("no run of ELK Layered");
		return (found, rounded);
	}

	/// <summary>
	/// Compares each centre label's box with the recorded one, exactly, or for a <paramref name="listed"/> call across the
	/// layers to within <see cref="RoundingUlps"/>. Returns the number of labels that differ only within that rounding.
	/// </summary>
	private static int Compare(RrkCall call, LayeredLayout expected, LayeredLayout layout, bool horizontal, bool listed, Stats stats, List<string> problems)
	{
		var rounded = 0;
		foreach (var edge in call.Input.Edges)
		{
			if (edge.Source == edge.Target || !expected.Edges.TryGetValue(edge.Id, out var route))
				continue;
			var own = layout.Edges[edge.Id].Labels;
			for (var i = 0; i < edge.Labels.Length; i++)
			{
				if (edge.Labels[i].Placement != LabelPlacement.Center)
					continue;
				if (route.Labels.Count != edge.Labels.Length || own.Count != edge.Labels.Length)
				{
					problems.Add($"{edge.Id} has {own.Count} label boxes, and the recording {route.Labels.Count}, of {edge.Labels.Length} labels");
					break;
				}

				stats.Labels++;
				var (a, b) = (own[i], route.Labels[i]);
				if (a.X == b.X && a.Y == b.Y && a.Width == b.Width && a.Height == b.Height)
					continue;
				var (ownAcross, across) = horizontal ? (a.Y, b.Y) : (a.X, b.X);
				var alongEqual = horizontal ? a.X == b.X : a.Y == b.Y;
				if (listed && alongEqual && a.Width == b.Width && a.Height == b.Height && WithinRounding(ownAcross, across))
				{
					rounded++;
					continue;
				}

				problems.Add($"{edge.Id} label {i} is ({a.X}, {a.Y}, {a.Width}, {a.Height}), not ({b.X}, {b.Y}, {b.Width}, {b.Height})");
			}
		}

		return rounded;
	}

	private static bool WithinRounding(double own, double recorded)
	{
		var x = recorded;
		var y = recorded;
		for (var i = 0; i < RoundingUlps; i++)
		{
			(x, y) = (Math.BitDecrement(x), Math.BitIncrement(y));
			if (own == x || own == y)
				return true;
		}

		return false;
	}

	/// <summary>The cases of <see cref="ExactFile"/> under the issue line that starts with <see cref="RoundedLine"/>.</summary>
	private static HashSet<string> ListedRoundedCases()
	{
		var cases = new HashSet<string>(StringComparer.Ordinal);
		var under = false;
		foreach (var line in File.ReadLines(Path.Combine(CorpusCheck.RepositoryRoot, "tests", "ReindeerRenderingKernel.Conformance", ExactFile)))
		{
			if (line.Length == 0 || line[0] == '#')
				continue;
			if (line.Contains(' ', StringComparison.Ordinal))
				under = line.StartsWith(RoundedLine, StringComparison.Ordinal);
			else if (under)
				cases.Add(line);
		}

		return cases;
	}

	private sealed class Stats
	{
		public int Calls;
		public int Failed;
		public int Labels;
		public int Switched;

		public override string ToString() => $"{Labels} centre labels, {Switched} label dummies moved by LabelDummySwitcher";
	}
}
