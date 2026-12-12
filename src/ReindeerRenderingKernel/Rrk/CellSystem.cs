// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// The cells of ELK's <c>alg.common.nodespacing.cellsystem</c> that size one node: <c>AtomicCell</c>, <c>LabelCell</c>,
/// <c>StripContainerCell</c> and <c>GridContainerCell</c>, each a <see cref="CellKind"/> of a cell id, with ELK's
/// virtual calls as switches on the kind. A cell's padding is four values in the order of <see cref="RrkModel.Top"/>,
/// and its rectangle four in the order x, y, width, height. -1 is ELK's null cell. <see cref="Reset"/> empties the
/// cells and keeps the arrays.
/// </summary>
/// <remarks>
/// Mermaid sets no <c>nodeSize.options</c>, so no grid is tabular, every strip and grid is symmetrical, and no grid
/// has a minimum size of its centre cell or lets only that cell count. Only <c>COMPUTE_PADDING</c> reads a grid's
/// centre cell rectangle. Those parts of ELK are left out.
/// </remarks>
internal sealed class CellSystem
{
	/// <summary>The areas of <c>ContainerArea</c>: a child's place in a strip, and a row or column of a grid.</summary>
	public const int Begin = 0;
	public const int Center = 1;
	public const int End = 2;

	/// <summary><c>HorizontalLabelAlignment</c> and <c>VerticalLabelAlignment</c>, whose values share these three.</summary>
	public const int AlignBegin = 0;
	public const int AlignCenter = 1;
	public const int AlignEnd = 2;

	private const int FirstLength = 16;
	private const int Children = 9;
	private const int X = 0;
	private const int Y = 1;
	private const int Width = 2;
	private const int Height = 3;

	private int _count;
	private int[] _kind = new int[FirstLength];
	private bool[] _contributesWidth = new bool[FirstLength];
	private bool[] _contributesHeight = new bool[FirstLength];
	private bool[] _vertical = new bool[FirstLength];
	private int[] _horizontalAlignment = new int[FirstLength];
	private int[] _verticalAlignment = new int[FirstLength];
	private int[] _labelCount = new int[FirstLength];
	private double[] _gap = new double[FirstLength];
	private int[] _children = new int[FirstLength * Children];

	public double[] Padding = new double[FirstLength * 4];
	public double[] Rect = new double[FirstLength * 4];

	/// <summary>The minimum size of an atomic or label cell's content area.</summary>
	public double[] MinContentX = new double[FirstLength];

	public double[] MinContentY = new double[FirstLength];

	/// <summary>Empties the cells and keeps their arrays.</summary>
	public void Reset() => _count = 0;

	/// <summary>A new <c>AtomicCell</c>.</summary>
	public int AddAtomic() => Add(CellKind.Atomic);

	/// <summary>
	/// A new <c>LabelCell</c> with ELK's gap between its labels, aligned as its location says, stacking its labels
	/// vertically in <paramref name="horizontalLayoutMode"/> and side by side otherwise.
	/// </summary>
	public int AddLabelCell(double gap, int horizontalAlignment, int verticalAlignment, bool horizontalLayoutMode)
	{
		var cell = Add(CellKind.Label);
		_gap[cell] = gap;
		_horizontalAlignment[cell] = horizontalAlignment;
		_verticalAlignment[cell] = verticalAlignment;
		_vertical[cell] = !horizontalLayoutMode;
		return cell;
	}

	/// <summary>A new symmetrical <c>StripContainerCell</c>, <c>VERTICAL</c> or <c>HORIZONTAL</c>, without children.</summary>
	public int AddStrip(bool vertical, double gap)
	{
		var cell = Add(CellKind.Strip);
		_vertical[cell] = vertical;
		_gap[cell] = gap;
		return cell;
	}

	/// <summary>A new symmetrical <c>GridContainerCell</c> that is not tabular, without cells.</summary>
	public int AddGrid(double gap)
	{
		var cell = Add(CellKind.Grid);
		_gap[cell] = gap;
		return cell;
	}

