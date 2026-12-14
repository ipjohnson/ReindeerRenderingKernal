
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The new engine's <see cref="BoxLayoutProvider"/> on every recorded ELK call with a node whose algorithm is
/// <c>elk.box</c>: the call's runs laid out in ELK's order from ELK's input, the box runs and the layered runs round
/// them, must equal the recording in every number, the measure "Same numbers".
/// </summary>
public sealed class RrkBoxTests
{
	private static readonly string[] Expected =
	[
		"flowchart/e2e-flowchart-nightly-check-elk-container-algorithms-elk-box-layout-with-edges",
		"flowchart/e2e-flowchart-nightly-check-elk-container-algorithms-elk-subgraph-with-box-algorithm",
	];

	[VerifyTest]
	public void EveryCallWithABoxRunHasElksNumbers()
	{
		var problems = new List<string>();
		var names = new List<string>();
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!HasBoxRun(call))
				continue;
			names.Add(name);
			if (Difference(call, call.Recorded) is { } difference)
				problems.Add($"{name} layout {record.Number}: {difference}");
		}

		VerifyEquivalent(names.ToHashSet(), Expected.ToHashSet());
		problems.Should().BeEmpty($"{string.Join('\n', problems)}");
	}

	[VerifyTest]
	public void ANumberOffElksIsReported()
	{
		var (_, record) = RrkCall.Records().First(r => r.Name == Expected[0]);
		var call = new RrkCall(record);
		var own = call.Recorded.Nodes["B"];
		var nodes = call.Recorded.Nodes.ToDictionary(n => n.Key, n => n.Key == "B" ? own with { Y = own.Y + 1 } : n.Value);

		Difference(call, call.Recorded with { Nodes = nodes }).Should().Be("B: (15, 75, 152, 45), not (15, 76, 152, 45)");
	}

	private static bool HasBoxRun(RrkCall call)
	{
		var graph = call.Fill();
		for (var node = 0; node < graph.NodeCount; node++)
		{
			if (graph.IsBox(node) && graph.HasChildren(node))
				return true;
		}

		return false;
	}

	/// <summary>Lays out the call's runs and names the first number in which its export differs from <paramref name="expected"/>.</summary>
	private static string? Difference(RrkCall call, LayeredLayout expected)
	{
		call.Drive(null, (_, _) => { });
		return RrkImportTests.FirstDifference(call.Export(), expected);
	}
}
