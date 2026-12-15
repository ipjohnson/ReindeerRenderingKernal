namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// <see cref="GreedyCycleBreaker"/> through <see cref="RrkLayout"/>, held to elkjs 0.12.1 on the graphs of
/// <c>Fixtures/elk-greedy.txt</c>: graphs with cycles whose root sets <c>GREEDY</c>, or whose root sets mermaid's
/// <c>DEPTH_FIRST</c> and whose containers leave cycle breaking at ELK's default <c>GREEDY</c>. Every call but those of
/// <see cref="Differing"/> has elkjs's numbers, the whole layout and not only the edges that turn.
/// </summary>
public class RrkGreedyTests
{
	private static readonly string FixturePath = Path.Combine(CorpusCheck.RepositoryRoot, "tests", "ReindeerRenderingKernel.Conformance", "Fixtures", "elk-greedy.txt");

	/// <summary>
	/// The calls whose root has another size than elkjs gives. Each has a <c>SEPARATE_CHILDREN</c> container that holds
	/// an <c>INCLUDE_CHILDREN</c> container, and self loops, and no cycle of two nodes or more, so no edge turns and the
	/// greedy breaker draws nothing. The same graphs with <c>DEPTH_FIRST</c> on every graph differ from elkjs in the same
	/// numbers. Without their self loops, or without the separate run, they have elkjs's numbers.
	/// </summary>
	private static readonly int[] Differing = [60, 69];

	[VerifyTest]
	public void EveryGreedyCallHasElkjssNumbers()
	{
		var records = ElkRecords.Read(FixturePath);
		var differences = new List<string>();
		var differing = new List<int>();
		foreach (var record in records)
		{
			if (ElkLayoutComparer.Exact(ElkGraphs.Run(record.Input), ElkDrawing.Result(record)) is not { } difference)
				continue;
			differing.Add(record.Number);
			if (!Differing.Contains(record.Number))
				differences.Add($"layout {record.Number}: {difference}");
		}

		differences.Should().BeEmpty($"{differences.Count} calls differ:\n{string.Join('\n', differences.Take(20))}");
		VerifyEquivalent(differing.ToArray(), Differing);
		records.Count.Should().Be(90);
	}

	[VerifyTest]
	public void TheGraphsLeaveCycleBreakingAtGreedy()
	{
		var records = ElkRecords.Read(FixturePath);
		var greedyRoots = records.Count(r => r.Input.Options.Any(o => o.Owner == "root" && o.Key == "elk.layered.cycleBreaking.strategy" && o.Value == "GREEDY"));
		var greedyContainers = records.Count(r =>
			r.Input.Options.Any(o => o.Owner == "root" && o.Key == "elk.layered.cycleBreaking.strategy" && o.Value == "DEPTH_FIRST")
			&& r.Input.Nodes.Any(n => n.Parent is not null && r.Input.Nodes.Any(c => c.Parent == n.Id)
				&& !r.Input.Options.Any(o => o.Owner == n.Id && o.Key == "elk.layered.cycleBreaking.strategy")));

		greedyRoots.Should().Be(60);
		greedyContainers.Should().Be(30);
	}
}
