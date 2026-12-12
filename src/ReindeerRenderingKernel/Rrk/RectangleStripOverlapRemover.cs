// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>RectangleStripOverlapRemover</c> of <c>alg.common.overlaps</c> with its default strategy,
/// <c>GreedyRectangleStripOverlapRemover</c>: moves rectangles that keep their place along one axis apart along the
/// other, the rectangles being the cells of a <see cref="CellSystem"/>. Each rectangle is turned into a space where
/// overlaps are removed downwards from 0, as <c>importRectangle</c> turns it, and turned back by
/// <c>exportRectangle</c>.
/// </summary>
/// <remarks>
/// <see cref="Start"/> stands for <c>createForDirection</c> with <c>withGap</c> and <c>withStartCoordinate</c>. ELK
/// finds the overlaps with a <c>TreeSet</c> ordered by the rectangles' right borders, so a rectangle whose right border
/// equals one in the set is not added, as here.
/// </remarks>
internal sealed class RectangleStripOverlapRemover
{
	private const int FirstLength = 16;

	private readonly RrkLists _lists = new RrkLists();
	private readonly IntComparison _compareLeftRectangleBorders;
	private readonly IntComparison _compareByYCoordinate;

	private RrkScratch? _scratch;
	private CellSystem? _cells;
	private OverlapRemovalDirection _direction;
	private double _gapVertical;
	private double _startCoordinate;

	private int _count;
	private int[] _cell = new int[FirstLength];
	private double[] _x = new double[FirstLength];
	private double[] _y = new double[FirstLength];
	private double[] _width = new double[FirstLength];
	private double[] _height = new double[FirstLength];
	private int[] _overlapping = new int[FirstLength];
	private bool[] _placed = new bool[FirstLength];
	private int[] _nodes = new int[FirstLength];
	private int[] _intersecting = new int[FirstLength];

	public RectangleStripOverlapRemover()
	{
		_compareLeftRectangleBorders = CompareLeftRectangleBorders;
		_compareByYCoordinate = CompareByYCoordinate;
	}

	/// <summary>
	/// Starts a removal of the cells' overlaps in the direction, without rectangles, sorting in the scratch's array. Of the two gaps of <c>withGap</c>,
	/// the greedy strategy reads only the vertical one.
	/// </summary>
	public void Start(RrkScratch scratch, CellSystem cells, OverlapRemovalDirection direction, double verticalGap, double startCoordinate)
	{
		_scratch = scratch;
		_cells = cells;
		_direction = direction;
		_gapVertical = verticalGap;
		_startCoordinate = startCoordinate;
		_count = 0;
		_lists.Reset();
	}

	/// <summary><c>addRectangle</c>: adds the cell's rectangle, turned by <c>importRectangle</c>.</summary>
	public void AddRectangle(int cell)
	{
		var cells = _cells!;
		var node = _count;
		if (node == _cell.Length)
		{
			_cell = RrkScratch.GrowInts(_cell, node + 1);
			_x = RrkScratch.GrowDoubles(_x, node + 1);
			_y = RrkScratch.GrowDoubles(_y, node + 1);
			_width = RrkScratch.GrowDoubles(_width, node + 1);
			_height = RrkScratch.GrowDoubles(_height, node + 1);
			_overlapping = RrkScratch.GrowInts(_overlapping, node + 1);
			_placed = RrkScratch.GrowBools(_placed, node + 1);
			_nodes = RrkScratch.GrowInts(_nodes, node + 1);
			_intersecting = RrkScratch.GrowInts(_intersecting, node + 1);
		}

		_cell[node] = cell;
		if (_direction == OverlapRemovalDirection.Up || _direction == OverlapRemovalDirection.Down)
		{
			_x[node] = cells.RectX(cell);
			_y[node] = cells.RectY(cell);
			_width[node] = cells.RectWidth(cell);
			_height[node] = cells.RectHeight(cell);
		}
		else
		{
			_x[node] = cells.RectY(cell);
			_y[node] = 0.0;
			_width[node] = cells.RectHeight(cell);
			_height[node] = cells.RectWidth(cell);
		}

		_overlapping[node] = _lists.Create();
		_placed[node] = false;
		_nodes[node] = node;
		_count = node + 1;
	}

