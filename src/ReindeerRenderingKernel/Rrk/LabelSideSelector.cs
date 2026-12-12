// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// The part of ELK's <c>LabelSideSelector</c> that moves a label dummy's ports for the side its label takes. Choosing
/// the side is not ported yet. mermaid makes every edge label inline, so every label dummy takes
/// <see cref="LabelSide.Inline"/> whatever side is chosen, and its ports move to the middle of its label.
/// </summary>
internal static class LabelSideSelector
{
	/// <summary>
	/// <c>LabelSideSelector.applyLabelSide(LNode, LabelSide)</c>: a label dummy whose labels are all inline takes
	/// <see cref="LabelSide.Inline"/>, and a side other than <see cref="LabelSide.Below"/> moves its ports. Returns the
	/// side the dummy takes, or <see cref="LabelSide.Unknown"/> for a node that is not a label dummy.
	/// </summary>
	public static LabelSide ApplyLabelSide(RrkModel model, int labelDummy, LabelSide side)
	{
		if (model.TypeOf(labelDummy) != NodeType.Label)
			return LabelSide.Unknown;

		var effectiveSide = IsInlineEdgeLabel(model, labelDummy) ? LabelSide.Inline : side;
		if (effectiveSide != LabelSide.Below)
		{
			var thickness = model.EdgeThickness[model.NodeOriginEdge(labelDummy)];
			var portPos = 0.0;
			if (effectiveSide == LabelSide.Above)
			{
				portPos = model.NodeHeight[labelDummy] - JavaMath.Ceil(thickness / 2);
			}
			else if (effectiveSide == LabelSide.Inline)
			{
				var edgeLabelSpacing = model.Spacing(model.NodeGraph(labelDummy), SpacingOption.EdgeLabel);
				portPos = JavaMath.Ceil(model.NodeHeight[labelDummy] - edgeLabelSpacing - thickness) / 2.0;
				model.NodeHeight[labelDummy] -= edgeLabelSpacing;
				model.NodeHeight[labelDummy] -= thickness;
			}

			var lists = model.Lists;
			var ports = model.Ports(labelDummy);
			for (var i = 0; i < lists.Count(ports); i++)
				model.PortY[lists.Get(ports, i)] = portPos;
		}

		return effectiveSide;
	}

	/// <summary><c>LNode.isInlineEdgeLabel</c>: a label dummy whose represented labels are all inline.</summary>
	public static bool IsInlineEdgeLabel(RrkModel model, int node)
	{
		if (model.TypeOf(node) != NodeType.Label)
			return false;
		var lists = model.Lists;
		var labels = model.RepresentedLabels(node);
		for (var i = 0; i < lists.Count(labels); i++)
		{
			if (!model.IsInline(lists.Get(labels, i)))
				return false;
		}

		return true;
	}
}
