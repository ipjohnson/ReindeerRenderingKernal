// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace ReindeerRenderingKernel;

/// <summary>
/// ELK's <c>GraphConfigurator</c> for mermaid's options: sets a graph's properties and builds its list of processors
/// with <see cref="AlgorithmAssembler"/>, from the five phases' own configurations and the processors the graph's
/// direction, hierarchy handling, model order and <see cref="GraphProperties"/> ask for.
/// </summary>
/// <remarks>
/// Mermaid sets <c>NETWORK_SIMPLEX</c> and <c>BRANDES_KOEPF</c>, and ELK's defaults give <c>LAYER_SWEEP</c> and
/// <c>ORTHOGONAL</c>, on every graph of the calls this engine takes, so those phases are fixed. P1 is
/// <see cref="GreedyCycleBreaker"/>, ELK's default, or <see cref="DepthFirstCycleBreaker"/>, which mermaid sets. Of
/// the options the phase-independent configuration reads, mermaid sets none to other than its default but
/// <c>considerModelOrder.strategy</c>: no feedback edges, label manager, interactive layout, comments, node promotion,
/// partitions, compaction, high degree nodes, semi-interactive crossing minimisation, layer unzipping, wrapping or node
/// flexibility. <c>crossingMinimization.greedySwitch.type</c> keeps <c>TWO_SIDED</c> and its threshold 40, and
/// <c>greedySwitchHierarchical.type</c> keeps <c>OFF</c>.
/// </remarks>
internal sealed class GraphConfigurator
{
	/// <summary><c>crossingMinimization.greedySwitch.activationThreshold</c>'s default.</summary>
	private const int GreedySwitchActivationThreshold = 40;

	private readonly AlgorithmAssembler _assembler = new AlgorithmAssembler();

	/// <summary>Sets the graph's properties and fills its <see cref="RrkModel.Processors"/>, as <c>prepareGraphForLayout</c>.</summary>
	public void PrepareGraphForLayout(RrkModel model, int graph)
	{
		ConfigureGraphProperties(model, graph);

		_assembler.Reset();
		_assembler.SetPhase(
			LayeredPhases.P1CycleBreaking,
			model.GraphCycleBreaking(graph) == CycleBreakingStrategy.Greedy ? LayoutProcessor.GreedyCycleBreaker : LayoutProcessor.DepthFirstCycleBreaker);
		_assembler.SetPhase(LayeredPhases.P2Layering, LayoutProcessor.NetworkSimplexLayerer);
		_assembler.SetPhase(LayeredPhases.P3NodeOrdering, LayoutProcessor.LayerSweepCrossingMinimizer);
		_assembler.SetPhase(LayeredPhases.P4NodePlacement, LayoutProcessor.BKNodePlacer);
		_assembler.SetPhase(LayeredPhases.P5EdgeRouting, LayoutProcessor.OrthogonalEdgeRouter);

		AddCycleBreakerConfiguration();
		AddNetworkSimplexLayererConfiguration();
		AddLayerSweepCrossingMinimizerConfiguration();
		AddBKNodePlacerConfiguration(model, graph);
		AddOrthogonalEdgeRouterConfiguration(model, graph);
		AddPhaseIndependentConfiguration(model, graph);

		_assembler.Build(model, model.Processors(graph));
	}

	/// <summary>
	/// Whether the graph runs the greedy switch, as <c>activateGreedySwitchFor</c>: never in a hierarchical layout, whose
	/// type is <c>OFF</c>, and otherwise when the graph has fewer nodes than the activation threshold.
	/// </summary>
	public static bool ActivateGreedySwitchFor(RrkModel model, int graph)
	{
		if (model.GraphHierarchy(graph) == HierarchyHandling.IncludeChildren)
			return false;
		var graphSize = model.Lists.Count(model.LayerlessNodes(graph));
		return GreedySwitchActivationThreshold > graphSize;
	}

	/// <summary>
	/// What <c>configureGraphProperties</c> does for mermaid's options: raises <c>spacing.edgeEdge</c> to 2, gives a
	/// graph without a direction <c>LGraphUtil.getDirection</c>'s, gives the graph a random source of its own seeded with
	/// its <c>randomSeed</c>, sets <c>favorStraightEdges</c>, which mermaid leaves unset, to whether the edge routing is
	/// <c>ORTHOGONAL</c>, which it always is, and keeps each node's port constraints as its original ones. ELK seeds a
	/// source of the seed 0 from the clock, and this one with 0.
	/// </summary>
	private static void ConfigureGraphProperties(RrkModel model, int graph)
	{
		model.NodeTypeSpacings.Prepare(graph);
		if (model.GraphDirection(graph) == Direction.Undefined)
			model.SetGraphDirection(graph, Direction.Right);
		model.NewGraphRandom(graph, model.RandomSeed(graph));
		model.SetFavorStraightEdges(graph, true);
		CopyPortConstraints(model, graph);
	}

