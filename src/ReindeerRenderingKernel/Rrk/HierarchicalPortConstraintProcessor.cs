// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.HierarchicalPortConstraintProcessor</c>. Where the graph's port order is fixed, the east and west
/// external port dummies of the first and last layers follow each other in the order of their ports' places along the
/// container's side, through in-layer successor constraints. Where its port sides are fixed, each north or south
/// external port dummy leaves its layer, and each node with an edge to one gets a dummy of its own for it in the layer
/// before or after, which takes the edge.
/// </summary>
/// <remarks>
/// It runs on a graph with <see cref="GraphProperties.ExternalPorts"/>. Mermaid sets no port constraints, so each
/// nested graph's are <see cref="PortConstraints.Free"/>, as <see cref="CompoundGraphPreprocessor"/> leaves them, and
/// the processor changes nothing in mermaid's graphs. The dummies it takes out are the graph's
/// <see cref="RrkModel.ExtPortReplacedDummies"/>, which <see cref="HierarchicalPortOrthogonalEdgeRouter"/> puts back.
/// </remarks>
internal sealed class HierarchicalPortConstraintProcessor
{
	private const int FirstLength = 16;

	/// <summary>The index of the input port in the ports of a new north or south dummy.</summary>
	private const int DummyInputPort = 0;

	/// <summary>The index of the output port in the ports of a new north or south dummy.</summary>
	private const int DummyOutputPort = 1;

	private readonly RrkScratch _scratch;
	private readonly RrkModel _model;
	private readonly IntComparison _compareNodes;
	private int[] _nodes = new int[FirstLength];
	private int[] _newDummyNodes = new int[FirstLength];

	public HierarchicalPortConstraintProcessor(RrkScratch scratch)
	{
		_scratch = scratch;
		_model = scratch.Model;
		_compareNodes = CompareNodes;
	}

	public void Process(int graph)
	{
		ProcessEasternAndWesternPortDummies(graph);
		ProcessNorthernAndSouthernPortDummies(graph);
	}

	/// <summary>The first and last layers' east and west dummies, where the graph's port order is fixed.</summary>
	private void ProcessEasternAndWesternPortDummies(int graph)
	{
		var model = _model;
		if (!PortConstraintsPredicates.IsOrderFixed(model.GraphPortConstraints(graph)))
			return;
		var lists = model.Lists;
		var layers = model.Layers(graph);
		ProcessEasternAndWesternPortDummiesOfLayer(lists.Get(layers, 0));
		ProcessEasternAndWesternPortDummiesOfLayer(lists.Get(layers, lists.Count(layers) - 1));
	}

	/// <summary>
	/// Sorts a copy of the layer's nodes, external port dummies first by their port's ratio or position, and makes each
	/// east or west dummy the successor of the one before it.
	/// </summary>
	private void ProcessEasternAndWesternPortDummiesOfLayer(int layer)
	{
		var model = _model;
		var lists = model.Lists;
		var layerNodes = model.LayerNodes(layer);
		var count = lists.Count(layerNodes);
		_nodes = RrkScratch.GrowInts(_nodes, count);
		for (var i = 0; i < count; i++)
			_nodes[i] = lists.Get(layerNodes, i);
		_scratch.Sort(_nodes.AsSpan(0, count), _compareNodes);

		var lastHierarchicalDummy = -1;
		for (var i = 0; i < count; i++)
		{
			var node = _nodes[i];
			if (model.TypeOf(node) != NodeType.ExternalPort)
				break;
			var externalPortSide = model.ExtPortSide(node);
			if (externalPortSide != PortSide.West && externalPortSide != PortSide.East)
				continue;
			if (lastHierarchicalDummy >= 0)
				model.AddInLayerSuccessor(lastHierarchicalDummy, node);
			lastHierarchicalDummy = node;
		}
	}

	/// <summary>
	/// <c>NodeComparator</c>: external port dummies by their ratio or position, ascending, before every other node. It
	/// puts the left node after the right one whenever the right one is not an external port dummy.
	/// </summary>
	private int CompareNodes(int node1, int node2)
	{
		var model = _model;
		var nodePos1 = model.NodePortRatioOrPosition[node1];
		var nodePos2 = model.NodePortRatioOrPosition[node2];
		if (model.TypeOf(node2) != NodeType.ExternalPort)
			return -1;
		if (model.TypeOf(node1) != NodeType.ExternalPort)
			return 1;
		if (nodePos1 == nodePos2)
			return 0;
		return nodePos1 < nodePos2 ? -1 : 1;
	}

