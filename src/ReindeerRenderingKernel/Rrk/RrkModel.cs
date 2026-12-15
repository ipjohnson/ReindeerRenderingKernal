// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

namespace ReindeerRenderingKernel;

/// <summary>
/// ELK's graph model for one layout run, as arrays indexed by element id: the graphs of <c>LGraph</c>, the layers of
/// <c>Layer</c>, the nodes of <c>LNode</c>, the ports of <c>LPort</c>, the edges of <c>LEdge</c> and the labels of
/// <c>LLabel</c>. A margin of <c>LMargin</c> and a padding of <c>LPadding</c> are four values at four times the id, in the
/// order <see cref="Top"/>, <see cref="Bottom"/>, <see cref="Left"/>, <see cref="Right"/>. Each list of an element, such
/// as a node's ports, is a list of <see cref="Lists"/> in ELK's order. An id is the element's place in the order it was
/// made, and -1 is ELK's null. <see cref="RrkScratch"/> holds one model, and <see cref="Reset"/> empties it and keeps
/// every array, so a run no larger than one before allocates nothing.
/// </summary>
/// <remarks>
/// Positions, sizes, margins and paddings are public arrays that a stage reads and writes as ELK does a <c>KVector</c>.
/// Making an element may replace the arrays of its kind, so a stage reads the field again after it makes one.
/// </remarks>
internal sealed partial class RrkModel
{
	public const int Top = 0;
	public const int Bottom = 1;
	public const int Left = 2;
	public const int Right = 3;

	/// <summary>The number of values of <see cref="SpacingOption"/>, each graph's row of <see cref="GraphSpacing"/>.</summary>
	public const int SpacingOptions = 14;

	private const int FirstLength = 16;

	public readonly RrkLists Lists = new RrkLists();

	/// <summary>The label cells of the nodes' <c>END_LABELS</c>, which <see cref="EndLabelPreprocessor"/> makes.</summary>
	public readonly CellSystem EndLabelCells = new CellSystem();

	/// <summary>The spacings between nodes by their types, which <c>GraphConfigurator</c> gives every graph.</summary>
	public readonly Spacings NodeTypeSpacings;

	/// <summary>The self loops of the nodes that have any, which <see cref="SelfLoopPreProcessor"/> takes out of the graph.</summary>
	public readonly SelfLoopHolder SelfLoopHolders;

	public readonly SelfHyperLoop SelfHyperLoops;

	public readonly SelfLoopPort SelfLoopPorts;

	public readonly SelfLoopEdge SelfLoopEdges;

	/// <summary>The labels of the self hyper loops whose edges have any, as <see cref="SelfHyperLoop"/> gathers them.</summary>
	public readonly SelfHyperLoopLabels SelfLoopLabels;

	private int _graphCount;
	private int[] _graphParentNode = RrkScratch.NoInts;
	private int[] _graphLayerlessNodes = RrkScratch.NoInts;
	private int[] _graphLayers = RrkScratch.NoInts;
	private int[] _graphOrigin = RrkScratch.NoInts;
	private int[] _graphDirection = RrkScratch.NoInts;
	private int[] _graphProperties = RrkScratch.NoInts;
	private int[] _graphMaxModelOrderNodes = RrkScratch.NoInts;
	private int[] _graphHierarchy = RrkScratch.NoInts;
	private int[] _graphEdgeLabelSideSelection = RrkScratch.NoInts;
	private int[] _graphProcessors = RrkScratch.NoInts;
	private int[] _graphHiddenNodes = RrkScratch.NoInts;
	private int[] _graphEdgeStraightening = RrkScratch.NoInts;
	private int[] _graphRandomSeed = RrkScratch.NoInts;
	private int[] _graphThoroughness = RrkScratch.NoInts;
	private int[] _graphRandom = RrkScratch.NoInts;
	private JavaRandom[] _randoms = new JavaRandom[FirstLength];
	private int _randomCount;
	private int _randomsMade;
	private bool[] _graphConsidersModelOrder = RrkScratch.NoBools;
	private bool[] _graphUnnecessaryBendpoints = RrkScratch.NoBools;
	private int[] _graphFixedAlignment = RrkScratch.NoInts;
	private int[] _graphCycleBreaking = RrkScratch.NoInts;
	private bool[] _graphFavorStraightEdges = RrkScratch.NoBools;
	private int[] _graphSizeConstraints = RrkScratch.NoInts;
	private int[] _graphPortConstraints = RrkScratch.NoInts;
	private int[] _graphExtPortReplacedDummies = RrkScratch.NoInts;
	private bool[] _graphSpacingSet = RrkScratch.NoBools;
	public double[] GraphWidth = RrkScratch.NoDoubles;
	public double[] GraphHeight = RrkScratch.NoDoubles;
	public double[] GraphOffsetX = RrkScratch.NoDoubles;
	public double[] GraphOffsetY = RrkScratch.NoDoubles;
	public double[] GraphPadding = RrkScratch.NoDoubles;

