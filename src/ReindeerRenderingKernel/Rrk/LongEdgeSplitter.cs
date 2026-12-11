// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.LongEdgeSplitter</c>. So far only <see cref="SplitEdge"/>, which
/// <see cref="LabelDummyInserter"/> calls. The processor itself, which splits every edge longer than one layer, is not
/// built yet.
/// </summary>
internal static class LongEdgeSplitter
{
	/// <summary>
	/// Splits the edge at <paramref name="dummyNode"/>, as <c>splitEdge</c>: the dummy gets a west input and an east
	/// output port at half the edge's thickness, the edge ends at the input, and a new edge with the edge's properties
	/// runs from the output to the edge's old target and takes its head labels. Returns the new edge.
	/// </summary>
	public static int SplitEdge(RrkModel model, int edge, int dummyNode)
	{
		var oldEdgeTarget = model.Target(edge);

		var thickness = model.EdgeThickness[edge];
		if (thickness < 0)
		{
			thickness = 0;
			model.EdgeThickness[edge] = thickness;
		}

		model.NodeHeight[dummyNode] = thickness;
		var portPos = JavaMath.Floor(thickness / 2);

		var dummyInput = model.AddPort();
		model.SetSide(dummyInput, PortSide.West);
		model.SetNode(dummyInput, dummyNode);
		model.PortY[dummyInput] = portPos;

		var dummyOutput = model.AddPort();
		model.SetSide(dummyOutput, PortSide.East);
		model.SetNode(dummyOutput, dummyNode);
		model.PortY[dummyOutput] = portPos;

		model.SetTarget(edge, dummyInput);

		var dummyEdge = model.AddEdge();
		model.CopyEdgeProperties(edge, dummyEdge);
		model.SetSource(dummyEdge, dummyOutput);
		model.SetTarget(dummyEdge, oldEdgeTarget);

		SetDummyNodeProperties(model, dummyNode, edge, dummyEdge);
		MoveHeadLabels(model, edge, dummyEdge);

		return dummyEdge;
	}

	/// <summary>
	/// Gives the dummy the ends of the long edge it is part of, from a long edge or label dummy beside it or from the two
	/// edges' outer ends, as <c>setDummyNodeProperties</c>.
	/// </summary>
	private static void SetDummyNodeProperties(RrkModel model, int dummyNode, int inEdge, int outEdge)
	{
		var inEdgeSourceNode = model.PortNode(model.Source(inEdge));
		var outEdgeTargetNode = model.PortNode(model.Target(outEdge));

		if (model.TypeOf(inEdgeSourceNode) == NodeType.LongEdge)
		{
			model.SetLongEdgeSource(dummyNode, model.LongEdgeSource(inEdgeSourceNode));
			model.SetLongEdgeTarget(dummyNode, model.LongEdgeTarget(inEdgeSourceNode));
			model.SetLongEdgeHasLabelDummies(dummyNode, model.LongEdgeHasLabelDummies(inEdgeSourceNode));
		}
		else if (model.TypeOf(inEdgeSourceNode) == NodeType.Label)
		{
			model.SetLongEdgeSource(dummyNode, model.LongEdgeSource(inEdgeSourceNode));
			model.SetLongEdgeTarget(dummyNode, model.LongEdgeTarget(inEdgeSourceNode));
			model.SetLongEdgeHasLabelDummies(dummyNode, true);
		}
		else if (model.TypeOf(outEdgeTargetNode) == NodeType.Label)
		{
			model.SetLongEdgeSource(dummyNode, model.LongEdgeSource(outEdgeTargetNode));
			model.SetLongEdgeTarget(dummyNode, model.LongEdgeTarget(outEdgeTargetNode));
			model.SetLongEdgeHasLabelDummies(dummyNode, true);
		}
		else
		{
			model.SetLongEdgeSource(dummyNode, model.Source(inEdge));
			model.SetLongEdgeTarget(dummyNode, model.Target(outEdge));
		}
	}

	/// <summary>Moves the head labels of the old edge to the end of the new one's, each keeping the edge it came from, as <c>moveHeadLabels</c>.</summary>
	private static void MoveHeadLabels(RrkModel model, int oldEdge, int newEdge)
	{
		var lists = model.Lists;
		var labels = model.EdgeLabels(oldEdge);
		var i = 0;
		while (i < lists.Count(labels))
		{
			var label = lists.Get(labels, i);
			if (model.LabelPlacement(label) == EdgeLabelPlacement.Head)
			{
				lists.RemoveAt(labels, i);
				lists.Add(model.EdgeLabels(newEdge), label);
				if (model.EndLabelEdge(label) < 0)
					model.SetEndLabelEdge(label, oldEdge);
			}
			else
			{
				i++;
			}
		}
	}
}
