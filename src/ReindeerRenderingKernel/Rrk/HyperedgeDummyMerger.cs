// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.HyperedgeDummyMerger</c>: merges two long edge dummies that P3 left side by side in a layer
/// into the first of them. Two dummies without label dummies on their edges merge when they belong to one hyperedge.
/// Otherwise they merge when they share their long edge's source before both edges' label dummies, or its target after
/// them. The merged dummy keeps a source or target only where the two shared it.
/// </summary>
/// <remarks>
/// It runs on a graph with <see cref="GraphProperties.Hyperedges"/>, which <see cref="ElkGraphImporter"/> sets only
/// for a port with more than one edge. Mermaid's input has none, so it runs in no recorded call. The hyperedges are
/// numbered in each port's <see cref="RrkModel.PortId"/>: the ports joined by edges or by a long edge dummy share a
/// number. ELK numbers them by a recursive search, here a stack, which gives each port the same number. A merged
/// dummy leaves its layer's list and keeps its layer, as ELK's does.
/// </remarks>
internal sealed class HyperedgeDummyMerger
{
	private const int FirstLength = 16;

	private int[] _stack = RrkScratch.NoInts;
	private bool _sameSource;
	private bool _sameTarget;

	public void Process(RrkModel model, int graph)
	{
		IdentifyHyperedges(model, graph);

		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			if (lists.Count(nodes) == 0)
				continue;

			var lastNode = -1;
			var lastIsLongEdge = false;
			for (var nodeIndex = 0; nodeIndex < lists.Count(nodes); nodeIndex++)
			{
				var currNode = lists.Get(nodes, nodeIndex);
				var currIsLongEdge = model.TypeOf(currNode) == NodeType.LongEdge;
				if (currIsLongEdge && lastIsLongEdge && CheckMergeAllowed(model, currNode, lastNode))
				{
					MergeNodes(model, currNode, lastNode, _sameSource, _sameTarget);
					lists.RemoveAt(nodes, nodeIndex);
					nodeIndex--;
					currNode = lastNode;
					currIsLongEdge = lastIsLongEdge;
				}

				lastNode = currNode;
				lastIsLongEdge = currIsLongEdge;
			}
		}
	}

	/// <summary>
	/// <c>checkMergeAllowed</c>: whether the two dummies may merge, with whether they share a source and a target in
	/// <c>_sameSource</c> and <c>_sameTarget</c>.
	/// </summary>
	private bool CheckMergeAllowed(RrkModel model, int currNode, int lastNode)
	{
		var currHasLabelDummies = model.LongEdgeHasLabelDummies(currNode);
		var lastHasLabelDummies = model.LongEdgeHasLabelDummies(lastNode);
		var currNodeSource = model.LongEdgeSource(currNode);
		var lastNodeSource = model.LongEdgeSource(lastNode);
		var currNodeTarget = model.LongEdgeTarget(currNode);
		var lastNodeTarget = model.LongEdgeTarget(lastNode);
		_sameSource = currNodeSource >= 0 && currNodeSource == lastNodeSource;
		_sameTarget = currNodeTarget >= 0 && currNodeTarget == lastNodeTarget;

		if (!currHasLabelDummies && !lastHasLabelDummies)
		{
			var lists = model.Lists;
			return model.PortId[lists.Get(model.Ports(currNode), 0)] == model.PortId[lists.Get(model.Ports(lastNode), 0)];
		}

		var eligibleForSourceMerging =
			(!currHasLabelDummies || model.LongEdgeBeforeLabelDummy(currNode))
			&& (!lastHasLabelDummies || model.LongEdgeBeforeLabelDummy(lastNode));
		var eligibleForTargetMerging =
			(!currHasLabelDummies || !model.LongEdgeBeforeLabelDummy(currNode))
			&& (!lastHasLabelDummies || !model.LongEdgeBeforeLabelDummy(lastNode));
		return (_sameSource && eligibleForSourceMerging) || (_sameTarget && eligibleForTargetMerging);
	}

	/// <summary>
	/// <c>mergeNodes</c>: moves every edge of <paramref name="mergeSource"/>'s ports to <paramref name="mergeTarget"/>'s
	/// first west port or first east port, and clears the target's long edge source or target where the two differ.
	/// </summary>
	private static void MergeNodes(RrkModel model, int mergeSource, int mergeTarget, bool keepSourcePort, bool keepTargetPort)
	{
		var mergeTargetInputPort = FirstPort(model, mergeTarget, PortSide.West);
		var mergeTargetOutputPort = FirstPort(model, mergeTarget, PortSide.East);

		var lists = model.Lists;
		var ports = model.Ports(mergeSource);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var port = lists.Get(ports, p);
			var incoming = model.Incoming(port);
			while (lists.Count(incoming) > 0)
				model.SetTarget(lists.Get(incoming, 0), mergeTargetInputPort);
			var outgoing = model.Outgoing(port);
			while (lists.Count(outgoing) > 0)
				model.SetSource(lists.Get(outgoing, 0), mergeTargetOutputPort);
		}

		if (!keepSourcePort)
			model.SetLongEdgeSource(mergeTarget, -1);
		if (!keepTargetPort)
			model.SetLongEdgeTarget(mergeTarget, -1);
	}

	/// <summary>The node's first port of the side, as <c>getPorts(side).iterator().next()</c>, which fails where there is none.</summary>
	private static int FirstPort(RrkModel model, int node, PortSide side)
	{
		var lists = model.Lists;
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var port = lists.Get(ports, p);
			if (model.Side(port) == side)
				return port;
		}

		throw new InvalidOperationException("A long edge dummy has a west and an east port.");
	}

	/// <summary>
	/// <c>identifyHyperedges</c>: numbers the ports of the layers' nodes from 0, a number per hyperedge, in the order of
	/// the first port of each.
	/// </summary>
	private void IdentifyHyperedges(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var ports = model.Ports(lists.Get(nodes, n));
				for (var p = 0; p < lists.Count(ports); p++)
					model.PortId[lists.Get(ports, p)] = -1;
			}
		}

		var index = 0;
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var ports = model.Ports(lists.Get(nodes, n));
				for (var p = 0; p < lists.Count(ports); p++)
				{
					var port = lists.Get(ports, p);
					if (model.PortId[port] == -1)
					{
						Search(model, port, index);
						index++;
					}
				}
			}
		}
	}

	/// <summary>
	/// <c>dfs</c>: gives <paramref name="index"/> to the port and to each port without a number that it reaches over its
	/// edges and, at a long edge dummy, over the dummy's other ports.
	/// </summary>
	private void Search(RrkModel model, int start, int index)
	{
		var lists = model.Lists;
		model.PortId[start] = index;
		_stack = RrkScratch.GrowInts(_stack, 1);
		_stack[0] = start;
		var top = 1;
		while (top > 0)
		{
			top--;
			var p = _stack[top];
			var incoming = model.Incoming(p);
			for (var e = 0; e < lists.Count(incoming); e++)
				top = Push(model, model.Source(lists.Get(incoming, e)), index, top);
			var outgoing = model.Outgoing(p);
			for (var e = 0; e < lists.Count(outgoing); e++)
				top = Push(model, model.Target(lists.Get(outgoing, e)), index, top);

			var node = model.PortNode(p);
			if (model.TypeOf(node) != NodeType.LongEdge)
				continue;
			var ports = model.Ports(node);
			for (var i = 0; i < lists.Count(ports); i++)
			{
				var other = lists.Get(ports, i);
				if (other != p)
					top = Push(model, other, index, top);
			}
		}
	}

	private int Push(RrkModel model, int port, int index, int top)
	{
		if (model.PortId[port] != -1)
			return top;
		model.PortId[port] = index;
		_stack = RrkScratch.GrowInts(_stack, top + 1);
		_stack[top] = port;
		return top + 1;
	}
}