	/// <summary>The graph's <c>nodeSize.minimum</c>, its container's, which ELK does not transpose with the graph.</summary>
	public double[] GraphMinimumWidth = RrkScratch.NoDoubles;

	public double[] GraphMinimumHeight = RrkScratch.NoDoubles;

	/// <summary>The graph's <c>spacing.portsSurrounding</c>, which mermaid sets to one value on every side.</summary>
	public double[] GraphPortsSurrounding = RrkScratch.NoDoubles;

	/// <summary>Each graph's value of each <see cref="SpacingOption"/>, at the graph's id times <see cref="SpacingOptions"/>.</summary>
	public double[] GraphSpacing = RrkScratch.NoDoubles;

	private int _layerCount;
	private int[] _layerGraph = RrkScratch.NoInts;
	private int[] _layerNodes = RrkScratch.NoInts;
	public double[] LayerWidth = RrkScratch.NoDoubles;
	public double[] LayerHeight = RrkScratch.NoDoubles;

	/// <summary>Each layer's <c>id</c>, a number a processor sets for its own use, 0 for a new layer as in Java.</summary>
	public int[] LayerId = RrkScratch.NoInts;

	public RrkModel()
	{
		NodeTypeSpacings = new Spacings(this);
		SelfLoopHolders = new SelfLoopHolder(this);
		SelfHyperLoops = new SelfHyperLoop(this);
		SelfLoopPorts = new SelfLoopPort(this);
		SelfLoopEdges = new SelfLoopEdge(this);
		SelfLoopLabels = new SelfHyperLoopLabels(this);
	}

	public int GraphCount => _graphCount;

	public int LayerCount => _layerCount;

	/// <summary>
	/// The log each random source <see cref="NewGraphRandom"/> makes records its draws in, under its graph's id, or null.
	/// A test sets it.
	/// </summary>
	public JavaRandomLog? RandomLog;

	/// <summary>Empties the model and its lists and keeps their arrays.</summary>
	public void Reset()
	{
		_graphCount = 0;
		_layerCount = 0;
		_nodeCount = 0;
		_portCount = 0;
		_edgeCount = 0;
		_labelCount = 0;
		_pointCount = 0;
		_randomCount = 0;
		Lists.Reset();
		EndLabelCells.Reset();
		SelfLoopHolders.Reset();
		SelfHyperLoops.Reset();
		SelfLoopPorts.Reset();
		SelfLoopEdges.Reset();
		SelfLoopLabels.Reset();
	}

