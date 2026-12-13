// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>NodeLabelAndSizeCalculator.process</c> of one node, with its results applied, for mermaid's options: the
/// <c>NodeContext</c> and <c>PortContext</c>s of the node, then the phases of <c>PortContextCreator</c>,
/// <c>NodeLabelCellCreator</c>, <c>InsidePortLabelCellCreator</c>, <c>NodeLabelAndSizeUtilities</c>,
/// <c>HorizontalPortPlacementSizeCalculator</c>, <c>VerticalPortPlacementSizeCalculator</c>,
/// <c>CellSystemConfigurator</c>, <c>NodeSizeCalculator</c>, <c>PortPlacementCalculator</c> and <c>LabelPlacer</c> in
/// ELK's order. It places the node's ports and inside labels and sizes the node.
/// </summary>
/// <remarks>
/// Mermaid gives no port labels, no individual spacings and no <c>nodeSize.options</c>, puts
/// every node label inside its node, and sets <c>nodeSize.constraints</c> to nothing or to <c>NODE_LABELS</c> with
/// <c>MINIMUM_SIZE</c>. So the port label cells stay empty, <c>PortLabelPlacementCalculator</c> changes nothing, the
/// outside label containers have no size, and the node keeps its padding. The ports of a node are <c>FREE</c>,
/// <c>FIXED_SIDE</c> or <c>FIXED_ORDER</c>, which ELK places alike, or <c>FIXED_POS</c> on a container with external
/// ports, whose ports stand their border offset outside it. The branches for other options are left out, and a node
/// outside them is refused.
/// </remarks>
internal sealed class NodeLabelAndSizeCalculator
{
	/// <summary><c>CoreOptions.NODE_LABELS_PADDING</c>'s default on each side, which mermaid does not set.</summary>
	public const double NodeLabelsPadding = 5.0;

	/// <summary><c>ElkUtil.DEFAULT_MIN_WIDTH</c> and <c>DEFAULT_MIN_HEIGHT</c>, which <c>DEFAULT_MINIMUM_SIZE</c> puts in for a minimum of 0.</summary>
	private const double DefaultMinWidth = 20.0;

	private const double DefaultMinHeight = 20.0;

	/// <summary>A <c>PortContext</c>'s margin on each side, which only <c>PORT_LABELS</c> widens.</summary>
	private const double NoPortMargin = 0.0;

	private const int FirstLength = 16;

	private readonly CellSystem _cells = new CellSystem();
	private readonly int[] _sideStart = new int[5];
	private readonly int[] _sideCount = new int[5];
	private readonly int[] _locationCell = new int[9];
	private int[] _ports = new int[FirstLength];
	private double[] _portX = new double[FirstLength];
	private double[] _portY = new double[FirstLength];
	private int[] _cellOfLabel = new int[FirstLength];

	private double _sizeX;
	private double _sizeY;
	private int _constraints;
	private double _portPortSpacing;
	private double _labelCellSpacing;
	private double _surrounding;
	private int _nodeContainer;
	private int _middleRow;
	private int _grid;
	private int _north;
	private int _south;
	private int _west;
	private int _east;

	/// <summary>The cells of the last node, which a test reads.</summary>
	public CellSystem Cells => _cells;

	/// <summary>The node's width the last <see cref="Process"/> or <see cref="MinimumSize"/> calculated.</summary>
	public double Width => _sizeX;

	/// <summary>The node's height the last <see cref="Process"/> or <see cref="MinimumSize"/> calculated.</summary>
	public double Height => _sizeY;