	/// <summary>
	/// Where the graph's port sides are fixed, replaces each north or south dummy by a dummy per layer next to the nodes
	/// connected to it. The list at index <c>i</c> of <c>_newDummyNodes</c> holds the new dummies of layer <c>i - 1</c>,
	/// the first for a new first layer and the last for a new last layer, and a dummy's port is looked up among them, as
	/// ELK looks it up in its map of the layer.
	/// </summary>
	private void ProcessNorthernAndSouthernPortDummies(int graph)
	{
		var model = _model;
		if (!PortConstraintsPredicates.IsSideFixed(model.GraphPortConstraints(graph)))
			return;

		var lists = model.Lists;
		var layers = model.Layers(graph);
		var layerCount = lists.Count(layers);
		var listCount = layerCount + 2;
		_newDummyNodes = RrkScratch.GrowInts(_newDummyNodes, listCount);
		_newDummyNodes[0] = lists.Create();
		_newDummyNodes[1] = lists.Create();
		var originalExternalPortDummies = lists.Create();

		for (var currLayerIdx = 0; currLayerIdx < layerCount; currLayerIdx++)
		{
			var currentLayer = lists.Get(layers, currLayerIdx);
			var prevNewDummyNodes = _newDummyNodes[currLayerIdx];
			var nextNewDummyNodes = lists.Create();
			_newDummyNodes[currLayerIdx + 2] = nextNewDummyNodes;

			var nodes = model.LayerNodes(currentLayer);
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var currentNode = lists.Get(nodes, n);
				if (IsNorthernOrSouthernDummy(currentNode))
				{
					lists.Add(originalExternalPortDummies, currentNode);
					continue;
				}

				var ports = model.Ports(currentNode);
				for (var p = 0; p < lists.Count(ports); p++)
				{
					var incoming = model.Incoming(lists.Get(ports, p));
					for (var e = 0; e < lists.Count(incoming); e++)
					{
						var edge = lists.Get(incoming, e);
						var sourceNode = model.PortNode(model.Source(edge));
						if (!IsNorthernOrSouthernDummy(sourceNode))
							continue;
						var prevLayerDummy = DummyOf(prevNewDummyNodes, model.OriginPort(sourceNode));
						if (prevLayerDummy < 0)
						{
							prevLayerDummy = CreateDummy(graph, sourceNode);
							lists.Add(prevNewDummyNodes, prevLayerDummy);
						}

						model.SetSource(edge, lists.Get(model.Ports(prevLayerDummy), DummyOutputPort));
					}
				}

				for (var p = 0; p < lists.Count(ports); p++)
				{
					var outgoing = model.Outgoing(lists.Get(ports, p));
					for (var e = 0; e < lists.Count(outgoing); e++)
					{
						var edge = lists.Get(outgoing, e);
						var targetNode = model.PortNode(model.Target(edge));
						if (!IsNorthernOrSouthernDummy(targetNode))
							continue;
						var nextLayerDummy = DummyOf(nextNewDummyNodes, model.OriginPort(targetNode));
						if (nextLayerDummy < 0)
						{
							nextLayerDummy = CreateDummy(graph, targetNode);
							lists.Add(nextNewDummyNodes, nextLayerDummy);
						}

						model.SetTarget(edge, lists.Get(model.Ports(nextLayerDummy), DummyInputPort));
					}
				}
			}
		}

		for (var i = 0; i < listCount; i++)
		{
			var nodeList = _newDummyNodes[i];
			if (lists.Count(nodeList) == 0)
				continue;
			int layer;
			if (i == 0)
			{
				layer = model.AddLayer(graph);
				lists.Insert(layers, 0, layer);
			}
			else if (i == listCount - 1)
			{
				layer = model.AddLayer(graph);
				lists.Add(layers, layer);
			}
			else
			{
				layer = lists.Get(layers, i - 1);
			}

			for (var d = 0; d < lists.Count(nodeList); d++)
				model.SetLayer(lists.Get(nodeList, d), layer);
		}

		for (var i = 0; i < lists.Count(originalExternalPortDummies); i++)
			model.SetLayer(lists.Get(originalExternalPortDummies, i), -1);
		model.SetExtPortReplacedDummies(graph, originalExternalPortDummies);
	}

	/// <summary>The new dummy of the list made for the external port dummy whose origin is <paramref name="origin"/>, or -1.</summary>
	private int DummyOf(int list, int origin)
	{
		var model = _model;
		var lists = model.Lists;
		for (var i = 0; i < lists.Count(list); i++)
		{
			var dummy = lists.Get(list, i);
			if (model.OriginPort(dummy) == origin)
				return dummy;
		}

		return -1;
	}

	private bool IsNorthernOrSouthernDummy(int node)
	{
		var model = _model;
		if (model.TypeOf(node) != NodeType.ExternalPort)
			return false;
		var portSide = model.ExtPortSide(node);
		return portSide == PortSide.North || portSide == PortSide.South;
	}

	/// <summary>
	/// <c>createDummy</c>: a dummy with the properties of <paramref name="originalDummy"/>, which it replaces, fixed port
	/// positions, centred in its layer, with a west input port and an east output port.
	/// </summary>
	private int CreateDummy(int graph, int originalDummy)
	{
		var model = _model;
		var newDummy = model.AddNode(graph);
		model.CopyNodeProperties(originalDummy, newDummy);
		model.SetExtPortReplacedDummy(newDummy, originalDummy);
		model.SetPortConstraints(newDummy, PortConstraints.FixedPos);
		model.SetAlignment(newDummy, Alignment.Center);
		model.SetType(newDummy, NodeType.ExternalPort);

		var inputPort = model.AddPort();
		model.SetNode(inputPort, newDummy);
		model.SetSide(inputPort, PortSide.West);

		var outputPort = model.AddPort();
		model.SetNode(outputPort, newDummy);
		model.SetSide(outputPort, PortSide.East);
		return newDummy;
	}
}
