// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// The part of ELK's <c>NetworkSimplexLayerer</c> that decides the order of each layer's nodes: the graph's connected
/// components in the order <c>connectedComponents</c> finds and sorts them, and each component's nodes in the order of
/// <c>NetworkSimplex</c>'s node list, which <c>removeSubtrees</c> and <c>reattachSubtrees</c> change for a component of
/// 40 nodes or more. <see cref="PutInLayers"/> puts each node in the layer it is given in that order.
/// </summary>
/// <remarks>
/// The layering itself, <c>NetworkSimplex</c>'s feasible tree, its exchanges, <c>normalize</c> and <c>balance</c>, is
/// not built yet, so a caller gives each node's layer.
/// </remarks>
internal sealed class NetworkSimplexLayerer
{
	private const int FirstLength = 16;

	/// <summary><c>NetworkSimplex.REMOVE_SUBTREES_THRESH</c>.</summary>
	private const int RemoveSubtreesThreshold = 40;

	private readonly RrkLists _components = new RrkLists();
	private readonly RrkLists _edges = new RrkLists();
	private int[] _componentOrder = new int[FirstLength];
	private int _componentCount;
	private int[] _nodeId = new int[FirstLength];
	private bool[] _nodeVisited = new bool[FirstLength];
	private int[] _stackNode = new int[FirstLength];
	private int[] _stackPort = new int[FirstLength];
	private int[] _stackEdge = new int[FirstLength];

	private int[] _order = new int[FirstLength];
	private int[] _nodes = new int[FirstLength];
	private int _nodeCount;
	private int[] _nNode = new int[FirstLength];
	private int[] _origin = new int[FirstLength];
	private int[] _incoming = new int[FirstLength];
	private int[] _outgoing = new int[FirstLength];
	private int[] _edgeSource = new int[FirstLength];
	private int[] _edgeTarget = new int[FirstLength];
	private int[] _leafs = new int[FirstLength];
	private int[] _subtreeNodes = new int[FirstLength];

	/// <summary>
	/// Puts each of the graph's layerless nodes in the layer <paramref name="layerOfNode"/> gives it, adding layers as
	/// needed, component by component and in each component's node order, and empties the layerless nodes, as
	/// <c>process</c> does with the layers <c>NetworkSimplex</c> finds.
	/// </summary>
	public void PutInLayers(RrkModel model, int graph, int[] layerOfNode)
	{
		var lists = model.Lists;
		var theNodes = model.LayerlessNodes(graph);
		if (lists.Count(theNodes) < 1)
			return;

		var count = OrderNodes(model, graph);
		var layers = model.Layers(graph);
		for (var i = 0; i < count; i++)
		{
			var node = _order[i];
			var layer = layerOfNode[node];
			while (lists.Count(layers) <= layer)
				lists.Add(layers, model.AddLayer(graph));
			model.SetLayer(node, lists.Get(layers, layer));
		}

		lists.Clear(theNodes);
	}

	/// <summary>
	/// Orders the graph's layerless nodes as <see cref="PutInLayers"/> puts them in their layers, which does not depend
	/// on the layers, and returns their number. <see cref="OrderedNode"/> reads them.
	/// </summary>
	public int OrderNodes(RrkModel model, int graph)
	{
		var theNodes = model.LayerlessNodes(graph);
		var total = model.Lists.Count(theNodes);
		_order = RrkScratch.GrowInts(_order, total);
		if (total < 1)
			return 0;
		ConnectedComponents(model, theNodes);
		var count = 0;
		for (var c = 0; c < _componentCount; c++)
		{
			NodeOrder(model, _componentOrder[c]);
			Array.Copy(_nodes, 0, _order, count, _nodeCount);
			count += _nodeCount;
		}

		return count;
	}

	/// <summary>The node at <paramref name="index"/> of the order <see cref="OrderNodes"/> found.</summary>
	public int OrderedNode(int index) => _order[index];

