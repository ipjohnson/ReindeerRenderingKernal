// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.InvertedPortProcessor</c>: where a normal node with fixed port sides has an edge into an east
/// port or out of a west port, the edge runs through a new <see cref="NodeType.LongEdge"/> dummy in the node's layer,
/// added to the end of the layer once the layer's nodes are done. A self loop keeps its ports.
/// </summary>
/// <remarks>
/// It runs on a graph with <see cref="GraphProperties.NonFreePorts"/>. In mermaid's graphs that is the parent of a
/// container whose border an edge crosses, as <see cref="CompoundGraphPreprocessor"/> fixes the container's port sides.
/// Mermaid sets no junction points, so the dummy edge has none to clear.
/// </remarks>
internal sealed class InvertedPortProcessor
{
	private const int FirstLength = 16;

	private int[] _edges = new int[FirstLength];

	public void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var layers = model.Layers(graph);
		var currentLayer = -1;
		var unassignedNodes = lists.Create();
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var previousLayer = currentLayer;
			currentLayer = lists.Get(layers, l);
			for (var i = 0; i < lists.Count(unassignedNodes); i++)
				model.SetLayer(lists.Get(unassignedNodes, i), previousLayer);
			lists.Clear(unassignedNodes);

			var nodes = model.LayerNodes(currentLayer);
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var node = lists.Get(nodes, n);
				if (model.TypeOf(node) != NodeType.Normal)
					continue;
				if (!PortConstraintsPredicates.IsSideFixed(model.NodePortConstraints(node)))
					continue;

				var ports = model.Ports(node);
				for (var p = 0; p < lists.Count(ports); p++)
				{
					var port = lists.Get(ports, p);
					if (model.Side(port) != PortSide.East || lists.Count(model.Incoming(port)) == 0)
						continue;
					var count = CopyEdges(lists, model.Incoming(port));
					for (var e = 0; e < count; e++)
						CreateEastPortSideDummies(model, graph, port, _edges[e], unassignedNodes);
				}

