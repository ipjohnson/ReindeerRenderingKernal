// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace ReindeerRenderingKernel;

/// <summary>What <see cref="ElkLayered.Observe"/> calls after each processor, with its graph.</summary>
internal delegate void ProcessorObserver(int graph, LayoutProcessor processor);

/// <summary>
/// ELK's <c>ElkLayered</c>: the drivers that prepare each graph of a run with <see cref="GraphConfigurator"/> and run
/// its processors in ELK's order. <see cref="DoCompoundLayout"/> lays out a run whose root includes its children, and
/// <see cref="DoLayout"/> a separate container's run, component by component.
/// </summary>
/// <remarks>
/// P3, <see cref="LayerSweepCrossingMinimizer"/>, runs once on a run's root for every graph of the run. The greedy switch
/// of a separate run is a second <see cref="LayerSweepCrossingMinimizer"/>, of the type
/// <see cref="CrossMinType.TwoSidedGreedySwitch"/>, which runs on each component after P3.
/// <see cref="GreedyCycleBreaker"/> draws from the graph's <see cref="RrkModel.GraphRandom"/> before them, and
/// <see cref="SelfLoopRouter"/>, <see cref="OrthogonalEdgeRouter"/> and
/// <see cref="HierarchicalPortOrthogonalEdgeRouter"/> draw from the graph's <see cref="RrkModel.GraphRandom"/>, after
/// the draws of the two minimisers.
/// </remarks>
internal sealed class ElkLayered
{
	private const int FirstLength = 16;

	private readonly GraphConfigurator _configurator = new GraphConfigurator();
	private readonly ComponentsProcessor _components;
	private readonly CompoundGraphPreprocessor _compoundPreprocessor;
	private readonly CompoundGraphPostprocessor _compoundPostprocessor;
	private readonly GraphTransformer _transformer = new GraphTransformer();
	private readonly LabelAndNodeSizeProcessor _labelAndNodeSize = new LabelAndNodeSizeProcessor();
	private readonly InnermostNodeMarginCalculator _innermostNodeMargins = new InnermostNodeMarginCalculator();
	private readonly PortListSorter _portListSorter;
	private readonly InLayerConstraintProcessor _inLayerConstraints = new InLayerConstraintProcessor();
	private readonly LabelDummySwitcher _labelDummySwitcher = new LabelDummySwitcher();
	private readonly LabelSideSelector _labelSideSelector = new LabelSideSelector();
	private readonly EdgeAndLayerConstraintEdgeReverser _edgeReverser = new EdgeAndLayerConstraintEdgeReverser();
	private readonly DepthFirstCycleBreaker _cycleBreaker = new DepthFirstCycleBreaker();
	private readonly GreedyCycleBreaker _greedyCycleBreaker = new GreedyCycleBreaker();
	private readonly LabelDummyInserter _labelDummyInserter = new LabelDummyInserter();
	private readonly LayerConstraintPreprocessor _layerConstraintPreprocessor = new LayerConstraintPreprocessor();
	private readonly NetworkSimplexLayerer _layerer = new NetworkSimplexLayerer();
	private readonly LayerConstraintPostprocessor _layerConstraintPostprocessor = new LayerConstraintPostprocessor();
	private readonly ReversedEdgeRestorer _reversedEdgeRestorer = new ReversedEdgeRestorer();
	private readonly SelfLoopPreProcessor _selfLoopPreProcessor = new SelfLoopPreProcessor();
	private readonly SelfLoopPortRestorer _selfLoopPortRestorer;
	private readonly SelfLoopRouter _selfLoopRouter;
	private readonly OrthogonalEdgeRouter _edgeRouter;
	private readonly RrkScratch _scratch;
	private readonly EndLabelPreprocessor _endLabelPreprocessor = new EndLabelPreprocessor();
	private readonly EndLabelSorter _endLabelSorter;
	private readonly EndLabelPostprocessor _endLabelPostprocessor;
	private readonly HierarchicalPortConstraintProcessor _hierarchicalPortConstraints;
	private readonly InvertedPortProcessor _invertedPorts = new InvertedPortProcessor();
	private readonly HyperedgeDummyMerger _hyperedgeDummyMerger = new HyperedgeDummyMerger();
	private readonly HierarchicalPortDummySizeProcessor _hierarchicalPortDummySizes = new HierarchicalPortDummySizeProcessor();
	private readonly HierarchicalPortOrthogonalEdgeRouter _hierarchicalPortRouter;
	private readonly LayerSweepCrossingMinimizer _greedySwitch;

