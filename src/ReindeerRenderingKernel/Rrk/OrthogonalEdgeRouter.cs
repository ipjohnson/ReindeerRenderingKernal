// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>p5edges.OrthogonalEdgeRouter</c>: places the layers from left to right, each node in its layer with
/// <see cref="LGraphUtil.PlaceNodesHorizontally"/>, routes the edges between each two layers with
/// <see cref="OrthogonalRoutingGenerator"/> from west to east, makes each gap as wide as its routing slots ask, and
/// sets the graph's width.
/// </summary>
/// <remarks>
/// ELK accumulates the layers' places in a Java <c>float</c>, which elkjs does not round to 32 bits, as
/// elk-port-design.md records, so the place is a <c>double</c>.
/// </remarks>
internal sealed class OrthogonalEdgeRouter
{
	private readonly OrthogonalRoutingGenerator _routingGenerator;

	public OrthogonalEdgeRouter(RrkScratch scratch)
	{
		_routingGenerator = new OrthogonalRoutingGenerator(scratch);
	}

	/// <summary>The generator of the last <see cref="Process"/>, whose segments a test reads.</summary>
	public OrthogonalRoutingGenerator RoutingGenerator => _routingGenerator;

	/// <summary>Routes the graph's edges, drawing from <paramref name="random"/> where a cycle of segments is broken.</summary>
	public void Process(RrkModel model, int graph, JavaRandom random)
	{
		var nodeNodeSpacing = model.Spacing(graph, SpacingOption.NodeNodeBetweenLayers);
		var edgeEdgeSpacing = model.Spacing(graph, SpacingOption.EdgeEdgeBetweenLayers);
		var edgeNodeSpacing = model.Spacing(graph, SpacingOption.EdgeNodeBetweenLayers);

		_routingGenerator.Configure(RoutingDirection.WestToEast, edgeEdgeSpacing);
		var xpos = 0.0;
		var lists = model.Lists;
		var layers = model.Layers(graph);
		var layerCount = lists.Count(layers);
		var leftLayer = -1;
		var next = 0;
		int rightLayer;
		do
		{
			rightLayer = next < layerCount ? lists.Get(layers, next) : -1;
			next++;

			if (leftLayer >= 0)
			{
				LGraphUtil.PlaceNodesHorizontally(model, leftLayer, xpos);
				xpos += model.LayerWidth[leftLayer];
			}

			var startPos = leftLayer < 0 ? xpos : xpos + edgeNodeSpacing;
			var slotsCount = _routingGenerator.RouteEdges(model, leftLayer, rightLayer, random, startPos);

			var isLeftLayerExternal = leftLayer < 0 || AllExternalWestOrEastPorts(model, leftLayer);
			var isRightLayerExternal = rightLayer < 0 || AllExternalWestOrEastPorts(model, rightLayer);

			if (slotsCount > 0)
			{
				var routingWidth = (slotsCount - 1) * edgeEdgeSpacing;
				if (leftLayer >= 0)
					routingWidth += edgeNodeSpacing;
				if (rightLayer >= 0)
					routingWidth += edgeNodeSpacing;
				if (routingWidth < nodeNodeSpacing && !isLeftLayerExternal && !isRightLayerExternal)
					routingWidth = nodeNodeSpacing;
				xpos += routingWidth;
			}
			else if (!isLeftLayerExternal && !isRightLayerExternal)
			{
				xpos += nodeNodeSpacing;
			}

			leftLayer = rightLayer;
		}
		while (rightLayer >= 0);

		model.GraphWidth[graph] = xpos;
	}

	/// <summary>Whether every node of the layer is an external port dummy on the west or east side, as <c>PRED_EXTERNAL_WEST_OR_EAST_PORT</c>.</summary>
	private static bool AllExternalWestOrEastPorts(RrkModel model, int layer)
	{
		var lists = model.Lists;
		var nodes = model.LayerNodes(layer);
		for (var i = 0; i < lists.Count(nodes); i++)
		{
			var node = lists.Get(nodes, i);
			var extPortSide = model.ExtPortSide(node);
			if (model.TypeOf(node) != NodeType.ExternalPort || (extPortSide != PortSide.West && extPortSide != PortSide.East))
				return false;
		}

		return true;
	}
}
