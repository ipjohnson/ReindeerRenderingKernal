// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace ReindeerRenderingKernel;

/// <summary>
/// The processors of ELK's <c>ILayoutProcessor</c> that run for mermaid's options. The intermediate processors come
/// first, the values of <c>IntermediateProcessorStrategy</c> that mermaid's options reach, in that enum's order, which
/// <see cref="AlgorithmAssembler"/> sorts a slot by. The five phases follow, as <c>GraphConfigurator</c> picks them for
/// mermaid's options and ELK's default cycle breaking, and then the two processors <c>ElkLayered.doCompoundLayout</c> runs round the others.
/// </summary>
internal enum LayoutProcessor
{
	DirectionPreprocessor,
	EdgeAndLayerConstraintEdgeReverser,
	LabelDummyInserter,
	SelfLoopPreprocessor,
	LayerConstraintPreprocessor,
	LayerConstraintPostprocessor,
	HierarchicalPortConstraintProcessor,
	LongEdgeSplitter,
	PortSideProcessor,
	InvertedPortProcessor,
	PortListSorter,
	SortByInputOrderOfModel,
	NorthSouthPortPreprocessor,
	TwoSidedGreedySwitch,
	SelfLoopPortRestorer,
	InLayerConstraintProcessor,
	LabelAndNodeSizeProcessor,
	InnermostNodeMarginCalculator,
	SelfLoopRouter,
	EndLabelPreprocessor,
	LabelDummySwitcher,
	LabelSideSelector,
	HyperedgeDummyMerger,
	HierarchicalPortDummySizeProcessor,
	LayerSizeAndGraphHeightCalculator,
	HierarchicalPortPositionProcessor,
	HierarchicalPortOrthogonalEdgeRouter,
	LongEdgeJoiner,
	SelfLoopPostprocessor,
	NorthSouthPortPostprocessor,
	LabelDummyRemover,
	EndLabelSorter,
	ReversedEdgeRestorer,
	EndLabelPostprocessor,
	HierarchicalNodeResizer,
	DirectionPostprocessor,

	/// <summary><c>p1cycles.DepthFirstCycleBreaker</c>, mermaid's <c>cycleBreaking.strategy</c>.</summary>
	DepthFirstCycleBreaker,

	/// <summary><c>p1cycles.GreedyCycleBreaker</c>, ELK's default <c>cycleBreaking.strategy</c>.</summary>
	GreedyCycleBreaker,

	/// <summary><c>p2layers.NetworkSimplexLayerer</c>, ELK's default and mermaid's <c>layering.strategy</c>.</summary>
	NetworkSimplexLayerer,

	/// <summary><c>p3order.LayerSweepCrossingMinimizer</c> of the type <c>BARYCENTER</c>, ELK's default.</summary>
	LayerSweepCrossingMinimizer,

	/// <summary><c>p4nodes.bk.BKNodePlacer</c>, mermaid's <c>nodePlacement.strategy</c>.</summary>
	BKNodePlacer,

	/// <summary><c>p5edges.OrthogonalEdgeRouter</c>, ELK's default <c>edgeRouting</c>.</summary>
	OrthogonalEdgeRouter,

	CompoundGraphPreprocessor,
	CompoundGraphPostprocessor,
}