	/// <summary>Puts <paramref name="child"/> at <paramref name="area"/> of a strip, as <c>setCell(area, cell)</c>.</summary>
	public void SetStripCell(int strip, int area, int child) => _children[strip * Children + area] = child;

	public int StripCell(int strip, int area) => _children[strip * Children + area];

	/// <summary>Puts <paramref name="child"/> in a grid's row and column, as <c>setCell(row, col, cell)</c>.</summary>
	public void SetGridCell(int grid, int row, int column, int child) => _children[grid * Children + row * 3 + column] = child;

	public int GridCell(int grid, int row, int column) => _children[grid * Children + row * 3 + column];

	public bool ContributesToMinimumWidth(int cell) => _contributesWidth[cell];

	public void SetContributesToMinimumWidth(int cell, bool contributes) => _contributesWidth[cell] = contributes;

	public bool ContributesToMinimumHeight(int cell) => _contributesHeight[cell];

	public void SetContributesToMinimumHeight(int cell, bool contributes) => _contributesHeight[cell] = contributes;

	public int LabelCount(int cell) => _labelCount[cell];

	/// <summary>A label cell's <c>setHorizontalAlignment</c>.</summary>
	public void SetHorizontalAlignment(int cell, int alignment) => _horizontalAlignment[cell] = alignment;

	/// <summary>A label cell's <c>setVerticalAlignment</c>.</summary>
	public void SetVerticalAlignment(int cell, int alignment) => _verticalAlignment[cell] = alignment;

	/// <summary>Grows a label cell's content area by a label of that size, as <c>LabelCell.addLabel</c>.</summary>
	public void AddLabel(int cell, double labelWidth, double labelHeight)
	{
		_labelCount[cell]++;
		if (!_vertical[cell])
		{
			MinContentX[cell] = JavaMath.Max(MinContentX[cell], labelWidth);
			MinContentY[cell] += labelHeight;
			if (_labelCount[cell] > 1)
				MinContentY[cell] += _gap[cell];
		}
		else
		{
			MinContentX[cell] += labelWidth;
			MinContentY[cell] = JavaMath.Max(MinContentY[cell], labelHeight);
			if (_labelCount[cell] > 1)
				MinContentX[cell] += _gap[cell];
		}
	}

	/// <summary>
	/// Places the labels of a label cell in its rectangle, as <c>LabelCell.applyLabelLayout</c>: the labels of the
	/// node's list <paramref name="labels"/> whose entry of <paramref name="cellOfLabel"/> is the cell, in their order.
	/// </summary>
	public void ApplyLabelLayout(int cell, RrkModel model, int labels, int[] cellOfLabel)
	{
		var lists = model.Lists;
		var rect = cell * 4;
		var padding = cell * 4;
		if (!_vertical[cell])
		{
			var yPos = Rect[rect + Y];
			if (_verticalAlignment[cell] == AlignCenter)
				yPos += (Rect[rect + Height] - MinContentY[cell]) / 2;
			else if (_verticalAlignment[cell] == AlignEnd)
				yPos += Rect[rect + Height] - MinContentY[cell];
			for (var i = 0; i < lists.Count(labels); i++)
			{
				if (cellOfLabel[i] != cell)
					continue;
				var label = lists.Get(labels, i);
				var labelX = 0.0;
				var labelY = yPos;
				yPos += model.LabelHeight[label] + _gap[cell];
				switch (_horizontalAlignment[cell])
				{
					case AlignBegin:
						labelX = Rect[rect + X] + Padding[padding + RrkModel.Left];
						break;
					case AlignCenter:
						labelX = Rect[rect + X] + Padding[padding + RrkModel.Left] + (Rect[rect + Width] - model.LabelWidth[label]) / 2;
						break;
					case AlignEnd:
						labelX = Rect[rect + X] + Rect[rect + Width] - Padding[padding + RrkModel.Right] - model.LabelWidth[label];
						break;
				}

				model.LabelX[label] = labelX;
				model.LabelY[label] = labelY;
			}
		}
		else
		{
			var xPos = Rect[rect + X];
			if (_horizontalAlignment[cell] == AlignCenter)
				xPos += (Rect[rect + Width] - MinContentX[cell]) / 2;
			else if (_horizontalAlignment[cell] == AlignEnd)
				xPos += Rect[rect + Width] - MinContentX[cell];
			for (var i = 0; i < lists.Count(labels); i++)
			{
				if (cellOfLabel[i] != cell)
					continue;
				var label = lists.Get(labels, i);
				var labelX = xPos;
				var labelY = 0.0;
				xPos += model.LabelWidth[label] + _gap[cell];
				switch (_verticalAlignment[cell])
				{
					case AlignBegin:
						labelY = Rect[rect + Y] + Padding[padding + RrkModel.Top];
						break;
					case AlignCenter:
						labelY = Rect[rect + Y] + Padding[padding + RrkModel.Top] + (Rect[rect + Height] - model.LabelHeight[label]) / 2;
						break;
					case AlignEnd:
						labelY = Rect[rect + Y] + Rect[rect + Height] - Padding[padding + RrkModel.Bottom] - model.LabelHeight[label];
						break;
				}

				model.LabelX[label] = labelX;
				model.LabelY[label] = labelY;
			}
		}
	}

