// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.HierarchicalPortDummySizeProcessor</c>: in each layer, the north external port dummies widen
/// from 0 by twice the graph's edge spacing between layers, and the south ones narrow to 0 by the same step, so that
/// their edges' vertical segments keep that spacing. Each is centred in its layer and its east ports move to its right
/// border.
/// </summary>
/// <remarks>
/// It runs on a graph with <see cref="GraphProperties.ExternalPorts"/>. <see cref="GraphTransformer"/> turns every
/// external port dummy of mermaid's graphs to the west or east side, so the processor changes nothing there.
/// </remarks>
internal sealed class HierarchicalPortDummySizeProcessor
{
	private const int FirstLength = 16;

	private int[] _northernDummies = new int[FirstLength];
	private int[] _southernDummies = new int[FirstLength];

	public void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var edgeSpacing = model.Spacing(graph, SpacingOption.EdgeEdgeBetweenLayers);
		var delta = edgeSpacing * 2;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var northern = 0;
			var southern = 0;
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var node = lists.Get(nodes, n);
				if (model.TypeOf(node) != NodeType.ExternalPort)
					continue;
				var side = model.ExtPortSide(node);
				if (side == PortSide.North)
				{
					_northernDummies = RrkScratch.GrowInts(_northernDummies, northern + 1);
					_northernDummies[northern] = node;
					northern++;
				}
				else if (side == PortSide.South)
				{
					_southernDummies = RrkScratch.GrowInts(_southernDummies, southern + 1);
					_southernDummies[southern] = node;
					southern++;
				}
			}

			SetWidths(model, _northernDummies, northern, true, delta);
			SetWidths(model, _southernDummies, southern, false, delta);
		}
	}

	/// <summary>
	/// <c>setWidths</c>: widens the nodes by <paramref name="delta"/> each from 0, or narrows them to 0 from the widest
	/// when not <paramref name="topDown"/>.
	/// </summary>
	private static void SetWidths(RrkModel model, int[] nodes, int count, bool topDown, double delta)
	{
		var lists = model.Lists;
		var currentWidth = 0.0;
		var step = delta;
		if (!topDown)
		{
			currentWidth = delta * (count - 1);
			step *= -1.0;
		}

		for (var i = 0; i < count; i++)
		{
			var node = nodes[i];
			model.SetAlignment(node, Alignment.Center);
			model.NodeWidth[node] = currentWidth;
			var ports = model.Ports(node);
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var port = lists.Get(ports, p);
				if (model.Side(port) == PortSide.East)
					model.PortX[port] = currentWidth;
			}

			currentWidth += step;
		}
	}
}
