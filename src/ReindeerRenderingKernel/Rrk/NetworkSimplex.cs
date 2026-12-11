// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>alg.common.networksimplex.NetworkSimplex</c> with the graph it works on, <c>NGraph</c> with its
/// <c>NNode</c>s and <c>NEdge</c>s, as arrays indexed by the id of each node and edge, its place in the order it was
/// made. It layers the graph so that the weighted length of its edges is least, by Gansner, Koutsofios, North and Vo's
/// network simplex, and can balance the layers' widths after. <see cref="Reset"/> empties the graph and restores the
/// defaults of <c>forGraph</c>, and keeps every array.
/// </summary>
/// <remarks>
/// A node's incoming and outgoing edges are lists of <see cref="RrkLists"/>. Its connected edges are its incoming ones,
/// then its outgoing ones, which is the order of the list <c>NNode.getConnectedEdges</c> caches. <c>treeEdges</c>, a
/// <c>LinkedHashSet</c> in ELK, is a list linked through the edges, in the order they were added.
/// </remarks>
internal sealed class NetworkSimplex
{
	/// <summary>The number of nodes from which <c>removeSubtrees</c> pays off.</summary>
	private const int RemoveSubtreesThreshold = 40;

	/// <summary>A value below 0 that a cut value must be under to count as negative.</summary>
	private const double FuzzyStZero = -1e-10;

	private const int FirstLength = 16;

	private readonly RrkLists _lists = new RrkLists();

	private int[] _previousLayeringNodeCounts = new int[FirstLength];
	private int _previousLayers;
	private bool _balance;
	private int _iterationLimit = int.MaxValue;

	private int[] _nodes = new int[FirstLength];
	private int _nodeCount;

	private int _nnodeCount;
	private int[] _nodeOrigin = new int[FirstLength];
	private int[] _nodeLayer = new int[FirstLength];
	private int[] _nodeInternalId = new int[FirstLength];
	private int[] _nodeOutgoing = new int[FirstLength];
	private int[] _nodeIncoming = new int[FirstLength];
	private int[] _nodeUnknownCutvalues = new int[FirstLength];
	private bool[] _nodeTreeNode = new bool[FirstLength];

	private int _nedgeCount;
	private int[] _edgeSource = new int[FirstLength];
	private int[] _edgeTarget = new int[FirstLength];
	private int[] _edgeDelta = new int[FirstLength];
	private int[] _edgeInternalId = new int[FirstLength];
	private double[] _edgeWeight = new double[FirstLength];
	private bool[] _edgeTreeEdge = new bool[FirstLength];

	private int[] _edges = new int[FirstLength];
	private int _edgeCount;
	private int _treeFirst;
	private int _treeLast;
	private int[] _treeNext = new int[FirstLength];
	private int[] _treePrevious = new int[FirstLength];
	private bool[] _inTreeEdges = new bool[FirstLength];
	private int[] _sources = new int[FirstLength];
	private int _sourceCount;
	private bool[] _edgeVisited = new bool[FirstLength];
	private int _postOrder;
	private int[] _poId = new int[FirstLength];
	private int[] _lowestPoId = new int[FirstLength];
	private double[] _cutvalue = new double[FirstLength];
	private int[] _subtreeNodes = new int[FirstLength];
	private int[] _subtreeEdges = new int[FirstLength];
	private int _subtreeCount;
	private int[] _queue = new int[FirstLength];
	private int[] _incident = new int[FirstLength];
	private int[] _leafs = new int[FirstLength];
	private int[] _filling = new int[FirstLength];
	private int _minSpanIn;
	private int _minSpanOut;

	/// <summary>The number of the graph's nodes, <c>NGraph.nodes</c>.</summary>
	public int NodeCount => _nodeCount;

	/// <summary>The node at <paramref name="index"/> of the graph's nodes, which <see cref="Execute"/> may reorder.</summary>
	public int NodeAt(int index) => _nodes[index];

	/// <summary>The node's <c>origin</c>, the id it was made with.</summary>
	public int Origin(int node) => _nodeOrigin[node];

	/// <summary>The node's <c>layer</c>, from 0 after <see cref="Execute"/>.</summary>
	public int Layer(int node) => _nodeLayer[node];

