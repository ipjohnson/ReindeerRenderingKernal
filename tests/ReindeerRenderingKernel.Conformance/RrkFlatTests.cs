
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The new engine assembled on every recorded flat ELK call without a self loop: <see cref="LayeredLayoutProvider"/>
/// lays out each run from ELK's input with every processor the driver runs and no stage held at ELK's state, and the
/// export must equal the recording in every number, the measure "Same numbers".
/// </summary>
/// <remarks>
/// The test reads no lines of <c>rrk-exact.txt</c>: every such call has ELK's numbers, and the test fails on a call
/// that differs. <see cref="RrkSelfLoopTests"/> holds the calls with a self loop to the same measure, and
/// <see cref="RrkNestedTests"/> and <see cref="RrkSeparateTests"/> the calls with a container.
/// </remarks>
public sealed class RrkFlatTests
{
	private const int MaxReported = 20;

	[VerifyTest]
	public void EveryFlatCallWithoutASelfLoopHasElksNumbers()
	{
		var problems = new List<string>();
		var calls = 0;
		var withEdges = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!IsFlatWithoutSelfLoops(call))
				continue;
			calls++;
			withEdges += call.Input.Edges.Count > 0 ? 1 : 0;
			if (Difference(call, call.Recorded) is { } difference)
				problems.Add($"{name} layout {record.Number}: {difference}");
		}

		calls.Should().BeGreaterThan(0);
		withEdges.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} of {calls} flat calls without a self loop miss ELK's numbers, {withEdges} of them with edges");
	}

	[VerifyTest]
	public void ANumberOffElksIsReported()
	{
		var name = "flowchart/e2e-flowchart-nightly-check-8292-elk-edge-label-jog";
		var (_, record) = RrkCall.Records().First(r => r.Name == name);
		var call = new RrkCall(record);
		IsFlatWithoutSelfLoops(call).Should().BeTrue(name);
		var (id, route) = call.Recorded.Edges.First(e => e.Value.Points.Count > 2);
		var points = route.Points.ToList();
		var own = points[1];
		points[1] = own with { X = own.X + 1 };
		var edges = call.Recorded.Edges.ToDictionary(e => e.Key, e => e.Key == id ? route with { Points = points } : e.Value);

		Difference(call, call.Recorded with { Edges = edges }).Should().Be($"point 1 of {id} is ({own.X}, {own.Y}), not ({own.X + 1}, {own.Y})", name);
	}

	/// <summary>Whether the call has no container and no self loop, and its root is laid out by ELK Layered.</summary>
	internal static bool IsFlatWithoutSelfLoops(RrkCall call) =>
		!call.Input.Root.Children.Any(n => n.Children.Count > 0)
		&& !call.Input.Edges.Any(e => e.Source == e.Target)
		&& call.Fill().IsLayered(0);

	/// <summary>Lays out the call with the new engine's driver and names the first number in which its export differs from <paramref name="expected"/>.</summary>
	private static string? Difference(RrkCall call, LayeredLayout expected)
	{
		call.Drive(null, (_, _) => { });
		return RrkImportTests.FirstDifference(call.Export(), expected);
	}
}
