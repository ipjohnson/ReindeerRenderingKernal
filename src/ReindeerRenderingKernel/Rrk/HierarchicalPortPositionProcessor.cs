// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.HierarchicalPortPositionProcessor</c>: where the graph's port ratios or positions are fixed,
/// moves each east and west external port dummy of the first and last layers to its port's place along the
/// container's side, less its anchor, in the graph's content area.
/// </summary>
/// <remarks>
/// It runs on a graph with <see cref="GraphProperties.ExternalPorts"/>. Mermaid's nested graphs have
/// <see cref="PortConstraints.Free"/> port constraints, so the processor changes nothing in mermaid's graphs.
/// </remarks>
internal static class HierarchicalPortPositionProcessor
{
	public static void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var layers = model.Layers(graph);
		if (lists.Count(layers) > 0)
			FixCoordinates(model, lists.Get(layers, 0), graph);
		if (lists.Count(layers) > 1)
			FixCoordinates(model, lists.Get(layers, lists.Count(layers) - 1), graph);
	}

	private static void FixCoordinates(RrkModel model, int layer, int graph)
	{
		var portConstraints = model.GraphPortConstraints(graph);
		if (!(PortConstraintsPredicates.IsRatioFixed(portConstraints) || PortConstraintsPredicates.IsPosFixed(portConstraints)))
			return;

		var padding = graph * 4;
		var graphHeight = model.GraphHeight[graph] + model.GraphPadding[padding + RrkModel.Top] + model.GraphPadding[padding + RrkModel.Bottom];
		var lists = model.Lists;
		var nodes = model.LayerNodes(layer);
		for (var n = 0; n < lists.Count(nodes); n++)
		{
			var node = lists.Get(nodes, n);
			if (model.TypeOf(node) != NodeType.ExternalPort)
				continue;
			var extPortSide = model.ExtPortSide(node);
			if (extPortSide != PortSide.East && extPortSide != PortSide.West)
				continue;

			var finalYCoordinate = model.NodePortRatioOrPosition[node];
			if (portConstraints == PortConstraints.FixedRatio)
				finalYCoordinate *= graphHeight;

			model.NodeY[node] = finalYCoordinate - model.NodePortAnchorY[node];
			BorderToContentAreaY(model, node);
		}
	}

	/// <summary><c>borderToContentAreaCoordinates(false, true)</c>: moves the node up by its graph's top padding and offset.</summary>
	private static void BorderToContentAreaY(RrkModel model, int node)
	{
		var graph = model.NodeGraph(node);
		model.NodeY[node] = model.NodeY[node] - model.GraphPadding[graph * 4 + RrkModel.Top] - model.GraphOffsetY[graph];
	}
}