	/// <summary>The cell's <c>getMinimumWidth</c>.</summary>
	public double MinimumWidth(int cell)
	{
		switch ((CellKind)_kind[cell])
		{
			case CellKind.Atomic or CellKind.Label:
				return MinContentX[cell] + Padding[cell * 4 + RrkModel.Left] + Padding[cell * 4 + RrkModel.Right];
			case CellKind.Strip:
				return StripMinimumWidth(cell);
			default:
				return GridMinimumWidth(cell);
		}
	}

	/// <summary>The cell's <c>getMinimumHeight</c>.</summary>
	public double MinimumHeight(int cell)
	{
		switch ((CellKind)_kind[cell])
		{
			case CellKind.Atomic or CellKind.Label:
				return MinContentY[cell] + Padding[cell * 4 + RrkModel.Top] + Padding[cell * 4 + RrkModel.Bottom];
			case CellKind.Strip:
				return StripMinimumHeight(cell);
			default:
				return GridMinimumHeight(cell);
		}
	}

	/// <summary>A container's <c>layoutChildrenHorizontally</c>, which a strip passes on to its children that are containers.</summary>
	public void LayoutChildrenHorizontally(int cell)
	{
		if ((CellKind)_kind[cell] == CellKind.Strip)
			StripLayoutChildrenHorizontally(cell);
		else
			GridLayoutChildrenHorizontally(cell);
	}

	/// <summary>A container's <c>layoutChildrenVertically</c>, which a strip passes on to its children that are containers.</summary>
	public void LayoutChildrenVertically(int cell)
	{
		if ((CellKind)_kind[cell] == CellKind.Strip)
			StripLayoutChildrenVertically(cell);
		else
			GridLayoutChildrenVertically(cell);
	}

	public double RectX(int cell) => Rect[cell * 4 + X];

	public double RectY(int cell) => Rect[cell * 4 + Y];

	public double RectWidth(int cell) => Rect[cell * 4 + Width];

	public double RectHeight(int cell) => Rect[cell * 4 + Height];

	public void SetRectX(int cell, double x) => Rect[cell * 4 + X] = x;

	public void SetRectY(int cell, double y) => Rect[cell * 4 + Y] = y;

	public void SetRectWidth(int cell, double width) => Rect[cell * 4 + Width] = width;

	public void SetRectHeight(int cell, double height) => Rect[cell * 4 + Height] = height;

