// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>BoxLayoutProvider</c> in its packing mode <c>SIMPLE</c>, the default, which mermaid keeps: the
/// <c>placeBoxes</c> path. It sorts a node's children from the smallest to the largest area and fills rows of a width
/// that gives about the node's aspect ratio, then resizes the node round them. It routes no edge.
/// </summary>
/// <remarks>
/// Mermaid sets no <c>priority</c> and no <c>interactive</c>, so every child's priority is 0 and the sort compares
/// areas alone. The grouping modes of <c>placeBoxesGrouping</c> are left out.
/// </remarks>
internal sealed class BoxLayoutProvider
{
	/// <summary><c>DEF_ASPECT_RATIO</c>, which stands in for an aspect ratio of 0 or less.</summary>
	private const double DefAspectRatio = 1.3;

	/// <summary>The box algorithm's default of <c>aspectRatio</c>, the <c>float</c> <c>1.3f</c>, which elkjs keeps as this double.</summary>
	private const double DefaultAspectRatio = 1.2999999523162842;

	/// <summary>The box algorithm's default of <c>spacing.nodeNode</c>.</summary>
	private const double DefaultNodeSpacing = 15.0;

	/// <summary>The box algorithm's default of <c>padding</c> on each side.</summary>
	private const double DefaultPadding = 15.0;

	private readonly RrkScratch _scratch;
	private readonly IntComparison _compare;
	private RrkGraph _elk;
	private int[] _boxes = RrkScratch.NoInts;
	private int[] _rowIndices = RrkScratch.NoInts;
	private double[] _rowHeights = RrkScratch.NoDoubles;
	private int _rowIndexCount;
	private int _rowHeightCount;

	/// <summary>The bounding box <see cref="PlaceSortedBoxes"/> gives the parent.</summary>
	private double _parentWidth;

	private double _parentHeight;

	public BoxLayoutProvider(RrkScratch scratch)
	{
		_scratch = scratch;
		_elk = scratch.Graph;
		_compare = Compare;
	}

	/// <summary>
	/// <c>layout</c>: places the children of <paramref name="layoutNode"/> of <see cref="RrkScratch.Graph"/> relative to
	/// it and gives it the size round them.
	/// </summary>
	public void Layout(int layoutNode)
	{
		var elk = _scratch.Graph;
		_elk = elk;
		var objSpacing = elk.HasSpacing(layoutNode, SpacingOption.NodeNode) ? elk.Spacing(layoutNode, SpacingOption.NodeNode) : DefaultNodeSpacing;
		var expandNodes = elk.ExpandsNodes(layoutNode);
		PlaceBoxes(layoutNode, objSpacing, expandNodes);
	}

	/// <summary><c>placeBoxes(parentNode, ...)</c>: sorts the children, places them and resizes the parent round them.</summary>
	private void PlaceBoxes(int parentNode, double objSpacing, bool expandNodes)
	{
		var elk = _elk;
		var count = Sort(parentNode);
		var minWidth = ElkUtil.EffectiveMinimumWidth(elk, parentNode);
		var minHeight = ElkUtil.EffectiveMinimumHeight(elk, parentNode);

		var aspectRatio = elk.HasAspectRatio(parentNode) ? elk.AspectRatio(parentNode) : DefaultAspectRatio;
		if (aspectRatio <= 0)
			aspectRatio = DefAspectRatio;

		var top = DefaultPadding;
		var left = DefaultPadding;
		var bottom = DefaultPadding;
		var right = DefaultPadding;
		if (elk.HasPadding(parentNode))
		{
			top = elk.Padding[parentNode * 4 + RrkModel.Top];
			left = elk.Padding[parentNode * 4 + RrkModel.Left];
			bottom = elk.Padding[parentNode * 4 + RrkModel.Bottom];
			right = elk.Padding[parentNode * 4 + RrkModel.Right];
		}

		PlaceSortedBoxes(count, objSpacing, top, left, bottom, right, minWidth, minHeight, expandNodes, aspectRatio);
		ElkUtil.ResizeNodeTo(elk, parentNode, _parentWidth, _parentHeight);
	}

	/// <summary><c>sort</c>: the parent's children in <c>_boxes</c>, the smaller area first, and their number.</summary>
	private int Sort(int parentNode)
	{
		var elk = _elk;
		var count = 0;
		for (var child = elk.FirstChild(parentNode); child >= 0; child = elk.NextSibling(child))
		{
			_boxes = RrkScratch.GrowInts(_boxes, count + 1);
			_boxes[count] = child;
			count++;
		}

		_scratch.Sort(_boxes.AsSpan(0, count), _compare);
		return count;
	}

	private int Compare(int child1, int child2)
	{
		var size1 = _elk.Width[child1] * _elk.Height[child1];
		var size2 = _elk.Width[child2] * _elk.Height[child2];
		return JavaMath.Compare(size1, size2);
	}