	/// <summary>
	/// <c>connectedComponents</c>: the components in <see cref="_componentOrder"/>, each a list of <see cref="_components"/>
	/// of its nodes in the order of a depth-first search through each node's ports and their incoming, then outgoing
	/// edges. A component goes first when it has more nodes than the first so far, and last otherwise.
	/// </summary>
	private void ConnectedComponents(RrkModel model, int theNodes)
	{
		var lists = model.Lists;
		var count = lists.Count(theNodes);
		_nodeId = RrkScratch.GrowInts(_nodeId, model.NodeCount);
		_nodeVisited = RrkScratch.GrowBools(_nodeVisited, count);
		for (var i = 0; i < count; i++)
		{
			_nodeId[lists.Get(theNodes, i)] = i;
			_nodeVisited[i] = false;
		}

		_components.Reset();
		_componentCount = 0;
		for (var i = 0; i < count; i++)
		{
			var node = lists.Get(theNodes, i);
			if (_nodeVisited[_nodeId[node]])
				continue;
			var component = _components.Create();
			ConnectedComponentsDfs(model, node, component);
			_componentOrder = RrkScratch.GrowInts(_componentOrder, _componentCount + 1);
			if (_componentCount == 0 || _components.Count(_componentOrder[0]) < _components.Count(component))
			{
				Array.Copy(_componentOrder, 0, _componentOrder, 1, _componentCount);
				_componentOrder[0] = component;
			}
			else
			{
				_componentOrder[_componentCount] = component;
			}

			_componentCount++;
		}
	}

	/// <summary><c>connectedComponentsDFS</c> from <paramref name="start"/>, with a stack of its own in place of recursion.</summary>
	private void ConnectedComponentsDfs(RrkModel model, int start, int component)
	{
		var lists = model.Lists;
		var top = Visit(start, component, 0);
		while (top > 0)
		{
			var node = _stackNode[top - 1];
			var ports = model.Ports(node);
			var p = _stackPort[top - 1];
			if (p >= lists.Count(ports))
			{
				top--;
				continue;
			}

			var port = lists.Get(ports, p);
			var incoming = model.Incoming(port);
			var outgoing = model.Outgoing(port);
			var e = _stackEdge[top - 1];
			if (e >= lists.Count(incoming) + lists.Count(outgoing))
			{
				_stackPort[top - 1] = p + 1;
				_stackEdge[top - 1] = 0;
				continue;
			}

			_stackEdge[top - 1] = e + 1;
			var edge = e < lists.Count(incoming) ? lists.Get(incoming, e) : lists.Get(outgoing, e - lists.Count(incoming));
			var opposite = model.Source(edge) == port ? model.Target(edge) : model.Source(edge);
			var oppositeNode = model.PortNode(opposite);
			if (!_nodeVisited[_nodeId[oppositeNode]])
				top = Visit(oppositeNode, component, top);
		}
	}

	private int Visit(int node, int component, int top)
	{
		_nodeVisited[_nodeId[node]] = true;
		_components.Add(component, node);
		_stackNode = RrkScratch.GrowInts(_stackNode, top + 1);
		_stackPort = RrkScratch.GrowInts(_stackPort, top + 1);
		_stackEdge = RrkScratch.GrowInts(_stackEdge, top + 1);
		_stackNode[top] = node;
		_stackPort[top] = 0;
		_stackEdge[top] = 0;
		return top + 1;
	}

	/// <summary>
	/// The component's nodes in <see cref="_nodes"/> in the order of <c>NetworkSimplex</c>'s node list after
	/// <c>execute</c>: the order <c>initialize</c> makes them in, with the leaves <c>removeSubtrees</c> takes off moved to
	/// the end in the reverse order of their removal when the component has 40 nodes or more.
	/// </summary>
	private void NodeOrder(RrkModel model, int component)
	{
		var count = _components.Count(component);
		_nodes = RrkScratch.GrowInts(_nodes, count);
		for (var i = 0; i < count; i++)
			_nodes[i] = _components.Get(component, i);
		_nodeCount = count;
		if (count >= RemoveSubtreesThreshold)
			RemoveAndReattachSubtrees(model);
	}