	private int Add(CellKind kind)
	{
		var cell = _count;
		if (cell == _kind.Length)
		{
			_kind = RrkScratch.GrowInts(_kind, cell + 1);
			_contributesWidth = RrkScratch.GrowBools(_contributesWidth, cell + 1);
			_contributesHeight = RrkScratch.GrowBools(_contributesHeight, cell + 1);
			_vertical = RrkScratch.GrowBools(_vertical, cell + 1);
			_horizontalAlignment = RrkScratch.GrowInts(_horizontalAlignment, cell + 1);
			_verticalAlignment = RrkScratch.GrowInts(_verticalAlignment, cell + 1);
			_labelCount = RrkScratch.GrowInts(_labelCount, cell + 1);
			_gap = RrkScratch.GrowDoubles(_gap, cell + 1);
			_children = RrkScratch.GrowInts(_children, (cell + 1) * Children);
			Padding = RrkScratch.GrowDoubles(Padding, (cell + 1) * 4);
			Rect = RrkScratch.GrowDoubles(Rect, (cell + 1) * 4);
			MinContentX = RrkScratch.GrowDoubles(MinContentX, cell + 1);
			MinContentY = RrkScratch.GrowDoubles(MinContentY, cell + 1);
		}

		_kind[cell] = (int)kind;
		_contributesWidth[cell] = false;
		_contributesHeight[cell] = false;
		_vertical[cell] = false;
		_horizontalAlignment[cell] = AlignCenter;
		_verticalAlignment[cell] = AlignCenter;
		_labelCount[cell] = 0;
		_gap[cell] = 0.0;
		Array.Fill(_children, -1, cell * Children, Children);
		Array.Fill(Padding, 0.0, cell * 4, 4);
		Array.Fill(Rect, 0.0, cell * 4, 4);
		MinContentX[cell] = 0.0;
		MinContentY[cell] = 0.0;
		_count = cell + 1;
		return cell;
	}

	/// <summary><c>ContainerCell.minWidthOfCell</c>.</summary>
	private double MinWidthOfCell(int cell, bool respectContributionFlag)
	{
		if (cell < 0)
			return 0.0;
		if (respectContributionFlag && !_contributesWidth[cell])
			return 0.0;
		if ((CellKind)_kind[cell] == CellKind.Atomic && MinContentX[cell] == 0)
			return 0.0;
		return MinimumWidth(cell);
	}

	/// <summary><c>ContainerCell.minHeightOfCell</c>.</summary>
	private double MinHeightOfCell(int cell, bool respectContributionFlag)
	{
		if (cell < 0)
			return 0.0;
		if (respectContributionFlag && !_contributesHeight[cell])
			return 0.0;
		if ((CellKind)_kind[cell] == CellKind.Atomic && MinContentY[cell] == 0)
			return 0.0;
		return MinimumHeight(cell);
	}

	private void ApplyHorizontalLayout(int cell, double x, double width)
	{
		if (cell < 0)
			return;
		Rect[cell * 4 + X] = x;
		Rect[cell * 4 + Width] = width;
	}

	private void ApplyVerticalLayout(int cell, double y, double height)
	{
		if (cell < 0)
			return;
		Rect[cell * 4 + Y] = y;
		Rect[cell * 4 + Height] = height;
	}

	private bool IsContainer(int cell) => cell >= 0 && ((CellKind)_kind[cell] == CellKind.Strip || (CellKind)_kind[cell] == CellKind.Grid);

