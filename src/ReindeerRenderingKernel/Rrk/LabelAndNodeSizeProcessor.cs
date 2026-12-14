// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>LabelAndNodeSizeProcessor</c>: places the ports and inside labels of each normal node of the graph's layers
/// and sizes it, through <see cref="NodeLabelAndSizeCalculator"/>, as <c>NodeDimensionCalculation
/// .calculateLabelAndNodeSizes</c> does.
/// </summary>
/// <remarks>
/// ELK then places the labels of the ports of external port dummies, of which mermaid's input has none, so that part is
/// left out.
/// </remarks>
internal sealed class LabelAndNodeSizeProcessor
{
	private readonly NodeLabelAndSizeCalculator _calculator = new NodeLabelAndSizeCalculator();

	public void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var i = 0; i < lists.Count(nodes); i++)
			{
				var node = lists.Get(nodes, i);
				if (model.TypeOf(node) == NodeType.Normal)
					_calculator.Process(model, graph, node);
			}
		}
	}
}
