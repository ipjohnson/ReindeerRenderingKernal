// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.LayerConstraintPostprocessor</c>, after P2. It moves each <see cref="LayerConstraint.First"/>
/// node to the end of the first layer and each <see cref="LayerConstraint.Last"/> node to the end of the last, with the
/// label dummies of their edges in a layer of their own beside it, and drops the layers left empty. It then puts the
/// nodes <see cref="LayerConstraintPreprocessor"/> hid back into a layer before the first and a layer after the last,
/// with their edges attached again.
/// </summary>
internal sealed class LayerConstraintPostprocessor
{
	private int[] _nodes = RrkScratch.NoInts;

	public void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var layers = model.Layers(graph);
		if (lists.Count(layers) > 0)
		{
			var firstLayer = lists.Get(layers, 0);
			var lastLayer = lists.Last(layers);
			var firstLabelLayer = model.AddLayer(graph);
			var lastLabelLayer = model.AddLayer(graph);
			MoveFirstAndLastNodes(model, graph, firstLayer, lastLayer, firstLabelLayer, lastLabelLayer);
			if (lists.Count(model.LayerNodes(firstLabelLayer)) > 0)
				lists.Insert(layers, 0, firstLabelLayer);
			if (lists.Count(model.LayerNodes(lastLabelLayer)) > 0)
				lists.Add(layers, lastLabelLayer);
		}

		if (model.HiddenNodes(graph) >= 0)
		{
			var firstSeparateLayer = model.AddLayer(graph);
			var lastSeparateLayer = model.AddLayer(graph);
			RestoreHiddenNodes(model, graph, firstSeparateLayer, lastSeparateLayer);
			if (lists.Count(model.LayerNodes(firstSeparateLayer)) > 0)
				lists.Insert(layers, 0, firstSeparateLayer);
			if (lists.Count(model.LayerNodes(lastSeparateLayer)) > 0)
				lists.Add(layers, lastSeparateLayer);
		}
	}

	/// <summary>
	/// Moves the first and last nodes, walking each layer over a copy of its nodes, and the label dummies of their edges,
	/// then removes the layers left empty.
	/// </summary>
	private void MoveFirstAndLastNodes(RrkModel model, int graph, int firstLayer, int lastLayer, int firstLabelLayer, int lastLabelLayer)
	{
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var layerNodes = model.LayerNodes(lists.Get(layers, l));
			var count = lists.Count(layerNodes);
			_nodes = RrkScratch.GrowInts(_nodes, count);
			for (var n = 0; n < count; n++)
				_nodes[n] = lists.Get(layerNodes, n);
			for (var n = 0; n < count; n++)
			{
				var node = _nodes[n];
				var constraint = model.NodeLayerConstraint(node);
				if (constraint == LayerConstraint.First)
				{
					ThrowUpUnlessNoIncomingEdges(model, node);
					model.SetLayer(node, firstLayer);
					MoveLabelsToLabelLayer(model, node, true, firstLabelLayer);
				}
				else if (constraint == LayerConstraint.Last)
				{
					ThrowUpUnlessNoOutgoingEdges(model, node);
					model.SetLayer(node, lastLayer);
					MoveLabelsToLabelLayer(model, node, false, lastLabelLayer);
				}
			}
		}

		var i = 0;
		while (i < lists.Count(layers))
		{
			if (lists.Count(model.LayerNodes(lists.Get(layers, i))) == 0)
				lists.RemoveAt(layers, i);
			else
				i++;
		}
	}

	/// <summary>Moves the label dummies at the other end of the node's incoming or outgoing edges to the label layer.</summary>
	private static void MoveLabelsToLabelLayer(RrkModel model, int node, bool incoming, int labelLayer)
	{
		var lists = model.Lists;
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var port = lists.Get(ports, p);
			var edges = incoming ? model.Incoming(port) : model.Outgoing(port);
			for (var e = 0; e < lists.Count(edges); e++)
			{
				var edge = lists.Get(edges, e);
				var possibleLabelDummy = model.PortNode(incoming ? model.Source(edge) : model.Target(edge));
				if (model.TypeOf(possibleLabelDummy) == NodeType.Label)
					model.SetLayer(possibleLabelDummy, labelLayer);
			}
		}
	}

	/// <summary>
	/// Puts each hidden node in the first or the last separate layer by its constraint, and gives each of its edges that
	/// lacks an end its original opposite port back. An edge between two hidden nodes is whole again after the first.
	/// </summary>
	private static void RestoreHiddenNodes(RrkModel model, int graph, int firstSeparateLayer, int lastSeparateLayer)
	{
		var lists = model.Lists;
		var hiddenNodes = model.HiddenNodes(graph);
		for (var h = 0; h < lists.Count(hiddenNodes); h++)
		{
			var hiddenNode = lists.Get(hiddenNodes, h);
			var constraint = model.NodeLayerConstraint(hiddenNode);
			if (constraint == LayerConstraint.FirstSeparate)
				model.SetLayer(hiddenNode, firstSeparateLayer);
			else if (constraint == LayerConstraint.LastSeparate)
				model.SetLayer(hiddenNode, lastSeparateLayer);

			var ports = model.Ports(hiddenNode);
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var port = lists.Get(ports, p);
				var incoming = model.Incoming(port);
				for (var e = 0; e < lists.Count(incoming); e++)
					RestoreHiddenEdge(model, lists.Get(incoming, e));
				var outgoing = model.Outgoing(port);
				for (var e = 0; e < lists.Count(outgoing); e++)
					RestoreHiddenEdge(model, lists.Get(outgoing, e));
			}
		}
	}

	private static void RestoreHiddenEdge(RrkModel model, int hiddenEdge)
	{
		if (model.Source(hiddenEdge) >= 0 && model.Target(hiddenEdge) >= 0)
			return;
		var originalOppositePort = model.OriginalOppositePort(hiddenEdge);
		if (model.Target(hiddenEdge) < 0)
			model.SetTarget(hiddenEdge, originalOppositePort);
		else
			model.SetSource(hiddenEdge, originalOppositePort);
	}

	/// <summary>Refuses a <c>FIRST</c> node with an incoming edge that does not come from a label dummy.</summary>
	private static void ThrowUpUnlessNoIncomingEdges(RrkModel model, int node)
	{
		var lists = model.Lists;
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var incoming = model.Incoming(lists.Get(ports, p));
			for (var e = 0; e < lists.Count(incoming); e++)
			{
				if (model.TypeOf(model.PortNode(model.Source(lists.Get(incoming, e)))) != NodeType.Label)
					throw new InvalidOperationException("A node has its layer constraint set to FIRST, but has at least one incoming edge that does not come from a FIRST_SEPARATE node. That must not happen.");
			}
		}
	}

	/// <summary>Refuses a <c>LAST</c> node with an outgoing edge that does not go to a label dummy.</summary>
	private static void ThrowUpUnlessNoOutgoingEdges(RrkModel model, int node)
	{
		var lists = model.Lists;
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var outgoing = model.Outgoing(lists.Get(ports, p));
			for (var e = 0; e < lists.Count(outgoing); e++)
			{
				if (model.TypeOf(model.PortNode(model.Target(lists.Get(outgoing, e)))) != NodeType.Label)
					throw new InvalidOperationException("A node has its layer constraint set to LAST, but has at least one outgoing edge that does not go to a LAST_SEPARATE node. That must not happen.");
			}
		}
	}
}
