// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>ModelOrderNodeComparator</c> for the strategy <c>NODES_AND_EDGES</c>: orders the nodes of a layer by their
/// model order, and a dummy by the place of the node in the previous layer its edge comes from, or by the node a
/// feedback dummy stands beside. It remembers each decision and what follows from it, so it is not a total order and
/// its answers depend on the order of the comparisons.
/// </summary>
/// <remarks>
/// Mermaid sets neither <c>PREFER_EDGES</c> nor a group model order, and keeps <c>longEdgeStrategy</c>'s default
/// <c>DUMMY_NODE_OVER</c>, so the branches for them are left out.
/// </remarks>
internal sealed class ModelOrderNodeComparator
{
	private const int FirstLength = 16;

	/// <summary><c>LongEdgeOrderingStrategy.DUMMY_NODE_OVER.returnValue</c>: <c>Integer.MAX_VALUE</c>.</summary>
	private const int LongEdgeNodeOrder = int.MaxValue;

	private readonly RrkModel _model;
	private readonly TransitiveOrdering _ordering = new TransitiveOrdering();
	private readonly ModelOrderPortComparator _ports;
	private int[] _previousLayer = new int[FirstLength];
	private int _previousCount;
	private bool _beforePorts;

	public ModelOrderNodeComparator(RrkModel model)
	{
		_model = model;
		_ports = new ModelOrderPortComparator(model);
	}

	/// <summary>
	/// Starts a comparator of the nodes of one layer, as ELK makes a new one: without decisions, with the nodes
	/// <paramref name="previousLayer"/> holds now, and whether the layer's ports are sorted yet.
	/// </summary>
	public void Prepare(int previousLayer, bool beforePorts)
	{
		var lists = _model.Lists;
		var nodes = _model.LayerNodes(previousLayer);
		_previousCount = lists.Count(nodes);
		_previousLayer = RrkScratch.GrowInts(_previousLayer, _previousCount);
		for (var i = 0; i < _previousCount; i++)
			_previousLayer[i] = lists.Get(nodes, i);
		_beforePorts = beforePorts;
		_ordering.Ensure(_model.NodeCount);
		_ordering.Clear();
	}

	/// <summary>Forgets every decision, as <c>clearTransitiveOrdering</c> does.</summary>
	public void ClearTransitiveOrdering() => _ordering.Clear();

	public int Compare(int n1, int n2)
	{
		var ordering = _ordering;
		if (ordering.IsBigger(n1, n2))
			return 1;
		if (ordering.IsBigger(n2, n1))
			return -1;
		if (ordering.IsSmaller(n1, n2))
			return -1;
		if (ordering.IsBigger(n2, n1))
			return 1;

		var model = _model;
		var hasOrder1 = model.NodeModelOrder(n1) >= 0;
		var hasOrder2 = model.NodeModelOrder(n2) >= 0;
		if (!hasOrder1 || !hasOrder2)
		{
			var p1SourcePort = SourcePortInPreviousLayer(n1);
			var p2SourcePort = SourcePortInPreviousLayer(n2);
			if (p1SourcePort >= 0 && p2SourcePort >= 0)
			{
				var p1Node = model.PortNode(p1SourcePort);
				var p2Node = model.PortNode(p2SourcePort);
				if (p1Node >= 0 && p1Node == p2Node)
				{
					var lists = model.Lists;
					var ports = model.Ports(p1Node);
					for (var i = 0; i < lists.Count(ports); i++)
					{
						var port = lists.Get(ports, i);
						if (port == p1SourcePort)
						{
							ordering.Update(n2, n1);
							return -1;
						}

						if (port == p2SourcePort)
						{
							ordering.Update(n1, n2);
							return 1;
						}
					}

					if (ModelOrderFromConnectedEdges(n1) > ModelOrderFromConnectedEdges(n2))
					{
						ordering.Update(n1, n2);
						return 1;
					}

					ordering.Update(n2, n1);
					return -1;
				}

				for (var i = 0; i < _previousCount; i++)
				{
					var previousNode = _previousLayer[i];
					if (previousNode == p1Node)
					{
						ordering.Update(n2, n1);
						return -1;
					}

					if (previousNode == p2Node)
					{
						ordering.Update(n1, n2);
						return 1;
					}
				}
			}

			if ((p1SourcePort >= 0) != (p2SourcePort >= 0))
			{
				var compared = HandleHelperDummyNodes(n1, n2);
				if (compared != 0)
				{
					if (compared > 0)
						ordering.Update(n1, n2);
					else
						ordering.Update(n2, n1);
					return compared;
				}

				if (ModelOrderFromConnectedEdges(n1) > ModelOrderFromConnectedEdges(n2))
				{
					ordering.Update(n1, n2);
					return 1;
				}

				ordering.Update(n2, n1);
				return -1;
			}

			if (p1SourcePort < 0 && p2SourcePort < 0)
			{
				var compared = HandleHelperDummyNodes(n1, n2);
				if (compared != 0)
				{
					if (compared > 0)
						ordering.Update(n1, n2);
					else
						ordering.Update(n2, n1);
					return compared;
				}
			}
		}

		if (hasOrder1 && hasOrder2)
		{
			if (model.NodeModelOrder(n1) > model.NodeModelOrder(n2))
			{
				ordering.Update(n1, n2);
				return 1;
			}

			ordering.Update(n2, n1);
			return -1;
		}

		ordering.Update(n2, n1);
		return -1;
	}