	private double StripMinimumWidth(int cell)
	{
		var children = cell * Children;
		var width = 0.0;
		if (_vertical[cell])
		{
			var found = false;
			for (var area = 0; area < 3; area++)
			{
				var child = _children[children + area];
				if (child >= 0 && _contributesWidth[child])
				{
					width = found ? JavaMath.Max(width, MinimumWidth(child)) : MinimumWidth(child);
					found = true;
				}
			}
		}
		else
		{
			var begin = MinWidthOfCell(_children[children + Begin], true);
			var center = MinWidthOfCell(_children[children + Center], true);
			var end = MinWidthOfCell(_children[children + End], true);
			begin = JavaMath.Max(begin, end);
			end = begin;
			var activeCells = 0;
			if (begin > 0)
			{
				width += begin;
				activeCells++;
			}

			if (center > 0)
			{
				width += center;
				activeCells++;
			}

			if (end > 0)
			{
				width += end;
				activeCells++;
			}

			if (activeCells > 1)
				width += _gap[cell] * (activeCells - 1);
		}

		return width > 0 ? width + Padding[cell * 4 + RrkModel.Left] + Padding[cell * 4 + RrkModel.Right] : 0.0;
	}

	private double StripMinimumHeight(int cell)
	{
		var children = cell * Children;
		var height = 0.0;
		if (_vertical[cell])
		{
			var begin = MinHeightOfCell(_children[children + Begin], true);
			var center = MinHeightOfCell(_children[children + Center], true);
			var end = MinHeightOfCell(_children[children + End], true);
			begin = JavaMath.Max(begin, end);
			end = begin;
			var activeCells = 0;
			if (begin > 0)
			{
				height += begin;
				activeCells++;
			}

			if (center > 0)
			{
				height += center;
				activeCells++;
			}

			if (end > 0)
			{
				height += end;
				activeCells++;
			}

			if (activeCells > 1)
				height += _gap[cell] * (activeCells - 1);
		}
		else
		{
			var found = false;
			for (var area = 0; area < 3; area++)
			{
				var child = _children[children + area];
				if (child >= 0 && _contributesHeight[child])
				{
					height = found ? JavaMath.Max(height, MinimumHeight(child)) : MinimumHeight(child);
					found = true;
				}
			}
		}

		return height > 0 ? height + Padding[cell * 4 + RrkModel.Top] + Padding[cell * 4 + RrkModel.Bottom] : 0.0;
	}

	private void StripLayoutChildrenHorizontally(int cell)
	{
		var children = cell * Children;
		var rect = cell * 4;
		var padding = cell * 4;
		if (_vertical[cell])
		{
			var xPos = Rect[rect + X] + Padding[padding + RrkModel.Left];
			var width = Rect[rect + Width] - Padding[padding + RrkModel.Left] - Padding[padding + RrkModel.Right];
			for (var area = 0; area < 3; area++)
				ApplyHorizontalLayout(_children[children + area], xPos, width);
		}
		else
		{
			var begin = MinWidthOfCell(_children[children + Begin], false);
			var center = MinWidthOfCell(_children[children + Center], false);
			var end = MinWidthOfCell(_children[children + End], false);
			begin = JavaMath.Max(begin, end);
			end = begin;
			ApplyHorizontalLayout(_children[children + Begin], Rect[rect + X] + Padding[padding + RrkModel.Left], begin);
			ApplyHorizontalLayout(
				_children[children + End],
				Rect[rect + X] + Rect[rect + Width] - Padding[padding + RrkModel.Right] - end,
				end);
			var freeContentAreaWidth = Rect[rect + Width] - Padding[padding + RrkModel.Left] - Padding[padding + RrkModel.Right];
			if (begin > 0)
			{
				freeContentAreaWidth -= begin + _gap[cell];
				begin += _gap[cell];
			}

			if (end > 0)
				freeContentAreaWidth -= end + _gap[cell];
			center = JavaMath.Max(center, freeContentAreaWidth);
			ApplyHorizontalLayout(
				_children[children + Center],
				Rect[rect + X] + Padding[padding + RrkModel.Left] + begin - (center - freeContentAreaWidth) / 2,
				center);
		}

		for (var area = 0; area < 3; area++)
		{
			var child = _children[children + area];
			if (IsContainer(child))
				LayoutChildrenHorizontally(child);
		}
	}

