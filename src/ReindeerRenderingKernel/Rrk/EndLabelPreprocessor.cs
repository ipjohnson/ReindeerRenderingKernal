// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>EndLabelPreprocessor</c>: puts the head and tail labels at each port of a node into a label cell of
/// <see cref="RrkModel.EndLabelCells"/>, places the cell beside the port relative to the node's top left corner, moves
/// apart the cells of the sides across the layout direction, and widens the node's margins to take them in.
/// <see cref="EndLabelPostprocessor"/> moves the cells by the node's final place.
/// </summary>
/// <remarks>
/// ELK runs this processor before <c>LabelSideSelector</c>, so every end label's side is still
/// <see cref="LabelSide.Unknown"/> here and each cell takes the place ELK gives a side other than
/// <see cref="LabelSide.Above"/>. <see cref="LabelSideSelector"/> calls <see cref="GatherLabels"/> too.
/// </remarks>
internal sealed class EndLabelPreprocessor
{
	private const int FirstLength = 16;

	/// <summary><c>NO_INCIDENT_EDGE_THICKNESS</c>: no edge is incident to the port.</summary>
	private const double NoIncidentEdgeThickness = -1;

	private readonly RectangleStripOverlapRemover _overlapRemover = new RectangleStripOverlapRemover();
	private RrkScratch? _scratch;
	private RrkModel? _model;
	private int[] _portLabelCells = new int[FirstLength];
	private int[] _portLabels = new int[FirstLength];

	/// <summary>The labels the last <see cref="GatherLabels"/> found, the first <see cref="LabelCount"/> of them.</summary>
	public int[] Labels = new int[FirstLength];

	public int LabelCount;

