
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The new engine's drivers on every recorded ELK call. <see cref="LayeredLayoutProvider"/> lays out each run with the
/// processors <see cref="GraphConfigurator"/> builds for each graph, in the order <see cref="ElkLayered"/> runs them,
/// and the trace of those runs must name ELK's log's tasks in ELK's order. <see cref="GraphTransformer"/> turned to
/// the internal direction and back must leave every recorded layout as it was.
/// </summary>
public sealed class RrkDriverTests
{
	private const int MaxReported = 20;

	/// <summary>The task each processor logs, as its class's <c>monitor.begin</c> names it.</summary>
	private static readonly Dictionary<LayoutProcessor, string> TaskNames = new()
	{
		[LayoutProcessor.DirectionPreprocessor] = "Graph transformation (TO_INPUT_DIRECTION)",
		[LayoutProcessor.EdgeAndLayerConstraintEdgeReverser] = "Edge and layer constraint edge reversal",
		[LayoutProcessor.LabelDummyInserter] = "Label dummy insertions",
		[LayoutProcessor.SelfLoopPreprocessor] = "Self-Loop pre-processing",
		[LayoutProcessor.LayerConstraintPreprocessor] = "Layer constraint preprocessing",
		[LayoutProcessor.LayerConstraintPostprocessor] = "Layer constraint postprocessing",
		[LayoutProcessor.HierarchicalPortConstraintProcessor] = "Hierarchical port constraint processing",
		[LayoutProcessor.LongEdgeSplitter] = "Edge splitting",
		[LayoutProcessor.PortSideProcessor] = "Port side processing",
		[LayoutProcessor.InvertedPortProcessor] = "Inverted port preprocessing",
		[LayoutProcessor.PortListSorter] = "Port order processing",
		[LayoutProcessor.SortByInputOrderOfModel] = "Sort By Input Model NODES_AND_EDGES",
		[LayoutProcessor.NorthSouthPortPreprocessor] = "Odd port side processing",
		[LayoutProcessor.TwoSidedGreedySwitch] = "Minimize Crossings TWO_SIDED_GREEDY_SWITCH",
		[LayoutProcessor.SelfLoopPortRestorer] = "Self-Loop ordering",
		[LayoutProcessor.InLayerConstraintProcessor] = "Layer constraint edge reversal",
		[LayoutProcessor.LabelAndNodeSizeProcessor] = "Node and Port Label Placement and Node Sizing",
		[LayoutProcessor.InnermostNodeMarginCalculator] = "Node margin calculation",
		[LayoutProcessor.SelfLoopRouter] = "Self-Loop routing",
		[LayoutProcessor.EndLabelPreprocessor] = "End label pre-processing",
		[LayoutProcessor.LabelDummySwitcher] = "Label dummy switching",
		[LayoutProcessor.HyperedgeDummyMerger] = "Hyperedge merging",
		[LayoutProcessor.HierarchicalPortDummySizeProcessor] = "Hierarchical port dummy size processing",
		[LayoutProcessor.LayerSizeAndGraphHeightCalculator] = "Layer size calculation",
		[LayoutProcessor.HierarchicalPortPositionProcessor] = "Hierarchical port position processing",
		[LayoutProcessor.HierarchicalPortOrthogonalEdgeRouter] = "Orthogonally routing hierarchical port edges",
		[LayoutProcessor.LongEdgeJoiner] = "Edge joining",
		[LayoutProcessor.SelfLoopPostprocessor] = "Self-Loop post-processing",
		[LayoutProcessor.NorthSouthPortPostprocessor] = "Odd port side processing",
		[LayoutProcessor.LabelDummyRemover] = "Label dummy removal",
		[LayoutProcessor.EndLabelSorter] = "Sort end labels",
		[LayoutProcessor.ReversedEdgeRestorer] = "Restoring reversed edges",
		[LayoutProcessor.EndLabelPostprocessor] = "End label post-processing",
		[LayoutProcessor.HierarchicalNodeResizer] = "Resize child graph to fit parent.",
		[LayoutProcessor.DirectionPostprocessor] = "Graph transformation (TO_INTERNAL_LTR)",
		[LayoutProcessor.DepthFirstCycleBreaker] = "Depth-first cycle removal",
		[LayoutProcessor.GreedyCycleBreaker] = "Greedy cycle removal",
		[LayoutProcessor.NetworkSimplexLayerer] = "Network simplex layering",
		[LayoutProcessor.LayerSweepCrossingMinimizer] = "Minimize Crossings BARYCENTER",
		[LayoutProcessor.BKNodePlacer] = "Brandes & Koepf node placement",
		[LayoutProcessor.OrthogonalEdgeRouter] = "Orthogonal edge routing",
		[LayoutProcessor.CompoundGraphPreprocessor] = "Compound graph preprocessor",
		[LayoutProcessor.CompoundGraphPostprocessor] = "Compound graph postprocessor",
	};