	/// <summary>The processor that sorts by model order, whose trace a test reads.</summary>
	public readonly SortByInputModelProcessor SortByInputModel;

	/// <summary>P3, which a test reads the holders of.</summary>
	public readonly LayerSweepCrossingMinimizer CrossingMinimizer;

	/// <summary>P4, whose layouts a test reads.</summary>
	public readonly BKNodePlacer NodePlacer;

	private int[] _graphs = RrkScratch.NoInts;
	private int[] _search = RrkScratch.NoInts;
	private int[] _positions = RrkScratch.NoInts;

	private bool _stopping;
	private bool _stopped;
	private LayoutProcessor _stopAfter;

	private bool _observing;
	private ProcessorObserver _observer;

	private bool _tracing;
	private int _traceCount;
	private int[] _traceGraph = RrkScratch.NoInts;
	private int[] _traceProcessor = RrkScratch.NoInts;
	private int[] _traceSideSelection = RrkScratch.NoInts;

	public ElkLayered(RrkScratch scratch)
	{
		_scratch = scratch;
		_components = new ComponentsProcessor(scratch);
		_compoundPreprocessor = new CompoundGraphPreprocessor(scratch);
		_compoundPostprocessor = new CompoundGraphPostprocessor(_compoundPreprocessor);
		_portListSorter = new PortListSorter(scratch);
		_edgeRouter = new OrthogonalEdgeRouter(scratch);
		_selfLoopPortRestorer = new SelfLoopPortRestorer(scratch);
		_selfLoopRouter = new SelfLoopRouter(scratch);
		_endLabelSorter = new EndLabelSorter(scratch);
		_endLabelPostprocessor = new EndLabelPostprocessor(scratch);
		_hierarchicalPortConstraints = new HierarchicalPortConstraintProcessor(scratch);
		_hierarchicalPortRouter = new HierarchicalPortOrthogonalEdgeRouter(scratch);
		_observer = Ignore;
		SortByInputModel = new SortByInputModelProcessor(scratch);
		NodePlacer = new BKNodePlacer(scratch);
		CrossingMinimizer = new LayerSweepCrossingMinimizer(scratch, CrossMinType.Barycenter);
		_greedySwitch = new LayerSweepCrossingMinimizer(scratch, CrossMinType.TwoSidedGreedySwitch);
	}

	/// <summary>The number of processors run since <see cref="StartTrace"/>.</summary>
	public int TraceCount => _traceCount;

	/// <summary>Starts recording each processor run, with its graph, until <see cref="StopTrace"/>.</summary>
	public void StartTrace()
	{
		_tracing = true;
		_traceCount = 0;
	}

	public void StopTrace() => _tracing = false;

	/// <summary>Calls <paramref name="observer"/> after each processor runs until <see cref="StopObserving"/>, so that a test sees each graph as it leaves it.</summary>
	public void Observe(ProcessorObserver observer)
	{
		_observer = observer;
		_observing = true;
	}

	public void StopObserving()
	{
		_observing = false;
		_observer = Ignore;
	}

	private static void Ignore(int graph, LayoutProcessor processor)
	{
	}

	/// <summary>
	/// Makes each graph's processors stop after <paramref name="processor"/> until <see cref="RunToTheEnd"/>, as ELK's
	/// <c>runLayoutTestUntil</c> does, so that a test sees the graph as that processor left it.
	/// </summary>
	public void StopAfter(LayoutProcessor processor)
	{
		_stopping = true;
		_stopAfter = processor;
	}

	public void RunToTheEnd() => _stopping = false;

	/// <summary>The graph of the processor run at <paramref name="index"/> of the trace.</summary>
	public int TraceGraph(int index) => _traceGraph[index];

	public LayoutProcessor TraceProcessor(int index) => (LayoutProcessor)_traceProcessor[index];

	/// <summary>The graph's <c>edgeLabels.sideSelection</c> when the processor ran, which <c>LabelSideSelector</c> names in ELK's log.</summary>
	public EdgeLabelSideSelection TraceSideSelection(int index) => (EdgeLabelSideSelection)_traceSideSelection[index];