	/// <summary>Empties the graph and sets no iteration limit, no previous layering and no balancing, as <c>forGraph</c> makes a new instance.</summary>
	public void Reset()
	{
		_lists.Reset();
		_nodeCount = 0;
		_nnodeCount = 0;
		_nedgeCount = 0;
		_edgeCount = 0;
		_previousLayers = 0;
		_balance = false;
		_iterationLimit = int.MaxValue;
	}

	/// <summary>A new node at the end of the graph's nodes, as <c>NNode.of().origin(origin).create(graph)</c>.</summary>
	public int AddNode(int origin)
	{
		var node = _nnodeCount;
		if (node == _nodeOrigin.Length)
		{
			_nodeOrigin = RrkScratch.GrowInts(_nodeOrigin, node + 1);
			_nodeLayer = RrkScratch.GrowInts(_nodeLayer, node + 1);
			_nodeInternalId = RrkScratch.GrowInts(_nodeInternalId, node + 1);
			_nodeOutgoing = RrkScratch.GrowInts(_nodeOutgoing, node + 1);
			_nodeIncoming = RrkScratch.GrowInts(_nodeIncoming, node + 1);
			_nodeUnknownCutvalues = RrkScratch.GrowInts(_nodeUnknownCutvalues, node + 1);
			_nodeTreeNode = RrkScratch.GrowBools(_nodeTreeNode, node + 1);
		}

		_nodeOrigin[node] = origin;
		_nodeLayer[node] = 0;
		_nodeInternalId[node] = 0;
		_nodeOutgoing[node] = _lists.Create();
		_nodeIncoming[node] = _lists.Create();
		_nodeUnknownCutvalues[node] = _lists.Create();
		_nodeTreeNode[node] = false;
		_nnodeCount = node + 1;
		AddToNodes(node);
		return node;
	}

	/// <summary>
	/// A new edge from <paramref name="source"/> to <paramref name="target"/>, at the end of the source's outgoing and
	/// the target's incoming edges, as <c>NEdge.of().weight(weight).delta(delta).source(source).target(target).create()</c>.
	/// </summary>
	public int AddEdge(double weight, int delta, int source, int target)
	{
		if (source < 0 || target < 0)
			throw new InvalidOperationException("NEdge must have a source and target NNode specified.");
		if (source == target)
			throw new InvalidOperationException("Network simplex does not support self-loops.");
		var edge = _nedgeCount;
		if (edge == _edgeSource.Length)
		{
			_edgeSource = RrkScratch.GrowInts(_edgeSource, edge + 1);
			_edgeTarget = RrkScratch.GrowInts(_edgeTarget, edge + 1);
			_edgeDelta = RrkScratch.GrowInts(_edgeDelta, edge + 1);
			_edgeInternalId = RrkScratch.GrowInts(_edgeInternalId, edge + 1);
			_edgeWeight = RrkScratch.GrowDoubles(_edgeWeight, edge + 1);
			_edgeTreeEdge = RrkScratch.GrowBools(_edgeTreeEdge, edge + 1);
			_treeNext = RrkScratch.GrowInts(_treeNext, edge + 1);
			_treePrevious = RrkScratch.GrowInts(_treePrevious, edge + 1);
			_inTreeEdges = RrkScratch.GrowBools(_inTreeEdges, edge + 1);
		}

		_edgeSource[edge] = source;
		_edgeTarget[edge] = target;
		_edgeDelta[edge] = delta;
		_edgeInternalId[edge] = 0;
		_edgeWeight[edge] = weight;
		_edgeTreeEdge[edge] = false;
		_nedgeCount = edge + 1;
		_lists.Add(_nodeOutgoing[source], edge);
		_lists.Add(_nodeIncoming[target], edge);
		return edge;
	}

	/// <summary><c>withIterationLimit</c>: the most improving exchanges <see cref="Execute"/> makes.</summary>
	public void WithIterationLimit(int limit) => _iterationLimit = limit;

	/// <summary>
	/// <c>withPreviousLayering</c>: the number of nodes already in each of the first <paramref name="layers"/> layers,
	/// which the balance counts. 0 layers is ELK's null.
	/// </summary>
	public void WithPreviousLayering(int[] counts, int layers)
	{
		_previousLayeringNodeCounts = RrkScratch.GrowInts(_previousLayeringNodeCounts, layers);
		Array.Copy(counts, _previousLayeringNodeCounts, layers);
		_previousLayers = layers;
	}

	/// <summary><c>withBalancing</c>.</summary>
	public void WithBalancing(bool balance) => _balance = balance;