	private void StripLayoutChildrenVertically(int cell)
	{
		var children = cell * Children;
		var rect = cell * 4;
		var padding = cell * 4;
		if (_vertical[cell])
		{
			var begin = MinHeightOfCell(_children[children + Begin], false);
			var center = MinHeightOfCell(_children[children + Center], false);
			var end = MinHeightOfCell(_children[children + End], false);
			begin = JavaMath.Max(begin, end);
			end = begin;
			ApplyVerticalLayout(_children[children + Begin], Rect[rect + Y] + Padding[padding + RrkModel.Top], begin);
			ApplyVerticalLayout(
				_children[children + End],
				Rect[rect + Y] + Rect[rect + Height] - Padding[padding + RrkModel.Bottom] - end,
				end);
			var contentAreaHeight = Rect[rect + Height] - Padding[padding + RrkModel.Top] - Padding[padding + RrkModel.Bottom];
			var contentAreaFreeHeight = contentAreaHeight;
			if (begin > 0)
			{
				begin += _gap[cell];
				contentAreaFreeHeight -= begin;
			}

			if (end > 0)
				contentAreaFreeHeight -= end + _gap[cell];
			center = JavaMath.Max(center, contentAreaFreeHeight);
			ApplyVerticalLayout(
				_children[children + Center],
				Rect[rect + Y] + Padding[padding + RrkModel.Top] + begin - (center - contentAreaFreeHeight) / 2,
				center);
		}
		else
		{
			var yPos = Rect[rect + Y] + Padding[padding + RrkModel.Top];
			var height = Rect[rect + Height] - Padding[padding + RrkModel.Top] - Padding[padding + RrkModel.Bottom];
			for (var area = 0; area < 3; area++)
				ApplyVerticalLayout(_children[children + area], yPos, height);
		}

		for (var area = 0; area < 3; area++)
		{
			var child = _children[children + area];
			if (IsContainer(child))
				LayoutChildrenVertically(child);
		}
	}

	private double GridMinimumWidth(int cell)
	{
		var width = 0.0;
		for (var row = 0; row < 3; row++)
			width = JavaMath.Max(width, SumWithGaps(cell, MinWidthOfColumn(cell, Begin, row), MinWidthOfColumn(cell, Center, row), MinWidthOfColumn(cell, End, row)));
		return width > 0 ? width + Padding[cell * 4 + RrkModel.Left] + Padding[cell * 4 + RrkModel.Right] : 0.0;
	}

	private double GridMinimumHeight(int cell)
	{
		var height = SumWithGaps(cell, MinHeightOfRow(cell, Begin, true), MinHeightOfRow(cell, Center, true), MinHeightOfRow(cell, End, true));
		return height > 0 ? height + Padding[cell * 4 + RrkModel.Top] + Padding[cell * 4 + RrkModel.Bottom] : 0.0;
	}

	/// <summary>
	/// The sum of a grid's three widths or heights that are above 0, with its gap between each two, as
	/// <c>sumWithGaps</c> of the symmetrical values <c>minColumnWidths</c> and <c>minRowHeights</c> give.
	/// </summary>
	private double SumWithGaps(int cell, double begin, double center, double end)
	{
		begin = JavaMath.Max(begin, end);
		end = begin;
		var sum = 0.0;
		var activeComponents = 0;
		if (begin > 0)
		{
			sum += begin;
			activeComponents++;
		}

		if (center > 0)
		{
			sum += center;
			activeComponents++;
		}

		if (end > 0)
		{
			sum += end;
			activeComponents++;
		}

		if (activeComponents > 1)
			sum += _gap[cell] * (activeComponents - 1);
		return sum;
	}

	/// <summary><c>minWidthOfColumn</c> of one row, the contribution flags respected, as <c>getMinimumWidth</c> asks it.</summary>
	private double MinWidthOfColumn(int cell, int column, int row) => MinWidthOfCell(_children[cell * Children + row * 3 + column], true);

