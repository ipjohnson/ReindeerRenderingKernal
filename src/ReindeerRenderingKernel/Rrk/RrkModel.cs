// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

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

	/// <summary>The spacings between nodes by their types, which <c>GraphConfigurator</c> gives every graph.</summary>
	public readonly Spacings NodeTypeSpacings;

	private int _graphCount;
	private int[] _graphParentNode = new int[FirstLength];
	private int[] _graphLayerlessNodes = new int[FirstLength];
	private int[] _graphLayers = new int[FirstLength];
	private int[] _graphOrigin = new int[FirstLength];
	private int[] _graphDirection = new int[FirstLength];
	private int[] _graphProperties = new int[FirstLength];
	private int[] _graphMaxModelOrderNodes = new int[FirstLength];
	private bool[] _graphSpacingSet = new bool[FirstLength * SpacingOptions];
	public double[] GraphWidth = new double[FirstLength];
	public double[] GraphHeight = new double[FirstLength];
	public double[] GraphOffsetX = new double[FirstLength];
	public double[] GraphOffsetY = new double[FirstLength];
	public double[] GraphPadding = new double[FirstLength * 4];

	/// <summary>Each graph's value of each <see cref="SpacingOption"/>, at the graph's id times <see cref="SpacingOptions"/>.</summary>
	public double[] GraphSpacing = new double[FirstLength * SpacingOptions];

	private int _layerCount;
	private int[] _layerGraph = new int[FirstLength];
	private int[] _layerNodes = new int[FirstLength];
	public double[] LayerWidth = new double[FirstLength];
	public double[] LayerHeight = new double[FirstLength];

	public RrkModel()
	{
		NodeTypeSpacings = new Spacings(this);
	}

	public int GraphCount => _graphCount;

	public int LayerCount => _layerCount;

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
		Lists.Reset();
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
		GraphWidth[graph] = 0.0;
		GraphHeight[graph] = 0.0;
		GraphOffsetX[graph] = 0.0;
		GraphOffsetY[graph] = 0.0;
		Array.Fill(GraphPadding, 0.0, graph * 4, 4);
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
		}

		_layerGraph[layer] = graph;
		_layerNodes[layer] = Lists.Create();
		LayerWidth[layer] = 0.0;
		LayerHeight[layer] = 0.0;
		_layerCount = layer + 1;
		return layer;
	}

	public int LayerGraph(int layer) => _layerGraph[layer];

	/// <summary>The list of the layer's nodes in their order.</summary>
	public int LayerNodes(int layer) => _layerNodes[layer];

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
		_graphSpacingSet = RrkScratch.GrowBools(_graphSpacingSet, length * SpacingOptions);
		GraphWidth = RrkScratch.GrowDoubles(GraphWidth, length);
		GraphHeight = RrkScratch.GrowDoubles(GraphHeight, length);
		GraphOffsetX = RrkScratch.GrowDoubles(GraphOffsetX, length);
		GraphOffsetY = RrkScratch.GrowDoubles(GraphOffsetY, length);
		GraphPadding = RrkScratch.GrowDoubles(GraphPadding, length * 4);
		GraphSpacing = RrkScratch.GrowDoubles(GraphSpacing, length * SpacingOptions);
	}
}