	/// <summary>Determines the optimal layering, and balances it when asked, as <c>execute</c>.</summary>
	public void Execute()
	{
		if (_nodeCount < 1)
			return;

		for (var i = 0; i < _nodeCount; i++)
			_nodeLayer[_nodes[i]] = 0;

		var removeSubtrees = _nodeCount >= RemoveSubtreesThreshold;
		if (removeSubtrees)
			RemoveSubtrees();

		Initialize();
		FeasibleTree();
		var e = LeaveEdge();
		var iter = 0;
		while (e >= 0 && iter < _iterationLimit)
		{
			Exchange(e, EnterEdge(e));
			e = LeaveEdge();
			iter++;
		}

		if (removeSubtrees)
			ReattachSubtrees();

		Normalize();
		if (_balance)
			Balance();
	}

	private void AddToNodes(int node)
	{
		_nodes = RrkScratch.GrowInts(_nodes, _nodeCount + 1);
		_nodes[_nodeCount] = node;
		_nodeCount++;
	}

	private void RemoveFromNodes(int node)
	{
		for (var i = 0; i < _nodeCount; i++)
		{
			if (_nodes[i] == node)
			{
				Array.Copy(_nodes, i + 1, _nodes, i, _nodeCount - i - 1);
				_nodeCount--;
				return;
			}
		}
	}

	private int ConnectedCount(int node) => _lists.Count(_nodeIncoming[node]) + _lists.Count(_nodeOutgoing[node]);

	/// <summary>The edge at <paramref name="index"/> of the node's connected edges: its incoming edges, then its outgoing ones.</summary>
	private int ConnectedEdge(int node, int index)
	{
		var incoming = _nodeIncoming[node];
		var count = _lists.Count(incoming);
		return index < count ? _lists.Get(incoming, index) : _lists.Get(_nodeOutgoing[node], index - count);
	}

	/// <summary><c>NEdge.getOther</c>.</summary>
	private int Other(int edge, int node)
	{
		if (node == _edgeSource[edge])
			return _edgeTarget[edge];
		if (node == _edgeTarget[edge])
			return _edgeSource[edge];
		throw new ArgumentException("The node is not part of the edge.");
	}

	/// <summary>Removes leaves from the graph until none is left, as <c>removeSubtrees</c>, and keeps each with its edge on a stack.</summary>
	private void RemoveSubtrees()
	{
		_subtreeCount = 0;
		_queue = RrkScratch.GrowInts(_queue, _nodeCount);
		var head = 0;
		var tail = 0;
		for (var i = 0; i < _nodeCount; i++)
		{
			var node = _nodes[i];
			if (ConnectedCount(node) == 1)
			{
				_queue[tail] = node;
				tail++;
			}
		}

		while (head < tail)
		{
			var node = _queue[head];
			head++;
			if (ConnectedCount(node) == 0)
				continue;
			var edge = ConnectedEdge(node, 0);
			var isOutEdge = _lists.Count(_nodeOutgoing[node]) > 0;

			var other = Other(edge, node);
			if (isOutEdge)
				_lists.Remove(_nodeIncoming[other], edge);
			else
				_lists.Remove(_nodeOutgoing[other], edge);

			if (ConnectedCount(other) == 1)
			{
				_queue = RrkScratch.GrowInts(_queue, tail + 1);
				_queue[tail] = other;
				tail++;
			}

			_subtreeNodes = RrkScratch.GrowInts(_subtreeNodes, _subtreeCount + 1);
			_subtreeEdges = RrkScratch.GrowInts(_subtreeEdges, _subtreeCount + 1);
			_subtreeNodes[_subtreeCount] = node;
			_subtreeEdges[_subtreeCount] = edge;
			_subtreeCount++;
			RemoveFromNodes(node);
		}
	}

	/// <summary>Puts the removed leaves back in the reverse order of their removal, each one edge's delta from its neighbour, as <c>reattachSubtrees</c>.</summary>
	private void ReattachSubtrees()
	{
		while (_subtreeCount > 0)
		{
			_subtreeCount--;
			var node = _subtreeNodes[_subtreeCount];
			var edge = _subtreeEdges[_subtreeCount];
			var placed = Other(edge, node);
			if (_edgeTarget[edge] == node)
			{
				_lists.Add(_nodeOutgoing[placed], edge);
				_nodeLayer[node] = _nodeLayer[placed] + _edgeDelta[edge];
			}
			else
			{
				_lists.Add(_nodeIncoming[placed], edge);
				_nodeLayer[node] = _nodeLayer[placed] - _edgeDelta[edge];
			}

			AddToNodes(node);
		}
	}