				for (var p = 0; p < lists.Count(ports); p++)
				{
					var port = lists.Get(ports, p);
					if (model.Side(port) != PortSide.West || lists.Count(model.Outgoing(port)) == 0)
						continue;
					var count = CopyEdges(lists, model.Outgoing(port));
					for (var e = 0; e < count; e++)
						CreateWestPortSideDummies(model, graph, port, _edges[e], unassignedNodes);
				}
			}
		}

		for (var i = 0; i < lists.Count(unassignedNodes); i++)
			model.SetLayer(lists.Get(unassignedNodes, i), currentLayer);
	}

	/// <summary>Copies the list's edges to <c>_edges</c>, as <c>toEdgeArray</c>, and returns their number.</summary>
	private int CopyEdges(RrkLists lists, int list)
	{
		var count = lists.Count(list);
		_edges = RrkScratch.GrowInts(_edges, count);
		for (var i = 0; i < count; i++)
			_edges[i] = lists.Get(list, i);
		return count;
	}

	/// <summary>
	/// <c>createEastPortSideDummies</c>: the edge into <paramref name="eastwardPort"/> ends at a new dummy, and a copy of
	/// it runs on from the dummy to the port with the edge's head labels.
	/// </summary>
	private static void CreateEastPortSideDummies(RrkModel model, int graph, int eastwardPort, int edge, int layerNodeList)
	{
		if (model.PortNode(model.Source(edge)) == model.PortNode(eastwardPort))
			return;

		var dummy = CreateDummy(model, graph, edge, layerNodeList);
		var dummyInput = AddPort(model, dummy, PortSide.West);
		var dummyOutput = AddPort(model, dummy, PortSide.East);

		model.SetTarget(edge, dummyInput);

		var dummyEdge = model.AddEdge();
		model.CopyEdgeProperties(edge, dummyEdge);
		model.SetSource(dummyEdge, dummyOutput);
		model.SetTarget(dummyEdge, eastwardPort);

		SetLongEdgeSourceAndTarget(model, dummy, dummyInput, dummyOutput);
		MoveHeadLabels(model, edge, dummyEdge, true);
	}

	/// <summary>
	/// <c>createWestPortSideDummies</c>: the edge out of <paramref name="westwardPort"/> ends at a new dummy, and a copy of
	/// it runs on from the dummy to the edge's old target with the edge's head labels.
	/// </summary>
	private static void CreateWestPortSideDummies(RrkModel model, int graph, int westwardPort, int edge, int layerNodeList)
	{
		if (model.PortNode(model.Target(edge)) == model.PortNode(westwardPort))
			return;

		var dummy = CreateDummy(model, graph, edge, layerNodeList);
		var dummyInput = AddPort(model, dummy, PortSide.West);
		var dummyOutput = AddPort(model, dummy, PortSide.East);

		var originalTarget = model.Target(edge);
		model.SetTarget(edge, dummyInput);

		var dummyEdge = model.AddEdge();
		model.CopyEdgeProperties(edge, dummyEdge);
		model.SetSource(dummyEdge, dummyOutput);
		model.SetTarget(dummyEdge, originalTarget);

		MoveHeadLabels(model, edge, dummyEdge, false);
		SetLongEdgeSourceAndTarget(model, dummy, dummyInput, dummyOutput);
	}

	private static int CreateDummy(RrkModel model, int graph, int edge, int layerNodeList)
	{
		var dummy = model.AddNode(graph);
		model.SetType(dummy, NodeType.LongEdge);
		model.SetNodeOriginEdge(dummy, edge);
		model.SetPortConstraints(dummy, PortConstraints.FixedPos);
		model.Lists.Add(layerNodeList, dummy);
		return dummy;
	}

	private static int AddPort(RrkModel model, int node, PortSide side)
	{
		var port = model.AddPort();
		model.SetNode(port, node);
		model.SetSide(port, side);
		return port;
	}

	/// <summary>
	/// Moves the head labels of <paramref name="oldEdge"/> to the end of <paramref name="newEdge"/>'s, in order, each
	/// remembering <paramref name="oldEdge"/> as its edge. An east port's dummy keeps a label's edge where it has one.
	/// </summary>
	private static void MoveHeadLabels(RrkModel model, int oldEdge, int newEdge, bool keepEndLabelEdge)
	{
		var lists = model.Lists;
		var labels = model.EdgeLabels(oldEdge);
		var i = 0;
		while (i < lists.Count(labels))
		{
			var label = lists.Get(labels, i);
			if (model.LabelPlacement(label) != EdgeLabelPlacement.Head)
			{
				i++;
				continue;
			}

			if (!keepEndLabelEdge || model.EndLabelEdge(label) < 0)
				model.SetEndLabelEdge(label, oldEdge);
			lists.RemoveAt(labels, i);
			lists.Add(model.EdgeLabels(newEdge), label);
		}
	}

	/// <summary>
	/// <c>setLongEdgeSourceAndTarget</c>: the dummy's long edge starts where its neighbour's does when the neighbour is a
	/// long edge dummy, and at the port before it otherwise, and ends likewise.
	/// </summary>
	private static void SetLongEdgeSourceAndTarget(RrkModel model, int longEdgeDummy, int dummyInputPort, int dummyOutputPort)
	{
		var lists = model.Lists;
		var sourcePort = model.Source(lists.Get(model.Incoming(dummyInputPort), 0));
		var sourceNode = model.PortNode(sourcePort);
		var targetPort = model.Target(lists.Get(model.Outgoing(dummyOutputPort), 0));
		var targetNode = model.PortNode(targetPort);

		if (model.TypeOf(sourceNode) == NodeType.LongEdge)
			model.SetLongEdgeSource(longEdgeDummy, model.LongEdgeSource(sourceNode));
		else
			model.SetLongEdgeSource(longEdgeDummy, sourcePort);

		if (model.TypeOf(targetNode) == NodeType.LongEdge)
			model.SetLongEdgeTarget(longEdgeDummy, model.LongEdgeTarget(targetNode));
		else
			model.SetLongEdgeTarget(longEdgeDummy, targetPort);
	}
}
