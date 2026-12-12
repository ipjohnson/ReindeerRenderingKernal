// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.HierarchicalNodeResizingProcessor</c>: moves every node from its layer to the end of the
/// layerless nodes, drops the layers, and gives the graph the size <c>resizeGraph</c> gives it, at least its minimum
/// size. A nested graph then gives its parent node that size, and each port an external port dummy stands for its place
/// on the node's border, as <c>graphLayoutToNode</c>.
/// </summary>
/// <remarks>
/// Mermaid sets no <c>nodeSize.options</c> and no <c>contentAlignment</c>, so <c>DEFAULT_MINIMUM_SIZE</c> holds and
/// the content stays at the top left. ELK transposes a node's minimum size with its graph's direction and not a graph's,
/// so in a graph laid out <c>DOWN</c> or <c>UP</c> the minimum width bounds the internal x, which is the input's height.
/// The run's root has no size constraints in mermaid's input, so it keeps its actual size less its padding, which can
/// move the size by a unit in the last place.
/// </remarks>
internal static class HierarchicalNodeResizingProcessor
{
	/// <summary><c>ElkUtil.DEFAULT_MIN_WIDTH</c> and <c>DEFAULT_MIN_HEIGHT</c>, <c>float</c>s of 20.</summary>
	private const double DefaultMinimumSize = 20.0;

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

		ResizeGraph(model, graph);
		var parentNode = model.ParentNode(graph);
		if (parentNode >= 0)
			GraphLayoutToNode(model, parentNode, graph);
	}

	/// <summary>
	/// <c>graphLayoutToNode</c>: the ports external port dummies stand for move to the border and take their dummies'
	/// sides, and the node takes the graph's actual size. With external ports the node's port positions become fixed and
	/// its graph gets <c>NON_FREE_PORTS</c>.
	/// </summary>
	private static void GraphLayoutToNode(RrkModel model, int node, int graph)
	{
		var lists = model.Lists;
		var layerless = model.LayerlessNodes(graph);
		for (var i = 0; i < lists.Count(layerless); i++)
		{
			var childNode = lists.Get(layerless, i);
			var port = model.OriginPort(childNode);
			if (port < 0)
				continue;
			LGraphUtil.SetExternalPortPosition(model, graph, childNode, port);
			model.SetSide(port, model.ExtPortSide(childNode));
		}

		var actualWidth = model.ActualWidth(graph);
		var actualHeight = model.ActualHeight(graph);
		if (model.HasGraphProperty(graph, GraphProperties.ExternalPorts))
		{
			model.SetPortConstraints(node, PortConstraints.FixedPos);
			model.AddGraphProperty(model.NodeGraph(node), GraphProperties.NonFreePorts);
			LGraphUtil.ResizeNode(model, node, actualWidth, actualHeight, false, true);
		}
		else
		{
			LGraphUtil.ResizeNode(model, node, actualWidth, actualHeight, true, true);
		}
	}

	/// <summary><c>resizeGraph</c>: the graph's actual size, raised to its minimum size when it has the constraint.</summary>
	private static void ResizeGraph(RrkModel model, int graph)
	{
		var calculatedWidth = model.ActualWidth(graph);
		var calculatedHeight = model.ActualHeight(graph);
		var adjustedWidth = calculatedWidth;
		var adjustedHeight = calculatedHeight;
		if ((model.GraphSizeConstraintBits(graph) & (1 << (int)SizeConstraint.MinimumSize)) != 0)
		{
			if (model.GraphMinimumWidth[graph] <= 0)
				model.GraphMinimumWidth[graph] = DefaultMinimumSize;
			if (model.GraphMinimumHeight[graph] <= 0)
				model.GraphMinimumHeight[graph] = DefaultMinimumSize;
			adjustedWidth = JavaMath.Max(calculatedWidth, model.GraphMinimumWidth[graph]);
			adjustedHeight = JavaMath.Max(calculatedHeight, model.GraphMinimumHeight[graph]);
		}

		ResizeGraphNoReallyIMeanIt(model, graph, calculatedWidth, calculatedHeight, adjustedWidth, adjustedHeight);
	}

	/// <summary>
	/// <c>resizeGraphNoReallyIMeanIt</c>: an east external port dummy moves by the growth in width and a south one by the
	/// growth in height, and the graph's size is the new size less its padding.
	/// </summary>
	private static void ResizeGraphNoReallyIMeanIt(RrkModel model, int graph, double oldWidth, double oldHeight, double newWidth, double newHeight)
	{
		var lists = model.Lists;
		if (model.HasGraphProperty(graph, GraphProperties.ExternalPorts) && (newWidth > oldWidth || newHeight > oldHeight))
		{
			var layerless = model.LayerlessNodes(graph);
			for (var i = 0; i < lists.Count(layerless); i++)
			{
				var node = lists.Get(layerless, i);
				if (model.TypeOf(node) != NodeType.ExternalPort)
					continue;
				var extPortSide = model.ExtPortSide(node);
				if (extPortSide == PortSide.East)
					model.NodeX[node] += newWidth - oldWidth;
				else if (extPortSide == PortSide.South)
					model.NodeY[node] += newHeight - oldHeight;
			}
		}

		var padding = graph * 4;
		model.GraphWidth[graph] = newWidth - model.GraphPadding[padding + RrkModel.Left] - model.GraphPadding[padding + RrkModel.Right];
		model.GraphHeight[graph] = newHeight - model.GraphPadding[padding + RrkModel.Top] - model.GraphPadding[padding + RrkModel.Bottom];
	}
}
