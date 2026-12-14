// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>LayerSizeAndGraphHeightCalculator</c>: sizes each layer, its width the widest of its nodes with their
/// margins, and its height from its first node's top to its last node's bottom, each with its margin, and with the
/// graph's surrounding port spacing beyond an external port dummy. The graph's height is the span of all layers, and
/// its offset moves the highest top to 0.
/// </summary>
internal static class LayerSizeAndGraphHeightCalculator
{
	public static void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var minY = double.PositiveInfinity;
		var maxY = double.NegativeInfinity;
		var foundNodes = false;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var layer = lists.Get(layers, l);
			model.LayerWidth[layer] = 0.0;
			model.LayerHeight[layer] = 0.0;
			var nodes = model.LayerNodes(layer);
			var count = lists.Count(nodes);
			if (count == 0)
				continue;
			foundNodes = true;

			for (var i = 0; i < count; i++)
			{
				var node = lists.Get(nodes, i);
				var margin = node * 4;
				model.LayerWidth[layer] = JavaMath.Max(
					model.LayerWidth[layer],
					model.NodeWidth[node] + model.NodeMargin[margin + RrkModel.Left] + model.NodeMargin[margin + RrkModel.Right]);
			}

			var firstNode = lists.Get(nodes, 0);
			var top = model.NodeY[firstNode] - model.NodeMargin[firstNode * 4 + RrkModel.Top];
			if (model.TypeOf(firstNode) == NodeType.ExternalPort)
				top -= model.GraphPortsSurrounding[graph];
			var lastNode = lists.Get(nodes, count - 1);
			var bottom = model.NodeY[lastNode] + model.NodeHeight[lastNode] + model.NodeMargin[lastNode * 4 + RrkModel.Bottom];
			if (model.TypeOf(lastNode) == NodeType.ExternalPort)
				bottom += model.GraphPortsSurrounding[graph];
			model.LayerHeight[layer] = bottom - top;
			minY = JavaMath.Min(minY, top);
			maxY = JavaMath.Max(maxY, bottom);
		}

		if (!foundNodes)
		{
			minY = 0.0;
			maxY = 0.0;
		}

		model.GraphHeight[graph] = maxY - minY;
		model.GraphOffsetY[graph] -= minY;
	}
}
