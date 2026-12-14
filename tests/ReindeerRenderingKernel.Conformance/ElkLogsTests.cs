namespace ReindeerRenderingKernel.Conformance;

/// <summary>Reads every file of <c>Fixtures/elk-logs</c> with <see cref="ElkLogs"/> and holds it to the recordings.</summary>
public class ElkLogsTests
{
	private const int MaxReported = 20;

	private static readonly string[] Alignments = ["RIGHTDOWN", "RIGHTUP", "LEFTDOWN", "LEFTUP"];

	[VerifyTest]
	public void EveryRecordedCallHasItsLogWithTheRootsOrdersAndTheFourLayouts()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		var problems = new List<string>();
		var calls = 0;
		var placed = 0;
		foreach (var file in ElkRecords.Files(CorpusCheck.CorpusRoot, thirdParty: true))
		{
			var name = file[..^".elk.txt".Length];
			foreach (var record in ElkRecords.Read(Path.Combine(CorpusCheck.CorpusRoot, file)))
			{
				calls++;
				if (!logs.Remove((name, record.Number), out var log))
				{
					problems.Add($"{name} layout {record.Number}: no log");
					continue;
				}

				var found = Check(record, log).ToList();
				problems.AddRange(found.Select(p => $"{name} layout {record.Number}: {p}"));
				if (found.Count == 0 && log.Fixed.Count > 0)
				{
					placed++;
				}
			}
		}

