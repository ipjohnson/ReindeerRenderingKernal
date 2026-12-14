// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// The moves of ELK's <c>components.AbstractGraphPlacer</c>, which <see cref="SimpleRowGraphPlacer"/> and
/// <see cref="ComponentGroupGraphPlacer"/> share: a component's nodes, the bend points of their outgoing edges and those
/// edges' labels shifted by an offset, with or without moving the nodes to another graph.
/// </summary>
/// <remarks>Mermaid reads no junction points, so the model holds none to move.</remarks>
internal static class AbstractGraphPlacer
{
	/// <summary>
	/// <c>moveGraph</c>: adds the offset to the source's offset, shifts its nodes by the sum, and moves each node to the
	/// end of the destination's layerless nodes.
	/// </summary>
	public static void MoveGraph(RrkModel model, int destGraph, int sourceGraph, double offsetx, double offsety)
	{
		model.GraphOffsetX[sourceGraph] += offsetx;
		model.GraphOffsetY[sourceGraph] += offsety;
		var graphOffsetX = model.GraphOffsetX[sourceGraph];
		var graphOffsetY = model.GraphOffsetY[sourceGraph];
		var lists = model.Lists;
		var nodes = model.LayerlessNodes(sourceGraph);
		var dest = model.LayerlessNodes(destGraph);
		for (var i = 0; i < lists.Count(nodes); i++)
		{
			var node = lists.Get(nodes, i);
			Offset(model, node, graphOffsetX, graphOffsetY);
			lists.Add(dest, node);
			model.SetGraph(node, destGraph);
		}
	}

	/// <summary><c>offsetGraph</c>: shifts the graph's nodes by the offset and leaves them in the graph and its offset as it is.</summary>
	public static void OffsetGraph(RrkModel model, int graph, double offsetx, double offsety)
	{
		var lists = model.Lists;
		var nodes = model.LayerlessNodes(graph);
		for (var i = 0; i < lists.Count(nodes); i++)
			Offset(model, lists.Get(nodes, i), offsetx, offsety);
	}

	private static void Offset(RrkModel model, int node, double x, double y)
	{
		var lists = model.Lists;
		model.NodeX[node] += x;
		model.NodeY[node] += y;
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var outgoing = model.Outgoing(lists.Get(ports, p));
			for (var e = 0; e < lists.Count(outgoing); e++)
			{
				var edge = lists.Get(outgoing, e);
				var bendPoints = model.BendPoints(edge);
				for (var b = 0; b < lists.Count(bendPoints); b++)
				{
					var point = lists.Get(bendPoints, b);
					model.PointX[point] += x;
					model.PointY[point] += y;
				}

				var labels = model.EdgeLabels(edge);
				for (var l = 0; l < lists.Count(labels); l++)
				{
					var label = lists.Get(labels, l);
					model.LabelX[label] += x;
					model.LabelY[label] += y;
				}
			}
		}
	}
}
