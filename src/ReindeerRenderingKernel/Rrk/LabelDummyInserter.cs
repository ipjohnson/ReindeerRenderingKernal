// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>LabelDummyInserter</c>: splits each edge between two nodes that has a centre label with a
/// <see cref="NodeType.Label"/> dummy as large as its centre labels stacked across the layout direction, which takes
/// them as its <see cref="RrkModel.RepresentedLabels"/>. The dummies join the graph's layerless nodes after the others.
/// </summary>
internal sealed class LabelDummyInserter
{
	private const int FirstLength = 16;

	private int[] _newDummyNodes = new int[FirstLength];

	public void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var dummyCount = 0;
		var edgeLabelSpacing = model.Spacing(graph, SpacingOption.EdgeLabel);
		var labelLabelSpacing = model.Spacing(graph, SpacingOption.LabelLabel);
		var direction = model.GraphDirection(graph);
		var vertical = direction == Direction.Up || direction == Direction.Down;
		var layerless = model.LayerlessNodes(graph);
		for (var n = 0; n < lists.Count(layerless); n++)
		{
			var ports = model.Ports(lists.Get(layerless, n));
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var outgoing = model.Outgoing(lists.Get(ports, p));
				for (var e = 0; e < lists.Count(outgoing); e++)
				{
					var edge = lists.Get(outgoing, e);
					if (!EdgeNeedsToBeProcessed(model, edge))
						continue;

					var thickness = RetrieveThickness(model, edge);
					var representedLabels = lists.Create();
					var dummyNode = CreateLabelDummy(model, graph, edge, thickness, representedLabels);
					_newDummyNodes = RrkScratch.GrowInts(_newDummyNodes, dummyCount + 1);
					_newDummyNodes[dummyCount] = dummyNode;
					dummyCount++;

					var labels = model.EdgeLabels(edge);
					var i = 0;
					while (i < lists.Count(labels))
					{
						var label = lists.Get(labels, i);
						if (model.LabelPlacement(label) != EdgeLabelPlacement.Center)
						{
							i++;
							continue;
						}

						if (vertical)
						{
							model.NodeWidth[dummyNode] += model.LabelWidth[label] + labelLabelSpacing;
							model.NodeHeight[dummyNode] = JavaMath.Max(model.NodeHeight[dummyNode], model.LabelHeight[label]);
						}
						else
						{
							model.NodeWidth[dummyNode] = JavaMath.Max(model.NodeWidth[dummyNode], model.LabelWidth[label]);
							model.NodeHeight[dummyNode] += model.LabelHeight[label] + labelLabelSpacing;
						}

						lists.Add(representedLabels, label);
						lists.RemoveAt(labels, i);
					}

					if (vertical)
					{
						model.NodeWidth[dummyNode] -= labelLabelSpacing;
						model.NodeHeight[dummyNode] += edgeLabelSpacing + thickness;
					}
					else
					{
						model.NodeHeight[dummyNode] += edgeLabelSpacing - labelLabelSpacing + thickness;
					}
				}
			}
		}

		for (var i = 0; i < dummyCount; i++)
			lists.Add(layerless, _newDummyNodes[i]);
	}

	/// <summary>Whether the edge joins two nodes and has a centre label.</summary>
	private static bool EdgeNeedsToBeProcessed(RrkModel model, int edge)
	{
		if (model.PortNode(model.Source(edge)) == model.PortNode(model.Target(edge)))
			return false;
		var lists = model.Lists;
		var labels = model.EdgeLabels(edge);
		for (var i = 0; i < lists.Count(labels); i++)
		{
			if (model.LabelPlacement(lists.Get(labels, i)) == EdgeLabelPlacement.Center)
				return true;
		}

		return false;
	}

	/// <summary>The edge's thickness, set to 0 where it is negative.</summary>
	private static double RetrieveThickness(RrkModel model, int edge)
	{
		var thickness = model.EdgeThickness[edge];
		if (thickness < 0)
		{
			thickness = 0;
			model.EdgeThickness[edge] = thickness;
		}

		return thickness;
	}

	/// <summary>A label dummy of the graph that splits the edge, with both its ports at half the edge's thickness, rounded down.</summary>
	private static int CreateLabelDummy(RrkModel model, int graph, int edge, double thickness, int representedLabels)
	{
		var dummyNode = model.AddNode(graph);
		model.SetType(dummyNode, NodeType.Label);
		model.SetNodeOriginEdge(dummyNode, edge);
		model.SetRepresentedLabels(dummyNode, representedLabels);
		model.SetPortConstraints(dummyNode, PortConstraints.FixedPos);
		model.SetLongEdgeSource(dummyNode, model.Source(edge));
		model.SetLongEdgeTarget(dummyNode, model.Target(edge));
		LongEdgeSplitter.SplitEdge(model, edge, dummyNode);

		var portPos = JavaMath.Floor(thickness / 2);
		var lists = model.Lists;
		var ports = model.Ports(dummyNode);
		for (var p = 0; p < lists.Count(ports); p++)
			model.PortY[lists.Get(ports, p)] = portPos;
		return dummyNode;
	}
}
