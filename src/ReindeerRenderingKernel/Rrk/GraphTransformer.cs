// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>GraphTransformer</c>: turns a graph laid out <see cref="Direction.Left"/>, <see cref="Direction.Down"/> or
/// <see cref="Direction.Up"/> into one laid out right, and back. It mirrors and transposes the graph and every node of
/// it, in no layer or in its layer, with their ports, the bend points and labels of their outgoing edges, and their
/// labels, keeping the reading direction: <c>LEFT</c> is a mirror along x, <c>DOWN</c> a transposition, and <c>UP</c> a
/// transposition and a mirror along y, one order each way.
/// </summary>
/// <remarks>
/// Mermaid sets no <c>directionCongruency</c>, so the default <c>READING_DIRECTION</c> holds, and no
/// <c>alignment</c>, <c>position</c>, <c>port.index</c> or junction points, which ELK also turns. ELK turns the graph's
/// <c>nodeLabels.padding</c> too, which mermaid leaves at 5 on every side, so turning it changes nothing.
/// </remarks>
internal sealed class GraphTransformer
{
	private int[] _nodes = RrkScratch.NoInts;
	private int _nodeCount;

	public void Process(RrkModel model, int graph, GraphTransformerMode mode)
	{
		CollectNodes(model, graph);
		switch (model.GraphDirection(graph))
		{
			case Direction.Left:
				MirrorAllX(model, graph);
				break;
			case Direction.Down:
				TransposeAll(model, graph);
				break;
			case Direction.Up:
				if (mode == GraphTransformerMode.ToInternalLtr)
				{
					TransposeAll(model, graph);
					MirrorAllY(model, graph);
				}
				else
				{
					MirrorAllY(model, graph);
					TransposeAll(model, graph);
				}

				break;
		}
	}