	/// <summary>
	/// A new <c>LGraph</c> with ELK's default spacings. With a node, it is the node's nested graph and the node is its
	/// parent node, as <c>ElkGraphImporter</c> sets both. With -1, it is the run's top-level graph.
	/// </summary>
	public int AddGraph(int parentNode)
	{
		var graph = _graphCount;
		if (graph == _graphParentNode.Length)
			GrowGraphs(graph + 1);
		_graphParentNode[graph] = parentNode;
		_graphLayerlessNodes[graph] = Lists.Create();
		_graphLayers[graph] = Lists.Create();
		_graphOrigin[graph] = -1;
		_graphDirection[graph] = (int)Direction.Undefined;
		_graphProperties[graph] = 0;
		_graphMaxModelOrderNodes[graph] = 0;
		_graphHierarchy[graph] = (int)HierarchyHandling.Inherit;
		_graphEdgeLabelSideSelection[graph] = (int)EdgeLabelSideSelection.SmartDown;
		_graphProcessors[graph] = Lists.Create();
		_graphHiddenNodes[graph] = -1;
		_graphEdgeStraightening[graph] = (int)EdgeStraighteningStrategy.ImproveStraightness;
		_graphRandomSeed[graph] = RrkGraph.DefaultRandomSeed;
		_graphThoroughness[graph] = RrkGraph.DefaultThoroughness;
		_graphRandom[graph] = -1;
		_graphConsidersModelOrder[graph] = false;
		_graphUnnecessaryBendpoints[graph] = false;
		_graphFixedAlignment[graph] = (int)FixedAlignment.None;
		_graphCycleBreaking[graph] = (int)CycleBreakingStrategy.DepthFirst;
		_graphFavorStraightEdges[graph] = false;
		_graphSizeConstraints[graph] = 0;
		_graphPortConstraints[graph] = (int)PortConstraints.Undefined;
		_graphExtPortReplacedDummies[graph] = -1;
		GraphWidth[graph] = 0.0;
		GraphHeight[graph] = 0.0;
		GraphOffsetX[graph] = 0.0;
		GraphOffsetY[graph] = 0.0;
		Array.Fill(GraphPadding, 0.0, graph * 4, 4);
		GraphMinimumWidth[graph] = 0.0;
		GraphMinimumHeight[graph] = 0.0;
		GraphPortsSurrounding[graph] = 0.0;
		for (var option = 0; option < SpacingOptions; option++)
		{
			GraphSpacing[graph * SpacingOptions + option] = LayeredSpacings.Defaults[option];
			_graphSpacingSet[graph * SpacingOptions + option] = false;
		}

		_graphCount = graph + 1;
		if (parentNode >= 0)
			_nodeNestedGraph[parentNode] = graph;
		return graph;
	}

	/// <summary>The node whose nested graph this is, or -1 for a top-level graph.</summary>
	public int ParentNode(int graph) => _graphParentNode[graph];

	/// <summary>The list of the graph's nodes that are in no layer yet.</summary>
	public int LayerlessNodes(int graph) => _graphLayerlessNodes[graph];

	/// <summary>The list of the graph's layers.</summary>
	public int Layers(int graph) => _graphLayers[graph];

	/// <summary>The node of <see cref="RrkGraph"/> whose children the graph holds, ELK's <c>ORIGIN</c>, or -1.</summary>
	public int GraphOrigin(int graph) => _graphOrigin[graph];

	public void SetGraphOrigin(int graph, int origin) => _graphOrigin[graph] = origin;

	/// <summary>The graph's <c>DIRECTION</c>.</summary>
	public Direction GraphDirection(int graph) => (Direction)_graphDirection[graph];

	public void SetGraphDirection(int graph, Direction direction) => _graphDirection[graph] = (int)direction;

	/// <summary>Whether the graph's <c>GRAPH_PROPERTIES</c> hold the property.</summary>
	public bool HasGraphProperty(int graph, GraphProperties property) => (_graphProperties[graph] & (1 << (int)property)) != 0;

	public void AddGraphProperty(int graph, GraphProperties property) => _graphProperties[graph] |= 1 << (int)property;

	/// <summary>The graph's <c>GRAPH_PROPERTIES</c> as bits, <c>1 &lt;&lt; property</c> each.</summary>
	public int GraphPropertyBits(int graph) => _graphProperties[graph];

	/// <summary>The graph's <c>MAX_MODEL_ORDER_NODES</c>: one more than its import's last node model order, or 0.</summary>
	public int MaxModelOrderNodes(int graph) => _graphMaxModelOrderNodes[graph];

	public void SetMaxModelOrderNodes(int graph, int count) => _graphMaxModelOrderNodes[graph] = count;

