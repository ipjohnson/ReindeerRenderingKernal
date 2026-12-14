using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// <see cref="AlgorithmAssembler"/>, <see cref="GraphConfigurator"/>, <see cref="ElkLayered"/> with
/// <see cref="ComponentsProcessor"/> and <see cref="CompoundGraphPreprocessor"/>, and <see cref="GraphTransformer"/>, on
/// small graphs whose every list and number is worked out by hand from ELK's classes.
/// </summary>
public sealed class ElkLayeredTests
{
	private static int[] Items(RrkModel model, int list) =>
		[.. Enumerable.Range(0, model.Lists.Count(list)).Select(index => model.Lists.Get(list, index))];

	private static LayoutProcessor[] Processors(RrkModel model, int graph) =>
		[.. Items(model, model.Processors(graph)).Select(p => (LayoutProcessor)p)];

	[VerifyTest]
	public void TheAssemblerListsEachSlotAsASetInEnumOrderBeforeItsPhase()
	{
		var model = new RrkModel();
		var assembler = new AlgorithmAssembler();
		assembler.SetPhase(LayeredPhases.P1CycleBreaking, LayoutProcessor.DepthFirstCycleBreaker);
		assembler.SetPhase(LayeredPhases.P2Layering, LayoutProcessor.NetworkSimplexLayerer);
		assembler.SetPhase(LayeredPhases.P3NodeOrdering, LayoutProcessor.LayerSweepCrossingMinimizer);
		assembler.SetPhase(LayeredPhases.P4NodePlacement, LayoutProcessor.BKNodePlacer);
		assembler.SetPhase(LayeredPhases.P5EdgeRouting, LayoutProcessor.OrthogonalEdgeRouter);
		assembler.AddAfter(LayeredPhases.P5EdgeRouting, LayoutProcessor.DirectionPostprocessor);
		assembler.AddAfter(LayeredPhases.P5EdgeRouting, LayoutProcessor.LongEdgeJoiner);
		assembler.AddBefore(LayeredPhases.P4NodePlacement, LayoutProcessor.LabelSideSelector);
		assembler.AddBefore(LayeredPhases.P4NodePlacement, LayoutProcessor.LabelSideSelector);
		assembler.AddBefore(LayeredPhases.P4NodePlacement, LayoutProcessor.SelfLoopRouter);
		assembler.AddBefore(LayeredPhases.P1CycleBreaking, LayoutProcessor.DirectionPreprocessor);
		var list = model.Lists.Create();
		assembler.Build(model, list);

		VerifyEquivalent(Items(model, list).Select(p => (LayoutProcessor)p).ToArray(), new[]
		{
			LayoutProcessor.DirectionPreprocessor,
			LayoutProcessor.DepthFirstCycleBreaker,
			LayoutProcessor.NetworkSimplexLayerer,
			LayoutProcessor.LayerSweepCrossingMinimizer,
			LayoutProcessor.SelfLoopRouter,
			LayoutProcessor.LabelSideSelector,
			LayoutProcessor.BKNodePlacer,
			LayoutProcessor.OrthogonalEdgeRouter,
			LayoutProcessor.LongEdgeJoiner,
			LayoutProcessor.DirectionPostprocessor,
		});

		assembler.Reset();
		assembler.SetPhase(LayeredPhases.P1CycleBreaking, LayoutProcessor.DepthFirstCycleBreaker);
		Throws<InvalidOperationException>(() => assembler.Build(model, list));
	}