	/// <summary>
	/// Lays out a graph that does not include its children, as <c>doLayout</c>: prepares it, splits it into components,
	/// runs the graph's processors on each, packs them back into the graph and resizes it. A run that
	/// <see cref="StopAfter"/> stopped leaves the components apart, so a test sees each as the processor left it.
	/// </summary>
	public void DoLayout(RrkModel model, int graph)
	{
		_stopped = false;
		_configurator.PrepareGraphForLayout(model, graph);
		var lists = model.Lists;
		var components = _components.Split(model, graph);
		for (var i = 0; i < lists.Count(components); i++)
			Layout(model, lists.Get(components, i));
		if (_stopped)
			return;
		_components.Combine(model, components, graph);
		ResizeGraph(model, graph);
	}

	/// <summary>The processor that split and packed the components of the last <see cref="DoLayout"/>, which a test reads.</summary>
	public ComponentsProcessor Components => _components;

	/// <summary>
	/// <c>resizeGraph</c>: the graph's actual size, raised to its minimum size when it has the constraint, with an east or
	/// south external port dummy moved by the growth. It is the code of
	/// <see cref="HierarchicalNodeResizingProcessor.ResizeGraph"/>, which ELK copies into both classes.
	/// </summary>
	private static void ResizeGraph(RrkModel model, int graph) => HierarchicalNodeResizingProcessor.ResizeGraph(model, graph);

	/// <summary>
	/// Lays out a graph and its nested graphs as one, as <c>doCompoundLayout</c>: the compound graph preprocessor, then
	/// <c>hierarchicalLayout</c>, then the compound graph postprocessor. A run that <see cref="StopAfter"/> stopped skips
	/// the postprocessor, as ELK's layout test runs only the graphs' processors, so a test sees the segments.
	/// </summary>
	public void DoCompoundLayout(RrkModel model, int graph)
	{
		_stopped = false;
		Process(model, graph, LayoutProcessor.CompoundGraphPreprocessor);
		HierarchicalLayout(model, graph);
		if (!_stopped)
			Process(model, graph, LayoutProcessor.CompoundGraphPostprocessor);
	}

	/// <summary>
	/// <c>hierarchicalLayout</c>: prepares every graph bottom-up, then runs each graph's processors in that order until
	/// one is hierarchy-aware. The root runs that one for all its graphs, and every graph then goes on from after it.
	/// </summary>
	private void HierarchicalLayout(RrkModel model, int root)
	{
		var count = CollectAllGraphsBottomUp(model, root);
		for (var i = 0; i < count; i++)
		{
			_configurator.PrepareGraphForLayout(model, _graphs[i]);
			_positions[i] = 0;
		}

		var lists = model.Lists;
		var last = count - 1;
		while (_positions[last] < lists.Count(model.Processors(_graphs[last])))
		{
			for (var i = 0; i < count; i++)
			{
				var graph = _graphs[i];
				var processors = model.Processors(graph);
				while (_positions[i] < lists.Count(processors))
				{
					var processor = (LayoutProcessor)lists.Get(processors, _positions[i]);
					_positions[i]++;
					if (!IsHierarchyAware(processor))
					{
						Process(model, graph, processor);
						if (Stops(processor))
							_positions[i] = lists.Count(processors);
					}
					else
					{
						if (model.ParentNode(graph) < 0)
							Process(model, graph, processor);
						if (Stops(processor))
							_positions[i] = lists.Count(processors);
						break;
					}
				}
			}
		}
	}

	/// <summary>
	/// Puts the root and its nested graphs in <c>_graphs</c> as <c>collectAllGraphsBottomUp</c> orders them: the reverse
	/// of a depth-first search that pushes each graph's nested graphs in node order. Returns their number.
	/// </summary>
	private int CollectAllGraphsBottomUp(RrkModel model, int root)
	{
		var lists = model.Lists;
		var count = PushGraph(0, root);
		var top = PushSearch(0, root);
		while (top > 0)
		{
			top--;
			var next = _search[top];
			var nodes = model.LayerlessNodes(next);
			for (var i = 0; i < lists.Count(nodes); i++)
			{
				var nested = model.NestedGraph(lists.Get(nodes, i));
				if (nested >= 0)
				{
					count = PushGraph(count, nested);
					top = PushSearch(top, nested);
				}
			}
		}

		for (var low = 0; low < count / 2; low++)
		{
			var high = count - 1 - low;
			var swap = _graphs[low];
			_graphs[low] = _graphs[high];
			_graphs[high] = swap;
		}

		_positions = RrkScratch.GrowInts(_positions, count);
		return count;
	}