	/// <summary>The graph's <c>HIERARCHY_HANDLING</c>, its node's in the input.</summary>
	public HierarchyHandling GraphHierarchy(int graph) => (HierarchyHandling)_graphHierarchy[graph];

	public void SetGraphHierarchy(int graph, HierarchyHandling hierarchy) => _graphHierarchy[graph] = (int)hierarchy;

	/// <summary>Whether the graph's <c>considerModelOrder.strategy</c> is other than <c>NONE</c>.</summary>
	public bool ConsidersModelOrder(int graph) => _graphConsidersModelOrder[graph];

	public void SetConsidersModelOrder(int graph, bool consider) => _graphConsidersModelOrder[graph] = consider;

	/// <summary>The graph's <c>randomSeed</c>, which <see cref="GraphConfigurator"/> seeds its random source with.</summary>
	public int RandomSeed(int graph) => _graphRandomSeed[graph];

	public void SetRandomSeed(int graph, int seed) => _graphRandomSeed[graph] = seed;

	/// <summary>The graph's <c>layered.thoroughness</c>, the tries of <see cref="LayerSweepCrossingMinimizer"/>.</summary>
	public int Thoroughness(int graph) => _graphThoroughness[graph];

	public void SetThoroughness(int graph, int thoroughness) => _graphThoroughness[graph] = thoroughness;

	/// <summary>The graph's <c>RANDOM</c>, which <see cref="NewGraphRandom"/> gives it. A component of a graph shares its graph's.</summary>
	public JavaRandom GraphRandom(int graph)
	{
		var index = _graphRandom[graph];
		if (index < 0)
			throw new InvalidOperationException("The graph has no random source before GraphConfigurator prepares it.");
		return _randoms[index]!;
	}

	/// <summary>
	/// Gives the graph a random source of its own seeded with <paramref name="seed"/>, as <c>new Random(randomSeed)</c>.
	/// A source a run before made is seeded again rather than made anew, which gives the same draws.
	/// </summary>
	public void NewGraphRandom(int graph, int seed)
	{
		var index = _randomCount;
		if (index == _randoms.Length)
		{
			var grown = new JavaRandom[index * 2];
			for (var i = 0; i < index; i++)
				grown[i] = _randoms[i]!;
			_randoms = grown;
		}

		if (index == _randomsMade)
		{
			_randoms[index] = new JavaRandom(seed);
			_randomsMade = index + 1;
		}
		else
		{
			var reused = _randoms[index]!;
			reused.StopRecording();
			reused.SetSeed(seed);
		}

		var log = RandomLog;
		if (log != null)
			_randoms[index]!.RecordIn(log, graph);
		_randomCount = index + 1;
		_graphRandom[graph] = index;
	}

	/// <summary>The graph's <c>layered.unnecessaryBendpoints</c>, which <see cref="LongEdgeJoiner"/> reads.</summary>
	public bool UnnecessaryBendpoints(int graph) => _graphUnnecessaryBendpoints[graph];

	public void SetUnnecessaryBendpoints(int graph, bool add) => _graphUnnecessaryBendpoints[graph] = add;

	/// <summary>The graph's <c>layered.nodePlacement.bk.edgeStraightening</c>, which <see cref="BKCompactor"/> reads.</summary>
	public EdgeStraighteningStrategy EdgeStraightening(int graph) => (EdgeStraighteningStrategy)_graphEdgeStraightening[graph];

	public void SetEdgeStraightening(int graph, EdgeStraighteningStrategy strategy) => _graphEdgeStraightening[graph] = (int)strategy;

	/// <summary>The graph's <c>layered.nodePlacement.bk.fixedAlignment</c>, which <see cref="BKNodePlacer"/> reads.</summary>
	public FixedAlignment GraphFixedAlignment(int graph) => (FixedAlignment)_graphFixedAlignment[graph];

	public void SetGraphFixedAlignment(int graph, FixedAlignment alignment) => _graphFixedAlignment[graph] = (int)alignment;