	[VerifyTest]
	public void AFlatDownGraphWithModelOrderGetsTheProcessorsOfElksLog()
	{
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		var root = graph.AddNode(-1, 0, 0);
		graph.SetDirection(root, Direction.Down);
		graph.SetConsiderModelOrder(root, true);
		var a = graph.AddNode(root, 10, 10);
		var b = graph.AddNode(root, 10, 10);
		graph.AddEdge(a, b);
		var model = scratch.Model;
		var top = scratch.Importer.ImportGraph(graph, model, root);
		new GraphConfigurator().PrepareGraphForLayout(model, top);

		// The log of state/docs-stateDiagram-001, a flat graph laid out down.
		VerifyEquivalent(Processors(model, top), new[]
		{
			LayoutProcessor.DirectionPreprocessor,
			LayoutProcessor.EdgeAndLayerConstraintEdgeReverser,
			LayoutProcessor.DepthFirstCycleBreaker,
			LayoutProcessor.LayerConstraintPreprocessor,
			LayoutProcessor.NetworkSimplexLayerer,
			LayoutProcessor.LayerConstraintPostprocessor,
			LayoutProcessor.LongEdgeSplitter,
			LayoutProcessor.PortSideProcessor,
			LayoutProcessor.PortListSorter,
			LayoutProcessor.SortByInputOrderOfModel,
			LayoutProcessor.LayerSweepCrossingMinimizer,
			LayoutProcessor.InLayerConstraintProcessor,
			LayoutProcessor.LabelAndNodeSizeProcessor,
			LayoutProcessor.InnermostNodeMarginCalculator,
			LayoutProcessor.BKNodePlacer,
			LayoutProcessor.LayerSizeAndGraphHeightCalculator,
			LayoutProcessor.OrthogonalEdgeRouter,
			LayoutProcessor.LongEdgeJoiner,
			LayoutProcessor.EndLabelSorter,
			LayoutProcessor.ReversedEdgeRestorer,
			LayoutProcessor.HierarchicalNodeResizer,
			LayoutProcessor.DirectionPostprocessor,
		});
	}

	[VerifyTest]
	public void ASeparateRightGraphRunsTheGreedySwitchUnderFortyNodesAndNoResizerOrTransformer()
	{
		foreach (var (nodes, greedy) in new[] { (39, true), (40, false) })
		{
			var scratch = new RrkScratch();
			var graph = scratch.Graph;
			var root = graph.AddNode(-1, 0, 0);
			var separate = graph.AddNode(root, 0, 0);
			graph.SetHierarchy(separate, HierarchyHandling.SeparateChildren);
			graph.SetDirection(separate, Direction.Right);
			for (var i = 0; i < nodes; i++)
				graph.AddNode(separate, 10, 10);
			var model = scratch.Model;
			var top = scratch.Importer.ImportGraph(graph, model, separate);
			new GraphConfigurator().PrepareGraphForLayout(model, top);
			var processors = Processors(model, top);

			processors.Contains(LayoutProcessor.TwoSidedGreedySwitch).Should().Be(greedy);
			processors.Should().NotContain(LayoutProcessor.HierarchicalNodeResizer);
			processors.Should().NotContain(LayoutProcessor.DirectionPreprocessor);
			processors.Should().NotContain(LayoutProcessor.SortByInputOrderOfModel);
		}
	}

	[VerifyTest]
	public void GraphPropertiesAddTheirProcessorsInTheirSlots()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		model.SetGraphDirection(graph, Direction.Right);
		model.SetGraphHierarchy(graph, HierarchyHandling.IncludeChildren);
		model.AddGraphProperty(graph, GraphProperties.ExternalPorts);
		model.AddGraphProperty(graph, GraphProperties.NonFreePorts);
		model.AddGraphProperty(graph, GraphProperties.NorthSouthPorts);
		model.AddGraphProperty(graph, GraphProperties.SelfLoops);
		model.AddGraphProperty(graph, GraphProperties.CenterLabels);
		model.AddGraphProperty(graph, GraphProperties.EndLabels);
		model.AddGraphProperty(graph, GraphProperties.Hyperedges);
		new GraphConfigurator().PrepareGraphForLayout(model, graph);

