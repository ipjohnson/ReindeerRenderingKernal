// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>ModelOrderPortComparator</c> for the strategy <c>NODES_AND_EDGES</c>: orders the ports of a node by side,
/// incoming ports by the places of their edges' sources, and outgoing ports by the model order of their edges or of the
/// first edge to the same target. It remembers each decision and what follows from it, so it is not a total order and
/// its answers depend on the order of the comparisons.
/// </summary>
/// <remarks>
/// Mermaid gives no ports, so no port has a model order and <c>portModelOrder</c>'s comparisons decide nothing. The
/// branch of <c>PREFER_NODES</c> is left out, because mermaid sets <c>NODES_AND_EDGES</c>.
/// </remarks>
internal sealed class ModelOrderPortComparator
{
	private const int FirstLength = 16;

	private readonly RrkModel _model;
	private readonly TransitiveOrdering _ordering = new TransitiveOrdering();
	private int[] _previousLayer = new int[FirstLength];
	private int _previousCount;

	private bool _hasTargetNodeModelOrder;
	private int[] _targetNodeModelOrder = new int[FirstLength];
	private bool[] _hasTargetNode = new bool[FirstLength];
	private int[] _targetNodes = new int[FirstLength];
	private int _targetCount;

	public ModelOrderPortComparator(RrkModel model)
	{
		_model = model;
	}

	/// <summary>
	/// Starts a comparator of the ports of one node, as ELK makes a new one: without decisions or targets' model orders,
	/// and with the nodes <paramref name="previousLayer"/> holds now.
	/// </summary>
	public void Prepare(int previousLayer)
	{
		var lists = _model.Lists;
		var nodes = _model.LayerNodes(previousLayer);
		_previousCount = lists.Count(nodes);
		_previousLayer = RrkScratch.GrowInts(_previousLayer, _previousCount);
		for (var i = 0; i < _previousCount; i++)
			_previousLayer[i] = lists.Get(nodes, i);
		Reset();
	}

	/// <summary>As <see cref="Prepare"/>, with the nodes of the previous layer a node comparator holds.</summary>
	public void PrepareWith(int[] previousLayer, int previousCount)
	{
		_previousCount = previousCount;
		_previousLayer = RrkScratch.GrowInts(_previousLayer, previousCount);
		Array.Copy(previousLayer, _previousLayer, previousCount);
		Reset();
	}

	/// <summary>
	/// Gives the comparator a map of target nodes to model orders, the <c>targetNodeModelOrder</c> of
	/// <see cref="SortByInputModelProcessor.LongEdgeTargetNodePreprocessing"/>, which starts empty.
	/// </summary>
	public void StartTargetNodeModelOrder()
	{
		_hasTargetNodeModelOrder = true;
		_hasTargetNode = RrkScratch.GrowBools(_hasTargetNode, _model.NodeCount);
		_targetNodeModelOrder = RrkScratch.GrowInts(_targetNodeModelOrder, _model.NodeCount);
	}

	public bool HasTargetNodeModelOrder(int node) => node >= 0 && _hasTargetNodeModelOrder && _hasTargetNode[node];

	public int TargetNodeModelOrder(int node) => _targetNodeModelOrder[node];

	public void PutTargetNodeModelOrder(int node, int order)
	{
		if (!_hasTargetNode[node])
		{
			_hasTargetNode[node] = true;
			_targetNodes = RrkScratch.GrowInts(_targetNodes, _targetCount + 1);
			_targetNodes[_targetCount] = node;
			_targetCount++;
		}

		_targetNodeModelOrder[node] = order;
	}