	public void Process(RrkScratch scratch, int graph)
	{
		_scratch = scratch;
		_model = scratch.Model;
		var model = scratch.Model;
		var lists = model.Lists;
		var edgeLabelSpacing = model.Spacing(graph, SpacingOption.EdgeLabel);
		var labelLabelSpacing = model.Spacing(graph, SpacingOption.LabelLabel);
		var direction = model.GraphDirection(graph);
		var verticalLayout = direction == Direction.Up || direction == Direction.Down;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
				ProcessNode(lists.Get(nodes, n), edgeLabelSpacing, labelLabelSpacing, verticalLayout);
		}
	}

	private void ProcessNode(int node, double edgeLabelSpacing, double labelLabelSpacing, bool verticalLayout)
	{
		var model = _model!;
		var lists = model.Lists;
		var ports = model.Ports(node);
		var portCount = lists.Count(ports);
		_portLabelCells = RrkScratch.GrowInts(_portLabelCells, portCount);
		_portLabels = RrkScratch.GrowInts(_portLabels, portCount);
		for (var portIndex = 0; portIndex < portCount; portIndex++)
		{
			var port = lists.Get(ports, portIndex);
			model.PortId[port] = portIndex;
			var labels = -1;
			if (GatherLabels(model, port) && LabelCount > 0)
			{
				labels = lists.Create();
				for (var i = 0; i < LabelCount; i++)
					lists.Add(labels, Labels[i]);
			}

			_portLabels[portIndex] = labels;
			_portLabelCells[portIndex] = CreateConfiguredLabelCell(labels, labelLabelSpacing, verticalLayout);
		}

		PlaceLabels(node, labelLabelSpacing, edgeLabelSpacing, verticalLayout);

		var any = false;
		for (var index = 0; index < portCount; index++)
		{
			if (_portLabelCells[index] < 0)
				continue;
			var port = lists.Get(ports, index);
			model.SetPortEndLabelCell(port, _portLabelCells[index]);
			model.SetPortEndLabels(port, _portLabels[index]);
			any = true;
		}

		if (any)
		{
			model.SetHasEndLabels(node, true);
			UpdateNodeMargins(node, portCount);
		}
	}

	/// <summary>
	/// <c>createConfiguredLabelCell</c>: a label cell sized to hold the labels, which stacks them in a horizontal layout
	/// and puts them side by side in a vertical one, or -1 when there are none.
	/// </summary>
	private int CreateConfiguredLabelCell(int labels, double labelLabelSpacing, bool verticalLayout)
	{
		var model = _model!;
		var lists = model.Lists;
		if (labels < 0 || lists.Count(labels) == 0)
			return -1;
		var cells = model.EndLabelCells;
		var labelCell = cells.AddLabelCell(labelLabelSpacing, CellSystem.AlignCenter, CellSystem.AlignCenter, !verticalLayout);
		for (var i = 0; i < lists.Count(labels); i++)
		{
			var label = lists.Get(labels, i);
			cells.AddLabel(labelCell, model.LabelWidth[label], model.LabelHeight[label]);
		}

		cells.SetRectHeight(labelCell, cells.MinimumHeight(labelCell));
		cells.SetRectWidth(labelCell, cells.MinimumWidth(labelCell));
		return labelCell;
	}

	/// <summary>
	/// <c>gatherLabels(LPort)</c>: puts the end labels of the port's edges in <see cref="Labels"/>, the tail labels of
	/// each edge that leaves it and the head labels of each that enters it, in the order of its connected edges. Gives
	/// each label the edge it came from where it has none, and the port the largest thickness of its edges where it found
	/// a label. Returns false where no edge meets the port, where ELK returns null.
	/// </summary>
	/// <remarks>
	/// ELK also looks through the ports of the port's <c>PORT_DUMMY</c> whose origin is the port. Only
	/// <c>NorthSouthPortPreprocessor</c> gives a dummy's port a port as its origin, and it does not run for mermaid's
	/// options, so that search finds nothing and is left out.
	/// </remarks>
	public bool GatherLabels(RrkModel model, int port)
	{
		LabelCount = 0;
		var lists = model.Lists;
		var maxEdgeThickness = NoIncidentEdgeThickness;
		var degree = model.Degree(port);
		for (var e = 0; e < degree; e++)
		{
			var incidentEdge = model.ConnectedEdge(port, e);
			maxEdgeThickness = JavaMath.Max(maxEdgeThickness, model.EdgeThickness[incidentEdge]);
			var placement = model.Source(incidentEdge) == port ? EdgeLabelPlacement.Tail : EdgeLabelPlacement.Head;
			var labels = model.EdgeLabels(incidentEdge);
			for (var l = 0; l < lists.Count(labels); l++)
			{
				var label = lists.Get(labels, l);
				if (model.LabelPlacement(label) != placement)
					continue;
				if (model.EndLabelEdge(label) < 0)
					model.SetEndLabelEdge(label, incidentEdge);
				Labels = RrkScratch.GrowInts(Labels, LabelCount + 1);
				Labels[LabelCount] = label;
				LabelCount++;
			}
		}

		if (LabelCount > 0)
			model.PortMaxEdgeThickness[port] = maxEdgeThickness;
		return maxEdgeThickness != NoIncidentEdgeThickness;
	}

	/// <summary>
	/// <c>placeLabels(LNode, ...)</c>: places each port's cell, then removes the overlaps of the cells on the two sides
	/// where they can overlap: north and south in a horizontal layout, east and west in a vertical one.
	/// </summary>
	private void PlaceLabels(int node, double labelLabelSpacing, double edgeLabelSpacing, bool verticalLayout)
	{
		var model = _model!;
		var lists = model.Lists;
		var ports = model.Ports(node);
		for (var i = 0; i < lists.Count(ports); i++)
		{
			var port = lists.Get(ports, i);
			var id = model.PortId[port];
			if (_portLabelCells[id] >= 0)
				PlacePortLabels(port, _portLabelCells[id], _portLabels[id], edgeLabelSpacing);
		}

		if (verticalLayout)
		{
			RemoveLabelOverlaps(node, PortSide.East, 2 * labelLabelSpacing, edgeLabelSpacing);
			RemoveLabelOverlaps(node, PortSide.West, 2 * labelLabelSpacing, edgeLabelSpacing);
		}
		else
		{
			RemoveLabelOverlaps(node, PortSide.North, 2 * labelLabelSpacing, edgeLabelSpacing);
			RemoveLabelOverlaps(node, PortSide.South, 2 * labelLabelSpacing, edgeLabelSpacing);
		}
	}

	/// <summary>
	/// <c>placeLabels(LPort, ...)</c>: puts the cell beyond the node's margin on the port's side, and along that side
	/// beside the port's anchor, past the thickest edge and the edge label spacing.
	/// </summary>
	private void PlacePortLabels(int port, int labelCell, int labels, double edgeLabelSpacing)
	{
		var model = _model!;
		var cells = model.EndLabelCells;
		var node = model.PortNode(port);
		var nodeWidth = model.NodeWidth[node];
		var nodeHeight = model.NodeHeight[node];
		var margin = node * 4;
		var portAnchorX = model.PortX[port] + model.PortAnchorX[port];
		var portAnchorY = model.PortY[port] + model.PortAnchorY[port];
		var above = model.LabelSideOf(model.Lists.Get(labels, 0)) == LabelSide.Above;
		var maxEdgeThickness = model.PortMaxEdgeThickness[port];
		switch (model.Side(port))
		{
			case PortSide.North:
				cells.SetVerticalAlignment(labelCell, CellSystem.AlignEnd);
				cells.SetRectY(labelCell, -model.NodeMargin[margin + RrkModel.Top] - edgeLabelSpacing - cells.RectHeight(labelCell));
				if (above)
				{
					cells.SetHorizontalAlignment(labelCell, CellSystem.AlignEnd);
					cells.SetRectX(labelCell, portAnchorX - maxEdgeThickness - edgeLabelSpacing - cells.RectWidth(labelCell));
				}
				else
				{
					cells.SetHorizontalAlignment(labelCell, CellSystem.AlignBegin);
					cells.SetRectX(labelCell, portAnchorX + maxEdgeThickness + edgeLabelSpacing);
				}

				break;
			case PortSide.East:
				cells.SetHorizontalAlignment(labelCell, CellSystem.AlignBegin);
				cells.SetRectX(labelCell, nodeWidth + model.NodeMargin[margin + RrkModel.Right] + edgeLabelSpacing);
				if (above)
				{
					cells.SetVerticalAlignment(labelCell, CellSystem.AlignEnd);
					cells.SetRectY(labelCell, portAnchorY - maxEdgeThickness - edgeLabelSpacing - cells.RectHeight(labelCell));
				}
				else
				{
					cells.SetVerticalAlignment(labelCell, CellSystem.AlignBegin);
					cells.SetRectY(labelCell, portAnchorY + maxEdgeThickness + edgeLabelSpacing);
				}

				break;
			case PortSide.South:
				cells.SetVerticalAlignment(labelCell, CellSystem.AlignBegin);
				cells.SetRectY(labelCell, nodeHeight + model.NodeMargin[margin + RrkModel.Bottom] + edgeLabelSpacing);
				if (above)
				{
					cells.SetHorizontalAlignment(labelCell, CellSystem.AlignEnd);
					cells.SetRectX(labelCell, portAnchorX - maxEdgeThickness - edgeLabelSpacing - cells.RectWidth(labelCell));
				}
				else
				{
					cells.SetHorizontalAlignment(labelCell, CellSystem.AlignBegin);
					cells.SetRectX(labelCell, portAnchorX + maxEdgeThickness + edgeLabelSpacing);
				}

				break;
			case PortSide.West:
				cells.SetHorizontalAlignment(labelCell, CellSystem.AlignEnd);
				cells.SetRectX(labelCell, -model.NodeMargin[margin + RrkModel.Left] - edgeLabelSpacing - cells.RectWidth(labelCell));
				if (above)
				{
					cells.SetVerticalAlignment(labelCell, CellSystem.AlignEnd);
					cells.SetRectY(labelCell, portAnchorY - maxEdgeThickness - edgeLabelSpacing - cells.RectHeight(labelCell));
				}
				else
				{
					cells.SetVerticalAlignment(labelCell, CellSystem.AlignBegin);
					cells.SetRectY(labelCell, portAnchorY + maxEdgeThickness + edgeLabelSpacing);
				}

				break;
		}
	}

	/// <summary><c>removeLabelOverlaps</c>: moves apart the cells of the ports on the side, in port list order, from beyond the node's margin.</summary>
	private void RemoveLabelOverlaps(int node, PortSide portSide, double labelLabelSpacing, double edgeLabelSpacing)
	{
		var model = _model!;
		var lists = model.Lists;
		var overlapRemover = _overlapRemover;
		overlapRemover.Start(_scratch!, model.EndLabelCells, PortSideToOverlapRemovalDirection(portSide), labelLabelSpacing,
			CalculateOverlapStartCoordinate(node, portSide, edgeLabelSpacing));
		var ports = model.Ports(node);
		for (var i = 0; i < lists.Count(ports); i++)
		{
			var port = lists.Get(ports, i);
			if (model.Side(port) != portSide)
				continue;
			var labelCell = _portLabelCells[model.PortId[port]];
			if (labelCell >= 0)
				overlapRemover.AddRectangle(labelCell);
		}

		overlapRemover.RemoveOverlaps();
	}

	/// <summary><c>calculateOverlapStartCoordinate</c>: the outer edge of the node's margin on the side, past the edge label spacing.</summary>
	private double CalculateOverlapStartCoordinate(int node, PortSide portSide, double edgeLabelSpacing)
	{
		var model = _model!;
		var margin = node * 4;
		switch (portSide)
		{
			case PortSide.North:
				return -model.NodeMargin[margin + RrkModel.Top] - edgeLabelSpacing;
			case PortSide.South:
				return model.NodeHeight[node] + model.NodeMargin[margin + RrkModel.Bottom] + edgeLabelSpacing;
			case PortSide.East:
				return model.NodeWidth[node] + model.NodeMargin[margin + RrkModel.Right] + edgeLabelSpacing;
			case PortSide.West:
				return -model.NodeMargin[margin + RrkModel.Left] - edgeLabelSpacing;
			default:
				return 0;
		}
	}

	/// <summary><c>updateNodeMargins</c>: widens the node's margins to the union of the rectangle they span and every port's cell.</summary>
	private void UpdateNodeMargins(int node, int portCount)
	{
		var model = _model!;
		var cells = model.EndLabelCells;
		var margin = node * 4;
		var nodeWidth = model.NodeWidth[node];
		var nodeHeight = model.NodeHeight[node];
		var left = model.NodeMargin[margin + RrkModel.Left];
		var top = model.NodeMargin[margin + RrkModel.Top];
		var x = -left;
		var y = -top;
		var width = left + nodeWidth + model.NodeMargin[margin + RrkModel.Right];
		var height = top + nodeHeight + model.NodeMargin[margin + RrkModel.Bottom];
		for (var i = 0; i < portCount; i++)
		{
			var labelCell = _portLabelCells[i];
			if (labelCell < 0)
				continue;
			var x1 = JavaMath.Min(x, cells.RectX(labelCell));
			var y1 = JavaMath.Min(y, cells.RectY(labelCell));
			var x2 = JavaMath.Max(x + width, cells.RectX(labelCell) + cells.RectWidth(labelCell));
			var y2 = JavaMath.Max(y + height, cells.RectY(labelCell) + cells.RectHeight(labelCell));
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

			x = x1;
			y = y1;
			width = x2 - x1;
			height = y2 - y1;
		}

		model.NodeMargin[margin + RrkModel.Left] = -x;
		model.NodeMargin[margin + RrkModel.Top] = -y;
		model.NodeMargin[margin + RrkModel.Right] = width - model.NodeMargin[margin + RrkModel.Left] - nodeWidth;
		model.NodeMargin[margin + RrkModel.Bottom] = height - model.NodeMargin[margin + RrkModel.Top] - nodeHeight;
	}

	/// <summary><c>portSideToOverlapRemovalDirection</c>: away from the node.</summary>
	private static OverlapRemovalDirection PortSideToOverlapRemovalDirection(PortSide portSide) => portSide switch
	{
		PortSide.North => OverlapRemovalDirection.Up,
		PortSide.South => OverlapRemovalDirection.Down,
		PortSide.East => OverlapRemovalDirection.Right,
		_ => OverlapRemovalDirection.Left,
	};
}