	/// <summary>
	/// Places the ports and inside labels of a node of <paramref name="graph"/> and sizes it, as
	/// <c>process(graph, node, true, false)</c>.
	/// </summary>
	public void Process(RrkModel model, int graph, int node)
	{
		Calculate(model, graph, node);

		var south = _sideStart[(int)PortSide.South];
		for (var k = south; k < south + _sideCount[(int)PortSide.South]; k++)
			_portY[k] += _sizeY;
		if (model.NodePortConstraints(node) == PortConstraints.FixedPos)
		{
			PlaceVerticalFixedPosPorts(model, PortSide.East);
			PlaceVerticalFixedPosPorts(model, PortSide.West);
		}
		else
		{
			PlaceVerticalFreePorts(model, node, PortSide.East, _east);
			PlaceVerticalFreePorts(model, node, PortSide.West, _west);
		}

		var labels = model.NodeLabels(node);
		for (var location = 0; location < 9; location++)
		{
			if (_locationCell[location] >= 0)
				_cells.ApplyLabelLayout(_locationCell[location], model, labels, _cellOfLabel);
		}

		model.NodeWidth[node] = _sizeX;
		model.NodeHeight[node] = _sizeY;
		for (var k = 0; k < model.Lists.Count(model.Ports(node)); k++)
		{
			model.PortX[_ports[k]] = _portX[k];
			model.PortY[_ports[k]] = _portY[k];
		}
	}

	/// <summary>
	/// The size ELK's <c>process(graph, node, false, true)</c> returns, in <see cref="Width"/> and <see cref="Height"/>,
	/// with nothing applied to the node, as <c>ElkGraphImporter.calculateMinimumGraphSize</c> asks it for a container.
	/// </summary>
	public void MinimumSize(RrkModel model, int graph, int node) => Calculate(model, graph, node);

	/// <summary>The phases of <c>process</c> up to the node's height, the last before ELK applies anything.</summary>
	private void Calculate(RrkModel model, int graph, int node)
	{
		var portConstraints = model.NodePortConstraints(node);
		if (portConstraints == PortConstraints.FixedRatio)
			throw new InvalidOperationException("The ports of a node with fixed ratios are not placed by this port.");
		var sizeConstraintsOutside = (1 << (int)SizeConstraint.Ports) | (1 << (int)SizeConstraint.PortLabels);
		if ((model.SizeConstraintBits(node) & sizeConstraintsOutside) != 0)
			throw new InvalidOperationException("A node sized by its ports or port labels is not sized by this port.");

		// NodeContext
		_sizeX = model.NodeWidth[node];
		_sizeY = model.NodeHeight[node];
		_constraints = model.SizeConstraintBits(node);
		_portPortSpacing = model.Spacing(graph, SpacingOption.PortPort);
		_labelCellSpacing = 2 * model.Spacing(graph, SpacingOption.LabelLabel);
		_surrounding = model.GraphPortsSurrounding[graph];
		_cells.Reset();
		_nodeContainer = _cells.AddStrip(true, 0.0);
		_middleRow = _cells.AddStrip(false, 0.0);
		_cells.SetStripCell(_nodeContainer, CellSystem.Center, _middleRow);

		CreatePortContexts(model, node);

		var direction = model.GraphDirection(graph);
		var horizontalLayoutMode = direction == Direction.Undefined || direction == Direction.Left || direction == Direction.Right;
		CreateNodeLabelCells(model, graph, node, horizontalLayoutMode);
		CreateInsidePortLabelCells(model, graph);

		var fixedPos = portConstraints == PortConstraints.FixedPos;
		if (fixedPos)
		{
			CalculateHorizontalNodeSizeRequiredByFixedPosPorts(model, PortSide.North, _north);
			CalculateHorizontalNodeSizeRequiredByFixedPosPorts(model, PortSide.South, _south);
			CalculateVerticalNodeSizeRequiredByFixedPosPorts(model, PortSide.East, _east);
			CalculateVerticalNodeSizeRequiredByFixedPosPorts(model, PortSide.West, _west);
		}
		else
		{
			CalculateHorizontalPortPlacementSize(model, node, PortSide.North, _north);
			CalculateHorizontalPortPlacementSize(model, node, PortSide.South, _south);
			CalculateVerticalPortPlacementSize(model, node, PortSide.East, _east);
			CalculateVerticalPortPlacementSize(model, node, PortSide.West, _west);
		}

		ConfigureCellSystemSizeContributions();

		SetNodeWidth(model, node);
		if (fixedPos)
		{
			PlaceHorizontalFixedPosPorts(model, PortSide.North);
			PlaceHorizontalFixedPosPorts(model, PortSide.South);
		}
		else
		{
			PlaceHorizontalFreePorts(model, node, PortSide.North, _north);
			PlaceHorizontalFreePorts(model, node, PortSide.South, _south);
		}

		UpdateVerticalInsidePortLabelCellPadding();
		SetNodeHeight(model, node);
	}