	[VerifyTest]
	public void TheProcessorsOfEveryRecordedCallAreTheTasksOfElksLogInElksOrder()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		var problems = new List<string>();
		var calls = 0;
		var processors = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			calls++;
			if (!logs.TryGetValue((name, record.Number), out var log))
			{
				problems.Add($"{name} layout {record.Number}: no log");
				continue;
			}

			var actual = Driven(new RrkCall(record));
			processors += actual.Count;
			var expected = Logged(log);
			if (FirstDifference(actual, expected) is { } difference)
				problems.Add($"{name} layout {record.Number}: {difference}");
		}

		calls.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} of {calls} calls differ, of {processors} tasks run");
	}

	[VerifyTest]
	public void GraphTransformerThereAndBackLeavesEveryRecordedLayoutUnchanged()
	{
		var problems = new List<string>();
		var calls = 0;
		var turned = 0;
		var transformer = new GraphTransformer();
		foreach (var (name, record) in RrkCall.Records())
		{
			calls++;
			var call = new RrkCall(record);
			var model = call.Scratch.Model;
			call.Run(setFromRecording: true, laidOut: (_, _) =>
			{
				for (var graph = 0; graph < model.GraphCount; graph++)
				{
					if (model.GraphDirection(graph) == Direction.Right)
						continue;
					turned++;
					transformer.Process(model, graph, GraphTransformerMode.ToInputDirection);
					transformer.Process(model, graph, GraphTransformerMode.ToInternalLtr);
				}
			});
			if (RrkImportTests.FirstDifference(call.Export(), call.Recorded) is { } difference)
				problems.Add($"{name} layout {record.Number}: {difference}");
		}

		turned.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} of {calls} calls differ, {turned} graphs turned");
	}

	/// <summary>
	/// The call's runs as the drivers run them: each run's kind, a <c>component</c> line before each component of a
	/// separate run that has more than one, and the task name of each processor in the order it ran.
	/// </summary>
	private static List<string> Driven(RrkCall call)
	{
		var graph = call.Fill();
		var layered = call.Scratch.Layered;
		var lines = new List<string>();
		var runs = graph.LayoutRuns();
		for (var i = 0; i < runs; i++)
		{
			var run = graph.Run(i);
			if (!graph.IsLayered(run))
			{
				lines.Add("run other");
				call.LayOutOther(run);
				continue;
			}

			lines.Add("run layered");
			layered.StartTrace();
			LayeredLayoutProvider.Layout(call.Scratch, run);
			layered.StopTrace();
			var separate = graph.Hierarchy(run) == HierarchyHandling.SeparateChildren;
			var components = Enumerable.Range(0, layered.TraceCount).Select(layered.TraceGraph).Distinct().Count();
			var last = -1;
			for (var t = 0; t < layered.TraceCount; t++)
			{
				if (separate && components > 1 && layered.TraceGraph(t) != last)
					lines.Add("component");
				last = layered.TraceGraph(t);
				lines.Add(TaskName(layered.TraceProcessor(t), layered.TraceSideSelection(t)));
			}
		}

		return lines;
	}

	private static string TaskName(LayoutProcessor processor, EdgeLabelSideSelection selection) =>
		processor == LayoutProcessor.LabelSideSelector
			? $"Label side selection ({(selection == EdgeLabelSideSelection.SmartUp ? "SMART_UP" : selection == EdgeLabelSideSelection.SmartDown ? "SMART_DOWN" : selection.ToString())})"
			: TaskNames[processor];

	/// <summary>
	/// The log's runs in the terms of <see cref="Driven"/>: the tasks under each run of ELK Layered, under its recursive
	/// hierarchical layout and under each component layout, which are its processors and the compound graph
	/// processors. A task under a processor is part of it, and a run of another algorithm is one line.
	/// </summary>
	private static List<string> Logged(ElkLog log)
	{
		var lines = new List<string>();
		var parents = new List<string>();
		var inLayered = false;
		foreach (var task in log.Tasks)
		{
			while (parents.Count > task.Depth)
				parents.RemoveAt(parents.Count - 1);
			var parent = parents.Count > 0 ? parents[^1] : null;
			parents.Add(task.Name);
			if (task.Depth == 1)
			{
				inLayered = task.Name == "Layered layout";
				lines.Add(inLayered ? "run layered" : "run other");
				continue;
			}

			if (!inLayered || task.Depth < 2)
				continue;
			if (task.Name == "Component Layout" && parent == "Layered layout")
				lines.Add("component");
			else if (task.Name == "Recursive hierarchical layout" && parent == "Layered layout")
				continue;
			else if (parent is "Layered layout" or "Recursive hierarchical layout" or "Component Layout")
				lines.Add(task.Name);
		}

		return lines;
	}

	private static string? FirstDifference(List<string> actual, List<string> expected)
	{
		for (var i = 0; i < Math.Max(actual.Count, expected.Count); i++)
		{
			var own = i < actual.Count ? actual[i] : "nothing";
			var logged = i < expected.Count ? expected[i] : "nothing";
			if (own != logged)
				return $"task {i} is '{own}', not '{logged}'";
		}

		return null;
	}
}
