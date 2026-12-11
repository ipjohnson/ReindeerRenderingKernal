// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>The nodes of ELK's <c>LNode</c>.</summary>
internal sealed partial class RrkModel
{
	private int _nodeCount;
	private int[] _nodeGraph = new int[FirstLength];
	private int[] _nodeLayer = new int[FirstLength];
	private int[] _nodeType = new int[FirstLength];
	private int[] _nodePorts = new int[FirstLength];
	private int[] _nodeLabels = new int[FirstLength];
	private int[] _nodeNestedGraph = new int[FirstLength];
	public double[] NodeX = new double[FirstLength];
	public double[] NodeY = new double[FirstLength];
	public double[] NodeWidth = new double[FirstLength];
	public double[] NodeHeight = new double[FirstLength];
	public double[] NodeMargin = new double[FirstLength * 4];
	public double[] NodePadding = new double[FirstLength * 4];

	public int NodeCount => _nodeCount;

	/// <summary>
	/// A new <c>LNode</c> of the graph, of type <see cref="NodeType.Normal"/>, in no layer and without ports. It is not in
	/// the graph's layerless nodes until the caller adds it, as in ELK.
	/// </summary>
	public int AddNode(int graph)
	{
		var node = _nodeCount;
		if (node == _nodeGraph.Length)
			GrowNodes(node + 1);
		_nodeGraph[node] = graph;
		_nodeLayer[node] = -1;
		_nodeType[node] = (int)NodeType.Normal;
		_nodePorts[node] = Lists.Create();
		_nodeLabels[node] = Lists.Create();
		_nodeNestedGraph[node] = -1;
		NodeX[node] = 0.0;
		NodeY[node] = 0.0;
		NodeWidth[node] = 0.0;
		NodeHeight[node] = 0.0;
		Array.Fill(NodeMargin, 0.0, node * 4, 4);
		Array.Fill(NodePadding, 0.0, node * 4, 4);
		_nodeCount = node + 1;
		return node;
	}

	public NodeType TypeOf(int node) => (NodeType)_nodeType[node];

	public void SetType(int node, NodeType type) => _nodeType[node] = (int)type;

	/// <summary>The node's graph, or its layer's when it has none, as <c>LNode.getGraph</c>.</summary>
	public int NodeGraph(int node)
	{
		var graph = _nodeGraph[node];
		var layer = _nodeLayer[node];
		return graph < 0 && layer >= 0 ? _layerGraph[layer] : graph;
	}

	public void SetGraph(int node, int graph) => _nodeGraph[node] = graph;

	/// <summary>The node's layer, or -1.</summary>
	public int Layer(int node) => _nodeLayer[node];

	/// <summary>Moves the node from its layer to the end of <paramref name="layer"/>, or into no layer with -1, as <c>LNode.setLayer(Layer)</c>.</summary>
	public void SetLayer(int node, int layer)
	{
		var old = _nodeLayer[node];
		if (old >= 0)
			Lists.Remove(_layerNodes[old], node);
		_nodeLayer[node] = layer;
		if (layer >= 0)
			Lists.Add(_layerNodes[layer], node);
	}

	/// <summary>Moves the node from its layer to <paramref name="index"/> of <paramref name="layer"/>, as <c>LNode.setLayer(int, Layer)</c>.</summary>
	public void SetLayerAt(int node, int index, int layer)
	{
		if (layer >= 0 && (index < 0 || index > Lists.Count(_layerNodes[layer])))
			throw new ArgumentOutOfRangeException(nameof(index), "index must be >= 0 and <= layer node count");
		var old = _nodeLayer[node];
		if (old >= 0)
			Lists.Remove(_layerNodes[old], node);
		_nodeLayer[node] = layer;
		if (layer >= 0)
			Lists.Insert(_layerNodes[layer], index, node);
	}

	/// <summary>The list of the node's ports, in the order that decides ties in ELK.</summary>
	public int Ports(int node) => _nodePorts[node];

	public int NodeLabels(int node) => _nodeLabels[node];

	/// <summary>The graph of the node's children, or -1.</summary>
	public int NestedGraph(int node) => _nodeNestedGraph[node];

	/// <summary>The node's index in its layer, or -1, as <c>LNode.getIndex</c>.</summary>
	public int NodeIndex(int node)
	{
		var layer = _nodeLayer[node];
		return layer < 0 ? -1 : Lists.IndexOf(_layerNodes[layer], node);
	}

	private void GrowNodes(int length)
	{
		_nodeGraph = RrkScratch.GrowInts(_nodeGraph, length);
		_nodeLayer = RrkScratch.GrowInts(_nodeLayer, length);
		_nodeType = RrkScratch.GrowInts(_nodeType, length);
		_nodePorts = RrkScratch.GrowInts(_nodePorts, length);
		_nodeLabels = RrkScratch.GrowInts(_nodeLabels, length);
		_nodeNestedGraph = RrkScratch.GrowInts(_nodeNestedGraph, length);
		NodeX = RrkScratch.GrowDoubles(NodeX, length);
		NodeY = RrkScratch.GrowDoubles(NodeY, length);
		NodeWidth = RrkScratch.GrowDoubles(NodeWidth, length);
		NodeHeight = RrkScratch.GrowDoubles(NodeHeight, length);
		NodeMargin = RrkScratch.GrowDoubles(NodeMargin, length * 4);
		NodePadding = RrkScratch.GrowDoubles(NodePadding, length * 4);
	}
}