	/// <summary>
	/// <c>PortContextCreator.createPortContexts</c>: the node's ports by side, in the order of <c>NodeContext</c>'s
	/// <c>TreeMultimap</c>, the sides in their order, and on each side the ports by their place in the node's list,
	/// rising on the north and east sides and falling on the south and west sides.
	/// </summary>
	private void CreatePortContexts(RrkModel model, int node)
	{
		var lists = model.Lists;
		var ports = model.Ports(node);
		var count = lists.Count(ports);
		_ports = RrkScratch.GrowInts(_ports, count);
		_portX = RrkScratch.GrowDoubles(_portX, count);
		_portY = RrkScratch.GrowDoubles(_portY, count);
		Array.Fill(_sideCount, 0);
		for (var i = 0; i < count; i++)
		{
			var side = model.Side(lists.Get(ports, i));
			if (side == PortSide.Undefined)
				throw new ArgumentException("Label and node size calculator can only be used with ports that have port sides assigned.");
			_sideCount[(int)side]++;
		}

		var start = 0;
		for (var side = (int)PortSide.North; side <= (int)PortSide.West; side++)
		{
			_sideStart[side] = start;
			start += _sideCount[side];
		}

		for (var side = (int)PortSide.North; side <= (int)PortSide.West; side++)
		{
			var next = _sideStart[side];
			var rising = side == (int)PortSide.North || side == (int)PortSide.East;
			for (var j = 0; j < count; j++)
			{
				var i = rising ? j : count - 1 - j;
				var port = lists.Get(ports, i);
				if ((int)model.Side(port) != side)
					continue;
				_ports[next] = port;
				_portX[next] = model.PortX[port];
				_portY[next] = model.PortY[port];
				next++;
			}
		}
	}

	/// <summary>
	/// <c>NodeLabelCellCreator.createNodeLabelCells</c> of the inside labels: the grid of inside labels in the middle of
	/// the middle row, with the node label padding and twice the label spacing as its gap, and a label cell for each
	/// location the node's labels take.
	/// </summary>
	private void CreateNodeLabelCells(RrkModel model, int graph, int node, bool horizontalLayoutMode)
	{
		_grid = _cells.AddGrid(_labelCellSpacing);
		var gridPadding = _grid * 4;
		_cells.Padding[gridPadding + RrkModel.Top] = NodeLabelsPadding;
		_cells.Padding[gridPadding + RrkModel.Bottom] = NodeLabelsPadding;
		_cells.Padding[gridPadding + RrkModel.Left] = NodeLabelsPadding;
		_cells.Padding[gridPadding + RrkModel.Right] = NodeLabelsPadding;
		_cells.SetStripCell(_middleRow, CellSystem.Center, _grid);
		Array.Fill(_locationCell, -1);

		var lists = model.Lists;
		var labels = model.NodeLabels(node);
		var count = lists.Count(labels);
		_cellOfLabel = RrkScratch.GrowInts(_cellOfLabel, count);
		var location = InsideLocation(model.NodeLabelPlacementBits(node));
		for (var i = 0; i < count; i++)
		{
			_cellOfLabel[i] = -1;
			if (location < 0)
				continue;
			var cell = _locationCell[location];
			if (cell < 0)
			{
				var row = location / 3;
				var column = location % 3;
				cell = _cells.AddLabelCell(model.Spacing(graph, SpacingOption.LabelLabel), column, row, horizontalLayoutMode);
				_locationCell[location] = cell;
				_cells.SetGridCell(_grid, row, column, cell);
			}

			var label = lists.Get(labels, i);
			_cells.AddLabel(cell, model.LabelWidth[label], model.LabelHeight[label]);
			_cellOfLabel[i] = cell;
		}
	}