	/// <summary>The source of the first incoming edge of the node's first port whose first incoming edge comes from the previous layer, or -1.</summary>
	private int SourcePortInPreviousLayer(int node)
	{
		var model = _model;
		var lists = model.Lists;
		var layerId = model.LayerId[model.Layer(node)];
		var ports = model.Ports(node);
		for (var i = 0; i < lists.Count(ports); i++)
		{
			var incoming = model.Incoming(lists.Get(ports, i));
			if (lists.Count(incoming) == 0)
				continue;
			var source = model.Source(lists.Get(incoming, 0));
			if (model.LayerId[model.Layer(model.PortNode(source))] == layerId - 1)
				return source;
		}

		return -1;
	}

	/// <summary>The model order of the first incoming edge of the node, or <see cref="LongEdgeNodeOrder"/> when it has none.</summary>
	private int ModelOrderFromConnectedEdges(int node)
	{
		var model = _model;
		var lists = model.Lists;
		var port = FirstPortWith(node, true);
		if (port >= 0)
			return model.EdgeModelOrder(lists.Get(model.Incoming(port), 0));
		return LongEdgeNodeOrder;
	}

	/// <summary>
	/// Orders a long edge dummy against a normal node or another dummy when the dummy is a feedback dummy, which has its
	/// source or target in its own layer: by that node, or by the order of the ports it leaves from. 0 when it is not.
	/// </summary>
	private int HandleHelperDummyNodes(int n1, int n2)
	{
		var model = _model;
		var ordering = _ordering;
		var type1 = model.TypeOf(n1);
		var type2 = model.TypeOf(n2);
		if (type1 == NodeType.LongEdge && type2 == NodeType.Normal)
		{
			var dummyNodeSourceNode = model.PortNode(FirstIncomingSourcePort(n1));
			var dummyNodeTargetNode = model.PortNode(FirstOutgoingTargetPort(n1));
			var dummyLayerId = model.LayerId[model.Layer(n1)];
			if (model.LayerId[model.Layer(dummyNodeSourceNode)] != dummyLayerId && model.LayerId[model.Layer(dummyNodeTargetNode)] != dummyLayerId)
				return 0;
			if (dummyNodeSourceNode == n2 || dummyNodeTargetNode == n2)
			{
				ordering.Update(n1, n2);
				return 1;
			}

			return Compare(dummyNodeSourceNode, n2);
		}

		if (type1 == NodeType.Normal && type2 == NodeType.LongEdge)
		{
			var dummyNodeSourceNode = model.PortNode(FirstIncomingSourcePort(n2));
			var dummyNodeTargetNode = model.PortNode(FirstOutgoingTargetPort(n2));
			var dummyLayerId = model.LayerId[model.Layer(n1)];
			if (model.LayerId[model.Layer(dummyNodeSourceNode)] != dummyLayerId && model.LayerId[model.Layer(dummyNodeTargetNode)] != dummyLayerId)
				return 0;
			if (dummyNodeSourceNode == n1 || dummyNodeTargetNode == n1)
			{
				ordering.Update(n2, n1);
				return -1;
			}

			return Compare(n1, dummyNodeSourceNode);
		}

		if (type1 == NodeType.LongEdge && type2 == NodeType.LongEdge)
			return CompareFeedbackDummies(n1, n2);
		return 0;
	}

