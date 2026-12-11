// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>ElkGraphLayoutTransferrer</c>: writes the result of a layout run from the model back to
/// <see cref="RrkGraph"/>. Each node gets its position relative to its parent, a container its size, each edge a section
/// from its source's anchor over its bend points to its target's anchor, and each label its box, all in the coordinates
/// of the node that contains the edge. The run's root gets the size of its graph, as <c>ElkUtil.resizeNode</c> sets it.
/// </summary>
/// <remarks>
/// Mermaid gives no ports and sets no <c>nodeSize.options</c>, so the branches of ELK for external ports, port
/// positions and a computed padding are left out, as are the junction points and the properties mermaid does not read.
/// </remarks>
internal sealed class ElkGraphLayoutTransferrer
{
	/// <summary><c>ElkUtil.DEFAULT_MIN_WIDTH</c> and <c>DEFAULT_MIN_HEIGHT</c>, which are <c>float</c>s of 20.</summary>
	private const double DefaultMinimumSize = 20.0;

	private double _hierarchicalX;
	private double _hierarchicalY;

	/// <summary>Writes the result of <paramref name="lgraph"/> and of its nested graphs, as <c>applyLayout</c>.</summary>
	public void ApplyLayout(RrkModel model, RrkGraph elk, int lgraph)
	{
		var parentElkNode = model.GraphOrigin(lgraph);
		if (parentElkNode < 0)
			return;
		var parentLNode = model.ParentNode(lgraph);
		var offsetX = OffsetX(model, lgraph);
		var offsetY = OffsetY(model, lgraph);

		var lists = model.Lists;
		var nodes = model.LayerlessNodes(lgraph);
		for (var i = 0; i < lists.Count(nodes); i++)
		{
			var lnode = lists.Get(nodes, i);
			if (model.NodeOrigin(lnode) >= 0)
				ApplyNodeLayout(model, elk, lnode, offsetX, offsetY);
		}

		for (var i = 0; i < lists.Count(nodes); i++)
		{
			var lnode = lists.Get(nodes, i);
			var ports = model.Ports(lnode);
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var outgoing = model.Outgoing(lists.Get(ports, p));
				for (var e = 0; e < lists.Count(outgoing); e++)
				{
					var ledge = lists.Get(outgoing, e);
					if (!model.IsDescendant(model.PortNode(model.Target(ledge)), lnode))
						ApplyEdgeLayout(model, elk, ledge, offsetX, offsetY);
				}
			}
		}

