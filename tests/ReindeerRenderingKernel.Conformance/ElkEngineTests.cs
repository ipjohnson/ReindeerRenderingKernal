namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The layered engine, the port of ELK, on every recorded layered call, third-party cases included, as
/// <see cref="ElkBaseline.RunEngine"/> scores it: "Same numbers" on 90% of the calls, as the owner decided on
/// 2026-12-12, and every case that differs listed under its issue. <c>Fixtures/rrk-exact.txt</c> lists the cases
/// without "Same numbers" under its issue lines that name this test, and <c>Fixtures/elk-order.txt</c>,
/// <c>elk-layers-and-bends.txt</c> and <c>elk-placement.txt</c> the cases whose order, layers, routes or boxes differ.
/// Each test fails on a case that differs and is not listed, and on a listed case that no longer differs.
/// </summary>
public class ElkEngineTests
{
	/// <summary>The share of the layered calls the engine must give ELK's numbers on.</summary>
	private const double Target = 0.90;

	/// <summary>The words after the issue of an issue line of <c>rrk-exact.txt</c> whose cases this test reads.</summary>
	private const string IssueLineTest = ", ElkEngineTests: ";

	private static readonly Lazy<List<CaseScore>> Scores = new(() => ElkBaseline.RunEngine(CorpusCheck.CorpusRoot, thirdParty: true));

	private static string Fixture(string name) => Path.Combine(CorpusCheck.RepositoryRoot, "tests", "ReindeerRenderingKernel.Conformance", "Fixtures", name);

	[VerifyTest]
	public void TheEngineHasElksNumbersOnNinetyPercentOfTheLayeredCalls()
	{
		var scores = Scores.Value;
		var calls = scores.Sum(c => c.Calls);
		var exact = scores.Sum(c => c.SameNumbers);
		var share = calls == 0 ? 0 : (double)exact / calls;
		var shares = string.Join('\n', scores.GroupBy(c => c.Type).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g =>
			$"{g.Key}: {g.Sum(c => c.SameNumbers)} of {g.Sum(c => c.Calls)} calls, {g.Count(c => c.Score.SameNumbers)} of {g.Count()} cases"));

		calls.Should().BeGreaterThan(0);
		share.Should().BeGreaterThanOrEqualTo(Target, $"{exact} of {calls} calls have ELK's numbers\n{shares}");
	}

	[VerifyTest]
	public void EveryCaseWithoutElksNumbersIsListedUnderItsIssue()
	{
		var listed = new HashSet<string>(StringComparer.Ordinal);
		var under = false;
		foreach (var line in File.ReadLines(Fixture("rrk-exact.txt")))
		{
			if (line.Length == 0 || line[0] == '#')
				continue;
			if (line.Contains(' ', StringComparison.Ordinal))
				under = line.Contains(IssueLineTest, StringComparison.Ordinal);
			else if (under)
				listed.Add(line);
		}

		var problems = Problems(
			Scores.Value.Where(c => !c.Score.SameNumbers).Select(c => (c.Case, Why: c.Error ?? c.Score.BoxFailure ?? c.Score.BendFailure ?? "")),
			listed,
			"rrk-exact.txt");
		problems.Should().BeEmpty($"{string.Join('\n', problems)}");
	}

	/// <summary>Every case whose order differs from ELK's is listed in <c>Fixtures/elk-order.txt</c>, and every listed case differs.</summary>
	[VerifyTest]
	public void EveryOrderDifferenceIsListed()
	{
		var problems = Problems(
			Scores.Value.Where(c => !c.Score.SameOrder).Select(c => (c.Case, Why: c.Score.OrderFailure!)),
			Cases("elk-order.txt"),
			"elk-order.txt");
		problems.Should().BeEmpty($"{string.Join('\n', problems)}");
	}

	/// <summary>
	/// Every case whose layers differ from ELK's is a line <c>layers</c> of <c>Fixtures/elk-layers-and-bends.txt</c>, and
	/// every case with a route whose points are not ELK's a line <c>bends</c>, and every listed line differs.
	/// </summary>
	[VerifyTest]
	public void EveryLayerAndRouteDifferenceIsListed()
	{
		var scores = Scores.Value;
		var differences = scores.Where(c => !c.Score.SameLayers).Select(c => ($"layers\t{c.Case}", Why: c.Score.LayerFailure!))
			.Concat(scores.Where(c => !c.Score.SameBends).Select(c => ($"bends\t{c.Case}", Why: c.Score.BendFailure!)));
		var listed = File.ReadLines(Fixture("elk-layers-and-bends.txt"))
			.Where(l => l.Length > 0 && l[0] != '#' && l.Contains('\t', StringComparison.Ordinal))
			.ToHashSet(StringComparer.Ordinal);
		var problems = Problems(differences, listed, "elk-layers-and-bends.txt");
		problems.Should().BeEmpty($"{string.Join('\n', problems)}");
	}

	/// <summary>Every case with a node or label box that is not ELK's is listed in <c>Fixtures/elk-placement.txt</c>, and every listed case differs.</summary>
	[VerifyTest]
	public void EveryPlacementDifferenceIsListed()
	{
		var problems = Problems(
			Scores.Value.Where(c => !c.Score.BoxesOverlap).Select(c => (c.Case, Why: c.Score.BoxFailure!)),
			Cases("elk-placement.txt"),
			"elk-placement.txt");
		problems.Should().BeEmpty($"{string.Join('\n', problems)}");
	}

	[VerifyTest]
	public void TheEngineIsScoredBySameNumbers()
	{
		Scores.Value.Where(c => c.Error is null).Should().OnlyContain(c => c.Score.Exact);
	}

	/// <summary>The lines of a list without a leading <c>#</c> and without a space: the cases under its issue lines.</summary>
	private static HashSet<string> Cases(string list) =>
		[.. File.ReadLines(Fixture(list)).Where(l => l.Length > 0 && l[0] != '#' && !l.Contains(' ', StringComparison.Ordinal))];

	private static List<string> Problems(IEnumerable<(string Line, string Why)> differences, HashSet<string> listed, string list)
	{
		var found = differences.ToList();
		var differing = found.Select(d => d.Line).ToHashSet(StringComparer.Ordinal);
		return
		[
			.. found.Where(d => !listed.Contains(d.Line)).Select(d => $"{d.Line} differs and {list} does not list it: {d.Why}"),
			.. listed.Where(l => !differing.Contains(l)).Select(l => $"{l} is listed in {list} and no longer differs"),
		];
	}
}
