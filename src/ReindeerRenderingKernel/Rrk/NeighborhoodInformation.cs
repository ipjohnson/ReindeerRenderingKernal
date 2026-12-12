// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>NeighborhoodInformation</c>: what <see cref="BKNodePlacer"/> reads of a layered graph many times, worked
/// out once. <see cref="BuildFor"/> numbers the layers and their nodes in order, setting <see cref="RrkModel.LayerId"/>
/// and <see cref="RrkModel.NodeId"/> as ELK sets <c>id</c>, and lists each node's left and right neighbours, each with
/// the edge that joins them, sorted by the neighbour's index in its layer. mermaid sets no
/// <c>priority.straightness</c>, so every edge has ELK's default priority of 0 and each neighbour is listed.
/// </summary>
internal sealed class NeighborhoodInformation
{
	private const int FirstLength = 16;

	private readonly RrkScratch _scratch;
	private readonly IntComparison _compareNeighbors;

	private int[] _layerIndex = new int[FirstLength];
	private int[] _nodeIndex = new int[FirstLength];
	private int[] _leftStart = new int[FirstLength];
	private int[] _leftCount = new int[FirstLength];
	private int[] _rightStart = new int[FirstLength];
	private int[] _rightCount = new int[FirstLength];
	private int[] _leftNode = new int[FirstLength];
	private int[] _leftEdge = new int[FirstLength];
	private int[] _rightNode = new int[FirstLength];
	private int[] _rightEdge = new int[FirstLength];
	private int[] _order = new int[FirstLength];
	private int[] _heldNodes = new int[FirstLength];
	private int[] _heldEdges = new int[FirstLength];
	private int[] _sortNodes = new int[FirstLength];
	private RrkModel? _model;

	/// <summary>The number of nodes in the graph's layers.</summary>
	public int NodeCount;

	public NeighborhoodInformation(RrkScratch scratch)
	{
		_scratch = scratch;
		_compareNeighbors = CompareNeighbors;
	}

	/// <summary><c>layerIndex[l.id]</c>: the layer's index in its graph's layers.</summary>
	public int LayerIndex(int layer) => _layerIndex[_model!.LayerId[layer]];

	/// <summary><c>nodeIndex[n.id]</c>: the node's index in its layer.</summary>
	public int NodeIndex(int node) => _nodeIndex[_model!.NodeId[node]];

	/// <summary>The number of the node's left neighbours: nodes of earlier layers with an edge into it.</summary>
	public int LeftNeighborCount(int node) => _leftCount[_model!.NodeId[node]];

	/// <summary>The node of the node's left neighbour <paramref name="m"/>.</summary>
	public int LeftNeighbor(int node, int m) => _leftNode[LeftAt(node, m)];

	/// <summary>An edge that joins the node to its left neighbour <paramref name="m"/>.</summary>
	public int LeftNeighborEdge(int node, int m) => _leftEdge[LeftAt(node, m)];

	/// <summary>The number of the node's right neighbours: nodes of later layers with an edge from it.</summary>
	public int RightNeighborCount(int node) => _rightCount[_model!.NodeId[node]];

	public int RightNeighbor(int node, int m) => _rightNode[RightAt(node, m)];

	public int RightNeighborEdge(int node, int m) => _rightEdge[RightAt(node, m)];

	/// <summary><c>NeighborhoodInformation.buildFor</c>.</summary>
	public void BuildFor(RrkModel model, int graph)
	{
		_model = model;
		var lists = model.Lists;
		var layers = model.Layers(graph);

		NodeCount = 0;
		for (var l = 0; l < lists.Count(layers); l++)
			NodeCount += lists.Count(model.LayerNodes(lists.Get(layers, l)));

		var lId = 0;
		var lIndex = 0;
		_layerIndex = RrkScratch.GrowInts(_layerIndex, lists.Count(layers));
		var nId = 0;
		var nIndex = 0;
		_nodeIndex = RrkScratch.GrowInts(_nodeIndex, NodeCount);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var layer = lists.Get(layers, l);
			model.LayerId[layer] = lId++;
			_layerIndex[model.LayerId[layer]] = lIndex++;
			nIndex = 0;
			var nodes = model.LayerNodes(layer);
			for (var i = 0; i < lists.Count(nodes); i++)
			{
				var n = lists.Get(nodes, i);
				model.NodeId[n] = nId++;
				_nodeIndex[model.NodeId[n]] = nIndex++;
			}
		}