	/// <summary>
	/// Two long edge dummies, at least one a feedback dummy: each is compared through the node of its own layer at the
	/// other end of its edge, and two dummies of one such node by the ports they leave from.
	/// </summary>
	private int CompareFeedbackDummies(int n1, int n2)
	{
		var model = _model;
		var ordering = _ordering;
		var n1DummyNodeSourcePort = FirstIncomingSourcePort(n1);
		var n1DummyNodeTargetPort = FirstOutgoingTargetPort(n1);
		var n1DummySourceNode = model.PortNode(n1DummyNodeSourcePort);
		var n1DummyTargetNode = model.PortNode(n1DummyNodeTargetPort);
		var n1LayerId = model.LayerId[model.Layer(n1)];
		var n1SourceFeedbackNode = false;
		var n1TargetFeedbackNode = false;

		var n2DummyNodeSourcePort = FirstIncomingSourcePort(n2);
		var n2DummyNodeTargetPort = FirstOutgoingTargetPort(n2);
		var n2DummySourceNode = model.PortNode(n2DummyNodeSourcePort);
		var n2DummyTargetNode = model.PortNode(n2DummyNodeTargetPort);
		var n2LayerId = model.LayerId[model.Layer(n2)];
		var n2SourceFeedbackNode = false;
		var n2TargetFeedbackNode = false;

		var n1ReferenceNode = n1;
		var n2ReferenceNode = n2;
		if (model.LayerId[model.Layer(n1DummySourceNode)] == n1LayerId)
		{
			n1SourceFeedbackNode = true;
			n1ReferenceNode = n1DummySourceNode;
		}
		else if (model.LayerId[model.Layer(n1DummyTargetNode)] == n1LayerId)
		{
			n1TargetFeedbackNode = true;
			n1ReferenceNode = n1DummyTargetNode;
		}

		if (model.LayerId[model.Layer(n2DummySourceNode)] == n2LayerId)
		{
			n2SourceFeedbackNode = true;
			n2ReferenceNode = n2DummySourceNode;
		}
		else if (model.LayerId[model.Layer(n2DummyTargetNode)] == n2LayerId)
		{
			n2TargetFeedbackNode = true;
			n2ReferenceNode = n2DummyTargetNode;
		}

		if (n1ReferenceNode == n2ReferenceNode)
		{
			if (_beforePorts)
			{
				if (n1SourceFeedbackNode && n2SourceFeedbackNode)
				{
					_ports.PrepareWith(_previousLayer, _previousCount);
					if (_ports.Compare(n1DummyNodeSourcePort, n2DummyNodeSourcePort) > 0)
					{
						ordering.Update(n2, n1);
						return 1;
					}

					ordering.Update(n1, n2);
					return -1;
				}

				if (n1SourceFeedbackNode && n2TargetFeedbackNode)
				{
					ordering.Update(n2, n1);
					return 1;
				}

				if (n1TargetFeedbackNode && n2SourceFeedbackNode)
				{
					ordering.Update(n1, n2);
					return -1;
				}

				if (n1TargetFeedbackNode && n2TargetFeedbackNode)
					return 0;
			}
			else
			{
				var lists = model.Lists;
				var ports = model.Ports(n1ReferenceNode);
				for (var i = 0; i < lists.Count(ports); i++)
				{
					var port = lists.Get(ports, i);
					if (port == n1DummyNodeSourcePort)
					{
						ordering.Update(n2, n1);
						return -1;
					}

					if (port == n2DummyNodeSourcePort)
					{
						ordering.Update(n1, n2);
						return 1;
					}
				}
			}
		}

		return Compare(n1ReferenceNode, n2ReferenceNode);
	}

	/// <summary>The node's first port with an incoming edge, or with an outgoing one, or -1.</summary>
	private int FirstPortWith(int node, bool incoming)
	{
		var model = _model;
		var lists = model.Lists;
		var ports = model.Ports(node);
		for (var i = 0; i < lists.Count(ports); i++)
		{
			var port = lists.Get(ports, i);
			if (lists.Count(incoming ? model.Incoming(port) : model.Outgoing(port)) > 0)
				return port;
		}

		return -1;
	}

	/// <summary>The source of the first incoming edge of the node's first port that has one.</summary>
	private int FirstIncomingSourcePort(int node)
	{
		var port = FirstPortWith(node, true);
		if (port < 0)
			throw new InvalidOperationException("The dummy node has no incoming edge.");
		return _model.Source(_model.Lists.Get(_model.Incoming(port), 0));
	}

	/// <summary>The target of the first outgoing edge of the node's first port that has one.</summary>
	private int FirstOutgoingTargetPort(int node)
	{
		var port = FirstPortWith(node, false);
		if (port < 0)
			throw new InvalidOperationException("The dummy node has no outgoing edge.");
		return _model.Target(_model.Lists.Get(_model.Outgoing(port), 0));
	}
}