		if (parentLNode >= 0)
		{
			var ports = model.Ports(parentLNode);
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var outgoing = model.Outgoing(lists.Get(ports, p));
				for (var e = 0; e < lists.Count(outgoing); e++)
				{
					var ledge = lists.Get(outgoing, e);
					if (model.IsDescendant(model.PortNode(model.Target(ledge)), parentLNode))
						ApplyEdgeLayout(model, elk, ledge, offsetX, offsetY);
				}
			}
		}

		ApplyParentNodeLayout(model, elk, lgraph);

		for (var i = 0; i < lists.Count(nodes); i++)
		{
			var nestedGraph = model.NestedGraph(lists.Get(nodes, i));
			if (nestedGraph >= 0)
				ApplyLayout(model, elk, nestedGraph);
		}
	}

	/// <summary>What <see cref="ApplyLayout"/> adds to the x of each node of the graph: the graph's offset and its left padding.</summary>
	public static double OffsetX(RrkModel model, int lgraph) => model.GraphOffsetX[lgraph] + model.GraphPadding[lgraph * 4 + RrkModel.Left];

	public static double OffsetY(RrkModel model, int lgraph) => model.GraphOffsetY[lgraph] + model.GraphPadding[lgraph * 4 + RrkModel.Top];

	/// <summary>
	/// The graph whose <see cref="ApplyLayout"/> writes the edge: the nested graph of its source when its target is a
	/// descendant of its source, and otherwise the graph of its source.
	/// </summary>
	public static int CollectingGraph(RrkModel model, int ledge)
	{
		var sourceNode = model.PortNode(model.Source(ledge));
		return model.IsDescendant(model.PortNode(model.Target(ledge)), sourceNode)
			? model.NestedGraph(sourceNode)
			: model.NodeGraph(sourceNode);
	}

	/// <summary>
	/// What <see cref="ApplyLayout"/> adds to each x of the edge: the offset of its <see cref="CollectingGraph"/>, and the
	/// offset from the graph of its source to its <see cref="RrkModel.CoordinateSystemOrigin"/>.
	/// </summary>
	public double EdgeOffsetX(RrkModel model, int ledge)
	{
		CalculateHierarchicalOffset(model, ledge);
		return OffsetX(model, CollectingGraph(model, ledge)) + _hierarchicalX;
	}

	public double EdgeOffsetY(RrkModel model, int ledge)
	{
		CalculateHierarchicalOffset(model, ledge);
		return OffsetY(model, CollectingGraph(model, ledge)) + _hierarchicalY;
	}

	/// <summary>
	/// The edge's start before the edge offset: its source's absolute anchor, or, for an edge into a descendant of its
	/// source, the anchor relative to the source less <paramref name="offsetX"/>, the source's nested graph's offset.
	/// </summary>
	public static double SourcePointX(RrkModel model, int ledge, double offsetX)
	{
		var sourcePort = model.Source(ledge);
		if (!model.IsDescendant(model.PortNode(model.Target(ledge)), model.PortNode(sourcePort)))
			return model.AbsoluteAnchorX(sourcePort);
		var x = 0.0 + model.PortX[sourcePort] + model.PortAnchorX[sourcePort];
		x -= offsetX;
		return x;
	}

	public static double SourcePointY(RrkModel model, int ledge, double offsetY)
	{
		var sourcePort = model.Source(ledge);
		if (!model.IsDescendant(model.PortNode(model.Target(ledge)), model.PortNode(sourcePort)))
			return model.AbsoluteAnchorY(sourcePort);
		var y = 0.0 + model.PortY[sourcePort] + model.PortAnchorY[sourcePort];
		y -= offsetY;
		return y;
	}

	/// <summary>The edge's end before the edge offset: its target's absolute anchor, with its <c>TARGET_OFFSET</c>.</summary>
	public static double TargetPointX(RrkModel model, int ledge)
	{
		var x = model.AbsoluteAnchorX(model.Target(ledge));
		if (model.HasTargetOffset(ledge))
			x += model.EdgeTargetOffsetX[ledge];
		return x;
	}

	public static double TargetPointY(RrkModel model, int ledge)
	{
		var y = model.AbsoluteAnchorY(model.Target(ledge));
		if (model.HasTargetOffset(ledge))
			y += model.EdgeTargetOffsetY[ledge];
		return y;
	}

	private static void ApplyNodeLayout(RrkModel model, RrkGraph elk, int lnode, double offsetX, double offsetY)
	{
		var elknode = model.NodeOrigin(lnode);
		elk.X[elknode] = model.NodeX[lnode] + offsetX;
		elk.Y[elknode] = model.NodeY[lnode] + offsetY;

		// Mermaid places nodes with BRANDES_KOEPF, so a node's flexibility under NETWORK_SIMPLEX does not count.
		if (elk.HasSizeConstraints(elknode) || model.NestedGraph(lnode) >= 0)
		{
			elk.Width[elknode] = model.NodeWidth[lnode];
			elk.Height[elknode] = model.NodeHeight[lnode];
		}

		// Mermaid's one node label has nodeLabels.placement set, so ELK writes its box back.
		var labels = model.NodeLabels(lnode);
		for (var i = 0; i < model.Lists.Count(labels); i++)
		{
			var llabel = model.Lists.Get(labels, i);
			var elklabel = model.LabelOrigin(llabel);
			elk.LabelWidth[elklabel] = model.LabelWidth[llabel];
			elk.LabelHeight[elklabel] = model.LabelHeight[llabel];
			elk.LabelX[elklabel] = model.LabelX[llabel];
			elk.LabelY[elklabel] = model.LabelY[llabel];
		}
	}

	private void ApplyEdgeLayout(RrkModel model, RrkGraph elk, int ledge, double offsetX, double offsetY)
	{
		var elkedge = model.EdgeOrigin(ledge);
		if (elkedge < 0)
			return;

		CalculateHierarchicalOffset(model, ledge);
		var edgeOffsetX = offsetX + _hierarchicalX;
		var edgeOffsetY = offsetY + _hierarchicalY;

		var sourceX = SourcePointX(model, ledge, offsetX);
		var sourceY = SourcePointY(model, ledge, offsetY);
		var targetX = TargetPointX(model, ledge);
		var targetY = TargetPointY(model, ledge);

		elk.StartSection(elkedge);
		elk.AddSectionPoint(elkedge, sourceX + edgeOffsetX, sourceY + edgeOffsetY);
		var lists = model.Lists;
		var bendPoints = model.BendPoints(ledge);
		for (var i = 0; i < lists.Count(bendPoints); i++)
		{
			var point = lists.Get(bendPoints, i);
			elk.AddSectionPoint(elkedge, model.PointX[point] + edgeOffsetX, model.PointY[point] + edgeOffsetY);
		}

		elk.AddSectionPoint(elkedge, targetX + edgeOffsetX, targetY + edgeOffsetY);

		var labels = model.EdgeLabels(ledge);
		for (var i = 0; i < lists.Count(labels); i++)
		{
			var llabel = lists.Get(labels, i);
			var elklabel = model.LabelOrigin(llabel);
			elk.LabelWidth[elklabel] = model.LabelWidth[llabel];
			elk.LabelHeight[elklabel] = model.LabelHeight[llabel];
			elk.LabelX[elklabel] = model.LabelX[llabel] + edgeOffsetX;
			elk.LabelY[elklabel] = model.LabelY[llabel] + edgeOffsetY;
		}
	}

	/// <summary>
	/// Sets <c>_hierarchicalX</c> and <c>_hierarchicalY</c> to the offset from the graph of the edge's source to its
	/// coordinate system's origin, through each parent node's position, its graph's offset and padding, or to 0, as
	/// <c>calculateHierarchicalOffset</c>.
	/// </summary>
	private void CalculateHierarchicalOffset(RrkModel model, int ledge)
	{
		_hierarchicalX = 0.0;
		_hierarchicalY = 0.0;
		var targetCoordinateSystem = model.CoordinateSystemOrigin(ledge);
		if (targetCoordinateSystem < 0)
			return;
		var currentGraph = model.NodeGraph(model.PortNode(model.Source(ledge)));
		while (currentGraph != targetCoordinateSystem)
		{
			var representingNode = model.ParentNode(currentGraph);
			currentGraph = model.NodeGraph(representingNode);
			_hierarchicalX += model.NodeX[representingNode];
			_hierarchicalY += model.NodeY[representingNode];
			_hierarchicalX += model.GraphOffsetX[currentGraph];
			_hierarchicalY += model.GraphOffsetY[currentGraph];
			_hierarchicalX += model.GraphPadding[currentGraph * 4 + RrkModel.Left];
			_hierarchicalY += model.GraphPadding[currentGraph * 4 + RrkModel.Top];
		}
	}

	/// <summary>
	/// Gives the run's root the size of its graph, and every graph's node <c>SizeConstraint.fixed()</c>, as
	/// <c>applyParentNodeLayout</c>.
	/// </summary>
	private static void ApplyParentNodeLayout(RrkModel model, RrkGraph elk, int lgraph)
	{
		var elknode = model.GraphOrigin(lgraph);
		if (model.ParentNode(lgraph) < 0)
			ResizeNode(elk, elknode, model.ActualWidth(lgraph), model.ActualHeight(lgraph));
		elk.FixSize(elknode);
	}

	/// <summary>
	/// <c>ElkUtil.resizeNode</c> of a node without ports: its new size is at least its minimum size, and its label moves
	/// with the side it is nearest.
	/// </summary>
	private static void ResizeNode(RrkGraph elk, int node, double newWidth, double newHeight)
	{
		var oldWidth = elk.Width[node];
		var oldHeight = elk.Height[node];

		var minimumWidth = 0.0;
		var minimumHeight = 0.0;
		if (elk.HasMinimumSizeConstraint(node))
		{
			// nodeSize.options keeps its default, DEFAULT_MINIMUM_SIZE.
			minimumWidth = elk.MinimumWidth[node];
			minimumHeight = elk.MinimumHeight[node];
			if (minimumWidth <= 0)
				minimumWidth = DefaultMinimumSize;
			if (minimumHeight <= 0)
				minimumHeight = DefaultMinimumSize;
		}

		var width = JavaMath.Max(minimumWidth, newWidth);
		var height = JavaMath.Max(minimumHeight, newHeight);
		var widthDiff = width - oldWidth;
		var heightDiff = height - oldHeight;
		elk.Width[node] = width;
		elk.Height[node] = height;

		var label = elk.NodeLabel(node);
		if (label >= 0)
		{
			var midx = elk.LabelX[label] + elk.LabelWidth[label] / 2;
			var midy = elk.LabelY[label] + elk.LabelHeight[label] / 2;
			var widthPercent = midx / oldWidth;
			var heightPercent = midy / oldHeight;
			if (widthPercent + heightPercent >= 1)
			{
				if (widthPercent - heightPercent > 0 && midy >= 0)
				{
					elk.LabelX[label] = elk.LabelX[label] + widthDiff;
					elk.LabelY[label] = elk.LabelY[label] + heightDiff * heightPercent;
				}
				else if (widthPercent - heightPercent < 0 && midx >= 0)
				{
					elk.LabelX[label] = elk.LabelX[label] + widthDiff * widthPercent;
					elk.LabelY[label] = elk.LabelY[label] + heightDiff;
				}
			}
		}
	}
}
