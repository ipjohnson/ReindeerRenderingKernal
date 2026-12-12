// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.HierarchicalNodeResizingProcessor</c> on a graph without a parent node: moves every node from
/// its layer to the end of the layerless nodes, drops the layers, and gives the graph the size <c>resizeGraph</c> gives
/// it.
/// </summary>
/// <remarks>
/// The run's root has no size constraints in mermaid's input, so <c>resizeGraph</c> keeps the graph's actual size and
/// takes the padding off it again, which can move the size by a unit in the last place. A nested graph's minimum size,
/// its content alignment, its external ports and <c>graphLayoutToNode</c> wait for the nested runs.
/// </remarks>
internal static class HierarchicalNodeResizingProcessor
{
	public static void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var layers = model.Layers(graph);
		var layerless = model.LayerlessNodes(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
				lists.Add(layerless, lists.Get(nodes, n));
			lists.Clear(nodes);
		}

		for (var n = 0; n < lists.Count(layerless); n++)
			model.SetLayer(lists.Get(layerless, n), -1);
		lists.Clear(layers);

		var width = model.ActualWidth(graph);
		var height = model.ActualHeight(graph);
		model.GraphWidth[graph] = width - model.GraphPadding[graph * 4 + RrkModel.Left] - model.GraphPadding[graph * 4 + RrkModel.Right];
		model.GraphHeight[graph] = height - model.GraphPadding[graph * 4 + RrkModel.Top] - model.GraphPadding[graph * 4 + RrkModel.Bottom];
	}
}