		VerifyEquivalent(Processors(model, graph), new[]
		{
			LayoutProcessor.EdgeAndLayerConstraintEdgeReverser,
			LayoutProcessor.SelfLoopPreprocessor,
			LayoutProcessor.DepthFirstCycleBreaker,
			LayoutProcessor.LabelDummyInserter,
			LayoutProcessor.LayerConstraintPreprocessor,
			LayoutProcessor.NetworkSimplexLayerer,
			LayoutProcessor.LayerConstraintPostprocessor,
			LayoutProcessor.HierarchicalPortConstraintProcessor,
			LayoutProcessor.LongEdgeSplitter,
			LayoutProcessor.PortSideProcessor,
			LayoutProcessor.InvertedPortProcessor,
			LayoutProcessor.PortListSorter,
			LayoutProcessor.NorthSouthPortPreprocessor,
			LayoutProcessor.LayerSweepCrossingMinimizer,
			LayoutProcessor.SelfLoopPortRestorer,
			LayoutProcessor.InLayerConstraintProcessor,
			LayoutProcessor.LabelAndNodeSizeProcessor,
			LayoutProcessor.InnermostNodeMarginCalculator,
			LayoutProcessor.SelfLoopRouter,
			LayoutProcessor.EndLabelPreprocessor,
			LayoutProcessor.LabelDummySwitcher,
			LayoutProcessor.LabelSideSelector,
			LayoutProcessor.HyperedgeDummyMerger,
			LayoutProcessor.HierarchicalPortDummySizeProcessor,
			LayoutProcessor.BKNodePlacer,
			LayoutProcessor.LayerSizeAndGraphHeightCalculator,
			LayoutProcessor.HierarchicalPortPositionProcessor,
			LayoutProcessor.OrthogonalEdgeRouter,
			LayoutProcessor.HierarchicalPortOrthogonalEdgeRouter,
			LayoutProcessor.LongEdgeJoiner,
			LayoutProcessor.SelfLoopPostprocessor,
			LayoutProcessor.NorthSouthPortPostprocessor,
			LayoutProcessor.LabelDummyRemover,
			LayoutProcessor.EndLabelSorter,
			LayoutProcessor.ReversedEdgeRestorer,
			LayoutProcessor.EndLabelPostprocessor,
			LayoutProcessor.HierarchicalNodeResizer,
		});
	}

	[VerifyTest]
	public void AnEdgeIntoTwoContainersMarksEachGraphItEntersAndPutsItsLabelsOnItsSegments()
	{
		// root ⊃ a, A ⊃ B ⊃ c; the edge a→c has a centre and a head label, and A→b ends on its container.
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		var root = graph.AddNode(-1, 0, 0);
		var a = graph.AddNode(root, 10, 10);
		var containerA = graph.AddNode(root, 0, 0);
		var containerB = graph.AddNode(containerA, 0, 0);
		var c = graph.AddNode(containerB, 10, 10);
		graph.AddEdge(a, c);
		graph.AddEdgeLabel(5, 5, EdgeLabelPlacement.Center, false, true);
		graph.AddEdgeLabel(5, 5, EdgeLabelPlacement.Head, false, true);
		var model = scratch.Model;
		var top = scratch.Importer.ImportGraph(graph, model, root);
		var graphA = model.NestedGraph(scratch.Importer.LNodeOf(containerA));
		var graphB = model.NestedGraph(scratch.Importer.LNodeOf(containerB));
		model.GraphPropertyBits(top).Should().Be(1 << (int)GraphProperties.CenterLabels | 1 << (int)GraphProperties.EndLabels);

		new CompoundGraphPreprocessor(scratch).Process(model, top);

		// The segments are the input ones from the shallowest: in the root, in A and in B.
		model.GraphPropertyBits(top).Should().Be(
			1 << (int)GraphProperties.NonFreePorts | 1 << (int)GraphProperties.CenterLabels | 1 << (int)GraphProperties.EndLabels);
		model.GraphPropertyBits(graphA).Should().Be(1 << (int)GraphProperties.ExternalPorts | 1 << (int)GraphProperties.NonFreePorts);
		model.GraphPropertyBits(graphB).Should().Be(
			1 << (int)GraphProperties.ExternalPorts | 1 << (int)GraphProperties.CenterLabels | 1 << (int)GraphProperties.EndLabels);
	}

	[VerifyTest]
	public void AnEdgeOutOfAContainerToItsParentsSiblingAndOneToItsContainerMarkOnlyTheGraphsTheyLeave()
	{
		// root ⊃ d, A ⊃ b; b→d leaves A, b→A ends on A, and a tail label of b→d stays in A's graph.
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		var root = graph.AddNode(-1, 0, 0);
		var d = graph.AddNode(root, 10, 10);
		var containerA = graph.AddNode(root, 0, 0);
		var b = graph.AddNode(containerA, 10, 10);
		graph.AddEdge(b, d);
		graph.AddEdgeLabel(5, 5, EdgeLabelPlacement.Tail, false, true);
		graph.AddEdge(b, containerA);
		var model = scratch.Model;
		var top = scratch.Importer.ImportGraph(graph, model, root);
		var graphA = model.NestedGraph(scratch.Importer.LNodeOf(containerA));
		model.GraphPropertyBits(top).Should().Be(1 << (int)GraphProperties.EndLabels);

		new CompoundGraphPreprocessor(scratch).Process(model, top);

		model.GraphPropertyBits(top).Should().Be(1 << (int)GraphProperties.NonFreePorts | 1 << (int)GraphProperties.EndLabels);
		model.GraphPropertyBits(graphA).Should().Be(
			1 << (int)GraphProperties.ExternalPorts | 1 << (int)GraphProperties.CenterLabels | 1 << (int)GraphProperties.EndLabels);
	}

	[VerifyTest]
	public void SplitMakesAComponentForEachFirstUnreachedNodeAndWalksIncomingEdgesFirst()
	{
		// a, b, c, d with c→a and d→c: the components are [a, c, d] and [b].
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		var root = graph.AddNode(-1, 0, 0);
		graph.SetHierarchy(root, HierarchyHandling.SeparateChildren);
		var a = graph.AddNode(root, 10, 10);
		var b = graph.AddNode(root, 10, 10);
		var c = graph.AddNode(root, 10, 10);
		var d = graph.AddNode(root, 10, 10);
		graph.AddEdge(c, a);
		graph.AddEdge(d, c);
		var model = scratch.Model;
		var top = scratch.Importer.ImportGraph(graph, model, root);
		model.GraphPadding[top * 4 + RrkModel.Left] = 7;

		var components = Items(model, new ComponentsProcessor(scratch).Split(model, top));

		components.Should().HaveCount(2);
		int L(int node) => scratch.Importer.LNodeOf(node);
		VerifyEquivalent(Items(model, model.LayerlessNodes(components[0])), new[] { L(a), L(c), L(d) });
		VerifyEquivalent(Items(model, model.LayerlessNodes(components[1])), new[] { L(b) });
		model.NodeGraph(L(d)).Should().Be(components[0]);
		model.GraphPadding[components[1] * 4 + RrkModel.Left].Should().Be(7);
		model.GraphHierarchy(components[1]).Should().Be(HierarchyHandling.SeparateChildren);
		Items(model, model.LayerlessNodes(top)).Should().HaveCount(4);
	}

	[VerifyTest]
	public void TheCompoundDriverRunsEachGraphUpToTheCrossingMinimizerBottomUpThenTheRestBottomUp()
	{
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		var root = graph.AddNode(-1, 0, 0);
		graph.SetDirection(root, Direction.Right);
		var container = graph.AddNode(root, 0, 0);
		graph.AddNode(container, 10, 10);
		graph.AddNode(root, 10, 10);
		graph.LayoutRuns().Should().Be(1);
		var layered = scratch.Layered;

		layered.StartTrace();
		var top = LayeredLayoutProvider.Layout(scratch, root);
		layered.StopTrace();

		var model = scratch.Model;
		var nested = model.NestedGraph(scratch.Importer.LNodeOf(container));
		var trace = Enumerable.Range(0, layered.TraceCount).Select(i => (layered.TraceGraph(i), layered.TraceProcessor(i))).ToList();
		var nestedList = Processors(model, nested);
		var rootList = Processors(model, top);
		var p3Nested = Array.IndexOf(nestedList, LayoutProcessor.LayerSweepCrossingMinimizer);
		var p3Root = Array.IndexOf(rootList, LayoutProcessor.LayerSweepCrossingMinimizer);
		var expected = new List<(int, LayoutProcessor)> { (top, LayoutProcessor.CompoundGraphPreprocessor) };
		expected.AddRange(nestedList.Take(p3Nested).Select(p => (nested, p)));
		expected.AddRange(rootList.Take(p3Root + 1).Select(p => (top, p)));
		expected.AddRange(nestedList.Skip(p3Nested + 1).Select(p => (nested, p)));
		expected.AddRange(rootList.Skip(p3Root + 1).Select(p => (top, p)));
		expected.Add((top, LayoutProcessor.CompoundGraphPostprocessor));
		VerifyEquivalent(trace, expected);
	}

	[VerifyTest]
	public void TheSeparateDriverRunsTheListOnEachComponentAndTheProviderRefusesAnotherAlgorithm()
	{
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		var root = graph.AddNode(-1, 0, 0);
		graph.SetHierarchy(root, HierarchyHandling.SeparateChildren);
		graph.SetDirection(root, Direction.Down);
		var a = graph.AddNode(root, 10, 10);
		var b = graph.AddNode(root, 10, 10);
		graph.AddNode(root, 10, 10);
		graph.AddEdge(a, b);
		var layered = scratch.Layered;

		layered.StartTrace();
		var top = LayeredLayoutProvider.Layout(scratch, root);
		layered.StopTrace();

		var list = Processors(scratch.Model, top);
		layered.TraceCount.Should().Be(2 * list.Length);
		layered.TraceGraph(0).Should().NotBe(layered.TraceGraph(list.Length));
		for (var i = 0; i < layered.TraceCount; i++)
			layered.TraceProcessor(i).Should().Be(list[i % list.Length]);
		var selector = Array.IndexOf(list, LayoutProcessor.DirectionPreprocessor);
		layered.TraceSideSelection(selector).Should().Be(EdgeLabelSideSelection.SmartDown);
		layered.TraceSideSelection(selector + 1).Should().Be(EdgeLabelSideSelection.SmartUp);

		graph.SetLayered(root, false);
		Throws<InvalidOperationException>(() => LayeredLayoutProvider.Layout(scratch, root));
	}

	/// <summary>
	/// One graph: node n at (10, 20), 30 by 40, with its padding, a minimum size, mermaid's label placement and a label at
	/// (1, 2), 4 by 3, and an east port at (30, 10); node m at (60, 0), 20 by 20, with a west port at (0, 10); the edge
	/// between the ports with a bend point at (50, 30) and a label at (40, 5), 8 by 4; and an external port dummy.
	/// </summary>
	private static (RrkModel Model, int Graph, int N, int M, int P, int Q, int Edge, int Dummy) Turnable(Direction direction)
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		model.SetGraphDirection(graph, direction);
		double[] padding = [3, 4, 1, 2];
		Array.Copy(padding, 0, model.GraphPadding, graph * 4, 4);
		var n = AddNode(model, graph, 10, 20, 30, 40);
		model.NodePadding[n * 4 + RrkModel.Left] = 5;
		model.NodePadding[n * 4 + RrkModel.Right] = 6;
		model.NodeMargin[n * 4 + RrkModel.Right] = 2;
		model.NodeMinimumWidth[n] = 50;
		model.SetNodeLabelPlacementBits(n, 1 << (int)NodeLabelPlacement.HCenter | 1 << (int)NodeLabelPlacement.VTop | 1 << (int)NodeLabelPlacement.Inside);
		var nodeLabel = model.AddLabel();
		model.LabelX[nodeLabel] = 1;
		model.LabelY[nodeLabel] = 2;
		model.LabelWidth[nodeLabel] = 4;
		model.LabelHeight[nodeLabel] = 3;
		model.Lists.Add(model.NodeLabels(n), nodeLabel);
		var m = AddNode(model, graph, 60, 0, 20, 20);
		var p = AddPort(model, n, 30, 10, PortSide.East);
		var q = AddPort(model, m, 0, 10, PortSide.West);
		var edge = model.AddEdge();
		model.SetSource(edge, p);
		model.SetTarget(edge, q);
		model.Lists.Add(model.BendPoints(edge), model.AddPoint(50, 30));
		var label = model.AddLabel();
		model.LabelX[label] = 40;
		model.LabelY[label] = 5;
		model.LabelWidth[label] = 8;
		model.LabelHeight[label] = 4;
		model.Lists.Add(model.EdgeLabels(edge), label);
		var dummy = AddNode(model, graph, 0, 0, 0, 0);
		model.SetType(dummy, NodeType.ExternalPort);
		model.SetExtPortSide(dummy, PortSide.North);
		model.SetLayerConstraint(dummy, LayerConstraint.FirstSeparate);
		return (model, graph, n, m, p, q, edge, dummy);
	}

	private static int AddNode(RrkModel model, int graph, double x, double y, double width, double height)
	{
		var node = model.AddNode(graph);
		model.NodeX[node] = x;
		model.NodeY[node] = y;
		model.NodeWidth[node] = width;
		model.NodeHeight[node] = height;
		model.Lists.Add(model.LayerlessNodes(graph), node);
		return node;
	}

	private static int AddPort(RrkModel model, int node, double x, double y, PortSide side)
	{
		var port = model.AddPort();
		model.SetNode(port, node);
		model.PortX[port] = x;
		model.PortY[port] = y;
		model.SetSide(port, side);
		return port;
	}

	[VerifyTest]
	public void ALeftGraphMirrorsAlongXAboutItsWidth()
	{
		var (model, graph, n, m, p, q, edge, dummy) = Turnable(Direction.Left);
		model.GraphWidth[graph] = 100;

		new GraphTransformer().Process(model, graph, GraphTransformerMode.ToInputDirection);

		model.NodeX[n].Should().Be(60);
		model.NodeY[n].Should().Be(20);
		model.NodeX[m].Should().Be(20);
		model.NodePadding[n * 4 + RrkModel.Left].Should().Be(6);
		model.NodePadding[n * 4 + RrkModel.Right].Should().Be(5);
		model.GraphPadding[graph * 4 + RrkModel.Left].Should().Be(2);
		model.GraphPadding[graph * 4 + RrkModel.Right].Should().Be(1);
		model.PortX[p].Should().Be(0);
		model.Side(p).Should().Be(PortSide.West);
		model.PortX[q].Should().Be(20);
		model.Side(q).Should().Be(PortSide.East);
		model.PointX[model.Lists.Get(model.BendPoints(edge), 0)].Should().Be(50);
		model.LabelX[model.Lists.Get(model.EdgeLabels(edge), 0)].Should().Be(52);
		model.LabelX[model.Lists.Get(model.NodeLabels(n), 0)].Should().Be(25);
		model.NodeLayerConstraint(dummy).Should().Be(LayerConstraint.LastSeparate);
		model.NodeLabelPlacementBits(n).Should().Be(1 << (int)NodeLabelPlacement.HCenter | 1 << (int)NodeLabelPlacement.VTop | 1 << (int)NodeLabelPlacement.Inside);
	}

	[VerifyTest]
	public void AGraphOfNoWidthMirrorsAboutTheRightOfItsNodesMargins()
	{
		var (model, graph, n, m, _, _, _, _) = Turnable(Direction.Left);
		model.GraphOffsetX[graph] = 1;

		new GraphTransformer().Process(model, graph, GraphTransformerMode.ToInternalLtr);

		// The offset is 60 + 20 for m, less the graph's offset of 1.
		model.NodeX[n].Should().Be(79 - 30 - 10);
		model.NodeX[m].Should().Be(79 - 20 - 60);
	}

	[VerifyTest]
	public void ADownGraphIsTransposed()
	{
		var (model, graph, n, _, p, _, edge, dummy) = Turnable(Direction.Down);
		model.GraphWidth[graph] = 100;
		model.GraphHeight[graph] = 70;
		model.GraphOffsetX[graph] = 1;

		new GraphTransformer().Process(model, graph, GraphTransformerMode.ToInputDirection);

		(model.NodeX[n], model.NodeY[n], model.NodeWidth[n], model.NodeHeight[n]).Should().Be((20.0, 10.0, 40.0, 30.0));
		(model.NodeMinimumWidth[n], model.NodeMinimumHeight[n]).Should().Be((0.0, 50.0));
		(model.PortX[p], model.PortY[p]).Should().Be((10.0, 30.0));
		model.Side(p).Should().Be(PortSide.South);
		var bend = model.Lists.Get(model.BendPoints(edge), 0);
		(model.PointX[bend], model.PointY[bend]).Should().Be((30.0, 50.0));
		var label = model.Lists.Get(model.EdgeLabels(edge), 0);
		(model.LabelX[label], model.LabelY[label], model.LabelWidth[label], model.LabelHeight[label]).Should().Be((5.0, 40.0, 4.0, 8.0));
		(model.GraphWidth[graph], model.GraphHeight[graph], model.GraphOffsetY[graph]).Should().Be((70.0, 100.0, 1.0));
		double[] padding = [1, 2, 3, 4];
		VerifyEquivalent(model.GraphPadding.Skip(graph * 4).Take(4).ToArray(), padding);
		model.GraphEdgeLabelSideSelection(graph).Should().Be(EdgeLabelSideSelection.SmartUp);
		model.NodeLabelPlacementBits(n).Should().Be(
			1 << (int)NodeLabelPlacement.Inside | 1 << (int)NodeLabelPlacement.HPriority | 1 << (int)NodeLabelPlacement.VCenter
			| 1 << (int)NodeLabelPlacement.HLeft);
		model.ExtPortSide(dummy).Should().Be(PortSide.West);
		model.NodeLayerConstraint(dummy).Should().Be(LayerConstraint.None);
		model.NodeInLayerConstraint(dummy).Should().Be(InLayerConstraint.Top);
	}

	[VerifyTest]
	public void AnUpGraphMirrorsAlongYThenTransposesOneWayAndTheOtherWayBack()
	{
		var (model, graph, n, _, p, _, _, dummy) = Turnable(Direction.Up);
		model.GraphWidth[graph] = 100;
		model.GraphHeight[graph] = 70;
		var transformer = new GraphTransformer();

		transformer.Process(model, graph, GraphTransformerMode.ToInputDirection);

		// y becomes 70 - 40 - 20, and the transposition swaps it into x.
		(model.NodeX[n], model.NodeY[n]).Should().Be((10.0, 10.0));
		model.Side(p).Should().Be(PortSide.South);
		model.ExtPortSide(dummy).Should().Be(PortSide.East);
		model.NodeInLayerConstraint(dummy).Should().Be(InLayerConstraint.Top);

		transformer.Process(model, graph, GraphTransformerMode.ToInternalLtr);

		(model.NodeX[n], model.NodeY[n], model.NodeWidth[n]).Should().Be((10.0, 20.0, 30.0));
		model.Side(p).Should().Be(PortSide.East);
		model.ExtPortSide(dummy).Should().Be(PortSide.North);
		model.NodeLayerConstraint(dummy).Should().Be(LayerConstraint.FirstSeparate);
		model.NodeInLayerConstraint(dummy).Should().Be(InLayerConstraint.None);
		model.GraphEdgeLabelSideSelection(graph).Should().Be(EdgeLabelSideSelection.SmartDown);
	}

	[VerifyTest]
	public void ARightGraphIsLeftAsItIs()
	{
		var (model, graph, n, _, p, _, _, _) = Turnable(Direction.Right);

		new GraphTransformer().Process(model, graph, GraphTransformerMode.ToInputDirection);

		(model.NodeX[n], model.NodeY[n]).Should().Be((10.0, 20.0));
		model.Side(p).Should().Be(PortSide.East);
	}

	[VerifyTest]
	public void TheResizerMovesEachLayersNodesToTheLayerlessNodesAndTakesThePaddingOffTheActualSizeAgain()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var nodes = new int[3];
		for (var l = 0; l < 2; l++)
		{
			var layer = model.AddLayer(graph);
			model.Lists.Add(model.Layers(graph), layer);
		}

		var layers = Items(model, model.Layers(graph));
		for (var i = 0; i < nodes.Length; i++)
		{
			nodes[i] = model.AddNode(graph);
			model.SetLayer(nodes[i], layers[i == 0 ? 0 : 1]);
		}

		model.GraphWidth[graph] = 0.1;
		model.GraphHeight[graph] = 10.3;
		model.GraphPadding[graph * 4 + RrkModel.Left] = 12;
		model.GraphPadding[graph * 4 + RrkModel.Right] = 12;
		model.GraphPadding[graph * 4 + RrkModel.Top] = 12.3;
		model.GraphPadding[graph * 4 + RrkModel.Bottom] = 12.7;

		HierarchicalNodeResizingProcessor.Process(model, graph);

		VerifyEquivalent(Items(model, model.LayerlessNodes(graph)), nodes);
		VerifyEquivalent(nodes.Select(model.Layer).ToArray(), new[] { -1, -1, -1 });
		model.Lists.Count(model.Layers(graph)).Should().Be(0);
		VerifyEquivalent(layers.Select(l => model.Lists.Count(model.LayerNodes(l))).ToArray(), new[] { 0, 0 });

		// (0.1 + 12 + 12) - 12 - 12 and (10.3 + 12.3 + 12.7) - 12.3 - 12.7 round away from the sizes they started from.
		model.GraphWidth[graph].Should().Be(0.10000000000000142);
		model.GraphHeight[graph].Should().Be(10.299999999999997);
	}
}