	/// <summary>
	/// The inside location of <c>NodeLabelLocation.fromNodeLabelPlacement</c> as its row times 3 plus its column, or -1
	/// for <c>UNDEFINED</c>: <c>INSIDE</c> with one vertical and one horizontal placement, and <c>H_PRIORITY</c> or not.
	/// </summary>
	private static int InsideLocation(int bits)
	{
		if ((bits & (1 << (int)NodeLabelPlacement.Outside)) != 0 && (bits & (1 << (int)NodeLabelPlacement.Inside)) == 0)
			throw new InvalidOperationException("Node labels outside their node are not placed by this port.");
		var placement = bits & ~(1 << (int)NodeLabelPlacement.HPriority);
		for (var row = 0; row < 3; row++)
		{
			for (var column = 0; column < 3; column++)
			{
				var location = (1 << (int)NodeLabelPlacement.Inside)
					| (1 << ((int)NodeLabelPlacement.VTop + row))
					| (1 << ((int)NodeLabelPlacement.HLeft + column));
				if (placement == location)
					return row * 3 + column;
			}
		}

		return -1;
	}

	/// <summary>
	/// <c>InsidePortLabelCellCreator.createInsidePortLabelCells</c>: an atomic cell for each side's ports, north and south
	/// in the node container and west and east in its middle row, with the port label spacing towards the node's inside
	/// and the ports' surrounding spacing along the side.
	/// </summary>
	private void CreateInsidePortLabelCells(RrkModel model, int graph)
	{
		_north = _cells.AddAtomic();
		_cells.SetStripCell(_nodeContainer, CellSystem.Begin, _north);
		_south = _cells.AddAtomic();
		_cells.SetStripCell(_nodeContainer, CellSystem.End, _south);
		_west = _cells.AddAtomic();
		_cells.SetStripCell(_middleRow, CellSystem.Begin, _west);
		_east = _cells.AddAtomic();
		_cells.SetStripCell(_middleRow, CellSystem.End, _east);

		var labelPortVertical = model.Spacing(graph, SpacingOption.LabelPortVertical);
		var padding = _cells.Padding;
		if (labelPortVertical >= 0)
			padding[_north * 4 + RrkModel.Top] = labelPortVertical;
		padding[_north * 4 + RrkModel.Left] = _surrounding;
		padding[_north * 4 + RrkModel.Right] = _surrounding;
		if (labelPortVertical >= 0)
			padding[_south * 4 + RrkModel.Bottom] = labelPortVertical;
		padding[_south * 4 + RrkModel.Left] = _surrounding;
		padding[_south * 4 + RrkModel.Right] = _surrounding;
		padding[_east * 4 + RrkModel.Top] = _surrounding;
		padding[_east * 4 + RrkModel.Bottom] = _surrounding;
		padding[_west * 4 + RrkModel.Top] = _surrounding;
		padding[_west * 4 + RrkModel.Bottom] = _surrounding;
	}

