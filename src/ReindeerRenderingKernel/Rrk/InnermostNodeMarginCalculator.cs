// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>InnermostNodeMarginCalculator</c>: sets the margins of each node of the graph's layers to what its labels,
/// its ports and their labels reach past its box, as <c>NodeMarginCalculator</c> does without the head and tail labels
/// of edges. Self loops and end labels widen the margins later.
/// </summary>
internal sealed class InnermostNodeMarginCalculator
{
	private double _boxX;
	private double _boxY;
	private double _boxWidth;
	private double _boxHeight;

	public void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var i = 0; i < lists.Count(nodes); i++)
				ProcessNode(model, lists.Get(nodes, i));
		}
	}

	/// <summary>
	/// <c>NodeMarginCalculator.processNode</c>: the union of the node's box with each label's, each port's and each port
	/// label's, and the margin on each side as the part of it past the box.
	/// </summary>
	private void ProcessNode(RrkModel model, int node)
	{
		var lists = model.Lists;
		var nodeX = model.NodeX[node];
		var nodeY = model.NodeY[node];
		_boxX = nodeX;
		_boxY = nodeY;
		_boxWidth = model.NodeWidth[node];
		_boxHeight = model.NodeHeight[node];

		var labels = model.NodeLabels(node);
		for (var i = 0; i < lists.Count(labels); i++)
		{
			var label = lists.Get(labels, i);
			Union(model.LabelX[label] + nodeX, model.LabelY[label] + nodeY, model.LabelWidth[label], model.LabelHeight[label]);
		}

		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var port = lists.Get(ports, p);
			var portX = model.PortX[port] + nodeX;
			var portY = model.PortY[port] + nodeY;
			Union(portX, portY, model.PortWidth[port], model.PortHeight[port]);
			var portLabels = model.PortLabels(port);
			for (var i = 0; i < lists.Count(portLabels); i++)
			{
				var label = lists.Get(portLabels, i);
				Union(model.LabelX[label] + portX, model.LabelY[label] + portY, model.LabelWidth[label], model.LabelHeight[label]);
			}
		}

		var margin = node * 4;
		model.NodeMargin[margin + RrkModel.Top] = JavaMath.Max(0.0, nodeY - _boxY);
		model.NodeMargin[margin + RrkModel.Bottom] = JavaMath.Max(0.0, _boxY + _boxHeight - (nodeY + model.NodeHeight[node]));
		model.NodeMargin[margin + RrkModel.Left] = JavaMath.Max(0.0, nodeX - _boxX);
		model.NodeMargin[margin + RrkModel.Right] = JavaMath.Max(0.0, _boxX + _boxWidth - (nodeX + model.NodeWidth[node]));
	}

	/// <summary><c>ElkRectangle.union</c> of the box with another.</summary>
	private void Union(double x, double y, double width, double height)
	{
		var x1 = JavaMath.Min(_boxX, x);
		var y1 = JavaMath.Min(_boxY, y);
		var x2 = JavaMath.Max(_boxX + _boxWidth, x + width);
		var y2 = JavaMath.Max(_boxY + _boxHeight, y + height);
		if (x2 < x1)
		{
			var t = x1;
			x1 = x2;
			x2 = t;
		}

		if (y2 < y1)
		{
			var t = y1;
			y1 = y2;
			y2 = t;
		}

		_boxX = x1;
		_boxY = y1;
		_boxWidth = x2 - x1;
		_boxHeight = y2 - y1;
	}
}
