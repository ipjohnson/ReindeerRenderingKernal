using System.Globalization;

namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The new engine on every recorded nested ELK call without a separate run, laid out whole by the driver of
/// <see cref="ElkLayered"/> with <see cref="HierarchicalPortOrthogonalEdgeRouter"/> after P5. Every graph must hold the
/// nodes ELK logs when <see cref="BKNodePlacer"/> reads them, in ELK's order, a dummy by its type and its index in its
/// layer, and the export must equal the recording in every number, the measure "Same numbers". A call that differs may
/// be listed in <c>rrk-exact.txt</c> under the issue of its cause, and none is.
/// </summary>
public sealed class RrkHierarchicalRouteTests
{
	private const int MaxReported = 20;

	private const string ExactFile = "Fixtures/rrk-exact.txt";

	/// <summary>The issue line of <see cref="ExactFile"/> whose cases this test reads.</summary>
	private const string IssueLine = "bug #725, RrkHierarchicalRouteTests: ";

	/// <summary>The three nested calls of #590, with an edge into a note's container.</summary>
	private static readonly string[] NoteCalls =
	[
		"state/e2e-state-diagram-pr-check-should-render-a-state-with-a-note-together-with-another-state",
		"state/e2e-state-diagram-v2-nightly-check-elk-elk-notes-keep-their-layout",
		"state/e2e-state-diagram-v2-nightly-check-v2-should-render-a-state-with-a-note-together-with-another-state",
	];

	[VerifyTest]
	public void EveryNestedCallHasElksOrderAndNumbersButTheListedOnes()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		var problems = new List<string>();
		var differing = new HashSet<string>(StringComparer.Ordinal);
		var calls = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!RrkNestedTests.IsNestedWithoutSeparateRuns(call))
				continue;
			calls++;
			if (!DriveAtElksOrder(call, logs[(name, record.Number)]))
			{
				differing.Add(name);
				problems.Add($"{name} layout {record.Number}: a graph is not in ELK's order when BKNodePlacer reads it");
			}
			else if (RrkImportTests.FirstDifference(call.Export(), call.Recorded) is { } difference)
			{
				differing.Add(name);
				problems.Add($"{name} layout {record.Number}: {difference}");
			}
		}

		var listed = ListedCases();
		var unlisted = problems.Where(p => !listed.Contains(p[..p.IndexOf(' ', StringComparison.Ordinal)])).ToList();
		unlisted.AddRange(listed.Except(differing).Order(StringComparer.Ordinal).Select(c => $"{c} is listed in {ExactFile} and has ELK's numbers: remove it"));

		calls.Should().BeGreaterThan(0);
		unlisted.Should().BeEmpty($"{string.Join('\n', unlisted.Take(MaxReported))}\n{problems.Count} of {calls} nested calls miss ELK's order or numbers");
	}

	[VerifyTest]
	public void TheThreeCallsOf590HaveElksCentreLabelBoxes()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		var problems = new List<string>();
		var labels = 0;
		foreach (var (name, record) in RrkCall.Records().Where(r => NoteCalls.Contains(r.Name)))
		{
			var call = new RrkCall(record);
			RrkNestedTests.IsNestedWithoutSeparateRuns(call).Should().BeTrue(name);
			DriveAtElksOrder(call, logs[(name, record.Number)]).Should().BeTrue(name);
			var layout = call.Export();
			foreach (var (id, route) in call.Recorded.Edges)
			{
				for (var i = 0; i < route.Labels.Count; i++)
				{
					labels++;
					var own = layout.Edges[id].Labels[i];
					if (own != route.Labels[i])
						problems.Add($"{name}: label {i} of {id} is {own}, not {route.Labels[i]}");
				}
			}
		}

		labels.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems)}");
	}

	[VerifyTest]
	public void ANumberOffElksIsReported()
	{
		var name = NoteCalls[0];
		var (_, record) = RrkCall.Records().First(r => r.Name == name);
		var call = new RrkCall(record);
		var (id, route) = call.Recorded.Edges.First(e => e.Value.Labels.Count > 0);
		var labels = route.Labels.ToList();
		var own = labels[0];
		labels[0] = own with { Y = own.Y + 1 };
		var edges = call.Recorded.Edges.ToDictionary(e => e.Key, e => e.Key == id ? route with { Labels = labels } : e.Value);

		DriveAtElksOrder(call, ElkLogs.All().First(l => l.Case == name && l.Number == record.Number)).Should().BeTrue(name);
		RrkImportTests.FirstDifference(call.Export(), call.Recorded with { Edges = edges })
			.Should().Be(string.Create(CultureInfo.InvariantCulture,
				$"label 0 of {id}: ({own.X:R}, {own.Y:R}, {own.Width:R}, {own.Height:R}), not ({own.X:R}, {own.Y + 1:R}, {own.Width:R}, {own.Height:R})"));
	}

	/// <summary>
	/// Lays out the call whole, and says whether every graph holds ELK's nodes in ELK's order when
	/// <see cref="BKNodePlacer"/> reads them.
	/// </summary>
	private static bool DriveAtElksOrder(RrkCall call, ElkLog log)
	{
		var model = call.Scratch.Model;
		var ordered = true;
		call.Scratch.Layered.Observe((graph, processor) =>
		{
			if (processor != LayoutProcessor.BKNodePlacer)
				return;
			var container = model.ParentNode(graph) < 0 ? "root" : call.Nodes[model.GraphOrigin(graph)].Id;
			var placement = log.Tasks.Select(t => t.Placement).FirstOrDefault(p => p is not null && p.Graph == container);
			if (placement is null)
				return;
			var elk = placement.Order.SelectMany(l => l).Select(n => n.ToString());
			if (!RrkHierarchicalPortTests.Order(call, graph).SequenceEqual(elk))
				ordered = false;
		});
		try
		{
			call.Drive(null, (_, _) => { });
		}
		finally
		{
			call.Scratch.Layered.StopObserving();
		}

		return ordered;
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
}
