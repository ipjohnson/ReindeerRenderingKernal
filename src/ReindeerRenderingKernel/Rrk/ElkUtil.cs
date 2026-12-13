// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// The parts of ELK's <c>ElkUtil</c> that run on <see cref="RrkGraph"/>: a node resized to its minimum size, and a
/// node's content moved by an offset or by its content alignment.
/// </summary>
/// <remarks>
/// Mermaid gives no ports, sets no <c>nodeSize.options</c> and no <c>nodeSize.constraints</c> with <c>PORTS</c>, and
/// gives no junction points, so the branches of ELK for them are left out.
/// </remarks>
internal static class ElkUtil
{
	/// <summary><c>ElkUtil.DEFAULT_MIN_WIDTH</c> and <c>DEFAULT_MIN_HEIGHT</c>, which are <c>float</c>s of 20.</summary>
	private const double DefaultMinimumSize = 20.0;

	/// <summary>
	/// <c>resizeNode(node)</c>: a node with size constraints takes its minimum size, and a node without keeps its size.
	/// </summary>
	public static void ResizeNode(RrkGraph elk, int node)
	{
		if (!elk.HasSizeConstraints(node))
			return;
		ResizeNodeTo(elk, node, 0.0, 0.0);
	}

	/// <summary>
	/// <c>resizeNode(node, newWidth, newHeight, movePorts, moveLabels)</c> of a node without ports: its new size is at
	/// least its minimum size, its label moves with the side it is nearest, and its size constraints become
	/// <c>SizeConstraint.fixed()</c>.
	/// </summary>
	public static void ResizeNodeTo(RrkGraph elk, int node, double newWidth, double newHeight)
	{
		var oldWidth = elk.Width[node];
		var oldHeight = elk.Height[node];

		var width = JavaMath.Max(EffectiveMinimumWidth(elk, node), newWidth);
		var height = JavaMath.Max(EffectiveMinimumHeight(elk, node), newHeight);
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

		elk.FixSize(node);
	}

	/// <summary>
	/// The x of <c>effectiveMinSizeConstraintFor</c>: the node's minimum width when its constraints hold
	/// <c>MINIMUM_SIZE</c>, 20 for one of 0 or less as <c>DEFAULT_MINIMUM_SIZE</c> puts in, and 0 otherwise.
	/// </summary>
	public static double EffectiveMinimumWidth(RrkGraph elk, int node)
	{
		if (!elk.HasMinimumSizeConstraint(node))
			return 0.0;
		var width = elk.MinimumWidth[node];
		return width <= 0 ? DefaultMinimumSize : width;
	}

	/// <summary>The y of <c>effectiveMinSizeConstraintFor</c>, as <see cref="EffectiveMinimumWidth"/>.</summary>
	public static double EffectiveMinimumHeight(RrkGraph elk, int node)
	{
		if (!elk.HasMinimumSizeConstraint(node))
			return 0.0;
		var height = elk.MinimumHeight[node];
		return height <= 0 ? DefaultMinimumSize : height;
	}

	/// <summary>
	/// <c>translate(parent, newSize, oldSize)</c>: moves the node's content by the room it gained on each side its
	/// <see cref="RrkGraph.ContentAlignmentBits"/> centres or puts it against the far side of.
	/// </summary>
	public static void TranslateAligned(RrkGraph elk, int parent, double newWidth, double newHeight, double oldWidth, double oldHeight)
	{
		var alignment = elk.ContentAlignmentBits(parent);
		var xTranslate = 0.0;
		var yTranslate = 0.0;

		if (newWidth > oldWidth)
		{
			if ((alignment & (1 << (int)ContentAlignment.HCenter)) != 0)
				xTranslate = (newWidth - oldWidth) / 2;
			else if ((alignment & (1 << (int)ContentAlignment.HRight)) != 0)
				xTranslate = newWidth - oldWidth;
		}

		if (newHeight > oldHeight)
		{
			if ((alignment & (1 << (int)ContentAlignment.VCenter)) != 0)
				yTranslate = (newHeight - oldHeight) / 2;
			else if ((alignment & (1 << (int)ContentAlignment.VBottom)) != 0)
				yTranslate = newHeight - oldHeight;
		}

		Translate(elk, parent, xTranslate, yTranslate);
	}

	/// <summary>
	/// <c>translate(parent, xoffset, yoffset)</c>: moves the node's children, and the sections and labels of the edges
	/// it contains.
	/// </summary>
	public static void Translate(RrkGraph elk, int parent, double xoffset, double yoffset)
	{
		for (var child = elk.FirstChild(parent); child >= 0; child = elk.NextSibling(child))
		{
			elk.X[child] = elk.X[child] + xoffset;
			elk.Y[child] = elk.Y[child] + yoffset;
		}

		for (var edge = elk.FirstContainedEdge(parent); edge >= 0; edge = elk.NextContainedEdge(edge))
		{
			if (elk.HasSection(edge))
			{
				var start = elk.SectionStart(edge);
				var end = start + elk.SectionPointCount(edge);
				for (var point = start; point < end; point++)
				{
					elk.PointX[point] = elk.PointX[point] + xoffset;
					elk.PointY[point] = elk.PointY[point] + yoffset;
				}
			}

			var first = elk.EdgeFirstLabel(edge);
			var last = first + elk.EdgeLabelCount(edge);
			for (var label = first; label < last; label++)
			{
				elk.LabelX[label] = elk.LabelX[label] + xoffset;
				elk.LabelY[label] = elk.LabelY[label] + yoffset;
			}
		}
	}
}