	/// <summary><c>HorizontalPortPlacementSizeCalculator.calculateHorizontalNodeSizeRequiredByFreePorts</c>.</summary>
	private void CalculateHorizontalPortPlacementSize(RrkModel model, int node, PortSide side, int cell)
	{
		var padding = _cells.Padding;
		var count = _sideCount[(int)side];
		if (count == 0)
		{
			padding[cell * 4 + RrkModel.Left] = 0.0;
			padding[cell * 4 + RrkModel.Right] = 0.0;
			return;
		}

		padding[cell * 4 + RrkModel.Left] = _surrounding;
		padding[cell * 4 + RrkModel.Right] = _surrounding;
		var width = 0.0;
		var start = _sideStart[(int)side];
		for (var k = start; k < start + count; k++)
		{
			width += NoPortMargin + model.PortWidth[_ports[k]] + NoPortMargin;
			if (k + 1 < start + count)
				width += _portPortSpacing;
		}

		if (model.NodePortAlignment(node) == PortAlignment.Distributed)
			width += 2 * _portPortSpacing;
		_cells.MinContentX[cell] = width;
	}

	/// <summary><c>VerticalPortPlacementSizeCalculator.calculateVerticalNodeSizeRequiredByFreePorts</c>.</summary>
	private void CalculateVerticalPortPlacementSize(RrkModel model, int node, PortSide side, int cell)
	{
		var padding = _cells.Padding;
		var count = _sideCount[(int)side];
		if (count == 0)
		{
			padding[cell * 4 + RrkModel.Top] = 0.0;
			padding[cell * 4 + RrkModel.Bottom] = 0.0;
			return;
		}

		padding[cell * 4 + RrkModel.Top] = _surrounding;
		padding[cell * 4 + RrkModel.Bottom] = _surrounding;
		var height = 0.0;
		var start = _sideStart[(int)side];
		for (var k = start; k < start + count; k++)
		{
			height += NoPortMargin + model.PortHeight[_ports[k]] + NoPortMargin;
			if (k + 1 < start + count)
				height += _portPortSpacing;
		}

		if (model.NodePortAlignment(node) == PortAlignment.Distributed)
			height += 2 * _portPortSpacing;
		_cells.MinContentY[cell] = height;
	}

	/// <summary>
	/// <c>CellSystemConfigurator.configureCellSystemSizeContributions</c>: with <c>NODE_LABELS</c>, the inside labels,
	/// their grid and the middle row count towards the node's size.
	/// </summary>
	private void ConfigureCellSystemSizeContributions()
	{
		if (_constraints == 0 || (_constraints & (1 << (int)SizeConstraint.NodeLabels)) == 0)
			return;
		_cells.SetContributesToMinimumHeight(_grid, true);
		_cells.SetContributesToMinimumWidth(_grid, true);
		_cells.SetContributesToMinimumHeight(_middleRow, true);
		_cells.SetContributesToMinimumWidth(_middleRow, true);
		for (var location = 0; location < 9; location++)
		{
			var cell = _locationCell[location];
			if (cell < 0)
				continue;
			_cells.SetContributesToMinimumHeight(cell, true);
			_cells.SetContributesToMinimumWidth(cell, true);
		}
	}

	/// <summary><c>NodeSizeCalculator.setNodeWidth</c>, then the horizontal layout of the cells.</summary>
	private void SetNodeWidth(RrkModel model, int node)
	{
		double width;
		if (_constraints == 0)
		{
			width = _sizeX;
		}
		else
		{
			width = _cells.MinimumWidth(_nodeContainer);

			// The outside label containers of the north and south are empty, of no width.
			if ((_constraints & (1 << (int)SizeConstraint.NodeLabels)) != 0)
			{
				width = JavaMath.Max(width, 0.0);
				width = JavaMath.Max(width, 0.0);
			}

			if ((_constraints & (1 << (int)SizeConstraint.MinimumSize)) != 0)
				width = JavaMath.Max(width, MinimumNodeWidth(model, node));
		}

		_sizeX = width;
		_cells.SetRectX(_nodeContainer, 0.0);
		_cells.SetRectWidth(_nodeContainer, width);
		_cells.LayoutChildrenHorizontally(_nodeContainer);
	}