		_leftStart = RrkScratch.GrowInts(_leftStart, NodeCount);
		_leftCount = RrkScratch.GrowInts(_leftCount, NodeCount);
		_rightStart = RrkScratch.GrowInts(_rightStart, NodeCount);
		_rightCount = RrkScratch.GrowInts(_rightCount, NodeCount);
		DetermineAllLeftNeighbors(model, graph);
		DetermineAllRightNeighbors(model, graph);
	}

	private int LeftAt(int node, int m)
	{
		var id = _model!.NodeId[node];
		if (m < 0 || m >= _leftCount[id])
			throw new ArgumentOutOfRangeException(nameof(m), "The node has no such neighbour.");
		return _leftStart[id] + m;
	}

	private int RightAt(int node, int m)
	{
		var id = _model!.NodeId[node];
		if (m < 0 || m >= _rightCount[id])
			throw new ArgumentOutOfRangeException(nameof(m), "The node has no such neighbour.");
		return _rightStart[id] + m;
	}

	/// <summary><c>determineAllRightNeighbors</c>: the targets of each node's outgoing edges, in port order, sorted.</summary>
	private void DetermineAllRightNeighbors(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var layers = model.Layers(graph);
		var used = 0;
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var i = 0; i < lists.Count(nodes); i++)
			{
				var n = lists.Get(nodes, i);
				var start = used;
				var ports = model.Ports(n);
				for (var p = 0; p < lists.Count(ports); p++)
				{
					var outgoing = model.Outgoing(lists.Get(ports, p));
					for (var e = 0; e < lists.Count(outgoing); e++)
					{
						var edge = lists.Get(outgoing, e);
						if (model.IsSelfLoop(edge) || model.IsInLayerEdge(edge))
							continue;
						_rightNode = RrkScratch.GrowInts(_rightNode, used + 1);
						_rightEdge = RrkScratch.GrowInts(_rightEdge, used + 1);
						_rightNode[used] = model.PortNode(model.Target(edge));
						_rightEdge[used] = edge;
						used++;
					}
				}

				SortNeighbors(_rightNode, _rightEdge, start, used - start);
				_rightStart[model.NodeId[n]] = start;
				_rightCount[model.NodeId[n]] = used - start;
			}
		}
	}

	/// <summary><c>determineAllLeftNeighbors</c>: the sources of each node's incoming edges, in port order, sorted.</summary>
	private void DetermineAllLeftNeighbors(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var layers = model.Layers(graph);
		var used = 0;
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var i = 0; i < lists.Count(nodes); i++)
			{
				var n = lists.Get(nodes, i);
				var start = used;
				var ports = model.Ports(n);
				for (var p = 0; p < lists.Count(ports); p++)
				{
					var incoming = model.Incoming(lists.Get(ports, p));
					for (var e = 0; e < lists.Count(incoming); e++)
					{
						var edge = lists.Get(incoming, e);
						if (model.IsSelfLoop(edge) || model.IsInLayerEdge(edge))
							continue;
						_leftNode = RrkScratch.GrowInts(_leftNode, used + 1);
						_leftEdge = RrkScratch.GrowInts(_leftEdge, used + 1);
						_leftNode[used] = model.PortNode(model.Source(edge));
						_leftEdge[used] = edge;
						used++;
					}
				}

				SortNeighbors(_leftNode, _leftEdge, start, used - start);
				_leftStart[model.NodeId[n]] = start;
				_leftCount[model.NodeId[n]] = used - start;
			}
		}
	}

	/// <summary><c>Collections.sort</c> of one node's neighbours with <c>NeighborComparator</c>.</summary>
	private void SortNeighbors(int[] neighborNodes, int[] neighborEdges, int start, int count)
	{
		if (count < 2)
			return;
		_order = RrkScratch.GrowInts(_order, count);
		_heldNodes = RrkScratch.GrowInts(_heldNodes, count);
		_heldEdges = RrkScratch.GrowInts(_heldEdges, count);
		for (var i = 0; i < count; i++)
		{
			_order[i] = i;
			_heldNodes[i] = neighborNodes[start + i];
			_heldEdges[i] = neighborEdges[start + i];
		}

		_sortNodes = _heldNodes;
		_scratch.Sort(_order.AsSpan(0, count), _compareNeighbors);
		for (var i = 0; i < count; i++)
		{
			neighborNodes[start + i] = _heldNodes[_order[i]];
			neighborEdges[start + i] = _heldEdges[_order[i]];
		}
	}

	/// <summary><c>NeighborComparator.compare</c>: by the neighbours' indices in their layer.</summary>
	private int CompareNeighbors(int left, int right)
	{
		var model = _model!;
		var cmp = _nodeIndex[model.NodeId[_sortNodes[left]]] - _nodeIndex[model.NodeId[_sortNodes[right]]];
		return (int)JavaMath.Signum(cmp);
	}
}
