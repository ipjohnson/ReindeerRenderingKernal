// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.SelfLoopPostProcessor</c>: for each normal node of the layers with a
/// <see cref="SelfLoopHolder"/>, puts each self loop back on its ports with its bend points moved from the node's
/// corner to the graph's, then places the labels of each hyper loop by the node's position.
/// </summary>
/// <remarks>
/// ELK iterates a hyper loop's edges in a <c>HashSet</c>'s order. That order decides only where each loop goes in its
/// ports' edge lists, which no processor after this one reads in an order that changes its result, so the loops are put
/// back in the order they were added.
/// </remarks>
internal static class SelfLoopPostProcessor
{
	public static void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var node = lists.Get(nodes, n);
				if (model.TypeOf(node) == NodeType.Normal && model.NodeSelfLoopHolder(node) >= 0)
					ProcessNode(model, node);
			}
		}
	}

	private static void ProcessNode(RrkModel model, int lNode)
	{
		var lists = model.Lists;
		var hyperLoops = model.SelfHyperLoops;
		var slLoops = model.SelfLoopHolders.SLHyperLoops(model.NodeSelfLoopHolder(lNode));
		for (var l = 0; l < lists.Count(slLoops); l++)
		{
			var slEdges = hyperLoops.SLEdges(lists.Get(slLoops, l));
			for (var e = 0; e < lists.Count(slEdges); e++)
				RestoreEdge(model, lNode, lists.Get(slEdges, e));
		}

		for (var l = 0; l < lists.Count(slLoops); l++)
		{
			var slLabels = hyperLoops.SLLabels(lists.Get(slLoops, l));
			if (slLabels >= 0)
				model.SelfLoopLabels.ApplyPlacement(slLabels, model.NodeX[lNode], model.NodeY[lNode]);
		}
	}

	private static void RestoreEdge(RrkModel model, int lNode, int slEdge)
	{
		var slEdges = model.SelfLoopEdges;
		var slPorts = model.SelfLoopPorts;
		var lEdge = slEdges.LEdge(slEdge);
		model.SetSource(lEdge, slPorts.LPort(slEdges.SLSource(slEdge)));
		model.SetTarget(lEdge, slPorts.LPort(slEdges.SLTarget(slEdge)));

		var lists = model.Lists;
		var bendPoints = model.BendPoints(lEdge);
		for (var b = 0; b < lists.Count(bendPoints); b++)
		{
			var point = lists.Get(bendPoints, b);
			model.PointX[point] += model.NodeX[lNode];
			model.PointY[point] += model.NodeY[lNode];
		}
	}
}