	/// <summary><c>NodeSizeCalculator.setNodeHeight</c>, then the vertical layout of the cells.</summary>
	private void SetNodeHeight(RrkModel model, int node)
	{
		double height;
		if (_constraints == 0)
		{
			height = _sizeY;
		}
		else
		{
			height = _cells.MinimumHeight(_nodeContainer);

			// The outside label containers of the east and west are empty, of no height.
			if ((_constraints & (1 << (int)SizeConstraint.NodeLabels)) != 0)
			{
				height = JavaMath.Max(height, 0.0);
				height = JavaMath.Max(height, 0.0);
			}

			if ((_constraints & (1 << (int)SizeConstraint.MinimumSize)) != 0)
				height = JavaMath.Max(height, MinimumNodeHeight(model, node));
		}

		_sizeY = height;
		_cells.SetRectY(_nodeContainer, 0.0);
		_cells.SetRectHeight(_nodeContainer, height);
		_cells.LayoutChildrenVertically(_nodeContainer);
	}

	/// <summary>The x of <c>getMinimumNodeOrClientAreaSize</c>: the node's minimum, or 20 for one of 0 or less.</summary>
	private static double MinimumNodeWidth(RrkModel model, int node)
	{
		var width = model.NodeMinimumWidth[node];
		return width <= 0 ? DefaultMinWidth : width;
	}

	private static double MinimumNodeHeight(RrkModel model, int node)
	{
		var height = model.NodeMinimumHeight[node];
		return height <= 0 ? DefaultMinHeight : height;
	}

	/// <summary>
	/// <c>CellSystemConfigurator.updateVerticalInsidePortLabelCellPadding</c>: the east and west cells keep of their
	/// surrounding spacing only what reaches past the north and south cells.
	/// </summary>
	private void UpdateVerticalInsidePortLabelCellPadding()
	{
		var padding = _cells.Padding;
		var topBorderOffset = padding[_nodeContainer * 4 + RrkModel.Top] + _cells.MinimumHeight(_north) + _labelCellSpacing;
		var bottomBorderOffset = padding[_nodeContainer * 4 + RrkModel.Bottom] + _cells.MinimumHeight(_south) + _labelCellSpacing;
		var topPadding = JavaMath.Max(0.0, padding[_east * 4 + RrkModel.Top] - topBorderOffset);
		topPadding = JavaMath.Max(topPadding, padding[_west * 4 + RrkModel.Top] - topBorderOffset);
		var bottomPadding = JavaMath.Max(0.0, padding[_east * 4 + RrkModel.Bottom] - bottomBorderOffset);
		bottomPadding = JavaMath.Max(bottomPadding, padding[_west * 4 + RrkModel.Bottom] - bottomBorderOffset);
		padding[_east * 4 + RrkModel.Top] = topPadding;
		padding[_west * 4 + RrkModel.Top] = topPadding;
		padding[_east * 4 + RrkModel.Bottom] = bottomPadding;
		padding[_west * 4 + RrkModel.Bottom] = bottomPadding;
	}