	private int PushGraph(int count, int graph)
	{
		_graphs = RrkScratch.GrowInts(_graphs, count + 1);
		_graphs[count] = graph;
		return count + 1;
	}

	private int PushSearch(int count, int graph)
	{
		_search = RrkScratch.GrowInts(_search, count + 1);
		_search[count] = graph;
		return count + 1;
	}

	/// <summary>
	/// Runs the graph's processors in turn, then moves every node from its layer to the end of the layerless nodes and
	/// drops the layers, as <c>layout</c>.
	/// </summary>
	private void Layout(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var processors = model.Processors(graph);
		for (var i = 0; i < lists.Count(processors); i++)
		{
			var processor = (LayoutProcessor)lists.Get(processors, i);
			Process(model, graph, processor);
			if (Stops(processor))
				return;
		}

		var layers = model.Layers(graph);
		var layerless = model.LayerlessNodes(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
				lists.Add(layerless, lists.Get(nodes, n));
			lists.Clear(nodes);
		}

		for (var n = 0; n < lists.Count(layerless); n++)
			model.SetLayer(lists.Get(layerless, n), -1);
		lists.Clear(layers);
	}

	private bool Stops(LayoutProcessor processor)
	{
		if (!_stopping || processor != _stopAfter)
			return false;
		_stopped = true;
		return true;
	}

	/// <summary>Whether the processor implements <c>IHierarchyAwareLayoutProcessor</c>, as <c>LayerSweepCrossingMinimizer</c> does.</summary>
	private static bool IsHierarchyAware(LayoutProcessor processor) =>
		processor == LayoutProcessor.LayerSweepCrossingMinimizer || processor == LayoutProcessor.TwoSidedGreedySwitch;

