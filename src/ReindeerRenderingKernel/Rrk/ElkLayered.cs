// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>ElkLayered</c>: the drivers that prepare each graph of a run with <see cref="GraphConfigurator"/> and run
/// its processors in ELK's order. <see cref="DoCompoundLayout"/> lays out a run whose root includes its children, and
/// <see cref="DoLayout"/> a separate container's run, component by component.
/// </summary>
/// <remarks>
/// A processor that is not built yet is a gap: it is in its graph's list and in the trace, and changes nothing. So far
/// the built ones are <see cref="GraphTransformer"/>, the graph properties of <see cref="CompoundGraphPreprocessor"/>,
/// <see cref="LongEdgeSplitter"/>, <see cref="PortSideProcessor"/>, <see cref="PortListSorter"/>,
/// <see cref="SortByInputModelProcessor"/>, <see cref="InLayerConstraintProcessor"/>, <see cref="LongEdgeJoiner"/>,
/// <see cref="LabelAndNodeSizeProcessor"/>, <see cref="InnermostNodeMarginCalculator"/> and
/// <see cref="LayerSizeAndGraphHeightCalculator"/>.
/// <c>ComponentsProcessor.combine</c> and <c>resizeGraph</c> of <see cref="DoLayout"/> are gaps too.
/// <see cref="LabelDummyInserter"/> and <see cref="NetworkSimplexLayerer"/> are built and are gaps here still: the
/// network simplex needs a graph without cycles and without edges across a container's border, which the cycle breaker
/// and the compound graph preprocessor make, and neither is built yet.
/// </remarks>
internal sealed class ElkLayered
{
	private const int FirstLength = 16;

	private readonly GraphConfigurator _configurator = new GraphConfigurator();
	private readonly ComponentsProcessor _components = new ComponentsProcessor();
	private readonly CompoundGraphPreprocessor _compoundPreprocessor = new CompoundGraphPreprocessor();
	private readonly GraphTransformer _transformer = new GraphTransformer();
	private readonly LabelAndNodeSizeProcessor _labelAndNodeSize = new LabelAndNodeSizeProcessor();
	private readonly InnermostNodeMarginCalculator _innermostNodeMargins = new InnermostNodeMarginCalculator();
	private readonly PortListSorter _portListSorter;
	private readonly InLayerConstraintProcessor _inLayerConstraints = new InLayerConstraintProcessor();

	/// <summary>The processor that sorts by model order, whose trace a test reads.</summary>
	public readonly SortByInputModelProcessor SortByInputModel;

	private int[] _graphs = new int[FirstLength];
	private int[] _search = new int[FirstLength];
	private int[] _positions = new int[FirstLength];

	private bool _tracing;
	private int _traceCount;
	private int[] _traceGraph = new int[FirstLength];
	private int[] _traceProcessor = new int[FirstLength];
	private int[] _traceSideSelection = new int[FirstLength];

	public ElkLayered(RrkScratch scratch)
	{
		_portListSorter = new PortListSorter(scratch);
		SortByInputModel = new SortByInputModelProcessor(scratch);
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

	/// <summary>The graph of the processor run at <paramref name="index"/> of the trace.</summary>
	public int TraceGraph(int index) => _traceGraph[index];

	public LayoutProcessor TraceProcessor(int index) => (LayoutProcessor)_traceProcessor[index];

	/// <summary>The graph's <c>edgeLabels.sideSelection</c> when the processor ran, which <c>LabelSideSelector</c> names in ELK's log.</summary>
	public EdgeLabelSideSelection TraceSideSelection(int index) => (EdgeLabelSideSelection)_traceSideSelection[index];

	/// <summary>
	/// Lays out a graph that does not include its children, as <c>doLayout</c>: prepares it, splits it into components
	/// and runs the graph's processors on each.
	/// </summary>
	public void DoLayout(RrkModel model, int graph)
	{
		_configurator.PrepareGraphForLayout(model, graph);
		var lists = model.Lists;
		var components = _components.Split(model, graph);
		for (var i = 0; i < lists.Count(components); i++)
			Layout(model, lists.Get(components, i));
	}

	/// <summary>
	/// Lays out a graph and its nested graphs as one, as <c>doCompoundLayout</c>: the compound graph preprocessor, then
	/// <c>hierarchicalLayout</c>, then the compound graph postprocessor.
	/// </summary>
	public void DoCompoundLayout(RrkModel model, int graph)
	{
		Process(model, graph, LayoutProcessor.CompoundGraphPreprocessor);
		HierarchicalLayout(model, graph);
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
					}
					else
					{
						if (model.ParentNode(graph) < 0)
							Process(model, graph, processor);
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

	/// <summary>Runs the graph's processors in turn, as <c>layout</c>.</summary>
	private void Layout(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var processors = model.Processors(graph);
		for (var i = 0; i < lists.Count(processors); i++)
			Process(model, graph, (LayoutProcessor)lists.Get(processors, i));
	}

	/// <summary>Whether the processor implements <c>IHierarchyAwareLayoutProcessor</c>, as <c>LayerSweepCrossingMinimizer</c> does.</summary>
	private static bool IsHierarchyAware(LayoutProcessor processor) =>
		processor == LayoutProcessor.LayerSweepCrossingMinimizer || processor == LayoutProcessor.TwoSidedGreedySwitch;

	private void Process(RrkModel model, int graph, LayoutProcessor processor)
	{
		if (_tracing)
			Record(model, graph, processor);
		switch (processor)
		{
			case LayoutProcessor.CompoundGraphPreprocessor:
				_compoundPreprocessor.Process(model, graph);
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
			case LayoutProcessor.LongEdgeJoiner:
				LongEdgeJoiner.Process(model, graph);
				break;
		}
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