	/// <summary>
	/// The node list after <c>removeSubtrees</c> and <c>reattachSubtrees</c>: each edge between two nodes of the component
	/// that is not a self loop is an edge of the network, made in node order and each node's outgoing edges in port order.
	/// A leaf is removed from the list as it leaves the queue, and the removed nodes are put back at its end, the last
	/// removed first.
	/// </summary>
	private void RemoveAndReattachSubtrees(RrkModel model)
	{
		var lists = model.Lists;
		var count = _nodeCount;
		_nNode = RrkScratch.GrowInts(_nNode, model.NodeCount);
		_incoming = RrkScratch.GrowInts(_incoming, count);
		_outgoing = RrkScratch.GrowInts(_outgoing, count);
		_origin = RrkScratch.GrowInts(_origin, count);
		_edges.Reset();
		for (var i = 0; i < count; i++)
		{
			_origin[i] = _nodes[i];
			_nNode[_nodes[i]] = i;
			_incoming[i] = _edges.Create();
			_outgoing[i] = _edges.Create();
		}

		var edgeCount = 0;
		for (var i = 0; i < count; i++)
		{
			var ports = model.Ports(_origin[i]);
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var outgoing = model.Outgoing(lists.Get(ports, p));
				for (var e = 0; e < lists.Count(outgoing); e++)
				{
					var edge = lists.Get(outgoing, e);
					if (model.IsSelfLoop(edge))
						continue;
					var target = _nNode[model.PortNode(model.Target(edge))];
					_edgeSource = RrkScratch.GrowInts(_edgeSource, edgeCount + 1);
					_edgeTarget = RrkScratch.GrowInts(_edgeTarget, edgeCount + 1);
					_edgeSource[edgeCount] = i;
					_edgeTarget[edgeCount] = target;
					_edges.Add(_outgoing[i], edgeCount);
					_edges.Add(_incoming[target], edgeCount);
					edgeCount++;
				}
			}
		}

		_leafs = RrkScratch.GrowInts(_leafs, count);
		var head = 0;
		var tail = 0;
		for (var i = 0; i < count; i++)
		{
			if (Connected(i) == 1)
			{
				_leafs[tail] = i;
				tail++;
			}
		}

		_subtreeNodes = RrkScratch.GrowInts(_subtreeNodes, count);
		var removed = 0;
		while (head < tail)
		{
			var node = _leafs[head];
			head++;
			if (Connected(node) == 0)
				continue;
			var edge = _edges.Count(_incoming[node]) > 0 ? _edges.Get(_incoming[node], 0) : _edges.Get(_outgoing[node], 0);
			var isOutEdge = _edges.Count(_outgoing[node]) > 0;
			var other = _edgeSource[edge] == node ? _edgeTarget[edge] : _edgeSource[edge];
			if (isOutEdge)
				_edges.Remove(_incoming[other], edge);
			else
				_edges.Remove(_outgoing[other], edge);
			if (Connected(other) == 1)
			{
				_leafs = RrkScratch.GrowInts(_leafs, tail + 1);
				_leafs[tail] = other;
				tail++;
			}

			_subtreeNodes[removed] = node;
			removed++;
			RemoveNode(_origin[node]);
		}

		for (var i = removed - 1; i >= 0; i--)
		{
			_nodes[_nodeCount] = _origin[_subtreeNodes[i]];
			_nodeCount++;
		}
	}

	/// <summary>The number of the network node's incoming and outgoing edges, as <c>getConnectedEdges().size()</c>.</summary>
	private int Connected(int node) => _edges.Count(_incoming[node]) + _edges.Count(_outgoing[node]);

	/// <summary>Takes the node out of <see cref="_nodes"/>, as <c>graph.nodes.remove(node)</c> does.</summary>
	private void RemoveNode(int node)
	{
		for (var i = 0; i < _nodeCount; i++)
		{
			if (_nodes[i] != node)
				continue;
			Array.Copy(_nodes, i + 1, _nodes, i, _nodeCount - i - 1);
			_nodeCount--;
			return;
		}
	}
}