	/// <summary>The graph's <c>layered.cycleBreaking.strategy</c>, which <see cref="GraphConfigurator"/> reads.</summary>
	public CycleBreakingStrategy GraphCycleBreaking(int graph) => (CycleBreakingStrategy)_graphCycleBreaking[graph];

	public void SetGraphCycleBreaking(int graph, CycleBreakingStrategy strategy) => _graphCycleBreaking[graph] = (int)strategy;

	/// <summary>The graph's <c>layered.nodePlacement.favorStraightEdges</c>, which <see cref="GraphConfigurator"/> sets.</summary>
	public bool FavorStraightEdges(int graph) => _graphFavorStraightEdges[graph];

	public void SetFavorStraightEdges(int graph, bool favor) => _graphFavorStraightEdges[graph] = favor;

	/// <summary>The graph's <c>edgeLabels.sideSelection</c>, which <see cref="GraphTransformer"/> transposes.</summary>
	public EdgeLabelSideSelection GraphEdgeLabelSideSelection(int graph) => (EdgeLabelSideSelection)_graphEdgeLabelSideSelection[graph];

	public void SetGraphEdgeLabelSideSelection(int graph, EdgeLabelSideSelection selection) =>
		_graphEdgeLabelSideSelection[graph] = (int)selection;

	/// <summary>The graph's <c>nodeSize.constraints</c> as the bits of <see cref="SizeConstraint"/>, its container's.</summary>
	public int GraphSizeConstraintBits(int graph) => _graphSizeConstraints[graph];

	public void SetGraphSizeConstraintBits(int graph, int bits) => _graphSizeConstraints[graph] = bits;

	/// <summary>The graph's <c>portConstraints</c>, which <see cref="CompoundGraphPreprocessor"/> sets on a graph with external ports.</summary>
	public PortConstraints GraphPortConstraints(int graph) => (PortConstraints)_graphPortConstraints[graph];

	public void SetGraphPortConstraints(int graph, PortConstraints constraints) => _graphPortConstraints[graph] = (int)constraints;

	/// <summary>
	/// The list of the north and south external port dummies <see cref="HierarchicalPortConstraintProcessor"/> took out of
	/// the graph's layers, ELK's <c>EXT_PORT_REPLACED_DUMMIES</c>, or -1 where it is not set.
	/// </summary>
	public int ExtPortReplacedDummies(int graph) => _graphExtPortReplacedDummies[graph];

	public void SetExtPortReplacedDummies(int graph, int list) => _graphExtPortReplacedDummies[graph] = list;

	/// <summary>
	/// The list of the graph's processors, values of <see cref="LayoutProcessor"/> in the order they run, ELK's
	/// <c>PROCESSORS</c>, which <see cref="GraphConfigurator.PrepareGraphForLayout"/> fills.
	/// </summary>
	public int Processors(int graph) => _graphProcessors[graph];

	/// <summary>
	/// The list of the nodes <see cref="LayerConstraintPreprocessor"/> took out of the graph, ELK's <c>HIDDEN_NODES</c>,
	/// or -1 when it hid none.
	/// </summary>
	public int HiddenNodes(int graph) => _graphHiddenNodes[graph];

	public void SetHiddenNodes(int graph, int list) => _graphHiddenNodes[graph] = list;