	public int Compare(int p1, int p2)
	{
		var ordering = _ordering;
		if (ordering.IsBigger(p1, p2))
			return 1;
		if (ordering.IsBigger(p2, p1))
			return -1;
		if (ordering.IsSmaller(p1, p2))
			return -1;
		if (ordering.IsBigger(p2, p1))
			return 1;

		var model = _model;
		var lists = model.Lists;
		var side1 = model.Side(p1);
		var side2 = model.Side(p2);
		if (side1 != side2)
		{
			var result = JavaMath.CompareInt((int)side1, (int)side2);
			if (result > 0)
				Update(p1, p2, 1);
			else
				Update(p2, p1, 1);
			return result;
		}

		var reverseOrder = 1;
		var incoming1 = model.Incoming(p1);
		var incoming2 = model.Incoming(p2);
		if (lists.Count(incoming1) > 0 && lists.Count(incoming2) > 0)
		{
			if (side1 == PortSide.West || side1 == PortSide.North || side1 == PortSide.South)
				reverseOrder = -reverseOrder;

			var p1SourcePort = model.Source(lists.Get(incoming1, 0));
			var p2SourcePort = model.Source(lists.Get(incoming2, 0));
			var p1Node = model.PortNode(p1SourcePort);
			var p2Node = model.PortNode(p2SourcePort);
			if (p1Node == p2Node)
			{
				var ports = model.Ports(p1Node);
				for (var i = 0; i < lists.Count(ports); i++)
				{
					var port = lists.Get(ports, i);
					if (port == p1SourcePort)
					{
						Update(p2, p1, reverseOrder);
						return -reverseOrder;
					}

					if (port == p2SourcePort)
					{
						Update(p1, p2, reverseOrder);
						return reverseOrder;
					}
				}
			}

			var layerId1 = model.LayerId[model.Layer(p1Node)];
			if (model.TypeOf(p1Node) == NodeType.LongEdge && model.TypeOf(p2Node) == NodeType.LongEdge
				&& layerId1 == model.LayerId[model.Layer(p2Node)] && layerId1 == model.LayerId[model.Layer(model.PortNode(p1))])
			{
				var inSameLayer = CheckReferenceLayer(model.Layer(p1Node), p1Node, p2Node);
				if (inSameLayer != 0)
				{
					if (side1 == PortSide.East)
						reverseOrder = -reverseOrder;
					if (inSameLayer > 0)
					{
						Update(p1, p2, reverseOrder);
						return reverseOrder;
					}

					Update(p2, p1, reverseOrder);
					return -reverseOrder;
				}
			}

			var inPreviousLayer = CheckPreviousLayer(p1Node, p2Node);
			if (inPreviousLayer != 0)
			{
				if (inPreviousLayer > 0)
				{
					Update(p1, p2, reverseOrder);
					return reverseOrder;
				}

				Update(p2, p1, reverseOrder);
				return -reverseOrder;
			}
		}

		var outgoing1 = model.Outgoing(p1);
		var outgoing2 = model.Outgoing(p2);
		if (lists.Count(outgoing1) > 0 && lists.Count(outgoing2) > 0)
		{
			if (side1 == PortSide.West || side1 == PortSide.South)
				reverseOrder = -reverseOrder;

			var p1TargetNode = model.LongEdgeTargetNode(p1);
			var p2TargetNode = model.LongEdgeTargetNode(p2);
			var p1Order = 0;
			var p2Order = 0;
			var edge1 = lists.Get(outgoing1, 0);
			var edge2 = lists.Get(outgoing2, 0);
			if (model.EdgeModelOrder(edge1) >= 0)
				p1Order = model.EdgeModelOrder(edge1);
			if (model.EdgeModelOrder(edge2) >= 0)
				p2Order = model.EdgeModelOrder(edge2);

			if (p1TargetNode >= 0 && p1TargetNode == p2TargetNode)
			{
				if (p1Order > p2Order)
				{
					Update(p1, p2, reverseOrder);
					return reverseOrder;
				}

				Update(p2, p1, reverseOrder);
				return -reverseOrder;
			}

			if (HasTargetNodeModelOrder(p1TargetNode))
				p1Order = _targetNodeModelOrder[p1TargetNode];
			if (HasTargetNodeModelOrder(p2TargetNode))
				p2Order = _targetNodeModelOrder[p2TargetNode];

			if (p1Order > p2Order)
			{
				Update(p1, p2, reverseOrder);
				return reverseOrder;
			}

			Update(p2, p1, reverseOrder);
			return -reverseOrder;
		}

		if (lists.Count(incoming1) > 0 && lists.Count(outgoing2) > 0)
		{
			Update(p1, p2, reverseOrder);
			return 1;
		}

		if (lists.Count(outgoing1) > 0 && lists.Count(incoming2) > 0)
		{
			Update(p2, p1, reverseOrder);
			return -1;
		}

		Update(p2, p1, reverseOrder);
		return -reverseOrder;
	}

	private void Reset()
	{
		_ordering.Ensure(_model.PortCount);
		_ordering.Clear();
		for (var i = 0; i < _targetCount; i++)
			_hasTargetNode[_targetNodes[i]] = false;
		_targetCount = 0;
		_hasTargetNodeModelOrder = false;
	}

	/// <summary>Records the decision, with its sides swapped when <paramref name="reverseOrder"/> is negative.</summary>
	private void Update(int bigger, int smaller, int reverseOrder)
	{
		if (reverseOrder < 0)
			_ordering.Update(smaller, bigger);
		else
			_ordering.Update(bigger, smaller);
	}

	/// <summary>-1 when <paramref name="p1Node"/> comes first in the layer, 1 when <paramref name="p2Node"/> does, and 0 when neither is in it.</summary>
	private int CheckReferenceLayer(int layer, int p1Node, int p2Node)
	{
		var lists = _model.Lists;
		var nodes = _model.LayerNodes(layer);
		for (var i = 0; i < lists.Count(nodes); i++)
		{
			var node = lists.Get(nodes, i);
			if (node == p1Node)
				return -1;
			if (node == p2Node)
				return 1;
		}

		return 0;
	}

	/// <summary><see cref="CheckReferenceLayer"/> on the nodes of the previous layer the comparator was prepared with.</summary>
	private int CheckPreviousLayer(int p1Node, int p2Node)
	{
		for (var i = 0; i < _previousCount; i++)
		{
			var node = _previousLayer[i];
			if (node == p1Node)
				return -1;
			if (node == p2Node)
				return 1;
		}

		return 0;
	}
}
