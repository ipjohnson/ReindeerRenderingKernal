// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>The methods of ELK's <c>LGraphUtil</c> that the processors of mermaid's options call.</summary>
internal static class LGraphUtil
{
	/// <summary>
	/// <c>placeNodesHorizontally</c>: puts each node of the layer at <paramref name="xoffset"/> plus its place in the
	/// layer's width. A node with ports of both kinds sits at the share of its ports with outgoing edges, pulled in by
	/// the layer's largest margin on that side, and inside its own margins. Mermaid sets no <c>alignment</c>, so each
	/// node takes the share of its ports.
	/// </summary>
	public static void PlaceNodesHorizontally(RrkModel model, int layer, double xoffset)
	{
		var lists = model.Lists;
		var nodes = model.LayerNodes(layer);
		var maxLeftMargin = 0.0;
		var maxRightMargin = 0.0;
		for (var i = 0; i < lists.Count(nodes); i++)
		{
			var node = lists.Get(nodes, i);
			maxLeftMargin = JavaMath.Max(maxLeftMargin, model.NodeMargin[node * 4 + RrkModel.Left]);
			maxRightMargin = JavaMath.Max(maxRightMargin, model.NodeMargin[node * 4 + RrkModel.Right]);
		}

		for (var i = 0; i < lists.Count(nodes); i++)
		{
			var node = lists.Get(nodes, i);
			var inports = 0;
			var outports = 0;
			var ports = model.Ports(node);
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var port = lists.Get(ports, p);
				if (lists.Count(model.Incoming(port)) > 0)
					inports++;
				if (lists.Count(model.Outgoing(port)) > 0)
					outports++;
			}

			var ratio = inports + outports == 0 ? 0.5 : (double)outports / (inports + outports);
			var sizeX = model.LayerWidth[layer];
			var nodeSize = model.NodeWidth[node];
			var xpos = (sizeX - nodeSize) * ratio;
			if (ratio > 0.5)
				xpos -= maxRightMargin * 2 * (ratio - 0.5);
			else if (ratio < 0.5)
				xpos += maxLeftMargin * 2 * (0.5 - ratio);

			var leftMargin = model.NodeMargin[node * 4 + RrkModel.Left];
			if (xpos < leftMargin)
				xpos = leftMargin;
			var rightMargin = model.NodeMargin[node * 4 + RrkModel.Right];
			if (xpos > sizeX - rightMargin - nodeSize)
				xpos = sizeX - rightMargin - nodeSize;
			model.NodeX[node] = xoffset + xpos;
		}
	}

	/// <summary>
	/// <c>getDirection</c>: the graph's direction, or <c>RIGHT</c> for an undefined one, as the default aspect ratio of
	/// 1.6 gives it. Mermaid sets another aspect ratio only for <c>elk.box</c>.
	/// </summary>
	public static Direction GetDirection(RrkModel model, int graph)
	{
		var direction = model.GraphDirection(graph);
		return direction == Direction.Undefined ? Direction.Right : direction;
	}

	/// <summary>
	/// <c>createExternalPortDummy</c>: a new node of type <see cref="NodeType.ExternalPort"/> in
	/// <paramref name="graph"/>, not yet in its layerless nodes, with one port that stands for an external port of the
	/// given size. Where the constraints leave the side free, the side is the direction's for a net flow of 0 or more and
	/// the opposite side otherwise. A west dummy is <see cref="LayerConstraint.FirstSeparate"/> and an east dummy
	/// <see cref="LayerConstraint.LastSeparate"/>, a north dummy at the top of its layer and a south dummy at the bottom.
	/// </summary>
	/// <remarks>
	/// Mermaid gives no port anchors, so the anchor is the port's middle moved to its side, kept as the dummy's
	/// <see cref="RrkModel.NodePortAnchorX"/>. Its <c>EDGE_CONSTRAINT</c> is read by no processor mermaid runs, and of its
	/// <c>EXT_PORT_SIZE</c> only the height, <see cref="RrkModel.NodeExtPortHeight"/>, is read. Where the order is fixed, the dummy's <see cref="RrkModel.NodePortRatioOrPosition"/> is the
	/// port's place along its side, <paramref name="portX"/> or <paramref name="portY"/>. Mermaid sets no
	/// <c>port.index</c>, so the index of a <see cref="PortConstraints.FixedOrder"/> port is never read. ELK's callers
	/// give no size of the port's node, which a ratio divides by, so a <see cref="PortConstraints.FixedRatio"/> port fails
	/// there and is refused here.
	/// </remarks>
	public static int CreateExternalPortDummy(RrkModel model, double portBorderOffset, PortConstraints portConstraints,
		PortSide portSide, int netFlow, double portX, double portY, double portWidth, double portHeight, Direction layoutDirection,
		int graph)
	{
		var finalExternalPortSide = portSide;
		var dummy = model.AddNode(graph);
		model.SetType(dummy, NodeType.ExternalPort);
		model.SetPortConstraints(dummy, PortConstraints.FixedPos);
		model.NodePortBorderOffset[dummy] = portBorderOffset;
		var dummyPort = model.AddPort();
		model.SetNode(dummyPort, dummy);

		if (!PortConstraintsPredicates.IsSideFixed(portConstraints))
		{
			finalExternalPortSide = netFlow >= 0
				? PortSides.FromDirection(layoutDirection)
				: PortSides.Opposed(PortSides.FromDirection(layoutDirection));
		}

		var anchorX = portWidth / 2;
		var anchorY = portHeight / 2;
		switch (finalExternalPortSide)
		{
			case PortSide.West:
				model.SetLayerConstraint(dummy, LayerConstraint.FirstSeparate);
				model.NodeHeight[dummy] = portHeight;
				if (portBorderOffset < 0)
					model.NodeWidth[dummy] = -portBorderOffset;
				model.SetSide(dummyPort, PortSide.East);
				anchorX = portWidth;
				anchorX -= portWidth;
				break;
			case PortSide.East:
				model.SetLayerConstraint(dummy, LayerConstraint.LastSeparate);
				model.NodeHeight[dummy] = portHeight;
				if (portBorderOffset < 0)
					model.NodeWidth[dummy] = -portBorderOffset;
				model.SetSide(dummyPort, PortSide.West);
				anchorX = 0;
				break;
			case PortSide.North:
				model.SetInLayerConstraint(dummy, InLayerConstraint.Top);
				model.NodeWidth[dummy] = portWidth;
				if (portBorderOffset < 0)
					model.NodeHeight[dummy] = -portBorderOffset;
				model.SetSide(dummyPort, PortSide.South);
				anchorY = portHeight;
				anchorY -= portHeight;
				break;
			case PortSide.South:
				model.SetInLayerConstraint(dummy, InLayerConstraint.Bottom);
				model.NodeWidth[dummy] = portWidth;
				if (portBorderOffset < 0)
					model.NodeHeight[dummy] = -portBorderOffset;
				model.SetSide(dummyPort, PortSide.North);
				anchorY = 0;
				break;
			default:
				throw new InvalidOperationException("An external port dummy needs a port side.");
		}

		model.PortX[dummyPort] = anchorX;
		model.PortY[dummyPort] = anchorY;
		model.NodePortAnchorX[dummy] = anchorX;
		model.NodePortAnchorY[dummy] = anchorY;
		model.NodeExtPortHeight[dummy] = portHeight;
		if (PortConstraintsPredicates.IsOrderFixed(portConstraints))
		{
			if (PortConstraintsPredicates.IsRatioFixed(portConstraints))
				throw new InvalidOperationException("The ratio of an external port needs the size of its node, which ELK does not give.");
			model.NodePortRatioOrPosition[dummy] = finalExternalPortSide == PortSide.West || finalExternalPortSide == PortSide.East
				? portY
				: portX;
		}

		model.SetExtPortSide(dummy, finalExternalPortSide);
		return dummy;
	}

	/// <summary>
	/// <c>getExternalPortPosition</c>, with the result given to <paramref name="port"/> as <c>graphLayoutToNode</c> does:
	/// the position of the external port <paramref name="portDummy"/> stands for on the border of the graph's parent node,
	/// from the dummy's middle and the graph's size, padding and offset. The dummy moves to the border too.
	/// </summary>
	public static void SetExternalPortPosition(RrkModel model, int graph, int portDummy, int port)
	{
		var portWidth = model.PortWidth[port];
		var portHeight = model.PortHeight[port];
		var x = model.NodeX[portDummy];
		var y = model.NodeY[portDummy];
		x += model.NodeWidth[portDummy] / 2.0;
		y += model.NodeHeight[portDummy] / 2.0;
		var portOffset = model.NodePortBorderOffset[portDummy];

		var padding = graph * 4;
		var paddingTop = model.GraphPadding[padding + RrkModel.Top];
		var paddingBottom = model.GraphPadding[padding + RrkModel.Bottom];
		var paddingLeft = model.GraphPadding[padding + RrkModel.Left];
		var paddingRight = model.GraphPadding[padding + RrkModel.Right];
		var offsetX = model.GraphOffsetX[graph];
		var offsetY = model.GraphOffsetY[graph];
		switch (model.ExtPortSide(portDummy))
		{
			case PortSide.North:
				x += paddingLeft + offsetX - (portWidth / 2.0);
				y = -portHeight - portOffset;
				model.NodeY[portDummy] = -(paddingTop + portOffset + offsetY);
				break;
			case PortSide.East:
				x = model.GraphWidth[graph] + paddingLeft + paddingRight + portOffset;
				y += paddingTop + offsetY - (portHeight / 2.0);
				model.NodeX[portDummy] = model.GraphWidth[graph] + paddingRight + portOffset - offsetX;
				break;
			case PortSide.South:
				x += paddingLeft + offsetX - (portWidth / 2.0);
				y = model.GraphHeight[graph] + paddingTop + paddingBottom + portOffset;
				model.NodeY[portDummy] = model.GraphHeight[graph] + paddingBottom + portOffset - offsetY;
				break;
			case PortSide.West:
				x = -portWidth - portOffset;
				y += paddingTop + offsetY - (portHeight / 2.0);
				model.NodeX[portDummy] = -(paddingLeft + portOffset + offsetX);
				break;
		}

		model.PortX[port] = x;
		model.PortY[port] = y;
	}

	/// <summary>
	/// <c>resizeNode</c>: gives the node the new size, moves its east and south ports by the growth and scales the others
	/// along their side unless their positions are fixed, moves a label right of or below the node's diagonal by the
	/// growth, and fixes the node's size by emptying its size constraints. ELK computes the ratios and growths as
	/// <c>float</c>s, which elkjs does not round.
	/// </summary>
	public static void ResizeNode(RrkModel model, int node, double newWidth, double newHeight, bool movePorts, bool moveLabels)
	{
		var lists = model.Lists;
		var oldWidth = model.NodeWidth[node];
		var oldHeight = model.NodeHeight[node];
		var widthRatio = newWidth / oldWidth;
		var heightRatio = newHeight / oldHeight;
		var widthDiff = newWidth - oldWidth;
		var heightDiff = newHeight - oldHeight;

		if (movePorts)
		{
			var fixedPorts = model.NodePortConstraints(node) == PortConstraints.FixedPos;
			var ports = model.Ports(node);
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var port = lists.Get(ports, p);
				switch (model.Side(port))
				{
					case PortSide.North:
						if (!fixedPorts)
							model.PortX[port] *= widthRatio;
						break;
					case PortSide.East:
						model.PortX[port] += widthDiff;
						if (!fixedPorts)
							model.PortY[port] *= heightRatio;
						break;
					case PortSide.South:
						if (!fixedPorts)
							model.PortX[port] *= widthRatio;
						model.PortY[port] += heightDiff;
						break;
					case PortSide.West:
						if (!fixedPorts)
							model.PortY[port] *= heightRatio;
						break;
				}
			}
		}

		if (moveLabels)
		{
			var labels = model.NodeLabels(node);
			for (var i = 0; i < lists.Count(labels); i++)
			{
				var label = lists.Get(labels, i);
				var midx = model.LabelX[label] + model.LabelWidth[label] / 2;
				var midy = model.LabelY[label] + model.LabelHeight[label] / 2;
				var widthPercent = midx / oldWidth;
				var heightPercent = midy / oldHeight;
				if (widthPercent + heightPercent >= 1)
				{
					if (widthPercent - heightPercent > 0 && midy >= 0)
					{
						model.LabelX[label] += widthDiff;
						model.LabelY[label] += heightDiff * heightPercent;
					}
					else if (widthPercent - heightPercent < 0 && midx >= 0)
					{
						model.LabelX[label] += widthDiff * widthPercent;
						model.LabelY[label] += heightDiff;
					}
				}
			}
		}

		model.NodeWidth[node] = newWidth;
		model.NodeHeight[node] = newHeight;
		model.SetSizeConstraintBits(node, 0);
	}

	/// <summary>
	/// The x of <c>changeCoordSystem</c>: <paramref name="x"/> in the coordinates of <paramref name="oldGraph"/> made
	/// absolute by each graph's offset, padding and parent node on the way up, then relative to
	/// <paramref name="newGraph"/> on its way up.
	/// </summary>
	public static double ChangeCoordSystemX(RrkModel model, double x, int oldGraph, int newGraph)
	{
		if (oldGraph == newGraph)
			return x;
		var graph = oldGraph;
		int node;
		do
		{
			x += model.GraphOffsetX[graph];
			node = model.ParentNode(graph);
			if (node >= 0)
			{
				x += model.GraphPadding[graph * 4 + RrkModel.Left];
				x += model.NodeX[node];
				graph = model.NodeGraph(node);
			}
		}
		while (node >= 0);

		graph = newGraph;
		do
		{
			x -= model.GraphOffsetX[graph];
			node = model.ParentNode(graph);
			if (node >= 0)
			{
				x -= model.GraphPadding[graph * 4 + RrkModel.Left];
				x -= model.NodeX[node];
				graph = model.NodeGraph(node);
			}
		}
		while (node >= 0);
		return x;
	}

	/// <summary>The y of <c>changeCoordSystem</c>, with each graph's top padding.</summary>
	public static double ChangeCoordSystemY(RrkModel model, double y, int oldGraph, int newGraph)
	{
		if (oldGraph == newGraph)
			return y;
		var graph = oldGraph;
		int node;
		do
		{
			y += model.GraphOffsetY[graph];
			node = model.ParentNode(graph);
			if (node >= 0)
			{
				y += model.GraphPadding[graph * 4 + RrkModel.Top];
				y += model.NodeY[node];
				graph = model.NodeGraph(node);
			}
		}
		while (node >= 0);

		graph = newGraph;
		do
		{
			y -= model.GraphOffsetY[graph];
			node = model.ParentNode(graph);
			if (node >= 0)
			{
				y -= model.GraphPadding[graph * 4 + RrkModel.Top];
				y -= model.NodeY[node];
				graph = model.NodeGraph(node);
			}
		}
		while (node >= 0);
		return y;
	}
}