	/// <summary>Numbers the nodes and edges, finds the sources and empties the tree, as <c>initialize</c>.</summary>
	private void Initialize()
	{
		var numNodes = _nodeCount;
		for (var i = 0; i < numNodes; i++)
			_nodeTreeNode[_nodes[i]] = false;
		_poId = RrkScratch.GrowInts(_poId, numNodes);
		_lowestPoId = RrkScratch.GrowInts(_lowestPoId, numNodes);
		Array.Clear(_poId, 0, numNodes);
		Array.Clear(_lowestPoId, 0, numNodes);
		_sources = RrkScratch.GrowInts(_sources, numNodes);
		_sourceCount = 0;

		var index = 0;
		_edgeCount = 0;
		for (var i = 0; i < numNodes; i++)
		{
			var node = _nodes[i];
			_nodeInternalId[node] = index;
			index++;
			if (_lists.Count(_nodeIncoming[node]) == 0)
			{
				_sources[_sourceCount] = node;
				_sourceCount++;
			}

			var outgoing = _nodeOutgoing[node];
			var count = _lists.Count(outgoing);
			_edges = RrkScratch.GrowInts(_edges, _edgeCount + count);
			for (var j = 0; j < count; j++)
			{
				_edges[_edgeCount] = _lists.Get(outgoing, j);
				_edgeCount++;
			}
		}

		for (var i = 0; i < _edgeCount; i++)
		{
			var edge = _edges[i];
			_edgeInternalId[edge] = i;
			_edgeTreeEdge[edge] = false;
		}

		_cutvalue = RrkScratch.GrowDoubles(_cutvalue, _edgeCount);
		_edgeVisited = RrkScratch.GrowBools(_edgeVisited, _edgeCount);
		Array.Clear(_cutvalue, 0, _edgeCount);
		Array.Clear(_edgeVisited, 0, _edgeCount);
		_treeFirst = -1;
		_treeLast = -1;
		for (var edge = 0; edge < _nedgeCount; edge++)
			_inTreeEdges[edge] = false;
		_postOrder = 1;
	}

	private void AddTreeEdge(int edge)
	{
		if (_inTreeEdges[edge])
			return;
		_inTreeEdges[edge] = true;
		_treePrevious[edge] = _treeLast;
		_treeNext[edge] = -1;
		if (_treeLast >= 0)
			_treeNext[_treeLast] = edge;
		else
			_treeFirst = edge;
		_treeLast = edge;
	}

	private void RemoveTreeEdge(int edge)
	{
		if (!_inTreeEdges[edge])
			return;
		_inTreeEdges[edge] = false;
		var previous = _treePrevious[edge];
		var next = _treeNext[edge];
		if (previous >= 0)
			_treeNext[previous] = next;
		else
			_treeFirst = next;
		if (next >= 0)
			_treePrevious[next] = previous;
		else
			_treeLast = previous;
	}

	/// <summary>
	/// An initial tight spanning tree, as <c>feasibleTree</c>: a topological numbering, then, while the tree of tight
	/// edges does not span the graph, the tree shifted to make the edge of least slack beside it tight, then the
	/// postorder numbers and the cut values.
	/// </summary>
	private void FeasibleTree()
	{
		LayeringTopologicalNumbering();

		if (_edgeCount > 0)
		{
			Array.Clear(_edgeVisited, 0, _edgeCount);
			while (TightTreeDfs(_nodes[0]) < _nodeCount)
			{
				var e = MinimalSlack();
				var slack = _nodeLayer[_edgeTarget[e]] - _nodeLayer[_edgeSource[e]] - _edgeDelta[e];
				if (_nodeTreeNode[_edgeTarget[e]])
					slack = -slack;

				for (var i = 0; i < _nodeCount; i++)
				{
					var node = _nodes[i];
					if (_nodeTreeNode[node])
						_nodeLayer[node] += slack;
				}

				Array.Clear(_edgeVisited, 0, _edgeCount);
			}

			Array.Clear(_edgeVisited, 0, _edgeCount);
			PostorderTraversal(_nodes[0]);
			Cutvalues();
		}
	}

