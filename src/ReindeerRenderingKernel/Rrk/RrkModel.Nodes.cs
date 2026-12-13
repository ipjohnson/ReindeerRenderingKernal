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
	private int[] _nodeOrigin = new int[FirstLength];
	private int[] _nodeOriginEdge = new int[FirstLength];
	private int[] _nodeOriginPort = new int[FirstLength];
	private int[] _nodeRepresentedLabels = new int[FirstLength];
	private int[] _nodeModelOrder = new int[FirstLength];
	private int[] _nodeLayerConstraint = new int[FirstLength];
	private bool[] _nodeHasLayerConstraint = new bool[FirstLength];
	private int[] _nodeInLayerConstraint = new int[FirstLength];
	private int[] _nodeInLayerSuccessors = new int[FirstLength];
	private int[] _nodeExtPortSide = new int[FirstLength];
	private int[] _nodeLabelPlacement = new int[FirstLength];
	private int[] _nodeSizeConstraints = new int[FirstLength];
	private int[] _nodePortConstraints = new int[FirstLength];
	private int[] _nodePortAlignment = new int[FirstLength];
	private int[] _nodeLongEdgeSource = new int[FirstLength];
	private int[] _nodeLongEdgeTarget = new int[FirstLength];
	private bool[] _nodeLongEdgeHasLabelDummies = new bool[FirstLength];
	private bool[] _nodeLongEdgeBeforeLabelDummy = new bool[FirstLength];
	private int[] _nodeLabelSide = new int[FirstLength];
	private bool[] _nodeCompound = new bool[FirstLength];
	private bool[] _nodeHasEndLabels = new bool[FirstLength];
	private int[] _nodeOriginalPortConstraints = new int[FirstLength];
	private int[] _nodeSelfLoopHolder = new int[FirstLength];
	private int[] _nodeSelfLoopDistribution = new int[FirstLength];
	private int[] _nodeSelfLoopOrdering = new int[FirstLength];
	public double[] NodeX = new double[FirstLength];
	public double[] NodeY = new double[FirstLength];
	public double[] NodeWidth = new double[FirstLength];
	public double[] NodeHeight = new double[FirstLength];
	public double[] NodeMargin = new double[FirstLength * 4];
	public double[] NodePadding = new double[FirstLength * 4];

	/// <summary>The node's <c>nodeSize.minimum</c>, which <see cref="GraphTransformer"/> transposes.</summary>
	public double[] NodeMinimumWidth = new double[FirstLength];

	public double[] NodeMinimumHeight = new double[FirstLength];

	/// <summary>The node's <c>port.borderOffset</c>, which <see cref="LGraphUtil.CreateExternalPortDummy"/> gives an external port dummy.</summary>
	public double[] NodePortBorderOffset = new double[FirstLength];

	/// <summary>Each node's <c>id</c>, a number a processor sets for its own use, 0 for a new node as in Java.</summary>
	public int[] NodeId = new int[FirstLength];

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
		_nodeOrigin[node] = -1;
		_nodeOriginEdge[node] = -1;
		_nodeOriginPort[node] = -1;
		_nodeRepresentedLabels[node] = -1;
		_nodeModelOrder[node] = -1;
		_nodeLayerConstraint[node] = (int)LayerConstraint.None;
		_nodeHasLayerConstraint[node] = false;
		_nodeInLayerConstraint[node] = (int)InLayerConstraint.None;
		_nodeInLayerSuccessors[node] = -1;
		_nodeExtPortSide[node] = (int)PortSide.Undefined;
		_nodeLabelPlacement[node] = 0;
		_nodeSizeConstraints[node] = 0;
		_nodePortConstraints[node] = (int)PortConstraints.Undefined;
		_nodePortAlignment[node] = (int)PortAlignment.Distributed;
		_nodeLongEdgeSource[node] = -1;
		_nodeLongEdgeTarget[node] = -1;
		_nodeLongEdgeHasLabelDummies[node] = false;
		_nodeHasEndLabels[node] = false;
		_nodeLongEdgeBeforeLabelDummy[node] = false;
		_nodeLabelSide[node] = (int)LabelSide.Unknown;
		_nodeCompound[node] = false;
		_nodeOriginalPortConstraints[node] = (int)PortConstraints.Undefined;
		_nodeSelfLoopHolder[node] = -1;
		_nodeSelfLoopDistribution[node] = (int)SelfLoopDistributionStrategy.North;
		_nodeSelfLoopOrdering[node] = (int)SelfLoopOrderingStrategy.Stacked;
		NodeX[node] = 0.0;
		NodeY[node] = 0.0;
		NodeWidth[node] = 0.0;
		NodeHeight[node] = 0.0;
		Array.Fill(NodeMargin, 0.0, node * 4, 4);
		Array.Fill(NodePadding, 0.0, node * 4, 4);
		NodeMinimumWidth[node] = 0.0;
		NodeMinimumHeight[node] = 0.0;
		NodePortBorderOffset[node] = 0.0;
		NodeId[node] = 0;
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

	/// <summary>The node of <see cref="RrkGraph"/> the node stands for, ELK's <c>ORIGIN</c>, or -1 for a dummy.</summary>
	public int NodeOrigin(int node) => _nodeOrigin[node];

	public void SetNodeOrigin(int node, int origin) => _nodeOrigin[node] = origin;

	/// <summary>The edge a long edge or label dummy splits, ELK's <c>ORIGIN</c> of such a dummy, or -1.</summary>
	public int NodeOriginEdge(int node) => _nodeOriginEdge[node];

	public void SetNodeOriginEdge(int node, int edge) => _nodeOriginEdge[node] = edge;

	/// <summary>The port an external port dummy stands for, its <c>ORIGIN</c> when that is an <c>LPort</c>, or -1.</summary>
	public int OriginPort(int node) => _nodeOriginPort[node];

	public void SetOriginPort(int node, int port) => _nodeOriginPort[node] = port;

	/// <summary>The list of the labels a label dummy stands for, ELK's <c>REPRESENTED_LABELS</c>, or -1.</summary>
	public int RepresentedLabels(int node) => _nodeRepresentedLabels[node];

	public void SetRepresentedLabels(int node, int list) => _nodeRepresentedLabels[node] = list;

	/// <summary>The node's <c>MODEL_ORDER</c>, or -1 where ELK sets none.</summary>
	public int NodeModelOrder(int node) => _nodeModelOrder[node];

	public void SetNodeModelOrder(int node, int order) => _nodeModelOrder[node] = order;

	/// <summary>Whether the node has children in the input, ELK's <c>COMPOUND_NODE</c>.</summary>
	public bool IsCompound(int node) => _nodeCompound[node];

	public void SetCompound(int node, bool compound) => _nodeCompound[node] = compound;

	/// <summary>The node's <c>layering.layerConstraint</c>.</summary>
	public LayerConstraint NodeLayerConstraint(int node) => (LayerConstraint)_nodeLayerConstraint[node];

	public void SetLayerConstraint(int node, LayerConstraint constraint)
	{
		_nodeLayerConstraint[node] = (int)constraint;
		_nodeHasLayerConstraint[node] = true;
	}

	/// <summary>Whether the node's layer constraint was ever set, even to <see cref="LayerConstraint.None"/>, as <c>hasProperty</c> asks.</summary>
	public bool HasLayerConstraint(int node) => _nodeHasLayerConstraint[node];

	/// <summary>The node's <c>IN_LAYER_CONSTRAINT</c>.</summary>
	public InLayerConstraint NodeInLayerConstraint(int node) => (InLayerConstraint)_nodeInLayerConstraint[node];

	public void SetInLayerConstraint(int node, InLayerConstraint constraint) => _nodeInLayerConstraint[node] = (int)constraint;

	/// <summary>
	/// The list of the nodes of its layer the node must come before, ELK's <c>IN_LAYER_SUCCESSOR_CONSTRAINTS</c>, or -1
	/// for none.
	/// </summary>
	public int InLayerSuccessors(int node) => _nodeInLayerSuccessors[node];

	public void AddInLayerSuccessor(int node, int successor)
	{
		if (_nodeInLayerSuccessors[node] < 0)
			_nodeInLayerSuccessors[node] = Lists.Create();
		Lists.Add(_nodeInLayerSuccessors[node], successor);
	}

	/// <summary>The side of its container an external port dummy stands for, ELK's <c>EXT_PORT_SIDE</c>.</summary>
	public PortSide ExtPortSide(int node) => (PortSide)_nodeExtPortSide[node];

	public void SetExtPortSide(int node, PortSide side) => _nodeExtPortSide[node] = (int)side;

	/// <summary>The node's <c>nodeLabels.placement</c> as the bits <c>1 &lt;&lt; placement</c>, or 0 where it is not set.</summary>
	public int NodeLabelPlacementBits(int node) => _nodeLabelPlacement[node];

	public void SetNodeLabelPlacementBits(int node, int bits) => _nodeLabelPlacement[node] = bits;

	/// <summary>The node's <c>nodeSize.constraints</c> as the bits <c>1 &lt;&lt; constraint</c>, or 0 for a fixed size.</summary>
	public int SizeConstraintBits(int node) => _nodeSizeConstraints[node];

	public void SetSizeConstraintBits(int node, int bits) => _nodeSizeConstraints[node] = bits;

	public bool HasSizeConstraint(int node, SizeConstraint constraint) => (_nodeSizeConstraints[node] & (1 << (int)constraint)) != 0;

	/// <summary>The node's <c>portConstraints</c>, which <see cref="ElkGraphImporter"/> makes <see cref="PortConstraints.Free"/> and ELK sets on its dummies.</summary>
	public PortConstraints NodePortConstraints(int node) => (PortConstraints)_nodePortConstraints[node];

	public void SetPortConstraints(int node, PortConstraints constraints) => _nodePortConstraints[node] = (int)constraints;

	/// <summary>The node's <c>portAlignment.default</c>, which mermaid sets on no side alone.</summary>
	public PortAlignment NodePortAlignment(int node) => (PortAlignment)_nodePortAlignment[node];

	public void SetPortAlignment(int node, PortAlignment alignment) => _nodePortAlignment[node] = (int)alignment;

	/// <summary>The port a long edge or label dummy's edge starts at, ELK's <c>LONG_EDGE_SOURCE</c>, or -1 where it is not set.</summary>
	public int LongEdgeSource(int node) => _nodeLongEdgeSource[node];

	public void SetLongEdgeSource(int node, int port) => _nodeLongEdgeSource[node] = port;

	/// <summary>The port a long edge or label dummy's edge ends at, ELK's <c>LONG_EDGE_TARGET</c>, or -1 where it is not set.</summary>
	public int LongEdgeTarget(int node) => _nodeLongEdgeTarget[node];

	public void SetLongEdgeTarget(int node, int port) => _nodeLongEdgeTarget[node] = port;

	/// <summary>Whether the long edge of a dummy has a label dummy, ELK's <c>LONG_EDGE_HAS_LABEL_DUMMIES</c>.</summary>
	public bool LongEdgeHasLabelDummies(int node) => _nodeLongEdgeHasLabelDummies[node];

	public void SetLongEdgeHasLabelDummies(int node, bool has) => _nodeLongEdgeHasLabelDummies[node] = has;

	/// <summary>
	/// Whether the node holds label cells of its ports' end labels, ELK's <c>END_LABELS</c>, which
	/// <see cref="EndLabelPreprocessor"/> sets and <see cref="EndLabelPostprocessor"/> clears. Each port's cell is
	/// <see cref="PortEndLabelCell"/>.
	/// </summary>
	public bool HasEndLabels(int node) => _nodeHasEndLabels[node];

	public void SetHasEndLabels(int node, bool has) => _nodeHasEndLabels[node] = has;

	/// <summary>
	/// Whether a long-edge dummy lies before the label dummy of its edge, ELK's <c>LONG_EDGE_BEFORE_LABEL_DUMMY</c>, which
	/// <see cref="LabelDummySwitcher"/> sets.
	/// </summary>
	public bool LongEdgeBeforeLabelDummy(int node) => _nodeLongEdgeBeforeLabelDummy[node];

	public void SetLongEdgeBeforeLabelDummy(int node, bool before) => _nodeLongEdgeBeforeLabelDummy[node] = before;

	/// <summary>The side of its edge a label dummy's labels go on, ELK's <c>LABEL_SIDE</c> of a node, which <see cref="LabelSideSelector"/> sets.</summary>
	public LabelSide NodeLabelSide(int node) => (LabelSide)_nodeLabelSide[node];

	public void SetNodeLabelSide(int node, LabelSide side) => _nodeLabelSide[node] = (int)side;

	/// <summary>The node's port constraints when its graph was prepared, ELK's <c>ORIGINAL_PORT_CONSTRAINTS</c>, which <see cref="GraphConfigurator"/> sets.</summary>
	public PortConstraints OriginalPortConstraints(int node) => (PortConstraints)_nodeOriginalPortConstraints[node];

	public void SetOriginalPortConstraints(int node, PortConstraints constraints) => _nodeOriginalPortConstraints[node] = (int)constraints;

	/// <summary>The node's holder of <see cref="SelfLoopHolder"/>, ELK's <c>SELF_LOOP_HOLDER</c>, or -1.</summary>
	public int NodeSelfLoopHolder(int node) => _nodeSelfLoopHolder[node];

	public void SetNodeSelfLoopHolder(int node, int holder) => _nodeSelfLoopHolder[node] = holder;

	/// <summary>
	/// The node's <c>edgeRouting.selfLoopDistribution</c>, <see cref="SelfLoopDistributionStrategy.North"/> by default.
	/// Mermaid sets the option on the root only, and it is an option of nodes, so no node of its graphs has another.
	/// </summary>
	public SelfLoopDistributionStrategy NodeSelfLoopDistribution(int node) => (SelfLoopDistributionStrategy)_nodeSelfLoopDistribution[node];

	public void SetNodeSelfLoopDistribution(int node, SelfLoopDistributionStrategy strategy) => _nodeSelfLoopDistribution[node] = (int)strategy;

	/// <summary>The node's <c>edgeRouting.selfLoopOrdering</c>, <see cref="SelfLoopOrderingStrategy.Stacked"/> by default, which mermaid does not set.</summary>
	public SelfLoopOrderingStrategy NodeSelfLoopOrdering(int node) => (SelfLoopOrderingStrategy)_nodeSelfLoopOrdering[node];

	public void SetNodeSelfLoopOrdering(int node, SelfLoopOrderingStrategy strategy) => _nodeSelfLoopOrdering[node] = (int)strategy;

	/// <summary>
	/// The first edge that enters the node, over its ports in their order, as <c>getIncomingEdges().iterator().next()</c>,
	/// which fails when there is none.
	/// </summary>
	public int FirstIncomingEdge(int node)
	{
		var ports = _nodePorts[node];
		for (var p = 0; p < Lists.Count(ports); p++)
		{
			var incoming = _portIncoming[Lists.Get(ports, p)];
			if (Lists.Count(incoming) > 0)
				return Lists.Get(incoming, 0);
		}

		throw new InvalidOperationException("The node has no incoming edge.");
	}

	/// <summary>The first edge that leaves the node, over its ports in their order, as <c>getOutgoingEdges().iterator().next()</c>.</summary>
	public int FirstOutgoingEdge(int node)
	{
		var ports = _nodePorts[node];
		for (var p = 0; p < Lists.Count(ports); p++)
		{
			var outgoing = _portOutgoing[Lists.Get(ports, p)];
			if (Lists.Count(outgoing) > 0)
				return Lists.Get(outgoing, 0);
		}

		throw new InvalidOperationException("The node has no outgoing edge.");
	}

	/// <summary>
	/// Whether <paramref name="node"/> is in the nested graph of <paramref name="ancestor"/> or of one of its descendants,
	/// as <c>LGraphUtil.isDescendant</c>.
	/// </summary>
	public bool IsDescendant(int node, int ancestor)
	{
		var next = _graphParentNode[NodeGraph(node)];
		while (next >= 0)
		{
			if (next == ancestor)
				return true;
			next = _graphParentNode[NodeGraph(next)];
		}

		return false;
	}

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
		_nodeOrigin = RrkScratch.GrowInts(_nodeOrigin, length);
		_nodeOriginEdge = RrkScratch.GrowInts(_nodeOriginEdge, length);
		_nodeOriginPort = RrkScratch.GrowInts(_nodeOriginPort, length);
		_nodeRepresentedLabels = RrkScratch.GrowInts(_nodeRepresentedLabels, length);
		_nodeModelOrder = RrkScratch.GrowInts(_nodeModelOrder, length);
		_nodeLayerConstraint = RrkScratch.GrowInts(_nodeLayerConstraint, length);
		_nodeHasLayerConstraint = RrkScratch.GrowBools(_nodeHasLayerConstraint, length);
		_nodeInLayerConstraint = RrkScratch.GrowInts(_nodeInLayerConstraint, length);
		_nodeInLayerSuccessors = RrkScratch.GrowInts(_nodeInLayerSuccessors, length);
		_nodeExtPortSide = RrkScratch.GrowInts(_nodeExtPortSide, length);
		_nodeLabelPlacement = RrkScratch.GrowInts(_nodeLabelPlacement, length);
		_nodeSizeConstraints = RrkScratch.GrowInts(_nodeSizeConstraints, length);
		_nodePortConstraints = RrkScratch.GrowInts(_nodePortConstraints, length);
		_nodePortAlignment = RrkScratch.GrowInts(_nodePortAlignment, length);
		_nodeLongEdgeSource = RrkScratch.GrowInts(_nodeLongEdgeSource, length);
		_nodeLongEdgeTarget = RrkScratch.GrowInts(_nodeLongEdgeTarget, length);
		_nodeLongEdgeHasLabelDummies = RrkScratch.GrowBools(_nodeLongEdgeHasLabelDummies, length);
		_nodeHasEndLabels = RrkScratch.GrowBools(_nodeHasEndLabels, length);
		_nodeLongEdgeBeforeLabelDummy = RrkScratch.GrowBools(_nodeLongEdgeBeforeLabelDummy, length);
		_nodeLabelSide = RrkScratch.GrowInts(_nodeLabelSide, length);
		_nodeCompound = RrkScratch.GrowBools(_nodeCompound, length);
		_nodeOriginalPortConstraints = RrkScratch.GrowInts(_nodeOriginalPortConstraints, length);
		_nodeSelfLoopHolder = RrkScratch.GrowInts(_nodeSelfLoopHolder, length);
		_nodeSelfLoopDistribution = RrkScratch.GrowInts(_nodeSelfLoopDistribution, length);
		_nodeSelfLoopOrdering = RrkScratch.GrowInts(_nodeSelfLoopOrdering, length);
		NodeX = RrkScratch.GrowDoubles(NodeX, length);
		NodeY = RrkScratch.GrowDoubles(NodeY, length);
		NodeWidth = RrkScratch.GrowDoubles(NodeWidth, length);
		NodeHeight = RrkScratch.GrowDoubles(NodeHeight, length);
		NodeMargin = RrkScratch.GrowDoubles(NodeMargin, length * 4);
		NodePadding = RrkScratch.GrowDoubles(NodePadding, length * 4);
		NodeMinimumWidth = RrkScratch.GrowDoubles(NodeMinimumWidth, length);
		NodeMinimumHeight = RrkScratch.GrowDoubles(NodeMinimumHeight, length);
		NodePortBorderOffset = RrkScratch.GrowDoubles(NodePortBorderOffset, length);
		NodeId = RrkScratch.GrowInts(NodeId, length);
	}
}
