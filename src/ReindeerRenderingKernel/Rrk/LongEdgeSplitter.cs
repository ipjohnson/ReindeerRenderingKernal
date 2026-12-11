// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>LongEdgeSplitter</c>: splits each edge that leaves a layer for one other than the next with a
/// <see cref="NodeType.LongEdge"/> dummy in the next layer, so every edge spans one layer. <c>LabelDummyInserter</c>
/// splits an edge with <see cref="SplitEdge"/> too.
/// </summary>
/// <remarks>Mermaid sets no junction points, so the dummy edge has none to clear.</remarks>
internal static class LongEdgeSplitter
{
	public static void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var layers = model.Layers(graph);
		if (lists.Count(layers) <= 2)
			return;

		var nextLayer = lists.Get(layers, 0);
		for (var next = 1; next < lists.Count(layers); next++)
		{
			var layer = nextLayer;
			nextLayer = lists.Get(layers, next);
			var nodes = model.LayerNodes(layer);
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var ports = model.Ports(lists.Get(nodes, n));
				for (var p = 0; p < lists.Count(ports); p++)
				{
					var outgoing = model.Outgoing(lists.Get(ports, p));
					for (var e = 0; e < lists.Count(outgoing); e++)
					{
						var edge = lists.Get(outgoing, e);
						var targetLayer = model.Layer(model.PortNode(model.Target(edge)));
						if (targetLayer != layer && targetLayer != nextLayer)
							SplitEdge(model, edge, CreateDummyNode(model, graph, nextLayer, edge));
					}
				}
			}
		}
	}

	/// <summary>A long edge dummy of the graph for <paramref name="edgeToSplit"/>, at the end of <paramref name="targetLayer"/>.</summary>
	private static int CreateDummyNode(RrkModel model, int graph, int targetLayer, int edgeToSplit)
	{
		var dummyNode = model.AddNode(graph);
		model.SetType(dummyNode, NodeType.LongEdge);
		model.SetNodeOriginEdge(dummyNode, edgeToSplit);
		model.SetPortConstraints(dummyNode, PortConstraints.FixedPos);
		model.SetLayer(dummyNode, targetLayer);
		return dummyNode;
	}

	/// <summary>
	/// Reroutes <paramref name="edge"/> to a new west port of <paramref name="dummyNode"/> and returns a new edge from a
	/// new east port to the edge's old target. The dummy is as high as the edge is thick, and both ports sit at half that,
	/// rounded down. The new edge takes the edge's properties and its head labels.
	/// </summary>
	public static int SplitEdge(RrkModel model, int edge, int dummyNode)
	{
		var oldEdgeTarget = model.Target(edge);

		var thickness = model.EdgeThickness[edge];
		if (thickness < 0)
		{
			thickness = 0;
			model.EdgeThickness[edge] = thickness;
		}

		model.NodeHeight[dummyNode] = thickness;
		var portPos = JavaMath.Floor(thickness / 2);

		var dummyInput = model.AddPort();
		model.SetSide(dummyInput, PortSide.West);
		model.SetNode(dummyInput, dummyNode);
		model.PortY[dummyInput] = portPos;

		var dummyOutput = model.AddPort();
		model.SetSide(dummyOutput, PortSide.East);
		model.SetNode(dummyOutput, dummyNode);
		model.PortY[dummyOutput] = portPos;

		model.SetTarget(edge, dummyInput);

		var dummyEdge = model.AddEdge();
		model.CopyEdgeProperties(edge, dummyEdge);
		model.SetSource(dummyEdge, dummyOutput);
		model.SetTarget(dummyEdge, oldEdgeTarget);

		SetDummyNodeProperties(model, dummyNode, edge, dummyEdge);
		MoveHeadLabels(model, edge, dummyEdge);
		return dummyEdge;
	}

	/// <summary>
	/// The ends of the long edge the dummy is part of: a dummy's or label dummy's neighbour's ends when the edge comes from
	/// one, a label dummy's when the edge goes to one, and the two edges' outer ports otherwise.
	/// </summary>
	private static void SetDummyNodeProperties(RrkModel model, int dummyNode, int inEdge, int outEdge)
	{
		var inEdgeSourceNode = model.PortNode(model.Source(inEdge));
		var outEdgeTargetNode = model.PortNode(model.Target(outEdge));

		if (model.TypeOf(inEdgeSourceNode) == NodeType.LongEdge)
		{
			model.SetLongEdgeSource(dummyNode, model.LongEdgeSource(inEdgeSourceNode));
			model.SetLongEdgeTarget(dummyNode, model.LongEdgeTarget(inEdgeSourceNode));
			model.SetLongEdgeHasLabelDummies(dummyNode, model.LongEdgeHasLabelDummies(inEdgeSourceNode));
		}
		else if (model.TypeOf(inEdgeSourceNode) == NodeType.Label)
		{
			model.SetLongEdgeSource(dummyNode, model.LongEdgeSource(inEdgeSourceNode));
			model.SetLongEdgeTarget(dummyNode, model.LongEdgeTarget(inEdgeSourceNode));
			model.SetLongEdgeHasLabelDummies(dummyNode, true);
		}
		else if (model.TypeOf(outEdgeTargetNode) == NodeType.Label)
		{
			model.SetLongEdgeSource(dummyNode, model.LongEdgeSource(outEdgeTargetNode));
			model.SetLongEdgeTarget(dummyNode, model.LongEdgeTarget(outEdgeTargetNode));
			model.SetLongEdgeHasLabelDummies(dummyNode, true);
		}
		else
		{
			model.SetLongEdgeSource(dummyNode, model.Source(inEdge));
			model.SetLongEdgeTarget(dummyNode, model.Target(outEdge));
		}
	}

	/// <summary>Moves the head labels of <paramref name="oldEdge"/> to the end of <paramref name="newEdge"/>'s labels, in order.</summary>
	private static void MoveHeadLabels(RrkModel model, int oldEdge, int newEdge)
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

			lists.RemoveAt(labels, i);
			lists.Add(model.EdgeLabels(newEdge), label);
			if (model.EndLabelEdge(label) < 0)
				model.SetEndLabelEdge(label, oldEdge);
		}
	}
}