	/// <summary>Layers the graph from its sources along the outgoing edges, each node after its last predecessor, as <c>layeringTopologicalNumbering</c>.</summary>
	private void LayeringTopologicalNumbering()
	{
		_incident = RrkScratch.GrowInts(_incident, _nodeCount);
		Array.Clear(_incident, 0, _nodeCount);
		for (var i = 0; i < _nodeCount; i++)
		{
			var node = _nodes[i];
			_incident[_nodeInternalId[node]] += _lists.Count(_nodeIncoming[node]);
		}

		_queue = RrkScratch.GrowInts(_queue, _nodeCount);
		var head = 0;
		var tail = 0;
		for (var i = 0; i < _sourceCount; i++)
		{
			_queue[tail] = _sources[i];
			tail++;
		}

		while (head < tail)
		{
			var node = _queue[head];
			head++;
			var outgoing = _nodeOutgoing[node];
			for (var i = 0; i < _lists.Count(outgoing); i++)
			{
				var edge = _lists.Get(outgoing, i);
				var target = _edgeTarget[edge];
				_nodeLayer[target] = JavaMath.MaxInt(_nodeLayer[target], _nodeLayer[node] + _edgeDelta[edge]);
				_incident[_nodeInternalId[target]]--;
				if (_incident[_nodeInternalId[target]] == 0)
				{
					_queue = RrkScratch.GrowInts(_queue, tail + 1);
					_queue[tail] = target;
					tail++;
				}
			}
		}
	}

	/// <summary>
	/// The length of the node's shortest incoming edge in <c>_minSpanIn</c> and of its shortest outgoing one in
	/// <c>_minSpanOut</c>, or -1 for none, as <c>minimalSpan</c>. As in ELK, an incoming edge that is not shorter than
	/// the shortest incoming one so far counts for the outgoing span.
	/// </summary>
	private void MinimalSpan(int node)
	{
		var minSpanOut = int.MaxValue;
		var minSpanIn = int.MaxValue;
		var count = ConnectedCount(node);
		for (var i = 0; i < count; i++)
		{
			var edge = ConnectedEdge(node, i);
			var currentSpan = _nodeLayer[_edgeTarget[edge]] - _nodeLayer[_edgeSource[edge]];
			if (_edgeTarget[edge] == node && currentSpan < minSpanIn)
				minSpanIn = currentSpan;
			else if (currentSpan < minSpanOut)
				minSpanOut = currentSpan;
		}

		if (minSpanIn == int.MaxValue)
			minSpanIn = -1;
		if (minSpanOut == int.MaxValue)
			minSpanOut = -1;
		_minSpanIn = minSpanIn;
		_minSpanOut = minSpanOut;
	}

	/// <summary>Adds the tight edges a depth-first search reaches from the node to the tree and returns the number of nodes it reached, as <c>tightTreeDFS</c>.</summary>
	private int TightTreeDfs(int node)
	{
		var nodeCount = 1;
		_nodeTreeNode[node] = true;
		var count = ConnectedCount(node);
		for (var i = 0; i < count; i++)
		{
			var edge = ConnectedEdge(node, i);
			if (!_edgeVisited[_edgeInternalId[edge]])
			{
				_edgeVisited[_edgeInternalId[edge]] = true;
				var opposite = Other(edge, node);
				if (_edgeTreeEdge[edge])
				{
					nodeCount += TightTreeDfs(opposite);
				}
				else if (!_nodeTreeNode[opposite]
					&& _edgeDelta[edge] == _nodeLayer[_edgeTarget[edge]] - _nodeLayer[_edgeSource[edge]])
				{
					_edgeTreeEdge[edge] = true;
					AddTreeEdge(edge);
					nodeCount += TightTreeDfs(opposite);
				}
			}
		}

		return nodeCount;
	}

	/// <summary>The edge of least slack between a node of the tree and one outside it, the first of equals, or -1, as <c>minimalSlack</c>.</summary>
	private int MinimalSlack()
	{
		var minSlack = int.MaxValue;
		var minSlackEdge = -1;
		for (var i = 0; i < _edgeCount; i++)
		{
			var edge = _edges[i];
			if (_nodeTreeNode[_edgeSource[edge]] != _nodeTreeNode[_edgeTarget[edge]])
			{
				var curSlack = _nodeLayer[_edgeTarget[edge]] - _nodeLayer[_edgeSource[edge]] - _edgeDelta[edge];
				if (curSlack < minSlack)
				{
					minSlack = curSlack;
					minSlackEdge = edge;
				}
			}
		}

		return minSlackEdge;
	}