	/// <summary><c>PortPlacementCalculator.placeHorizontalFreePorts</c>.</summary>
	private void PlaceHorizontalFreePorts(RrkModel model, int node, PortSide side, int cell)
	{
		var count = _sideCount[(int)side];
		if (count == 0)
			return;
		var padding = _cells.Padding;
		var portAlignment = model.NodePortAlignment(node);
		var availableSpace = _cells.RectWidth(cell) - padding[cell * 4 + RrkModel.Left] - padding[cell * 4 + RrkModel.Right];
		var calculatedPortPlacementWidth = _cells.MinContentX[cell];
		var currentXPos = _cells.RectX(cell) + padding[cell * 4 + RrkModel.Left];
		var spaceBetweenPorts = _portPortSpacing;
		if ((portAlignment == PortAlignment.Distributed || portAlignment == PortAlignment.Justified) && count == 1)
		{
			calculatedPortPlacementWidth = ModifiedPortPlacementSize(portAlignment, calculatedPortPlacementWidth);
			portAlignment = PortAlignment.Center;
		}

		if (availableSpace < calculatedPortPlacementWidth)
		{
			// Mermaid does not let ports overhang, so ELK narrows the space between them.
			if (portAlignment == PortAlignment.Distributed)
			{
				spaceBetweenPorts += (availableSpace - calculatedPortPlacementWidth) / (count + 1);
				currentXPos += spaceBetweenPorts;
			}
			else
			{
				spaceBetweenPorts += (availableSpace - calculatedPortPlacementWidth) / (count - 1);
			}
		}
		else
		{
			switch (portAlignment)
			{
				case PortAlignment.Center:
					currentXPos += (availableSpace - calculatedPortPlacementWidth) / 2;
					break;
				case PortAlignment.End:
					currentXPos += availableSpace - calculatedPortPlacementWidth;
					break;
				case PortAlignment.Distributed:
					spaceBetweenPorts += JavaMath.Max(0.0, (availableSpace - calculatedPortPlacementWidth) / (count + 1));
					currentXPos += spaceBetweenPorts;
					break;
				case PortAlignment.Justified:
					spaceBetweenPorts += JavaMath.Max(0.0, (availableSpace - calculatedPortPlacementWidth) / (count - 1));
					break;
			}
		}

		var start = _sideStart[(int)side];
		for (var k = start; k < start + count; k++)
		{
			var port = _ports[k];
			_portX[k] = currentXPos + NoPortMargin;
			_portY[k] = side == PortSide.North ? -model.PortHeight[port] : 0.0;
			currentXPos += NoPortMargin + model.PortWidth[port] + NoPortMargin + spaceBetweenPorts;
		}
	}

	/// <summary><c>PortPlacementCalculator.placeVerticalFreePorts</c>.</summary>
	private void PlaceVerticalFreePorts(RrkModel model, int node, PortSide side, int cell)
	{
		var count = _sideCount[(int)side];
		if (count == 0)
			return;
		var padding = _cells.Padding;
		var portAlignment = model.NodePortAlignment(node);
		var availableSpace = _cells.RectHeight(cell) - padding[cell * 4 + RrkModel.Top] - padding[cell * 4 + RrkModel.Bottom];
		var calculatedPortPlacementHeight = _cells.MinContentY[cell];
		var currentYPos = _cells.RectY(cell) + padding[cell * 4 + RrkModel.Top];
		var spaceBetweenPorts = _portPortSpacing;
		var nodeWidth = _sizeX;
		if ((portAlignment == PortAlignment.Distributed || portAlignment == PortAlignment.Justified) && count == 1)
		{
			calculatedPortPlacementHeight = ModifiedPortPlacementSize(portAlignment, calculatedPortPlacementHeight);
			portAlignment = PortAlignment.Center;
		}

		if (availableSpace < calculatedPortPlacementHeight)
		{
			if (portAlignment == PortAlignment.Distributed)
			{
				spaceBetweenPorts += (availableSpace - calculatedPortPlacementHeight) / (count + 1);
				currentYPos += spaceBetweenPorts;
			}
			else
			{
				spaceBetweenPorts += (availableSpace - calculatedPortPlacementHeight) / (count - 1);
			}
		}
		else
		{
			switch (portAlignment)
			{
				case PortAlignment.Center:
					currentYPos += (availableSpace - calculatedPortPlacementHeight) / 2;
					break;
				case PortAlignment.End:
					currentYPos += availableSpace - calculatedPortPlacementHeight;
					break;
				case PortAlignment.Distributed:
					spaceBetweenPorts += JavaMath.Max(0.0, (availableSpace - calculatedPortPlacementHeight) / (count + 1));
					currentYPos += spaceBetweenPorts;
					break;
				case PortAlignment.Justified:
					spaceBetweenPorts += JavaMath.Max(0.0, (availableSpace - calculatedPortPlacementHeight) / (count - 1));
					break;
			}
		}

		var start = _sideStart[(int)side];
		for (var k = start; k < start + count; k++)
		{
			var port = _ports[k];
			_portX[k] = side == PortSide.West ? -model.PortWidth[port] : nodeWidth;
			_portY[k] = currentYPos + NoPortMargin;
			currentYPos += NoPortMargin + model.PortHeight[port] + NoPortMargin + spaceBetweenPorts;
		}
	}

