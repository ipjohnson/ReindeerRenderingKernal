// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>components.SimpleRowGraphPlacer</c>: packs the components of a separate run, the smaller area first, into
/// rows no wider than the widest component or the square root of their total area times the aspect ratio, and moves
/// their nodes back into the run's graph.
/// </summary>
/// <remarks>
/// Mermaid sets no <c>priority</c>, no <c>considerModelOrder.components</c>, no <c>aspectRatio</c> and no
/// <c>compaction.connectedComponents</c>, so every component's priority is 0, the sort compares areas alone, the aspect
/// ratio is ELK Layered's default and <c>ComponentsCompactor</c> does not run.
/// </remarks>
internal sealed class SimpleRowGraphPlacer
{
	/// <summary>ELK Layered's default of <c>aspectRatio</c>, the <c>float</c> <c>1.6f</c>, which elkjs keeps as this double.</summary>
	public const double DefaultAspectRatio = 1.600000023841858;

	private readonly RrkScratch _scratch;
	private readonly IntComparison _compare;
	private RrkModel _model;

	public SimpleRowGraphPlacer(RrkScratch scratch)
	{
		_scratch = scratch;
		_model = scratch.Model;
		_compare = Compare;
	}

	/// <summary><c>combine</c>: places the components of the list and moves them into <paramref name="target"/>, which gets their size.</summary>
	public void Combine(RrkModel model, int components, int target)
	{
		var lists = model.Lists;
		var count = lists.Count(components);
		if (count == 1)
		{
			var source = lists.Get(components, 0);
			if (source != target)
			{
				lists.Clear(model.LayerlessNodes(target));
				AbstractGraphPlacer.MoveGraph(model, target, source, 0, 0);
				model.CopyGraphProperties(source, target);
				model.GraphWidth[target] = model.GraphWidth[source];
				model.GraphHeight[target] = model.GraphHeight[source];
			}

			return;
		}

		if (count == 0)
		{
			lists.Clear(model.LayerlessNodes(target));
			model.GraphWidth[target] = 0;
			model.GraphHeight[target] = 0;
			return;
		}

		_model = model;
		_scratch.SortList(lists, components, _compare);

		var firstComponent = lists.Get(components, 0);
		lists.Clear(model.LayerlessNodes(target));
		model.CopyGraphProperties(firstComponent, target);

		var maxRowWidth = 0.0;
		var totalArea = 0.0;
		for (var i = 0; i < count; i++)
		{
			var graph = lists.Get(components, i);
			maxRowWidth = JavaMath.Max(maxRowWidth, model.GraphWidth[graph]);
			totalArea += model.GraphWidth[graph] * model.GraphHeight[graph];
		}

		maxRowWidth = JavaMath.Max(maxRowWidth, JavaMath.Sqrt(totalArea) * DefaultAspectRatio);
		var componentSpacing = model.Spacing(target, SpacingOption.ComponentComponent);

		PlaceComponents(model, components, target, maxRowWidth, componentSpacing);

		for (var i = 0; i < count; i++)
			AbstractGraphPlacer.MoveGraph(model, target, lists.Get(components, i), 0, 0);
	}

	/// <summary><c>placeComponents</c>: the components in rows bounded by <paramref name="maxRowWidth"/>, each offset by its own offset, which is then reset.</summary>
	private static void PlaceComponents(RrkModel model, int components, int target, double maxRowWidth, double componentSpacing)
	{
		var lists = model.Lists;
		var xpos = 0.0;
		var ypos = 0.0;
		var highestBox = 0.0;
		var broadestRow = componentSpacing;
		for (var i = 0; i < lists.Count(components); i++)
		{
			var graph = lists.Get(components, i);
			var width = model.GraphWidth[graph];
			var height = model.GraphHeight[graph];
			if (xpos + width > maxRowWidth)
			{
				xpos = 0;
				ypos += highestBox + componentSpacing;
				highestBox = 0;
			}

			AbstractGraphPlacer.OffsetGraph(model, graph, xpos + model.GraphOffsetX[graph], ypos + model.GraphOffsetY[graph]);
			model.GraphOffsetX[graph] = 0;
			model.GraphOffsetY[graph] = 0;
			broadestRow = JavaMath.Max(broadestRow, xpos + width);
			highestBox = JavaMath.Max(highestBox, height);
			xpos += width + componentSpacing;
		}

		model.GraphWidth[target] = broadestRow;
		model.GraphHeight[target] = ypos + highestBox;
	}

	/// <summary><c>sortComponents</c>' comparator with every priority 0: the smaller area first.</summary>
	private int Compare(int graph1, int graph2)
	{
		var model = _model;
		var size1 = model.GraphWidth[graph1] * model.GraphHeight[graph1];
		var size2 = model.GraphWidth[graph2] * model.GraphHeight[graph2];
		return JavaMath.Compare(size1, size2);
	}
}