	/// <summary>Numbers the tree's nodes in postorder from the node, with the lowest number below each, and returns the node's lowest, as <c>postorderTraversal</c>.</summary>
	private int PostorderTraversal(int node)
	{
		var lowest = int.MaxValue;
		var count = ConnectedCount(node);
		for (var i = 0; i < count; i++)
		{
			var edge = ConnectedEdge(node, i);
			if (_edgeTreeEdge[edge] && !_edgeVisited[_edgeInternalId[edge]])
			{
				_edgeVisited[_edgeInternalId[edge]] = true;
				lowest = JavaMath.MinInt(lowest, PostorderTraversal(Other(edge, node)));
			}
		}

		var id = _nodeInternalId[node];
		_poId[id] = _postOrder;
		_lowestPoId[id] = JavaMath.MinInt(lowest, _postOrder);
		_postOrder++;
		return _lowestPoId[id];
	}

	/// <summary>Whether the node is in the part of the tree that holds the edge's target once the edge is cut, as <c>isInHead</c>.</summary>
	private bool IsInHead(int node, int edge)
	{
		var source = _nodeInternalId[_edgeSource[edge]];
		var target = _nodeInternalId[_edgeTarget[edge]];
		var id = _nodeInternalId[node];

		if (_lowestPoId[source] <= _poId[id]
			&& _poId[id] <= _poId[source]
			&& _lowestPoId[target] <= _poId[id]
			&& _poId[id] <= _poId[target])
		{
			if (_poId[source] < _poId[target])
				return false;
			return true;
		}

		if (_poId[source] < _poId[target])
			return true;
		return false;
	}

	/// <summary>The cut value of every tree edge, worked from the tree's leaves inwards, as <c>cutvalues</c>.</summary>
	private void Cutvalues()
	{
		_leafs = RrkScratch.GrowInts(_leafs, _nodeCount);
		var leafCount = 0;
		for (var i = 0; i < _nodeCount; i++)
		{
			var node = _nodes[i];
			var treeEdgeCount = 0;
			var unknown = _nodeUnknownCutvalues[node];
			_lists.Clear(unknown);
			var count = ConnectedCount(node);
			for (var j = 0; j < count; j++)
			{
				var edge = ConnectedEdge(node, j);
				if (_edgeTreeEdge[edge])
				{
					_lists.Add(unknown, edge);
					treeEdgeCount++;
				}
			}

			if (treeEdgeCount == 1)
			{
				_leafs[leafCount] = node;
				leafCount++;
			}
		}

		for (var l = 0; l < leafCount; l++)
		{
			var node = _leafs[l];
			while (_lists.Count(_nodeUnknownCutvalues[node]) == 1)
			{
				var toDetermine = _lists.Get(_nodeUnknownCutvalues[node], 0);
				var determined = _edgeInternalId[toDetermine];
				_cutvalue[determined] = _edgeWeight[toDetermine];
				var source = _edgeSource[toDetermine];
				var target = _edgeTarget[toDetermine];
				var count = ConnectedCount(node);
				for (var j = 0; j < count; j++)
				{
					var edge = ConnectedEdge(node, j);
					if (edge != toDetermine)
					{
						if (_edgeTreeEdge[edge])
						{
							if (source == _edgeSource[edge] || target == _edgeTarget[edge])
								_cutvalue[determined] -= _cutvalue[_edgeInternalId[edge]] - _edgeWeight[edge];
							else
								_cutvalue[determined] += _cutvalue[_edgeInternalId[edge]] - _edgeWeight[edge];
						}
						else if (node == source)
						{
							if (_edgeSource[edge] == node)
								_cutvalue[determined] += _edgeWeight[edge];
							else
								_cutvalue[determined] -= _edgeWeight[edge];
						}
						else
						{
							if (_edgeSource[edge] == node)
								_cutvalue[determined] -= _edgeWeight[edge];
							else
								_cutvalue[determined] += _edgeWeight[edge];
						}
					}
				}

				_lists.Remove(_nodeUnknownCutvalues[source], toDetermine);
				_lists.Remove(_nodeUnknownCutvalues[target], toDetermine);

				node = source == node ? target : source;
			}
		}
	}