	/// <summary>
	/// Gives <paramref name="target"/> the properties of <paramref name="source"/>, as <c>LGraph.copyProperties</c> and the
	/// copy of the padding do for a component of <c>ComponentsProcessor.split</c>. The list of processors is shared, as
	/// ELK shares it.
	/// </summary>
	public void CopyGraphProperties(int source, int target)
	{
		_graphOrigin[target] = _graphOrigin[source];
		_graphDirection[target] = _graphDirection[source];
		_graphProperties[target] = _graphProperties[source];
		_graphMaxModelOrderNodes[target] = _graphMaxModelOrderNodes[source];
		_graphHierarchy[target] = _graphHierarchy[source];
		_graphEdgeLabelSideSelection[target] = _graphEdgeLabelSideSelection[source];
		_graphProcessors[target] = _graphProcessors[source];
		_graphHiddenNodes[target] = _graphHiddenNodes[source];
		_graphEdgeStraightening[target] = _graphEdgeStraightening[source];
		_graphRandomSeed[target] = _graphRandomSeed[source];
		_graphThoroughness[target] = _graphThoroughness[source];
		_graphRandom[target] = _graphRandom[source];
		_graphConsidersModelOrder[target] = _graphConsidersModelOrder[source];
		_graphUnnecessaryBendpoints[target] = _graphUnnecessaryBendpoints[source];
		_graphFixedAlignment[target] = _graphFixedAlignment[source];
		_graphCycleBreaking[target] = _graphCycleBreaking[source];
		_graphFavorStraightEdges[target] = _graphFavorStraightEdges[source];
		_graphSizeConstraints[target] = _graphSizeConstraints[source];
		_graphPortConstraints[target] = _graphPortConstraints[source];
		_graphExtPortReplacedDummies[target] = _graphExtPortReplacedDummies[source];
		GraphMinimumWidth[target] = GraphMinimumWidth[source];
		GraphMinimumHeight[target] = GraphMinimumHeight[source];
		Array.Copy(GraphPadding, source * 4, GraphPadding, target * 4, 4);
		GraphPortsSurrounding[target] = GraphPortsSurrounding[source];
		Array.Copy(GraphSpacing, source * SpacingOptions, GraphSpacing, target * SpacingOptions, SpacingOptions);
		Array.Copy(_graphSpacingSet, source * SpacingOptions, _graphSpacingSet, target * SpacingOptions, SpacingOptions);
	}

	/// <summary>The graph's size with its padding, as <c>LGraph.getActualSize</c>.</summary>
	public double ActualWidth(int graph) => GraphWidth[graph] + GraphPadding[graph * 4 + Left] + GraphPadding[graph * 4 + Right];

	public double ActualHeight(int graph) => GraphHeight[graph] + GraphPadding[graph * 4 + Top] + GraphPadding[graph * 4 + Bottom];

	/// <summary>The graph's value of the option: the one set on it, or ELK's default.</summary>
	public double Spacing(int graph, SpacingOption option) => GraphSpacing[graph * SpacingOptions + (int)option];

	/// <summary>Whether the option is set on the graph, as ELK's <c>hasProperty</c> says.</summary>
	public bool HasSpacing(int graph, SpacingOption option) => _graphSpacingSet[graph * SpacingOptions + (int)option];

	public void SetSpacing(int graph, SpacingOption option, double value)
	{
		GraphSpacing[graph * SpacingOptions + (int)option] = value;
		_graphSpacingSet[graph * SpacingOptions + (int)option] = true;
	}

	/// <summary>A new <c>Layer</c> of the graph. It is not in the graph's list of layers until the caller adds it, as in ELK.</summary>
	public int AddLayer(int graph)
	{
		var layer = _layerCount;
		if (layer == _layerGraph.Length)
		{
			_layerGraph = RrkScratch.GrowInts(_layerGraph, layer + 1);
			_layerNodes = RrkScratch.GrowInts(_layerNodes, layer + 1);
			LayerWidth = RrkScratch.GrowDoubles(LayerWidth, layer + 1);
			LayerHeight = RrkScratch.GrowDoubles(LayerHeight, layer + 1);
			LayerId = RrkScratch.GrowInts(LayerId, layer + 1);
		}

		_layerGraph[layer] = graph;
		_layerNodes[layer] = Lists.Create();
		LayerWidth[layer] = 0.0;
		LayerHeight[layer] = 0.0;
		LayerId[layer] = 0;
		_layerCount = layer + 1;
		return layer;
	}

	public int LayerGraph(int layer) => _layerGraph[layer];

	/// <summary>The list of the layer's nodes in their order.</summary>
	public int LayerNodes(int layer) => _layerNodes[layer];