		problems.AddRange(logs.Keys.Select(k => $"{k.Case} layout {k.Number}: a log without a recording"));
		calls.Should().BeGreaterThan(0);
		placed.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} problems");
	}

	[VerifyTest]
	public void ParsesEachKindOfLine()
	{
		string[] lines =
		[
			"# ELK's progress log on the recorded ELK calls. Refresh with: mise run elk-logs",
			"case\tflowchart/a\\sb",
			"layout\t1",
			"task\t0\tRecursive Graph Layout",
			"task\t1\tLayered layout",
			"module\t0\torg.eclipse.elk.alg.layered.intermediate.GraphTransformer",
			"task\t2\tSort By Input Model NODES_AND_EDGES",
			"sorted-ports\troot\tA\\sB\t0 >> 1 (long_edge)1\t1",
			"sorted\troot\t0\tA\\sB \\(x)",
			"sorted\troot\t1\t(long_edge)0 C",
			"task\t2\tBrandes & Koepf node placement",
			"bk-size\troot\tRIGHTDOWN\t127.79869689941407",
			"bk-size\troot\tRIGHTUP\t140",
			"bk-feasible\troot\tBALANCED\ttrue",
			"bk-chosen\troot\tBALANCED",
			"bk-order\troot\t0\tA\\sB \\(x)",
			"bk-order\troot\t1\t(long_edge)0 C",
			"task\t2\tBrandes & Koepf node placement",
			"bk-size\tC\tRIGHTDOWN\t1",
			"bk-chosen\tC\tBALANCED",
			"bk-order\tC\t\t(external_port)0 D",
			"task\t2\tBrandes & Koepf node placement",
			"bk-size\tC\tRIGHTDOWN\t1",
			"bk-chosen\tC\tRIGHTDOWN",
			"bk-block\tC\tD\tD (long_edge)1",
			"bk-fixed\troot\tRIGHTDOWN\t127.79869689941407",
			"layout\t2",
			"task\t0\tRecursive Graph Layout",
		];

		var logs = ElkLogs.Parse(lines, "inline");

		logs.Should().HaveCount(2);
		var log = logs[0];
		log.Case.Should().Be("flowchart/a b");
		log.Tasks.Should().HaveCount(6);
		log.Tasks[1].Modules.Single().Should().Be("org.eclipse.elk.alg.layered.intermediate.GraphTransformer");
		var sorted = NotNull(log.Tasks[2].Sorted);
		sorted.Graph.Should().Be("root");
		sorted.Layers[0].Should().HaveCount(2);
		sorted.Layers[0][0].Should().Be(new ElkLogNode("A B", null, 0));
		sorted.Layers[0][1].Should().Be(new ElkLogNode("(x)", null, 0));
		sorted.Layers[1][0].Should().Be(new ElkLogNode(null, "long_edge", 0));
		var ports = sorted.Ports.Single();
		ports.Node.Id.Should().Be("A B");
		ports.Ports[0].Should().Be(new ElkLogPort("0", ">>", "1", new ElkLogNode(null, "long_edge", 1)));
		ports.Ports[1].Should().Be(new ElkLogPort("1", null, null, null));
		var placement = NotNull(log.Tasks[3].Placement);
		placement.Sizes[0].Should().Be(new ElkLogSize("RIGHTDOWN", 127.79869689941407));
		placement.Feasible.Single().Should().Be(("BALANCED", true));
		placement.Chosen.Should().Be("BALANCED");
		placement.IsSplit.Should().BeTrue();
		placement.Order.Should().HaveCount(2);
		var nested = NotNull(log.Tasks[4].Placement);
		nested.Graph.Should().Be("C");
		nested.IsSplit.Should().BeFalse();
		nested.Order.Single().Should().HaveCount(2);
		var block = NotNull(log.Tasks[5].Placement).Blocks.Single();
		block.Root.Id.Should().Be("D");
		block.Nodes[1].Should().Be(new ElkLogNode(null, "long_edge", 1));
		log.Fixed.Single().Should().Be(new ElkLogSize("RIGHTDOWN", 127.79869689941407));
		logs[1].Tasks.Single().Name.Should().Be("Recursive Graph Layout");
	}

	[VerifyTest]
	public void RefusesALineBeforeItsTask() =>
		Throws<FormatException>(() => ElkLogs.Parse(["case\tflowchart/a", "layout\t1", "sorted\troot\t0\ta"], "inline"));

	[VerifyTest]
	public void RefusesAnUnknownLine() =>
		Throws<FormatException>(() => ElkLogs.Parse(["case\tflowchart/a", "layout\t1", "task\t0\tRecursive Graph Layout", "bk-other\troot"], "inline"));

	// A call whose root has children and lays them out with ELK Layered logs SortByInputModelProcessor and BKNodePlacer on
	// the root graph. Its order before BKNodePlacer is split into the sorted layers, with the same nodes of the input in
	// each, since P3 and the processors after it move nodes only within their layer. Each fixed alignment's size equals
	// the size the balanced run logs for that layout, since only BKNodePlacer reads the option.
	private static IEnumerable<string> Check(ElkRecord record, ElkLog log)
	{
		if (log.Tasks.Count == 0 || log.Tasks[0] is not { Depth: 0, Name: "Recursive Graph Layout" })
		{
			yield return "the log does not start with Recursive Graph Layout";
			yield break;
		}

		var input = record.Input;
		var root = input.Nodes[0].Id;
		var children = input.Nodes.Where(n => n.Parent == root).Select(n => n.Id).ToHashSet(StringComparer.Ordinal);
		var layered = input.Options.Any(o => o is { OwnerKind: "node", Key: "elk.algorithm", Value: "elk.layered" } && o.Owner == root);
		var sorted = log.Tasks.Select(t => t.Sorted).LastOrDefault(s => s?.Graph == root);
		var placement = log.Tasks.Select(t => t.Placement).LastOrDefault(p => p?.Graph == root);
		if (children.Count == 0 || !layered)
		{
			if (sorted is not null || placement is not null || log.Fixed.Count > 0)
			{
				yield return "a root that ELK Layered does not lay out has layered facts";
			}

			yield break;
		}

		if (sorted is null || placement is null)
		{
			yield return "the root graph is not sorted or not placed";
			yield break;
		}

		foreach (var p in log.Tasks.Select(t => t.Placement).OfType<ElkLogPlacement>())
		{
			if (!p.Sizes.Select(s => s.Alignment).SequenceEqual(Alignments) || (p.Order.Count == 0) == (p.Blocks.Count == 0))
			{
				yield return $"graph {p.Graph} does not log the four layouts and either its order or its blocks";
			}
		}

		var sortedIds = sorted.Layers.SelectMany(l => l).Where(n => n.Id is not null).Select(n => n.Id!).ToHashSet(StringComparer.Ordinal);
		if (!sortedIds.SetEquals(children))
		{
			yield return "the sorted layers do not hold the root's children";
		}

		static string Members(IReadOnlyList<ElkLogNode> layer) =>
			string.Join(' ', layer.Where(n => n.Id is not null).Select(n => n.Id).Order(StringComparer.Ordinal));

		if (!placement.IsSplit || placement.Order.Count != sorted.Layers.Count
			|| !placement.Order.Select(Members).SequenceEqual(sorted.Layers.Select(Members), StringComparer.Ordinal))
		{
			yield return "the order before BKNodePlacer does not have the sorted layers' nodes of the input";
		}

		if (!log.Fixed.SequenceEqual(placement.Sizes))
		{
			yield return $"the fixed alignments' sizes {string.Join(' ', log.Fixed)} are not the balanced run's {string.Join(' ', placement.Sizes)}";
		}
	}
}