	/// <summary>The first tree edge, in the order the tree took them, whose cut value is negative, or -1, as <c>leaveEdge</c>.</summary>
	private int LeaveEdge()
	{
		for (var edge = _treeFirst; edge >= 0; edge = _treeNext[edge])
		{
			if (_edgeTreeEdge[edge] && _cutvalue[_edgeInternalId[edge]] < FuzzyStZero)
				return edge;
		}

		return -1;
	}

	/// <summary>The edge of least slack from the head part of the tree to the tail part of <paramref name="leave"/>, the first of equals, as <c>enterEdge</c>.</summary>
	private int EnterEdge(int leave)
	{
		if (!_edgeTreeEdge[leave])
			throw new ArgumentException("The input edge is not a tree edge.");

		var replace = -1;
		var repSlack = int.MaxValue;
		for (var i = 0; i < _edgeCount; i++)
		{
			var edge = _edges[i];
			var source = _edgeSource[edge];
			var target = _edgeTarget[edge];
			if (IsInHead(source, leave) && !IsInHead(target, leave))
			{
				var slack = _nodeLayer[target] - _nodeLayer[source] - _edgeDelta[edge];
				if (slack < repSlack)
				{
					repSlack = slack;
					replace = edge;
				}
			}
		}

		return replace;
	}

	/// <summary>Replaces the tree edge <paramref name="leave"/> with <paramref name="enter"/>, shifts the tail part, and numbers the tree and its cut values again, as <c>exchange</c>.</summary>
	private void Exchange(int leave, int enter)
	{
		if (!_edgeTreeEdge[leave])
			throw new ArgumentException("Given leave edge is no tree edge.");
		if (_edgeTreeEdge[enter])
			throw new ArgumentException("Given enter edge is a tree edge already.");

		_edgeTreeEdge[leave] = false;
		RemoveTreeEdge(leave);
		_edgeTreeEdge[enter] = true;
		AddTreeEdge(enter);
		var delta = _nodeLayer[_edgeTarget[enter]] - _nodeLayer[_edgeSource[enter]] - _edgeDelta[enter];
		if (!IsInHead(_edgeTarget[enter], leave))
			delta = -delta;
		for (var i = 0; i < _nodeCount; i++)
		{
			var node = _nodes[i];
			if (!IsInHead(node, leave))
				_nodeLayer[node] += delta;
		}

		_postOrder = 1;
		Array.Clear(_edgeVisited, 0, _edgeCount);
		PostorderTraversal(_nodes[0]);
		Cutvalues();
	}

	/// <summary>
	/// Shifts the layers so that the lowest is 0, as <c>normalize</c>, and counts the nodes of each in <c>_filling</c>
	/// with those of the previous layering.
	/// </summary>
	private void Normalize()
	{
		var highest = int.MinValue;
		var lowest = int.MaxValue;
		for (var i = 0; i < _nodeCount; i++)
		{
			var node = _nodes[i];
			lowest = JavaMath.MinInt(lowest, _nodeLayer[node]);
			highest = JavaMath.MaxInt(highest, _nodeLayer[node]);
		}

		var length = highest - lowest + 1;
		_filling = RrkScratch.GrowInts(_filling, length);
		Array.Clear(_filling, 0, length);
		for (var i = 0; i < _nodeCount; i++)
		{
			var node = _nodes[i];
			_nodeLayer[node] -= lowest;
			_filling[_nodeLayer[node]]++;
		}

		var layerId = 0;
		for (var i = 0; i < _previousLayers; i++)
		{
			_filling[layerId] += _previousLayeringNodeCounts[i];
			layerId++;
			if (length == layerId)
				break;
		}
	}

	/// <summary>
	/// Moves each node with as many incoming as outgoing edges to the least filled layer its edges allow, the lowest of
	/// equals, when that has fewer nodes than its own, as <c>balance</c>.
	/// </summary>
	private void Balance()
	{
		for (var n = 0; n < _nodeCount; n++)
		{
			var node = _nodes[n];
			if (_lists.Count(_nodeIncoming[node]) == _lists.Count(_nodeOutgoing[node]))
			{
				var layer = _nodeLayer[node];
				var newLayer = layer;
				MinimalSpan(node);
				for (var i = layer - _minSpanIn + 1; i < layer + _minSpanOut; i++)
				{
					if (_filling[i] < _filling[newLayer])
						newLayer = i;
				}

				if (_filling[newLayer] < _filling[layer])
				{
					_filling[layer]--;
					_filling[newLayer]++;
					_nodeLayer[node] = newLayer;
				}
			}
		}
	}
}