	/// <summary>
	/// <c>placeBoxes(sortedBoxes, ...)</c>: places the first <paramref name="count"/> boxes of <c>_boxes</c> in rows and
	/// leaves the bounding box in <c>_parentWidth</c> and <c>_parentHeight</c>.
	/// </summary>
	private void PlaceSortedBoxes(
		int count,
		double minSpacing,
		double top,
		double left,
		double bottom,
		double right,
		double minTotalWidth,
		double minTotalHeight,
		bool expandNodes,
		double aspectRatio)
	{
		var elk = _elk;

		// The maximal row width from the widest box and the total area.
		var maxRowWidth = 0.0;
		var totalArea = 0.0;
		for (var i = 0; i < count; i++)
		{
			var box = _boxes[i];
			ElkUtil.ResizeNode(elk, box);
			maxRowWidth = JavaMath.Max(maxRowWidth, elk.Width[box]);
			totalArea += elk.Width[box] * elk.Height[box];
		}

		var mean = totalArea / count;
		var stddev = AreaStdDev(count, mean);

		totalArea += count * stddev;
		totalArea += JavaMath.Sqrt(totalArea) * (bottom + top);
		totalArea += JavaMath.Sqrt(totalArea) * right;

		maxRowWidth = JavaMath.Max(maxRowWidth, JavaMath.Sqrt(totalArea * aspectRatio)) + left;

		var xpos = left;
		var ypos = top;
		var highestBox = 0.0;
		var broadestRow = left + right;
		_rowIndexCount = 0;
		_rowHeightCount = 0;
		AddRowIndex(0);
		for (var i = 0; i < count; i++)
		{
			var box = _boxes[i];
			var width = elk.Width[box];
			var height = elk.Height[box];
			if (xpos + width > maxRowWidth)
			{
				if (expandNodes)
				{
					AddRowHeight(highestBox);
					AddRowIndex(i);
				}

				xpos = left;
				ypos += highestBox + minSpacing;
				highestBox = 0.0;
				broadestRow = JavaMath.Max(broadestRow, left + right + width);
			}

			elk.X[box] = xpos;
			elk.Y[box] = ypos;
			broadestRow = JavaMath.Max(broadestRow, xpos + width + right);
			highestBox = JavaMath.Max(highestBox, height);
			xpos += width + minSpacing;
		}

		broadestRow = JavaMath.Max(broadestRow, minTotalWidth);
		var totalHeight = ypos + highestBox + bottom;
		if (totalHeight < minTotalHeight)
		{
			highestBox += minTotalHeight - totalHeight;
			totalHeight = minTotalHeight;
		}

		if (expandNodes)
		{
			xpos = left;
			AddRowIndex(count);
			AddRowHeight(highestBox);
			var nextRow = 0;
			var nextRowIndex = _rowIndices[nextRow];
			nextRow++;
			var nextHeight = 0;
			var rowHeight = 0.0;
			for (var i = 0; i < count; i++)
			{
				if (i == nextRowIndex)
				{
					xpos = left;
					rowHeight = _rowHeights[nextHeight];
					nextHeight++;
					nextRowIndex = _rowIndices[nextRow];
					nextRow++;
				}

				var box = _boxes[i];
				var oldHeight = elk.Height[box];
				elk.Height[box] = rowHeight;
				var newHeight = rowHeight;
				if (i + 1 == nextRowIndex)
				{
					var newWidth = broadestRow - xpos - right;
					var oldWidth = elk.Width[box];
					elk.Width[box] = newWidth;
					ElkUtil.TranslateAligned(elk, box, newWidth, newHeight, oldWidth, oldHeight);
				}

				xpos += elk.Width[box] + minSpacing;
			}
		}

		_parentWidth = broadestRow;
		_parentHeight = totalHeight;
	}

	/// <summary>
	/// <c>areaStdDev</c>, the sample standard deviation of the boxes' areas. <c>Math.pow(d, 2)</c> is <c>d * d</c>, as
	/// fdlibm's <c>pow</c> returns for an exponent of 2.
	/// </summary>
	private double AreaStdDev(int count, double mean)
	{
		var variance = 0.0;
		for (var i = 0; i < count; i++)
		{
			var box = _boxes[i];
			var deviation = _elk.Width[box] * _elk.Height[box] - mean;
			variance += deviation * deviation;
		}

		return JavaMath.Sqrt(variance / (count - 1));
	}

	private void AddRowIndex(int index)
	{
		_rowIndices = RrkScratch.GrowInts(_rowIndices, _rowIndexCount + 1);
		_rowIndices[_rowIndexCount] = index;
		_rowIndexCount++;
	}

	private void AddRowHeight(double height)
	{
		_rowHeights = RrkScratch.GrowDoubles(_rowHeights, _rowHeightCount + 1);
		_rowHeights[_rowHeightCount] = height;
		_rowHeightCount++;
	}
}