	/// <summary>The graph's layerless nodes, then the nodes of each layer, as ELK lists them before it turns them.</summary>
	private void CollectNodes(RrkModel model, int graph)
	{
		var lists = model.Lists;
		_nodeCount = 0;
		var layerless = model.LayerlessNodes(graph);
		for (var i = 0; i < lists.Count(layerless); i++)
			AddNode(lists.Get(layerless, i));
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var i = 0; i < lists.Count(nodes); i++)
				AddNode(lists.Get(nodes, i));
		}
	}

	private void AddNode(int node)
	{
		_nodes = RrkScratch.GrowInts(_nodes, _nodeCount + 1);
		_nodes[_nodeCount] = node;
		_nodeCount++;
	}

	private void MirrorAllX(RrkModel model, int graph)
	{
		MirrorX(model, graph);
		MirrorSpacingX(model.GraphPadding, graph * 4);
	}

	private void MirrorAllY(RrkModel model, int graph)
	{
		MirrorY(model, graph);
		MirrorSpacingY(model.GraphPadding, graph * 4);
	}

	private void TransposeAll(RrkModel model, int graph)
	{
		Transpose(model);
		model.SetGraphEdgeLabelSideSelection(graph, TransposeSideSelection(model.GraphEdgeLabelSideSelection(graph)));
		var offset = model.GraphOffsetX[graph];
		model.GraphOffsetX[graph] = model.GraphOffsetY[graph];
		model.GraphOffsetY[graph] = offset;
		var size = model.GraphWidth[graph];
		model.GraphWidth[graph] = model.GraphHeight[graph];
		model.GraphHeight[graph] = size;
		TransposeSpacing(model.GraphPadding, graph * 4);
	}

	/// <summary>
	/// Mirrors every node along x about the graph's width less twice its offset, or, for a graph of no width yet, about
	/// the right of its nodes' margins less its offset, as <c>mirrorX</c>.
	/// </summary>
	private void MirrorX(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var offset = 0.0;
		if (model.GraphWidth[graph] == 0)
		{
			for (var i = 0; i < _nodeCount; i++)
			{
				var node = _nodes[i];
				offset = JavaMath.Max(offset, model.NodeX[node] + model.NodeWidth[node] + model.NodeMargin[node * 4 + RrkModel.Right]);
			}
		}
		else
		{
			offset = model.GraphWidth[graph] - model.GraphOffsetX[graph];
		}

		offset -= model.GraphOffsetX[graph];

		for (var i = 0; i < _nodeCount; i++)
		{
			var node = _nodes[i];
			model.NodeX[node] = offset - model.NodeWidth[node] - model.NodeX[node];
			MirrorSpacingX(model.NodePadding, node * 4);
			model.SetNodeLabelPlacementBits(node, Swap(model.NodeLabelPlacementBits(node), NodeLabelPlacement.HLeft, NodeLabelPlacement.HRight));

			var nodeWidth = model.NodeWidth[node];
			var ports = model.Ports(node);
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var port = lists.Get(ports, p);
				model.PortX[port] = nodeWidth - model.PortWidth[port] - model.PortX[port];
				model.PortAnchorX[port] = model.PortWidth[port] - model.PortAnchorX[port];
				model.SetSide(port, MirroredPortSideX(model.Side(port)));

				var outgoing = model.Outgoing(port);
				for (var e = 0; e < lists.Count(outgoing); e++)
				{
					var edge = lists.Get(outgoing, e);
					var bendPoints = model.BendPoints(edge);
					for (var b = 0; b < lists.Count(bendPoints); b++)
					{
						var point = lists.Get(bendPoints, b);
						model.PointX[point] = offset - model.PointX[point];
					}

					var labels = model.EdgeLabels(edge);
					for (var l = 0; l < lists.Count(labels); l++)
					{
						var label = lists.Get(labels, l);
						model.LabelX[label] = offset - model.LabelWidth[label] - model.LabelX[label];
					}
				}

				var portLabels = model.PortLabels(port);
				for (var l = 0; l < lists.Count(portLabels); l++)
				{
					var label = lists.Get(portLabels, l);
					model.LabelX[label] = model.PortWidth[port] - model.LabelWidth[label] - model.LabelX[label];
				}
			}

			if (model.TypeOf(node) == NodeType.ExternalPort)
			{
				model.SetExtPortSide(node, MirroredPortSideX(model.ExtPortSide(node)));
				if (model.NodeLayerConstraint(node) != LayerConstraint.None)
					model.SetLayerConstraint(node, MirroredLayerConstraintX(model.NodeLayerConstraint(node)));
			}

			var nodeLabels = model.NodeLabels(node);
			for (var l = 0; l < lists.Count(nodeLabels); l++)
			{
				var label = lists.Get(nodeLabels, l);
				model.LabelX[label] = nodeWidth - model.LabelWidth[label] - model.LabelX[label];
			}
		}
	}

	/// <summary>Mirrors every node along y, as <see cref="MirrorX"/> does along x, as <c>mirrorY</c>.</summary>
	private void MirrorY(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var offset = 0.0;
		if (model.GraphHeight[graph] == 0)
		{
			for (var i = 0; i < _nodeCount; i++)
			{
				var node = _nodes[i];
				offset = JavaMath.Max(offset, model.NodeY[node] + model.NodeHeight[node] + model.NodeMargin[node * 4 + RrkModel.Bottom]);
			}
		}
		else
		{
			offset = model.GraphHeight[graph] - model.GraphOffsetY[graph];
		}

		offset -= model.GraphOffsetY[graph];

		for (var i = 0; i < _nodeCount; i++)
		{
			var node = _nodes[i];
			model.NodeY[node] = offset - model.NodeHeight[node] - model.NodeY[node];
			MirrorSpacingY(model.NodePadding, node * 4);
			model.SetNodeLabelPlacementBits(node, Swap(model.NodeLabelPlacementBits(node), NodeLabelPlacement.VTop, NodeLabelPlacement.VBottom));

			var nodeHeight = model.NodeHeight[node];
			var ports = model.Ports(node);
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var port = lists.Get(ports, p);
				model.PortY[port] = nodeHeight - model.PortHeight[port] - model.PortY[port];
				model.PortAnchorY[port] = model.PortHeight[port] - model.PortAnchorY[port];
				model.SetSide(port, MirroredPortSideY(model.Side(port)));

				var outgoing = model.Outgoing(port);
				for (var e = 0; e < lists.Count(outgoing); e++)
				{
					var edge = lists.Get(outgoing, e);
					var bendPoints = model.BendPoints(edge);
					for (var b = 0; b < lists.Count(bendPoints); b++)
					{
						var point = lists.Get(bendPoints, b);
						model.PointY[point] = offset - model.PointY[point];
					}

					var labels = model.EdgeLabels(edge);
					for (var l = 0; l < lists.Count(labels); l++)
					{
						var label = lists.Get(labels, l);
						model.LabelY[label] = offset - model.LabelHeight[label] - model.LabelY[label];
					}
				}

				var portLabels = model.PortLabels(port);
				for (var l = 0; l < lists.Count(portLabels); l++)
				{
					var label = lists.Get(portLabels, l);
					model.LabelY[label] = model.PortHeight[port] - model.LabelHeight[label] - model.LabelY[label];
				}
			}

			if (model.TypeOf(node) == NodeType.ExternalPort)
			{
				model.SetExtPortSide(node, MirroredPortSideY(model.ExtPortSide(node)));
				model.SetInLayerConstraint(node, MirroredInLayerConstraintY(model.NodeInLayerConstraint(node)));
			}

			var nodeLabels = model.NodeLabels(node);
			for (var l = 0; l < lists.Count(nodeLabels); l++)
			{
				var label = lists.Get(nodeLabels, l);
				model.LabelY[label] = nodeHeight - model.LabelHeight[label] - model.LabelY[label];
			}
		}
	}

	/// <summary>Swaps x and y of every node, port, bend point and label, as <c>transpose</c>.</summary>
	private void Transpose(RrkModel model)
	{
		var lists = model.Lists;
		for (var i = 0; i < _nodeCount; i++)
		{
			var node = _nodes[i];
			var x = model.NodeX[node];
			model.NodeX[node] = model.NodeY[node];
			model.NodeY[node] = x;
			var width = model.NodeWidth[node];
			model.NodeWidth[node] = model.NodeHeight[node];
			model.NodeHeight[node] = width;
			TransposeSpacing(model.NodePadding, node * 4);
			model.SetNodeLabelPlacementBits(node, TransposeNodeLabelPlacement(model.NodeLabelPlacementBits(node)));
			var minimum = model.NodeMinimumWidth[node];
			model.NodeMinimumWidth[node] = model.NodeMinimumHeight[node];
			model.NodeMinimumHeight[node] = minimum;

			var ports = model.Ports(node);
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var port = lists.Get(ports, p);
				var portX = model.PortX[port];
				model.PortX[port] = model.PortY[port];
				model.PortY[port] = portX;
				var anchorX = model.PortAnchorX[port];
				model.PortAnchorX[port] = model.PortAnchorY[port];
				model.PortAnchorY[port] = anchorX;
				var portWidth = model.PortWidth[port];
				model.PortWidth[port] = model.PortHeight[port];
				model.PortHeight[port] = portWidth;
				model.SetSide(port, TransposedPortSide(model.Side(port)));

				var outgoing = model.Outgoing(port);
				for (var e = 0; e < lists.Count(outgoing); e++)
				{
					var edge = lists.Get(outgoing, e);
					var bendPoints = model.BendPoints(edge);
					for (var b = 0; b < lists.Count(bendPoints); b++)
					{
						var point = lists.Get(bendPoints, b);
						var pointX = model.PointX[point];
						model.PointX[point] = model.PointY[point];
						model.PointY[point] = pointX;
					}

					var labels = model.EdgeLabels(edge);
					for (var l = 0; l < lists.Count(labels); l++)
						TransposeLabel(model, lists.Get(labels, l));
				}

				var portLabels = model.PortLabels(port);
				for (var l = 0; l < lists.Count(portLabels); l++)
					TransposeLabel(model, lists.Get(portLabels, l));
			}

			if (model.TypeOf(node) == NodeType.ExternalPort)
			{
				model.SetExtPortSide(node, TransposedPortSide(model.ExtPortSide(node)));
				TransposeLayerConstraint(model, node);
			}

			var nodeLabels = model.NodeLabels(node);
			for (var l = 0; l < lists.Count(nodeLabels); l++)
				TransposeLabel(model, lists.Get(nodeLabels, l));
		}
	}

	/// <summary>Swaps a label's x and y and its width and height. A label holds no <c>nodeLabels.placement</c> of its own.</summary>
	private static void TransposeLabel(RrkModel model, int label)
	{
		var x = model.LabelX[label];
		model.LabelX[label] = model.LabelY[label];
		model.LabelY[label] = x;
		var width = model.LabelWidth[label];
		model.LabelWidth[label] = model.LabelHeight[label];
		model.LabelHeight[label] = width;
	}

	/// <summary>Swaps the left and right of the spacing at <paramref name="at"/>, as <c>mirrorX(Spacing)</c>.</summary>
	private static void MirrorSpacingX(double[] spacing, int at)
	{
		var left = spacing[at + RrkModel.Left];
		spacing[at + RrkModel.Left] = spacing[at + RrkModel.Right];
		spacing[at + RrkModel.Right] = left;
	}

	private static void MirrorSpacingY(double[] spacing, int at)
	{
		var top = spacing[at + RrkModel.Top];
		spacing[at + RrkModel.Top] = spacing[at + RrkModel.Bottom];
		spacing[at + RrkModel.Bottom] = top;
	}

	/// <summary>Gives the top the left, the bottom the right, and the other way round, as <c>transpose(Spacing)</c>.</summary>
	private static void TransposeSpacing(double[] spacing, int at)
	{
		var top = spacing[at + RrkModel.Top];
		var bottom = spacing[at + RrkModel.Bottom];
		spacing[at + RrkModel.Top] = spacing[at + RrkModel.Left];
		spacing[at + RrkModel.Bottom] = spacing[at + RrkModel.Right];
		spacing[at + RrkModel.Left] = top;
		spacing[at + RrkModel.Right] = bottom;
	}

	/// <summary>
	/// The placement with <paramref name="first"/> replaced by <paramref name="second"/>, or else the other way round, as
	/// <c>mirrorNodeLabelPlacementX</c> and <c>mirrorNodeLabelPlacementY</c>.
	/// </summary>
	private static int Swap(int bits, NodeLabelPlacement first, NodeLabelPlacement second)
	{
		var firstBit = 1 << (int)first;
		var secondBit = 1 << (int)second;
		if ((bits & firstBit) != 0)
			return (bits & ~firstBit) | secondBit;
		if ((bits & secondBit) != 0)
			return (bits & ~secondBit) | firstBit;
		return bits;
	}

	/// <summary><c>transposeNodeLabelPlacement</c>: an unset or empty placement stays as it is.</summary>
	private static int TransposeNodeLabelPlacement(int bits)
	{
		if (bits == 0)
			return bits;
		var placement = Has(bits, NodeLabelPlacement.Inside) ? Bit(NodeLabelPlacement.Inside) : Bit(NodeLabelPlacement.Outside);
		if (!Has(bits, NodeLabelPlacement.HPriority))
			placement |= Bit(NodeLabelPlacement.HPriority);

		if (Has(bits, NodeLabelPlacement.HLeft))
			placement |= Bit(NodeLabelPlacement.VTop);
		else if (Has(bits, NodeLabelPlacement.HCenter))
			placement |= Bit(NodeLabelPlacement.VCenter);
		else if (Has(bits, NodeLabelPlacement.HRight))
			placement |= Bit(NodeLabelPlacement.VBottom);

		if (Has(bits, NodeLabelPlacement.VTop))
			placement |= Bit(NodeLabelPlacement.HLeft);
		else if (Has(bits, NodeLabelPlacement.VCenter))
			placement |= Bit(NodeLabelPlacement.HCenter);
		else if (Has(bits, NodeLabelPlacement.VBottom))
			placement |= Bit(NodeLabelPlacement.HRight);

		return placement;
	}

	private static bool Has(int bits, NodeLabelPlacement placement) => (bits & Bit(placement)) != 0;

	private static int Bit(NodeLabelPlacement placement) => 1 << (int)placement;

	private static PortSide MirroredPortSideX(PortSide side) => side switch
	{
		PortSide.East => PortSide.West,
		PortSide.West => PortSide.East,
		_ => side,
	};

	private static PortSide MirroredPortSideY(PortSide side) => side switch
	{
		PortSide.North => PortSide.South,
		PortSide.South => PortSide.North,
		_ => side,
	};

	private static PortSide TransposedPortSide(PortSide side) => side switch
	{
		PortSide.North => PortSide.West,
		PortSide.West => PortSide.North,
		PortSide.South => PortSide.East,
		PortSide.East => PortSide.South,
		_ => PortSide.Undefined,
	};

	private static LayerConstraint MirroredLayerConstraintX(LayerConstraint constraint) => constraint switch
	{
		LayerConstraint.First => LayerConstraint.Last,
		LayerConstraint.FirstSeparate => LayerConstraint.LastSeparate,
		LayerConstraint.Last => LayerConstraint.First,
		LayerConstraint.LastSeparate => LayerConstraint.FirstSeparate,
		_ => constraint,
	};

	private static InLayerConstraint MirroredInLayerConstraintY(InLayerConstraint constraint) => constraint switch
	{
		InLayerConstraint.Top => InLayerConstraint.Bottom,
		InLayerConstraint.Bottom => InLayerConstraint.Top,
		_ => constraint,
	};

	/// <summary><c>EdgeLabelSideSelection.transpose</c>.</summary>
	private static EdgeLabelSideSelection TransposeSideSelection(EdgeLabelSideSelection selection) => selection switch
	{
		EdgeLabelSideSelection.AlwaysUp => EdgeLabelSideSelection.AlwaysDown,
		EdgeLabelSideSelection.AlwaysDown => EdgeLabelSideSelection.AlwaysUp,
		EdgeLabelSideSelection.DirectionUp => EdgeLabelSideSelection.DirectionDown,
		EdgeLabelSideSelection.DirectionDown => EdgeLabelSideSelection.DirectionUp,
		EdgeLabelSideSelection.SmartUp => EdgeLabelSideSelection.SmartDown,
		_ => EdgeLabelSideSelection.SmartUp,
	};

	/// <summary>
	/// <c>transposeLayerConstraint</c> of an external port dummy: a separate first or last layer becomes the top or
	/// bottom of its layer, and the other way round.
	/// </summary>
	private static void TransposeLayerConstraint(RrkModel model, int node)
	{
		var layerConstraint = model.NodeLayerConstraint(node);
		var inLayerConstraint = model.NodeInLayerConstraint(node);
		if (layerConstraint == LayerConstraint.FirstSeparate)
		{
			model.SetLayerConstraint(node, LayerConstraint.None);
			model.SetInLayerConstraint(node, InLayerConstraint.Top);
		}
		else if (layerConstraint == LayerConstraint.LastSeparate)
		{
			model.SetLayerConstraint(node, LayerConstraint.None);
			model.SetInLayerConstraint(node, InLayerConstraint.Bottom);
		}
		else if (inLayerConstraint == InLayerConstraint.Top)
		{
			model.SetLayerConstraint(node, LayerConstraint.FirstSeparate);
			model.SetInLayerConstraint(node, InLayerConstraint.None);
		}
		else if (inLayerConstraint == InLayerConstraint.Bottom)
		{
			model.SetLayerConstraint(node, LayerConstraint.LastSeparate);
			model.SetInLayerConstraint(node, InLayerConstraint.None);
		}
	}
}