	/// <summary>
	/// <c>HorizontalPortPlacementSizeCalculator.calculateHorizontalNodeSizeRequiredByFixedPosPorts</c>: the side's cell is
	/// as wide as the right border of its rightmost port, without the space at its start.
	/// </summary>
	private void CalculateHorizontalNodeSizeRequiredByFixedPosPorts(RrkModel model, PortSide side, int cell)
	{
		var rightmostPortBorder = 0.0;
		var start = _sideStart[(int)side];
		for (var k = start; k < start + _sideCount[(int)side]; k++)
			rightmostPortBorder = JavaMath.Max(rightmostPortBorder, _portX[k] + model.PortWidth[_ports[k]]);
		_cells.Padding[cell * 4 + RrkModel.Left] = 0;
		_cells.MinContentX[cell] = rightmostPortBorder;
	}

	/// <summary><c>VerticalPortPlacementSizeCalculator.calculateVerticalNodeSizeRequiredByFixedPosPorts</c>.</summary>
	private void CalculateVerticalNodeSizeRequiredByFixedPosPorts(RrkModel model, PortSide side, int cell)
	{
		var bottommostPortBorder = 0.0;
		var start = _sideStart[(int)side];
		for (var k = start; k < start + _sideCount[(int)side]; k++)
			bottommostPortBorder = JavaMath.Max(bottommostPortBorder, _portY[k] + model.PortHeight[_ports[k]]);
		_cells.Padding[cell * 4 + RrkModel.Top] = 0;
		_cells.MinContentY[cell] = bottommostPortBorder;
	}

	/// <summary>
	/// <c>PortPlacementCalculator.placeHorizontalFixedPosPorts</c>: each port keeps its x and stands its border offset
	/// outside the side, as <c>calculateHorizontalPortYCoordinate</c> gives it.
	/// </summary>
	private void PlaceHorizontalFixedPosPorts(RrkModel model, PortSide side)
	{
		var start = _sideStart[(int)side];
		for (var k = start; k < start + _sideCount[(int)side]; k++)
		{
			var port = _ports[k];
			_portY[k] = side == PortSide.North ? -model.PortHeight[port] - model.PortBorderOffset[port] : model.PortBorderOffset[port];
		}
	}

	/// <summary>
	/// <c>PortPlacementCalculator.placeVerticalFixedPosPorts</c>: each port keeps its y and stands its border offset
	/// outside the side, as <c>calculateVerticalPortXCoordinate</c> gives it.
	/// </summary>
	private void PlaceVerticalFixedPosPorts(RrkModel model, PortSide side)
	{
		var nodeWidth = _sizeX;
		var start = _sideStart[(int)side];
		for (var k = start; k < start + _sideCount[(int)side]; k++)
		{
			var port = _ports[k];
			_portX[k] = side == PortSide.West ? -model.PortWidth[port] - model.PortBorderOffset[port] : nodeWidth + model.PortBorderOffset[port];
		}
	}

	/// <summary><c>PortPlacementCalculator.modifiedPortPlacementSize</c>: a distributed side's size without the space at its ends.</summary>
	private double ModifiedPortPlacementSize(PortAlignment oldPortAlignment, double currentPortPlacementSize) =>
		oldPortAlignment == PortAlignment.Distributed ? currentPortPlacementSize - 2 * _portPortSpacing : currentPortPlacementSize;
}
