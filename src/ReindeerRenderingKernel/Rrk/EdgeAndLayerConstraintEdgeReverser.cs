// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.EdgeAndLayerConstraintEdgeReverser</c>, before P1. It reverses the incoming edges of each
/// <see cref="LayerConstraint.First"/> or <see cref="LayerConstraint.FirstSeparate"/> node and the outgoing edges of
/// each <see cref="LayerConstraint.Last"/> or <see cref="LayerConstraint.LastSeparate"/> node, in the order of the
/// graph's layerless nodes. It then reverses every edge of a node without a layer constraint whose ports have fixed sides
/// and all point against the flow: each east port with more incoming than outgoing edges and each west port with more
/// outgoing than incoming ones, with no <c>LAST</c> node after it and no <c>FIRST</c> node before it.
/// </summary>
/// <remarks>
/// <c>handleInnerNodes</c> asks the layer constraint of each node <c>handleOuterNodes</c> left, which has none, so only
/// its branch for fixed port sides is kept. The <c>EDGE_CONSTRAINT</c> ELK sets on a node with a layer constraint is read
/// by none of the processors that run for mermaid's options, and is left out.
/// </remarks>
internal sealed class EdgeAndLayerConstraintEdgeReverser
{
	private const int FirstLength = 16;

	private int[] _remainingNodes = new int[FirstLength];
	private int[] _edges = new int[FirstLength];

	public void Process(RrkModel model, int graph)
	{
		var remaining = HandleOuterNodes(model, graph);
		HandleInnerNodes(model, remaining);
	}

	/// <summary>Reverses the edges of the nodes with a first or last layer constraint, and returns how many of the others it put in <c>_remainingNodes</c>.</summary>
	private int HandleOuterNodes(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var nodes = model.LayerlessNodes(graph);
		_remainingNodes = RrkScratch.GrowInts(_remainingNodes, lists.Count(nodes));
		var remaining = 0;
		for (var i = 0; i < lists.Count(nodes); i++)
		{
			var node = lists.Get(nodes, i);
			var layerConstraint = model.NodeLayerConstraint(node);
			if (layerConstraint == LayerConstraint.First || layerConstraint == LayerConstraint.FirstSeparate)
			{
				ReverseEdges(model, node, layerConstraint, false, true);
			}
			else if (layerConstraint == LayerConstraint.Last || layerConstraint == LayerConstraint.LastSeparate)
			{
				ReverseEdges(model, node, layerConstraint, true, false);
			}
			else
			{
				_remainingNodes[remaining] = node;
				remaining++;
			}
		}

		return remaining;
	}

	private void HandleInnerNodes(RrkModel model, int remaining)
	{
		for (var i = 0; i < remaining; i++)
		{
			var node = _remainingNodes[i];
			if (IsSideFixed(model.NodePortConstraints(node)) && model.Lists.Count(model.Ports(node)) > 0 && AllPortsReversed(model, node))
				ReverseEdges(model, node, model.NodeLayerConstraint(node), true, true);
		}
	}

	/// <summary>Whether every port of the node points against the flow, with no last node after it and no first node before it.</summary>
	private static bool AllPortsReversed(RrkModel model, int node)
	{
		var lists = model.Lists;
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var port = lists.Get(ports, p);
			var side = model.Side(port);
			if (!(side == PortSide.East && model.NetFlow(port) > 0 || side == PortSide.West && model.NetFlow(port) < 0))
				return false;

			var outgoing = model.Outgoing(port);
			for (var e = 0; e < lists.Count(outgoing); e++)
			{
				var constraint = model.NodeLayerConstraint(model.PortNode(model.Target(lists.Get(outgoing, e))));
				if (constraint == LayerConstraint.Last || constraint == LayerConstraint.LastSeparate)
					return false;
			}

			var incoming = model.Incoming(port);
			for (var e = 0; e < lists.Count(incoming); e++)
			{
				var constraint = model.NodeLayerConstraint(model.PortNode(model.Source(lists.Get(incoming, e))));
				if (constraint == LayerConstraint.First || constraint == LayerConstraint.FirstSeparate)
					return false;
			}
		}

		return true;
	}

	/// <summary>
	/// Reverses the node's outgoing edges when <paramref name="outgoing"/> and its incoming edges when
	/// <paramref name="incoming"/>, port by port over a copy of each list, where ELK may reverse them.
	/// </summary>
	private void ReverseEdges(RrkModel model, int node, LayerConstraint nodeLayerConstraint, bool outgoing, bool incoming)
	{
		var lists = model.Lists;
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var port = lists.Get(ports, p);
			if (outgoing)
			{
				var count = CopyEdges(lists, model.Outgoing(port));
				for (var e = 0; e < count; e++)
				{
					if (CanReverseOutgoingEdge(model, nodeLayerConstraint, _edges[e]))
						model.Reverse(_edges[e]);
				}
			}

			if (incoming)
			{
				var count = CopyEdges(lists, model.Incoming(port));
				for (var e = 0; e < count; e++)
				{
					if (CanReverseIncomingEdge(model, nodeLayerConstraint, _edges[e]))
						model.Reverse(_edges[e]);
				}
			}
		}
	}

	private int CopyEdges(RrkLists lists, int edges)
	{
		var count = lists.Count(edges);
		_edges = RrkScratch.GrowInts(_edges, count);
		for (var i = 0; i < count; i++)
			_edges[i] = lists.Get(edges, i);
		return count;
	}

	/// <summary>
	/// Whether an outgoing edge may be reversed: it is not reversed yet, it does not leave a <c>LAST</c> node for a label
	/// dummy, and it does not enter a <c>LAST_SEPARATE</c> node.
	/// </summary>
	private static bool CanReverseOutgoingEdge(RrkModel model, LayerConstraint sourceNodeLayerConstraint, int edge)
	{
		if (model.IsReversed(edge))
			return false;
		var targetNode = model.PortNode(model.Target(edge));
		if (sourceNodeLayerConstraint == LayerConstraint.Last && model.TypeOf(targetNode) == NodeType.Label)
			return false;
		return model.NodeLayerConstraint(targetNode) != LayerConstraint.LastSeparate;
	}

	/// <summary>
	/// Whether an incoming edge may be reversed: it is not reversed yet, it does not enter a <c>FIRST</c> node from a label
	/// dummy, and it does not leave a <c>FIRST_SEPARATE</c> node.
	/// </summary>
	private static bool CanReverseIncomingEdge(RrkModel model, LayerConstraint targetNodeLayerConstraint, int edge)
	{
		if (model.IsReversed(edge))
			return false;
		var sourceNode = model.PortNode(model.Source(edge));
		if (targetNodeLayerConstraint == LayerConstraint.First && model.TypeOf(sourceNode) == NodeType.Label)
			return false;
		return model.NodeLayerConstraint(sourceNode) != LayerConstraint.FirstSeparate;
	}

	/// <summary><c>PortConstraints.isSideFixed</c>.</summary>
	private static bool IsSideFixed(PortConstraints constraints) =>
		constraints == PortConstraints.FixedSide
		|| constraints == PortConstraints.FixedOrder
		|| constraints == PortConstraints.FixedRatio
		|| constraints == PortConstraints.FixedPos;
}