	private double MinHeightOfRow(int cell, int row, bool respectContributionFlag)
	{
		var maxMinHeight = 0.0;
		for (var column = 0; column < 3; column++)
			maxMinHeight = JavaMath.Max(maxMinHeight, MinHeightOfCell(_children[cell * Children + row * 3 + column], respectContributionFlag));
		return maxMinHeight;
	}

	private void GridLayoutChildrenHorizontally(int cell)
	{
		for (var row = 0; row < 3; row++)
		{
			var begin = MinWidthOfCell(_children[cell * Children + row * 3 + Begin], false);
			var center = MinWidthOfCell(_children[cell * Children + row * 3 + Center], false);
			var end = MinWidthOfCell(_children[cell * Children + row * 3 + End], false);
			begin = JavaMath.Max(begin, end);
			end = begin;
			ApplyWidthsToRow(cell, begin, center, end);
		}
	}

	/// <summary>
	/// <c>applyWidthsToRow</c>, which lays out each column in every row with the one row's widths, so the last row's
	/// widths are what the cells keep.
	/// </summary>
	private void ApplyWidthsToRow(int cell, double begin, double center, double end)
	{
		var rect = cell * 4;
		var padding = cell * 4;
		ApplyWidthToColumn(cell, Begin, Rect[rect + X] + Padding[padding + RrkModel.Left], begin);
		ApplyWidthToColumn(cell, End, Rect[rect + X] + Rect[rect + Width] - Padding[padding + RrkModel.Right] - end, end);
		var freeContentAreaWidth = Rect[rect + Width] - Padding[padding + RrkModel.Left] - Padding[padding + RrkModel.Right];
		if (begin > 0)
		{
			begin += _gap[cell];
			freeContentAreaWidth -= begin;
		}

		if (end > 0)
		{
			end += _gap[cell];
			freeContentAreaWidth -= end;
		}

		center = JavaMath.Max(center, freeContentAreaWidth);
		ApplyWidthToColumn(cell, Center, Rect[rect + X] + Padding[padding + RrkModel.Left] + begin - (center - freeContentAreaWidth) / 2, center);
	}

	private void ApplyWidthToColumn(int cell, int column, double x, double width)
	{
		for (var row = 0; row < 3; row++)
			ApplyHorizontalLayout(_children[cell * Children + row * 3 + column], x, width);
	}

	private void GridLayoutChildrenVertically(int cell)
	{
		var rect = cell * 4;
		var padding = cell * 4;
		var begin = MinHeightOfRow(cell, Begin, false);
		var center = MinHeightOfRow(cell, Center, false);
		var end = MinHeightOfRow(cell, End, false);
		begin = JavaMath.Max(begin, end);
		end = begin;
		ApplyHeightToRow(cell, Begin, Rect[rect + Y] + Padding[padding + RrkModel.Top], begin);
		ApplyHeightToRow(cell, End, Rect[rect + Y] + Rect[rect + Height] - Padding[padding + RrkModel.Bottom] - end, end);
		var freeContentAreaHeight = Rect[rect + Height] - Padding[padding + RrkModel.Top] - Padding[padding + RrkModel.Bottom];
		if (begin > 0)
		{
			begin += _gap[cell];
			freeContentAreaHeight -= begin;
		}

		if (end > 0)
		{
			end += _gap[cell];
			freeContentAreaHeight -= end;
		}

		center = JavaMath.Max(center, freeContentAreaHeight);
		ApplyHeightToRow(cell, Center, Rect[rect + Y] + Padding[padding + RrkModel.Top] + begin - (center - freeContentAreaHeight) / 2, center);
	}

	private void ApplyHeightToRow(int cell, int row, double y, double height)
	{
		for (var column = 0; column < 3; column++)
			ApplyVerticalLayout(_children[cell * Children + row * 3 + column], y, height);
	}
}