	private void Process(RrkModel model, int graph, LayoutProcessor processor)
	{
		_scratch.CheckNow();
		if (_tracing)
			Record(model, graph, processor);
		switch (processor)
		{
			case LayoutProcessor.CompoundGraphPreprocessor:
				_compoundPreprocessor.Process(model, graph);
				break;
			case LayoutProcessor.CompoundGraphPostprocessor:
				_compoundPostprocessor.Process(model, graph);
				break;
			case LayoutProcessor.DirectionPreprocessor:
				_transformer.Process(model, graph, GraphTransformerMode.ToInputDirection);
				break;
			case LayoutProcessor.DirectionPostprocessor:
				_transformer.Process(model, graph, GraphTransformerMode.ToInternalLtr);
				break;
			case LayoutProcessor.LabelAndNodeSizeProcessor:
				_labelAndNodeSize.Process(model, graph);
				break;
			case LayoutProcessor.InnermostNodeMarginCalculator:
				_innermostNodeMargins.Process(model, graph);
				break;
			case LayoutProcessor.LayerSizeAndGraphHeightCalculator:
				LayerSizeAndGraphHeightCalculator.Process(model, graph);
				break;
			case LayoutProcessor.LongEdgeSplitter:
				LongEdgeSplitter.Process(model, graph);
				break;
			case LayoutProcessor.PortSideProcessor:
				PortSideProcessor.Process(model, graph);
				break;
			case LayoutProcessor.PortListSorter:
				_portListSorter.Process(graph);
				break;
			case LayoutProcessor.SortByInputOrderOfModel:
				SortByInputModel.Process(graph);
				break;
			case LayoutProcessor.InLayerConstraintProcessor:
				_inLayerConstraints.Process(model, graph);
				break;
			case LayoutProcessor.LabelDummySwitcher:
				_labelDummySwitcher.Process(model, graph);
				break;
			case LayoutProcessor.LabelSideSelector:
				_labelSideSelector.Process(model, graph);
				break;
			case LayoutProcessor.OrthogonalEdgeRouter:
				_edgeRouter.Process(model, graph, model.GraphRandom(graph));
				break;
			case LayoutProcessor.LongEdgeJoiner:
				LongEdgeJoiner.Process(model, graph);
				break;
			case LayoutProcessor.LabelDummyRemover:
				LabelDummyRemover.Process(model, graph);
				break;
			case LayoutProcessor.EndLabelPreprocessor:
				_endLabelPreprocessor.Process(_scratch, graph);
				break;
			case LayoutProcessor.EndLabelSorter:
				_endLabelSorter.Process(graph);
				break;
			case LayoutProcessor.EndLabelPostprocessor:
				_endLabelPostprocessor.Process(graph);
				break;
			case LayoutProcessor.EdgeAndLayerConstraintEdgeReverser:
				_edgeReverser.Process(model, graph);
				break;
			case LayoutProcessor.SelfLoopPreprocessor:
				_selfLoopPreProcessor.Process(model, graph);
				break;
			case LayoutProcessor.DepthFirstCycleBreaker:
				_cycleBreaker.Process(model, graph);
				break;
			case LayoutProcessor.GreedyCycleBreaker:
				_greedyCycleBreaker.Process(model, graph);
				break;
			case LayoutProcessor.LabelDummyInserter:
				_labelDummyInserter.Process(model, graph);
				break;
			case LayoutProcessor.LayerConstraintPreprocessor:
				_layerConstraintPreprocessor.Process(model, graph);
				break;
			case LayoutProcessor.NetworkSimplexLayerer:
				_layerer.Process(model, graph);
				break;
			case LayoutProcessor.LayerConstraintPostprocessor:
				_layerConstraintPostprocessor.Process(model, graph);
				break;
			case LayoutProcessor.LayerSweepCrossingMinimizer:
				CrossingMinimizer.Process(graph);
				break;
			case LayoutProcessor.TwoSidedGreedySwitch:
				_greedySwitch.Process(graph);
				break;
			case LayoutProcessor.SelfLoopPortRestorer:
				_selfLoopPortRestorer.Process(graph);
				break;
			case LayoutProcessor.SelfLoopRouter:
				_selfLoopRouter.Process(graph);
				break;
			case LayoutProcessor.SelfLoopPostprocessor:
				SelfLoopPostProcessor.Process(model, graph);
				break;
			case LayoutProcessor.ReversedEdgeRestorer:
				_reversedEdgeRestorer.Process(model, graph);
				break;
			case LayoutProcessor.BKNodePlacer:
				NodePlacer.Process(model, graph);
				break;
			case LayoutProcessor.HierarchicalNodeResizer:
				HierarchicalNodeResizingProcessor.Process(model, graph);
				break;
			case LayoutProcessor.HierarchicalPortConstraintProcessor:
				_hierarchicalPortConstraints.Process(graph);
				break;
			case LayoutProcessor.InvertedPortProcessor:
				_invertedPorts.Process(model, graph);
				break;
			case LayoutProcessor.HyperedgeDummyMerger:
				_hyperedgeDummyMerger.Process(model, graph);
				break;
			case LayoutProcessor.HierarchicalPortDummySizeProcessor:
				_hierarchicalPortDummySizes.Process(model, graph);
				break;
			case LayoutProcessor.HierarchicalPortPositionProcessor:
				HierarchicalPortPositionProcessor.Process(model, graph);
				break;
			case LayoutProcessor.HierarchicalPortOrthogonalEdgeRouter:
				_hierarchicalPortRouter.Process(graph, model.GraphRandom(graph));
				break;
		}

		if (_observing)
			_observer(graph, processor);
	}

	private void Record(RrkModel model, int graph, LayoutProcessor processor)
	{
		var index = _traceCount;
		if (index == _traceGraph.Length)
		{
			_traceGraph = RrkScratch.GrowInts(_traceGraph, index + 1);
			_traceProcessor = RrkScratch.GrowInts(_traceProcessor, index + 1);
			_traceSideSelection = RrkScratch.GrowInts(_traceSideSelection, index + 1);
		}

		_traceGraph[index] = graph;
		_traceProcessor[index] = (int)processor;
		_traceSideSelection[index] = (int)model.GraphEdgeLabelSideSelection(graph);
		_traceCount = index + 1;
	}
}
