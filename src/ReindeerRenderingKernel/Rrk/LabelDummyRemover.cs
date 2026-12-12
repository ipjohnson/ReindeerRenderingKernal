// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.LabelDummyRemover</c>: places the labels of each label dummy in the dummy's box, gives them
/// back to the dummy's original edge, joins the edges at the dummy and takes it out of its layer.
/// </summary>
internal static class LabelDummyRemover
{
	public static void Process(RrkModel model, int graph)
	{
		var edgeLabelSpacing = model.Spacing(graph, SpacingOption.EdgeLabel);
		var labelLabelSpacing = model.Spacing(graph, SpacingOption.LabelLabel);
		var layoutDirection = model.GraphDirection(graph);
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			var i = 0;
			while (i < lists.Count(nodes))
			{
				var node = lists.Get(nodes, i);
				if (model.TypeOf(node) != NodeType.Label)
				{
					i++;
					continue;
				}

				var originEdge = model.NodeOriginEdge(node);
				var thickness = model.EdgeThickness[originEdge];
				var labelsBelowEdge = model.NodeLabelSide(node) == LabelSide.Below;
				var currLabelPosX = model.NodeX[node];
				var currLabelPosY = model.NodeY[node];
				if (labelsBelowEdge)
					currLabelPosY += thickness + edgeLabelSpacing;

				var labelSpaceX = model.NodeWidth[node];
				var labelSpaceY = model.NodeHeight[node] + (LabelSideSelector.IsInlineEdgeLabel(model, node) ? 0.0 : -thickness - edgeLabelSpacing);

				var representedLabels = model.RepresentedLabels(node);
				if (layoutDirection == Direction.Up || layoutDirection == Direction.Down)
					PlaceLabelsForVerticalLayout(model, representedLabels, currLabelPosX, currLabelPosY, labelLabelSpacing, labelSpaceY, labelsBelowEdge, layoutDirection);
				else
					PlaceLabelsForHorizontalLayout(model, representedLabels, currLabelPosX, currLabelPosY, labelLabelSpacing, labelSpaceX);

				var originLabels = model.EdgeLabels(originEdge);
				for (var r = 0; r < lists.Count(representedLabels); r++)
					lists.Add(originLabels, lists.Get(representedLabels, r));

				// ELK adds bend points round the dummy only for polyline routing, and mermaid's routing is orthogonal.
				LongEdgeJoiner.JoinAt(model, node, false);
				lists.RemoveAt(nodes, i);
			}
		}
	}

	/// <summary><c>placeLabelsForHorizontalLayout</c>: stacks the labels down from the position, each centred in the space's width.</summary>
	private static void PlaceLabelsForHorizontalLayout(RrkModel model, int labels, double labelPosX, double labelPosY, double labelSpacing, double labelSpaceX)
	{
		var lists = model.Lists;
		for (var i = 0; i < lists.Count(labels); i++)
		{
			var label = lists.Get(labels, i);
			model.LabelX[label] = labelPosX + (labelSpaceX - model.LabelWidth[label]) / 2.0;
			model.LabelY[label] = labelPosY;
			labelPosY += model.LabelHeight[label] + labelSpacing;
		}
	}

	/// <summary>
	/// <c>placeLabelsForVerticalLayout</c>: puts the labels side by side from the position, backwards for
	/// <see cref="Direction.Up"/>, centred in the space's height when all are inline, and else at its top when they go
	/// below the edge and at its bottom when not.
	/// </summary>
	private static void PlaceLabelsForVerticalLayout(RrkModel model, int labels, double labelPosX, double labelPosY, double labelSpacing, double labelSpaceY, bool leftAligned, Direction layoutDirection)
	{
		var lists = model.Lists;
		var count = lists.Count(labels);
		var inline = true;
		for (var i = 0; i < count; i++)
		{
			if (!model.IsInline(lists.Get(labels, i)))
				inline = false;
		}

		for (var i = 0; i < count; i++)
		{
			var label = lists.Get(labels, layoutDirection == Direction.Up ? count - 1 - i : i);
			model.LabelX[label] = labelPosX;
			if (inline)
				model.LabelY[label] = labelPosY + (labelSpaceY - model.LabelHeight[label]) / 2;
			else if (leftAligned)
				model.LabelY[label] = labelPosY;
			else
				model.LabelY[label] = labelPosY + labelSpaceY - model.LabelHeight[label];
			labelPosX += model.LabelWidth[label] + labelSpacing;
		}
	}
}
