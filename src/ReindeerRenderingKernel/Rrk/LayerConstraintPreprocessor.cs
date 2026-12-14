// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.LayerConstraintPreprocessor</c>, before P2. It takes each
/// <see cref="LayerConstraint.FirstSeparate"/> and <see cref="LayerConstraint.LastSeparate"/> node out of the graph's
/// layerless nodes into <see cref="RrkModel.HiddenNodes"/>, and takes each of its edges off the node at the other end,
/// remembering that end's port as <see cref="RrkModel.OriginalOppositePort"/>. A node without a layer constraint left
/// with no edge gets <c>FIRST</c> when all the hidden nodes it lost were <c>FIRST_SEPARATE</c>, and <c>LAST</c> when all
/// were <c>LAST_SEPARATE</c>, so that the layering keeps it near them.
/// </summary>
/// <remarks>
/// Only the external port dummies of <c>LGraphUtil.createExternalPortDummy</c> have these constraints, so the processor
/// hides nothing in a flat graph.
/// </remarks>
internal sealed class LayerConstraintPreprocessor
{
	/// <summary>The values of <c>HiddenNodeConnections</c>, a node's connections to the hidden nodes so far.</summary>
	private const int ConnectionsNone = 0;
	private const int ConnectionsFirstSeparate = 1;
	private const int ConnectionsLastSeparate = 2;
	private const int ConnectionsBoth = 3;

	private int[] _connections = RrkScratch.NoInts;

	public void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		_connections = RrkScratch.GrowInts(_connections, model.NodeCount);
		Array.Fill(_connections, ConnectionsNone, 0, model.NodeCount);

		var hiddenNodes = -1;
		var nodes = model.LayerlessNodes(graph);
		var i = 0;
		while (i < lists.Count(nodes))
		{
			var node = lists.Get(nodes, i);
			if (IsRelevantNode(model, node))
			{
				Hide(model, node);
				if (hiddenNodes < 0)
					hiddenNodes = lists.Create();
				lists.Add(hiddenNodes, node);
				lists.RemoveAt(nodes, i);
			}
			else
			{
				i++;
			}
		}

		if (hiddenNodes >= 0)
			model.SetHiddenNodes(graph, hiddenNodes);
	}

	private static bool IsRelevantNode(RrkModel model, int node)
	{
		var constraint = model.NodeLayerConstraint(node);
		return constraint == LayerConstraint.FirstSeparate || constraint == LayerConstraint.LastSeparate;
	}

	/// <summary>Takes each of the node's edges, incoming before outgoing at each port, off the node at its other end.</summary>
	private void Hide(RrkModel model, int node)
	{
		EnsureNoInacceptableEdges(model, node);
		var lists = model.Lists;
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var port = lists.Get(ports, p);
			var incoming = model.Incoming(port);
			for (var e = 0; e < lists.Count(incoming); e++)
				HideEdge(model, node, lists.Get(incoming, e));
			var outgoing = model.Outgoing(port);
			for (var e = 0; e < lists.Count(outgoing); e++)
				HideEdge(model, node, lists.Get(outgoing, e));
		}
	}

	private void HideEdge(RrkModel model, int node, int edge)
	{
		var isOutgoing = model.PortNode(model.Source(edge)) == node;
		var oppositePort = isOutgoing ? model.Target(edge) : model.Source(edge);
		if (isOutgoing)
			model.SetTarget(edge, -1);
		else
			model.SetSource(edge, -1);
		model.SetOriginalOppositePort(edge, oppositePort);
		UpdateOppositeNodeLayerConstraints(model, node, model.PortNode(oppositePort));
	}

	/// <summary>
	/// Records which kind of hidden node the opposite node lost an edge to, and gives a node without a layer constraint
	/// and with no edge left <c>FIRST</c> or <c>LAST</c> when all its hidden neighbours are of one kind.
	/// </summary>
	private void UpdateOppositeNodeLayerConstraints(RrkModel model, int hiddenNode, int oppositeNode)
	{
		if (model.HasLayerConstraint(oppositeNode))
			return;

		var connections = Combine(_connections[oppositeNode], model.NodeLayerConstraint(hiddenNode));
		_connections[oppositeNode] = connections;
		if (HasConnectedEdges(model, oppositeNode))
			return;

		if (connections == ConnectionsFirstSeparate)
			model.SetLayerConstraint(oppositeNode, LayerConstraint.First);
		else if (connections == ConnectionsLastSeparate)
			model.SetLayerConstraint(oppositeNode, LayerConstraint.Last);
	}

	/// <summary><c>HiddenNodeConnections.combine</c>.</summary>
	private static int Combine(int connections, LayerConstraint layerConstraint)
	{
		var first = layerConstraint == LayerConstraint.FirstSeparate;
		if (connections == ConnectionsNone)
			return first ? ConnectionsFirstSeparate : ConnectionsLastSeparate;
		if (connections == ConnectionsFirstSeparate)
			return first ? ConnectionsFirstSeparate : ConnectionsBoth;
		if (connections == ConnectionsLastSeparate)
			return first ? ConnectionsBoth : ConnectionsLastSeparate;
		return ConnectionsBoth;
	}

	private static bool HasConnectedEdges(RrkModel model, int node)
	{
		var ports = model.Ports(node);
		for (var p = 0; p < model.Lists.Count(ports); p++)
		{
			if (model.Degree(model.Lists.Get(ports, p)) > 0)
				return true;
		}

		return false;
	}

	/// <summary>
	/// Refuses a <c>FIRST_SEPARATE</c> node with an incoming edge or a <c>LAST_SEPARATE</c> node with an outgoing edge,
	/// unless that edge joins two external port dummies.
	/// </summary>
	private static void EnsureNoInacceptableEdges(RrkModel model, int node)
	{
		var lists = model.Lists;
		var layerConstraint = model.NodeLayerConstraint(node);
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var port = lists.Get(ports, p);
			if (layerConstraint == LayerConstraint.FirstSeparate)
			{
				var incoming = model.Incoming(port);
				for (var e = 0; e < lists.Count(incoming); e++)
				{
					if (!IsAcceptableIncidentEdge(model, lists.Get(incoming, e)))
						throw new InvalidOperationException("A node has its layer constraint set to FIRST_SEPARATE, but has at least one incoming edge. FIRST_SEPARATE nodes must not have incoming edges.");
				}
			}
			else if (layerConstraint == LayerConstraint.LastSeparate)
			{
				var outgoing = model.Outgoing(port);
				for (var e = 0; e < lists.Count(outgoing); e++)
				{
					if (!IsAcceptableIncidentEdge(model, lists.Get(outgoing, e)))
						throw new InvalidOperationException("A node has its layer constraint set to LAST_SEPARATE, but has at least one outgoing edge. LAST_SEPARATE nodes must not have outgoing edges.");
				}
			}
		}
	}

	private static bool IsAcceptableIncidentEdge(RrkModel model, int edge) =>
		model.TypeOf(model.PortNode(model.Source(edge))) == NodeType.ExternalPort
		&& model.TypeOf(model.PortNode(model.Target(edge))) == NodeType.ExternalPort;
}