	/// <summary>
	/// A new list of new lists, one per layer of the graph in its order, each with the layer's nodes in their order, as
	/// <c>LGraph.toNodeArray</c> makes an <c>LNode[][]</c>. A change to it leaves the layers as they are.
	/// </summary>
	public int ToNodeArray(int graph)
	{
		var lists = Lists;
		var layers = _graphLayers[graph];
		var array = lists.Create();
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = _layerNodes[lists.Get(layers, l)];
			var copy = lists.Create();
			for (var n = 0; n < lists.Count(nodes); n++)
				lists.Add(copy, lists.Get(nodes, n));
			lists.Add(array, copy);
		}

		return array;
	}

	/// <summary>The layer's index in its graph's layers, or -1, as <c>Layer.getIndex</c>.</summary>
	public int LayerIndex(int layer) => Lists.IndexOf(_graphLayers[_layerGraph[layer]], layer);

	private void GrowGraphs(int length)
	{
		_graphParentNode = RrkScratch.GrowInts(_graphParentNode, length);
		_graphLayerlessNodes = RrkScratch.GrowInts(_graphLayerlessNodes, length);
		_graphLayers = RrkScratch.GrowInts(_graphLayers, length);
		_graphOrigin = RrkScratch.GrowInts(_graphOrigin, length);
		_graphDirection = RrkScratch.GrowInts(_graphDirection, length);
		_graphProperties = RrkScratch.GrowInts(_graphProperties, length);
		_graphMaxModelOrderNodes = RrkScratch.GrowInts(_graphMaxModelOrderNodes, length);
		_graphHierarchy = RrkScratch.GrowInts(_graphHierarchy, length);
		_graphEdgeLabelSideSelection = RrkScratch.GrowInts(_graphEdgeLabelSideSelection, length);
		_graphProcessors = RrkScratch.GrowInts(_graphProcessors, length);
		_graphHiddenNodes = RrkScratch.GrowInts(_graphHiddenNodes, length);
		_graphEdgeStraightening = RrkScratch.GrowInts(_graphEdgeStraightening, length);
		_graphRandomSeed = RrkScratch.GrowInts(_graphRandomSeed, length);
		_graphThoroughness = RrkScratch.GrowInts(_graphThoroughness, length);
		_graphRandom = RrkScratch.GrowInts(_graphRandom, length);
		_graphConsidersModelOrder = RrkScratch.GrowBools(_graphConsidersModelOrder, length);
		_graphUnnecessaryBendpoints = RrkScratch.GrowBools(_graphUnnecessaryBendpoints, length);
		_graphFixedAlignment = RrkScratch.GrowInts(_graphFixedAlignment, length);
		_graphCycleBreaking = RrkScratch.GrowInts(_graphCycleBreaking, length);
		_graphFavorStraightEdges = RrkScratch.GrowBools(_graphFavorStraightEdges, length);
		_graphSizeConstraints = RrkScratch.GrowInts(_graphSizeConstraints, length);
		_graphPortConstraints = RrkScratch.GrowInts(_graphPortConstraints, length);
		_graphExtPortReplacedDummies = RrkScratch.GrowInts(_graphExtPortReplacedDummies, length);
		GraphMinimumWidth = RrkScratch.GrowDoubles(GraphMinimumWidth, length);
		GraphMinimumHeight = RrkScratch.GrowDoubles(GraphMinimumHeight, length);
		_graphSpacingSet = RrkScratch.GrowBools(_graphSpacingSet, _graphParentNode.Length * SpacingOptions);
		GraphWidth = RrkScratch.GrowDoubles(GraphWidth, length);
		GraphHeight = RrkScratch.GrowDoubles(GraphHeight, length);
		GraphOffsetX = RrkScratch.GrowDoubles(GraphOffsetX, length);
		GraphOffsetY = RrkScratch.GrowDoubles(GraphOffsetY, length);
		GraphPadding = RrkScratch.GrowDoubles(GraphPadding, _graphParentNode.Length * 4);
		GraphPortsSurrounding = RrkScratch.GrowDoubles(GraphPortsSurrounding, length);
		GraphSpacing = RrkScratch.GrowDoubles(GraphSpacing, _graphParentNode.Length * SpacingOptions);
	}
}