	/// <summary>
	/// <c>removeOverlaps</c>: sorts the rectangles by their left borders, finds the overlaps, places the rectangles
	/// greedily and moves the cells. Returns the size of the strip along the direction.
	/// </summary>
	public double RemoveOverlaps()
	{
		var count = _count;
		_scratch!.Sort(_nodes.AsSpan(0, count), _compareLeftRectangleBorders);
		ComputeOverlaps();
		var stripSize = RemoveOverlapsGreedily();
		for (var i = 0; i < count; i++)
			ExportRectangle(_nodes[i]);
		return stripSize;
	}

	/// <summary>
	/// <c>computeOverlaps</c>: a scan line over the left borders that drops the rectangles it has passed, by the right
	/// borders they are ordered by, and joins the new rectangle with each one left.
	/// </summary>
	private void ComputeOverlaps()
	{
		var intersectingCount = 0;
		for (var i = 0; i < _count; i++)
		{
			var currNode = _nodes[i];
			var scanlinePos = _x[currNode];
			while (intersectingCount > 0)
			{
				var first = _intersecting[0];
				if (_x[first] + _width[first] < scanlinePos)
				{
					Array.Copy(_intersecting, 1, _intersecting, 0, intersectingCount - 1);
					intersectingCount--;
				}
				else
				{
					break;
				}
			}

			for (var k = 0; k < intersectingCount; k++)
			{
				var intersectingNode = _intersecting[k];
				_lists.Add(_overlapping[intersectingNode], currNode);
				_lists.Add(_overlapping[currNode], intersectingNode);
			}

			intersectingCount = AddIntersecting(intersectingCount, currNode);
		}
	}

	/// <summary>Adds the node to the set ordered by right borders, unless one there has the same right border, as <c>TreeSet.add</c>.</summary>
	private int AddIntersecting(int count, int node)
	{
		var right = _x[node] + _width[node];
		var at = count;
		for (var k = 0; k < count; k++)
		{
			var other = _intersecting[k];
			var comparison = JavaMath.Compare(right, _x[other] + _width[other]);
			if (comparison == 0)
				return count;
			if (comparison < 0)
			{
				at = k;
				break;
			}
		}

		Array.Copy(_intersecting, at, _intersecting, at + 1, count - at);
		_intersecting[at] = node;
		return count + 1;
	}

	/// <summary>
	/// <c>GreedyRectangleStripOverlapRemover.removeOverlaps</c>: places each rectangle in left border order at the lowest
	/// y from 0 that keeps the vertical gap to every rectangle it overlaps that is placed already.
	/// </summary>
	private double RemoveOverlapsGreedily()
	{
		var verticalGap = _gapVertical;
		var stripSize = 0.0;
		for (var i = 0; i < _count; i++)
		{
			var currNode = _nodes[i];
			var yPos = 0.0;
			var overlapping = _overlapping[currNode];
			_scratch!.SortList(_lists, overlapping, _compareByYCoordinate);
			for (var k = 0; k < _lists.Count(overlapping); k++)
			{
				var overlapNode = _lists.Get(overlapping, k);
				if (_placed[overlapNode])
				{
					if (yPos < _y[overlapNode] + _height[overlapNode] + verticalGap
						&& yPos + _height[currNode] + verticalGap > _y[overlapNode])
					{
						yPos = _y[overlapNode] + _height[overlapNode] + verticalGap;
					}
				}
			}

			_y[currNode] = yPos;
			_placed[currNode] = true;
			stripSize = JavaMath.Max(stripSize, _y[currNode] + _height[currNode]);
		}

		return stripSize;
	}

	/// <summary><c>exportRectangle</c>: moves the cell by the place found for its turned rectangle.</summary>
	private void ExportRectangle(int node)
	{
		var cells = _cells!;
		var cell = _cell[node];
		switch (_direction)
		{
			case OverlapRemovalDirection.Up:
				cells.SetRectY(cell, _startCoordinate - _height[node] - _y[node]);
				break;
			case OverlapRemovalDirection.Down:
				cells.SetRectY(cell, _y[node] + _startCoordinate);
				break;
			case OverlapRemovalDirection.Left:
				cells.SetRectX(cell, _startCoordinate - _height[node] - _y[node]);
				break;
			case OverlapRemovalDirection.Right:
				cells.SetRectX(cell, _startCoordinate + _y[node]);
				break;
		}
	}

	private int CompareLeftRectangleBorders(int left, int right) => JavaMath.Compare(_x[left], _x[right]);

	private int CompareByYCoordinate(int left, int right) => JavaMath.Compare(_y[left], _y[right]);
}
