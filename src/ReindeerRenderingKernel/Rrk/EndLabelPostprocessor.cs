// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>EndLabelPostprocessor</c>: moves the end label cells of each normal or external port node by the node's
/// final place, places their labels in them with <c>LabelCell.applyLabelLayout</c>, and drops the node's cells.
/// </summary>
internal sealed class EndLabelPostprocessor
{
	private const int FirstLength = 16;

	private readonly RrkModel _model;
	private int[] _cellOfLabel = new int[FirstLength];

	public EndLabelPostprocessor(RrkScratch scratch)
	{
		_model = scratch.Model;
	}

	public void Process(int graph)
	{
		var model = _model;
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var node = lists.Get(nodes, n);
				var type = model.TypeOf(node);
				if ((type == NodeType.Normal || type == NodeType.ExternalPort) && model.HasEndLabels(node))
					ProcessNode(node);
			}
		}
	}

	private void ProcessNode(int node)
	{
		var model = _model;
		var lists = model.Lists;
		var cells = model.EndLabelCells;
		var nodeX = model.NodeX[node];
		var nodeY = model.NodeY[node];
		var ports = model.Ports(node);
		for (var i = 0; i < lists.Count(ports); i++)
		{
			var port = lists.Get(ports, i);
			var labelCell = model.PortEndLabelCell(port);
			if (labelCell < 0)
				continue;
			cells.SetRectX(labelCell, cells.RectX(labelCell) + nodeX);
			cells.SetRectY(labelCell, cells.RectY(labelCell) + nodeY);
			var labels = model.PortEndLabels(port);
			var count = lists.Count(labels);
			_cellOfLabel = RrkScratch.GrowInts(_cellOfLabel, count);
			Array.Fill(_cellOfLabel, labelCell, 0, count);
			cells.ApplyLabelLayout(labelCell, model, labels, _cellOfLabel);
			model.SetPortEndLabelCell(port, -1);
			model.SetPortEndLabels(port, -1);
		}

		model.SetHasEndLabels(node, false);
	}
}
