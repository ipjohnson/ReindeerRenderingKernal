
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// Self loops on every recorded ELK call with a self loop: the new engine lays out each run from ELK's input with every
/// processor the driver runs. Each end of each self loop must be on the side of its node where ELK's route starts or
/// ends, at ELK's place along that side, and the export of every call must have ELK's numbers.
/// </summary>
/// <remarks>
/// The place along the side is the port's position and anchor within its node, which <c>LabelAndNodeSizeProcessor</c>
/// gives each port from the node's ports in their order, so it holds the order. It is compared with the recorded end less
/// the recorded node's corner, to within <see cref="Tolerance"/>, because ELK adds the node's place and the port's in
/// turn.
/// </remarks>
public sealed class RrkSelfLoopTests
{
	private const int MaxReported = 20;
	private const double Tolerance = 1e-9;

	/// <summary>The cases whose numbers the new engine does not give, and their issues.</summary>
	private const string ExactFile = "Fixtures/rrk-exact.txt";

	/// <summary>The issue line of <see cref="ExactFile"/> whose cases <see cref="EveryCallWithASelfLoopHasElksNumbers"/> reads.</summary>
	private const string IssueLine = "bug #725, RrkSelfLoopTests: ";

	[VerifyTest]
	public void EverySelfLoopHasElksSidesAndPortOrder()
	{
		var problems = new List<string>();
		var calls = 0;
		var ends = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!HasSelfLoops(call))
				continue;
			calls++;
			var seen = Differences(call, call.Recorded, problems, $"{name} layout {record.Number}");
			seen.Should().BeGreaterThan(0, name);
			ends += seen;
		}

		calls.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} of {ends} self loop ends on {calls} calls miss ELK's side or place");
	}

	/// <summary>
	/// Every recorded call with a self loop whose root ELK Layered lays out must equal its recording in every number, the
	/// measure "Same numbers": its boxes, the routes of its self loops and the boxes of their labels among them. Only a
	/// nested call that <see cref="ExactFile"/> lists under <see cref="IssueLine"/> may differ, and none is listed.
	/// </summary>
	[VerifyTest]
	public void EveryCallWithASelfLoopHasElksNumbers()
	{
		var listed = ListedCases();
		var problems = new List<string>();
		var differing = new HashSet<string>(StringComparer.Ordinal);
		var calls = 0;
		var flat = 0;
		var loops = 0;
		var labels = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!HasSelfLoops(call))
				continue;
			calls++;
			flat += IsFlatWithSelfLoops(call) ? 1 : 0;
			foreach (var edge in call.Input.Edges.Where(e => e.Source == e.Target))
			{
				loops++;
				labels += edge.Labels.Length;
			}

			if (Difference(call, call.Recorded) is not { } difference)
				continue;
			differing.Add(name);
			if (!listed.Contains(name) || IsFlatWithSelfLoops(call))
				problems.Add($"{name} layout {record.Number}: {difference}");
		}

		problems.AddRange(listed.Except(differing).Order(StringComparer.Ordinal).Select(c => $"{c} is listed in {ExactFile} under {IssueLine.TrimEnd()} and has ELK's numbers: remove it"));
		calls.Should().BeGreaterThan(flat);
		flat.Should().BeGreaterThan(0);
		labels.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{differing.Count} of {calls} calls with a self loop miss ELK's numbers, {flat} of them flat, with {loops} self loops and {labels} labels of self loops");
	}

	[VerifyTest]
	public void ASelfLoopLabelOffElksIsReported()
	{
		var name = "state/mermaider-compat-state-multiple-self-loops";
		var (_, record) = RrkCall.Records().First(r => r.Name == name);
		var call = new RrkCall(record);
		IsFlatWithSelfLoops(call).Should().BeTrue(name);
		var (id, route) = call.Recorded.Edges.First(e => call.Input.Edges.Single(i => i.Id == e.Key) is var edge && edge.Source == edge.Target && e.Value.Labels.Count > 0);
		var labels = route.Labels.ToList();
		var own = labels[0];
		labels[0] = own with { Y = own.Y + 1 };
		var edges = call.Recorded.Edges.ToDictionary(e => e.Key, e => e.Key == id ? route with { Labels = labels } : e.Value);

		var difference = Difference(call, call.Recorded with { Edges = edges });
		NotNull(difference);
		difference.Should().StartWith($"label 0 of {id}: ", name);
	}

	[VerifyTest]
	public void AnEndOnAnotherSideIsReported()
	{
		var name = "state/mermaider-compat-state-multiple-self-loops";
		var (_, record) = RrkCall.Records().First(r => r.Name == name);
		var call = new RrkCall(record);
		IsFlatWithSelfLoops(call).Should().BeTrue(name);
		var (id, route) = call.Recorded.Edges.First(e => call.Input.Edges.Single(i => i.Id == e.Key) is var edge && edge.Source == edge.Target);
		var points = route.Points.ToList();
		var box = call.Recorded.Nodes[call.Input.Edges.Single(e => e.Id == id).Source];
		points[0] = points[0] with { X = box.X + box.Width };
		var edges = call.Recorded.Edges.ToDictionary(e => e.Key, e => e.Key == id ? route with { Points = points } : e.Value);

		var problems = new List<string>();
		Differences(call, call.Recorded with { Edges = edges }, problems, name);
		problems.Should().HaveCount(1, string.Join('\n', problems));
		problems[0].Should().Contain($"the source of {id} is on the side West, not East");
	}

	/// <summary>Lays out the call with the new engine's driver and names the first number in which its export differs from <paramref name="expected"/>.</summary>
	private static string? Difference(RrkCall call, LayeredLayout expected)
	{
		call.Drive(null, (_, _) => { });
		return RrkImportTests.FirstDifference(call.Export(), expected);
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

	/// <summary>Whether the call has a self loop and its root is laid out by ELK Layered.</summary>
	private static bool HasSelfLoops(RrkCall call) => call.Input.Edges.Any(e => e.Source == e.Target) && call.Fill().IsLayered(0);

	/// <summary>Whether the call has no container and a self loop, and its root is laid out by ELK Layered.</summary>
	private static bool IsFlatWithSelfLoops(RrkCall call) =>
		!call.Input.Root.Children.Any(n => n.Children.Count > 0)
		&& call.Input.Edges.Any(e => e.Source == e.Target)
		&& call.Fill().IsLayered(0);

	/// <summary>
	/// Lays out the call with the new engine's driver, adds a line to <paramref name="problems"/> for each end of a self
	/// loop that differs from <paramref name="expected"/>, and returns the number of ends it compared.
	/// </summary>
	private static int Differences(RrkCall call, LayeredLayout expected, List<string> problems, string label)
	{
		var compared = 0;
		call.Drive(null, (_, _) =>
		{
			var model = call.Scratch.Model;
			var slEdges = model.SelfLoopEdges;
			for (var slEdge = 0; slEdge < slEdges.Count; slEdge++)
			{
				var lEdge = slEdges.LEdge(slEdge);
				var id = call.Input.Edges[model.EdgeOrigin(lEdge)].Id;
				var points = expected.Edges[id].Points;
				var slPorts = model.SelfLoopPorts;
				Compare(call, model, slPorts.LPort(slEdges.SLSource(slEdge)), points[0], $"the source of {id}", expected, problems, label);
				Compare(call, model, slPorts.LPort(slEdges.SLTarget(slEdge)), points[^1], $"the target of {id}", expected, problems, label);
				compared += 2;
			}
		});
		return compared;
	}

	private static void Compare(RrkCall call, RrkModel model, int port, LayeredPoint end, string what, LayeredLayout expected, List<string> problems, string label)
	{
		var node = model.PortNode(port);
		if (node < 0)
		{
			problems.Add($"{label}: {what} is on no node");
			return;
		}

		var box = expected.Nodes[call.Nodes[model.NodeOrigin(node)].Id];
		var (x, y) = (end.X - box.X, end.Y - box.Y);
		var side = Near(x, 0) ? PortSide.West : Near(x, box.Width) ? PortSide.East : Near(y, 0) ? PortSide.North : Near(y, box.Height) ? PortSide.South : PortSide.Undefined;
		var (ownX, ownY) = (model.PortX[port] + model.PortAnchorX[port], model.PortY[port] + model.PortAnchorY[port]);
		if (model.Side(port) != side)
			problems.Add($"{label}: {what} is on the side {model.Side(port)}, not {side}");
		else if (!Near(ownX, x) || !Near(ownY, y))
			problems.Add($"{label}: {what} is at ({ownX}, {ownY}) in its node, not ({x}, {y})");
	}

	private static bool Near(double value, double expected) => Math.Abs(value - expected) <= Tolerance * Math.Max(1, Math.Abs(expected));
}
