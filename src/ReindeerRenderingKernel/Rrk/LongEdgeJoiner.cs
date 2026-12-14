// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>LongEdgeJoiner</c>: joins the two edges at each <see cref="NodeType.LongEdge"/> dummy into one, with the
/// bend points of both and the labels of both, and takes the dummy out of its layer.
/// </summary>
/// <remarks>The model holds no junction points, which ELK also joins, because mermaid does not read them.</remarks>
internal static class LongEdgeJoiner
{
	public static void Process(RrkModel model, int graph)
	{
		var addUnnecessaryBendpoints = model.UnnecessaryBendpoints(graph);
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			var i = 0;
			while (i < lists.Count(nodes))
			{
				var node = lists.Get(nodes, i);
				if (model.TypeOf(node) != NodeType.LongEdge)
				{
					i++;
					continue;
				}

				JoinAt(model, node, addUnnecessaryBendpoints);
				lists.RemoveAt(nodes, i);
			}
		}
	}

	/// <summary>
	/// Joins the edges at the dummy: each edge that enters its first west port keeps going to the target of the edge at
	/// the same index of its first east port, at that edge's place in the target's incoming edges, and the other edge
	/// leaves the graph. With <paramref name="addUnnecessaryBendpoints"/>, the anchor of the dummy's first port becomes a
	/// bend point between the two edges' bend points.
	/// </summary>
	public static void JoinAt(RrkModel model, int longEdgeDummy, bool addUnnecessaryBendpoints)
	{
		var lists = model.Lists;
		var inputPortEdges = model.Incoming(FirstPort(model, longEdgeDummy, PortSide.West));
		var outputPortEdges = model.Outgoing(FirstPort(model, longEdgeDummy, PortSide.East));
		var edgeCount = lists.Count(inputPortEdges);

		var firstPort = lists.Get(model.Ports(longEdgeDummy), 0);
		var bendX = model.AbsoluteAnchorX(firstPort);
		var bendY = model.AbsoluteAnchorY(firstPort);

		while (edgeCount > 0)
		{
			edgeCount--;
			var survivingEdge = lists.Get(inputPortEdges, 0);
			var droppedEdge = lists.Get(outputPortEdges, 0);

			var target = model.Target(droppedEdge);
			var droppedEdgeListIndex = lists.IndexOf(model.Incoming(target), droppedEdge);
			model.SetTargetAndInsertAtIndex(survivingEdge, target, droppedEdgeListIndex);

			model.SetSource(droppedEdge, -1);
			model.SetTarget(droppedEdge, -1);

			var survivingBendPoints = model.BendPoints(survivingEdge);
			if (addUnnecessaryBendpoints)
				lists.Add(survivingBendPoints, model.AddPoint(bendX, bendY));
			var droppedBendPoints = model.BendPoints(droppedEdge);
			for (var b = 0; b < lists.Count(droppedBendPoints); b++)
			{
				var point = lists.Get(droppedBendPoints, b);
				lists.Add(survivingBendPoints, model.AddPoint(model.PointX[point], model.PointY[point]));
			}

			var survivingLabels = model.EdgeLabels(survivingEdge);
			var droppedLabels = model.EdgeLabels(droppedEdge);
			for (var b = 0; b < lists.Count(droppedLabels); b++)
				lists.Add(survivingLabels, lists.Get(droppedLabels, b));
		}
	}

	/// <summary>The node's first port on the side, as <c>getPorts(side).iterator().next()</c>, which fails when there is none.</summary>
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

		throw new InvalidOperationException("The long edge dummy has no port on that side.");
	}
}
