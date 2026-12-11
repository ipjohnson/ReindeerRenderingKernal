// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>The methods of ELK's <c>LGraphUtil</c> that the processors of mermaid's options call.</summary>
internal static class LGraphUtil
{
	/// <summary>
	/// <c>placeNodesHorizontally</c>: puts each node of the layer at <paramref name="xoffset"/> plus its place in the
	/// layer's width. A node with ports of both kinds sits at the share of its ports with outgoing edges, pulled in by
	/// the layer's largest margin on that side, and inside its own margins. Mermaid sets no <c>alignment</c>, so each
	/// node takes the share of its ports.
	/// </summary>
	public static void PlaceNodesHorizontally(RrkModel model, int layer, double xoffset)
	{
		var lists = model.Lists;
		var nodes = model.LayerNodes(layer);
		var maxLeftMargin = 0.0;
		var maxRightMargin = 0.0;
		for (var i = 0; i < lists.Count(nodes); i++)
		{
			var node = lists.Get(nodes, i);
			maxLeftMargin = JavaMath.Max(maxLeftMargin, model.NodeMargin[node * 4 + RrkModel.Left]);
			maxRightMargin = JavaMath.Max(maxRightMargin, model.NodeMargin[node * 4 + RrkModel.Right]);
		}

		for (var i = 0; i < lists.Count(nodes); i++)
		{
			var node = lists.Get(nodes, i);
			var inports = 0;
			var outports = 0;
			var ports = model.Ports(node);
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var port = lists.Get(ports, p);
				if (lists.Count(model.Incoming(port)) > 0)
					inports++;
				if (lists.Count(model.Outgoing(port)) > 0)
					outports++;
			}

			var ratio = inports + outports == 0 ? 0.5 : (double)outports / (inports + outports);
			var sizeX = model.LayerWidth[layer];
			var nodeSize = model.NodeWidth[node];
			var xpos = (sizeX - nodeSize) * ratio;
			if (ratio > 0.5)
				xpos -= maxRightMargin * 2 * (ratio - 0.5);
			else if (ratio < 0.5)
				xpos += maxLeftMargin * 2 * (0.5 - ratio);

			var leftMargin = model.NodeMargin[node * 4 + RrkModel.Left];
			if (xpos < leftMargin)
				xpos = leftMargin;
			var rightMargin = model.NodeMargin[node * 4 + RrkModel.Right];
			if (xpos > sizeX - rightMargin - nodeSize)
				xpos = sizeX - rightMargin - nodeSize;
			model.NodeX[node] = xoffset + xpos;
		}
	}
}