	/// <summary>
	/// Sets each node's <see cref="RrkModel.OriginalPortConstraints"/> to its port constraints, the layerless nodes first
	/// and then those of the layers, and the same in each nested graph, as <c>copyPortContraints</c>.
	/// </summary>
	private static void CopyPortConstraints(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var nodes = model.LayerlessNodes(graph);
		for (var n = 0; n < lists.Count(nodes); n++)
			CopyNodePortConstraints(model, lists.Get(nodes, n));
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var layerNodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(layerNodes); n++)
				CopyNodePortConstraints(model, lists.Get(layerNodes, n));
		}
	}

	private static void CopyNodePortConstraints(RrkModel model, int node)
	{
		model.SetOriginalPortConstraints(node, model.NodePortConstraints(node));
		var nested = model.NestedGraph(node);
		if (nested >= 0)
			CopyPortConstraints(model, nested);
	}

	/// <summary>
	/// <c>getLayoutProcessorConfiguration</c> of <c>DepthFirstCycleBreaker</c> and of <c>GreedyCycleBreaker</c>, which
	/// are the same.
	/// </summary>
	private void AddCycleBreakerConfiguration() =>
		_assembler.AddAfter(LayeredPhases.P5EdgeRouting, LayoutProcessor.ReversedEdgeRestorer);

	/// <summary><c>NetworkSimplexLayerer.getLayoutProcessorConfiguration</c>.</summary>
	private void AddNetworkSimplexLayererConfiguration()
	{
		_assembler.AddBefore(LayeredPhases.P1CycleBreaking, LayoutProcessor.EdgeAndLayerConstraintEdgeReverser);
		_assembler.AddBefore(LayeredPhases.P2Layering, LayoutProcessor.LayerConstraintPreprocessor);
		_assembler.AddBefore(LayeredPhases.P3NodeOrdering, LayoutProcessor.LayerConstraintPostprocessor);
	}

	/// <summary><c>LayerSweepCrossingMinimizer.getLayoutProcessorConfiguration</c>.</summary>
	private void AddLayerSweepCrossingMinimizerConfiguration()
	{
		_assembler.AddBefore(LayeredPhases.P3NodeOrdering, LayoutProcessor.LongEdgeSplitter);
		_assembler.AddBefore(LayeredPhases.P4NodePlacement, LayoutProcessor.InLayerConstraintProcessor);
		_assembler.AddAfter(LayeredPhases.P5EdgeRouting, LayoutProcessor.LongEdgeJoiner);
		_assembler.AddBefore(LayeredPhases.P3NodeOrdering, LayoutProcessor.PortListSorter);
	}

	/// <summary><c>BKNodePlacer.getLayoutProcessorConfiguration</c>.</summary>
	private void AddBKNodePlacerConfiguration(RrkModel model, int graph)
	{
		if (model.HasGraphProperty(graph, GraphProperties.ExternalPorts))
			_assembler.AddBefore(LayeredPhases.P5EdgeRouting, LayoutProcessor.HierarchicalPortPositionProcessor);
	}

	/// <summary><c>OrthogonalEdgeRouter.getLayoutProcessorConfiguration</c>, without feedback edges.</summary>
	private void AddOrthogonalEdgeRouterConfiguration(RrkModel model, int graph)
	{
		if (model.HasGraphProperty(graph, GraphProperties.Hyperedges))
		{
			_assembler.AddBefore(LayeredPhases.P4NodePlacement, LayoutProcessor.HyperedgeDummyMerger);
			_assembler.AddBefore(LayeredPhases.P3NodeOrdering, LayoutProcessor.InvertedPortProcessor);
		}

		if (model.HasGraphProperty(graph, GraphProperties.NonFreePorts))
		{
			_assembler.AddBefore(LayeredPhases.P3NodeOrdering, LayoutProcessor.InvertedPortProcessor);
			if (model.HasGraphProperty(graph, GraphProperties.NorthSouthPorts))
			{
				_assembler.AddBefore(LayeredPhases.P3NodeOrdering, LayoutProcessor.NorthSouthPortPreprocessor);
				_assembler.AddAfter(LayeredPhases.P5EdgeRouting, LayoutProcessor.NorthSouthPortPostprocessor);
			}
		}

		if (model.HasGraphProperty(graph, GraphProperties.ExternalPorts))
		{
			_assembler.AddBefore(LayeredPhases.P3NodeOrdering, LayoutProcessor.HierarchicalPortConstraintProcessor);
			_assembler.AddBefore(LayeredPhases.P4NodePlacement, LayoutProcessor.HierarchicalPortDummySizeProcessor);
			_assembler.AddAfter(LayeredPhases.P5EdgeRouting, LayoutProcessor.HierarchicalPortOrthogonalEdgeRouter);
		}

		if (model.HasGraphProperty(graph, GraphProperties.SelfLoops))
		{
			_assembler.AddBefore(LayeredPhases.P1CycleBreaking, LayoutProcessor.SelfLoopPreprocessor);
			_assembler.AddAfter(LayeredPhases.P5EdgeRouting, LayoutProcessor.SelfLoopPostprocessor);
			_assembler.AddBefore(LayeredPhases.P4NodePlacement, LayoutProcessor.SelfLoopPortRestorer);
			_assembler.AddBefore(LayeredPhases.P4NodePlacement, LayoutProcessor.SelfLoopRouter);
		}

		if (model.HasGraphProperty(graph, GraphProperties.CenterLabels))
		{
			_assembler.AddBefore(LayeredPhases.P2Layering, LayoutProcessor.LabelDummyInserter);
			_assembler.AddBefore(LayeredPhases.P4NodePlacement, LayoutProcessor.LabelDummySwitcher);
			_assembler.AddBefore(LayeredPhases.P4NodePlacement, LayoutProcessor.LabelSideSelector);
			_assembler.AddAfter(LayeredPhases.P5EdgeRouting, LayoutProcessor.LabelDummyRemover);
		}

		if (model.HasGraphProperty(graph, GraphProperties.EndLabels))
		{
			_assembler.AddBefore(LayeredPhases.P4NodePlacement, LayoutProcessor.LabelSideSelector);
			_assembler.AddBefore(LayeredPhases.P4NodePlacement, LayoutProcessor.EndLabelPreprocessor);
			_assembler.AddAfter(LayeredPhases.P5EdgeRouting, LayoutProcessor.EndLabelPostprocessor);
		}
	}

	/// <summary><c>getPhaseIndependentLayoutProcessorConfiguration</c> for mermaid's options.</summary>
	private void AddPhaseIndependentConfiguration(RrkModel model, int graph)
	{
		_assembler.AddBefore(LayeredPhases.P4NodePlacement, LayoutProcessor.InnermostNodeMarginCalculator);
		_assembler.AddBefore(LayeredPhases.P4NodePlacement, LayoutProcessor.LabelAndNodeSizeProcessor);
		_assembler.AddBefore(LayeredPhases.P5EdgeRouting, LayoutProcessor.LayerSizeAndGraphHeightCalculator);
		_assembler.AddAfter(LayeredPhases.P5EdgeRouting, LayoutProcessor.EndLabelSorter);

		if (model.GraphHierarchy(graph) == HierarchyHandling.IncludeChildren)
			_assembler.AddAfter(LayeredPhases.P5EdgeRouting, LayoutProcessor.HierarchicalNodeResizer);

		_assembler.AddBefore(LayeredPhases.P3NodeOrdering, LayoutProcessor.PortSideProcessor);

		switch (model.GraphDirection(graph))
		{
			case Direction.Left or Direction.Down or Direction.Up:
				_assembler.AddBefore(LayeredPhases.P1CycleBreaking, LayoutProcessor.DirectionPreprocessor);
				_assembler.AddAfter(LayeredPhases.P5EdgeRouting, LayoutProcessor.DirectionPostprocessor);
				break;
		}

		if (ActivateGreedySwitchFor(model, graph))
			_assembler.AddBefore(LayeredPhases.P4NodePlacement, LayoutProcessor.TwoSidedGreedySwitch);

		if (model.ConsidersModelOrder(graph))
			_assembler.AddBefore(LayeredPhases.P3NodeOrdering, LayoutProcessor.SortByInputOrderOfModel);
	}
}
