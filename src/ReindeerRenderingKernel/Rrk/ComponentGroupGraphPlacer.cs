// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>components.ComponentGroupGraphPlacer</c> with its <c>ComponentGroup</c>: packs the components of a graph
/// with external ports by the sides of the external ports each connects to. Each component joins the first group that
/// holds no component whose sides conflict with its own, and a group is a grid of three rows and three columns, with a
/// fourth row for components on the west and east sides and a fourth column for those on the north and south sides.
/// The groups are placed diagonally, each after the last.
/// </summary>
/// <remarks>
/// A set of sides is a mask of the bits <c>1 &lt;&lt; side</c> of <see cref="PortSide"/>. Mermaid's input gives no ports,
/// so no separate run it makes has external ports, and only a model built with external port dummies reaches this
/// placer. Mermaid sets no <c>compaction.connectedComponents</c>, so <c>ComponentsCompactor</c> does not run. ELK keeps
/// a group's components in a <c>Multimap</c> keyed by sides, whose iteration order changes only the order the nodes
/// return to the graph's layerless nodes, so they return here in the order of the components.
/// </remarks>
internal sealed class ComponentGroupGraphPlacer
{
	private const int North = 1 << (int)PortSide.North;
	private const int East = 1 << (int)PortSide.East;
	private const int South = 1 << (int)PortSide.South;
	private const int West = 1 << (int)PortSide.West;

	private const int SidesNone = 0;
	private const int SidesNorth = North;
	private const int SidesEast = East;
	private const int SidesSouth = South;
	private const int SidesWest = West;
	private const int SidesNorthSouth = North | South;
	private const int SidesEastWest = East | West;
	private const int SidesNorthWest = North | West;
	private const int SidesNorthEast = North | East;
	private const int SidesSouthWest = South | West;
	private const int SidesEastSouth = East | South;
	private const int SidesNorthEastWest = North | East | West;
	private const int SidesEastSouthWest = East | South | West;
	private const int SidesNorthSouthWest = North | South | West;
	private const int SidesNorthEastSouth = North | East | South;
	private const int SidesNorthEastSouthWest = North | East | South | West;

	/// <summary>
	/// <c>ComponentGroup.CONSTRAINTS</c> as pairs: a component with the first sides cannot join a group that holds one
	/// with the second.
	/// </summary>
	private static readonly int[] Constraints =
	[
		SidesNone, SidesNorthEastSouthWest,
		SidesWest, SidesNorthEastSouthWest,
		SidesWest, SidesNorthSouthWest,
		SidesEast, SidesNorthEastSouth,
		SidesEast, SidesNorthEastSouthWest,
		SidesNorth, SidesNorthEastSouthWest,
		SidesNorth, SidesNorthEastWest,
		SidesSouth, SidesEastSouthWest,
		SidesSouth, SidesNorthEastSouthWest,
		SidesNorthSouth, SidesEastWest,
		SidesNorthSouth, SidesNorthEastSouthWest,
		SidesNorthSouth, SidesNorthEastWest,
		SidesNorthSouth, SidesEastSouthWest,
		SidesEastWest, SidesNorthSouth,
		SidesEastWest, SidesNorthSouthWest,
		SidesEastWest, SidesNorthEastSouth,
		SidesEastWest, SidesNorthEastSouthWest,
		SidesNorthWest, SidesNorthWest,
		SidesNorthWest, SidesNorthEastWest,
		SidesNorthWest, SidesNorthSouthWest,
		SidesNorthEast, SidesNorthEast,
		SidesNorthEast, SidesNorthEastWest,
		SidesNorthEast, SidesNorthEastSouth,
		SidesSouthWest, SidesSouthWest,
		SidesSouthWest, SidesEastSouthWest,
		SidesSouthWest, SidesNorthSouthWest,
		SidesEastSouth, SidesEastSouth,
		SidesEastSouth, SidesEastSouthWest,
		SidesEastSouth, SidesNorthEastSouth,
		SidesNorthEastWest, SidesNorth,
		SidesNorthEastWest, SidesNorthSouth,
		SidesNorthEastWest, SidesNorthWest,
		SidesNorthEastWest, SidesNorthEast,
		SidesNorthEastWest, SidesNorthEastSouthWest,
		SidesNorthEastWest, SidesNorthEastWest,
		SidesNorthEastWest, SidesNorthSouthWest,
		SidesNorthEastWest, SidesNorthEastSouth,
		SidesEastSouthWest, SidesSouth,
		SidesEastSouthWest, SidesNorthSouth,
		SidesEastSouthWest, SidesSouthWest,
		SidesEastSouthWest, SidesEastSouth,
		SidesEastSouthWest, SidesEastSouthWest,
		SidesEastSouthWest, SidesNorthSouthWest,
		SidesEastSouthWest, SidesNorthEastSouth,
		SidesEastSouthWest, SidesNorthEastSouthWest,
		SidesNorthSouthWest, SidesWest,
		SidesNorthSouthWest, SidesEastWest,
		SidesNorthSouthWest, SidesNorthWest,
		SidesNorthSouthWest, SidesSouthWest,
		SidesNorthSouthWest, SidesNorthEastWest,
		SidesNorthSouthWest, SidesEastSouthWest,
		SidesNorthSouthWest, SidesNorthSouthWest,
		SidesNorthSouthWest, SidesNorthEastSouthWest,
		SidesNorthEastSouth, SidesEast,
		SidesNorthEastSouth, SidesEastWest,
		SidesNorthEastSouth, SidesNorthEast,
		SidesNorthEastSouth, SidesEastSouth,
		SidesNorthEastSouth, SidesNorthEastWest,
		SidesNorthEastSouth, SidesEastSouthWest,
		SidesNorthEastSouth, SidesNorthEastSouth,
		SidesNorthEastSouth, SidesNorthEastSouthWest,
		SidesNorthEastSouthWest, SidesNone,
		SidesNorthEastSouthWest, SidesWest,
		SidesNorthEastSouthWest, SidesEast,
		SidesNorthEastSouthWest, SidesNorth,
		SidesNorthEastSouthWest, SidesSouth,
		SidesNorthEastSouthWest, SidesNorthSouth,
		SidesNorthEastSouthWest, SidesEastWest,
		SidesNorthEastSouthWest, SidesNorthEastWest,
		SidesNorthEastSouthWest, SidesEastSouthWest,
		SidesNorthEastSouthWest, SidesNorthSouthWest,
		SidesNorthEastSouthWest, SidesNorthEastSouth,
		SidesNorthEastSouthWest, SidesNorthEastSouthWest,
	];

	/// <summary>The group of the component at each index of the list being combined.</summary>
	private int[] _groupOf = RrkScratch.NoInts;

	private int _groupCount;

	/// <summary>The size each set of sides' placement of the current group takes, indexed by the sides.</summary>
	private readonly double[] _sizeX = new double[SidesNorthEastSouthWest + 1];

	private readonly double[] _sizeY = new double[SidesNorthEastSouthWest + 1];

	private double _groupSizeX;
	private double _groupSizeY;

	/// <summary>The number of groups the last <see cref="Combine"/> made, which a test reads.</summary>
	public int GroupCount => _groupCount;

	/// <summary>The group of the component at <paramref name="index"/> of the last list combined, which a test reads.</summary>
	public int GroupOf(int index) => _groupOf[index];

	/// <summary>
	/// <c>combine</c>: places the components of the list group by group and moves them into <paramref name="target"/>,
	/// which gets their size. <paramref name="extPortConnections"/> holds each component's sides by its graph.
	/// </summary>
	public void Combine(RrkModel model, int components, int target, int[] extPortConnections)
	{
		var lists = model.Lists;
		_groupCount = 0;
		lists.Clear(model.LayerlessNodes(target));
		var count = lists.Count(components);
		if (count == 0)
		{
			model.GraphWidth[target] = 0;
			model.GraphHeight[target] = 0;
			return;
		}

		var firstComponent = lists.Get(components, 0);
		model.CopyGraphProperties(firstComponent, target);

		_groupOf = RrkScratch.GrowInts(_groupOf, count);
		for (var i = 0; i < count; i++)
			AddComponent(model, components, i, extPortConnections);

		var offsetX = 0.0;
		var offsetY = 0.0;
		var componentSpacing = model.Spacing(firstComponent, SpacingOption.ComponentComponent);
		for (var group = 0; group < _groupCount; group++)
		{
			PlaceComponents(model, components, group, componentSpacing, extPortConnections);
			for (var i = 0; i < count; i++)
			{
				if (_groupOf[i] == group)
					AbstractGraphPlacer.OffsetGraph(model, lists.Get(components, i), offsetX, offsetY);
			}

			offsetX += _groupSizeX;
			offsetY += _groupSizeY;
		}

		model.GraphWidth[target] = offsetX - componentSpacing;
		model.GraphHeight[target] = offsetY - componentSpacing;

		for (var group = 0; group < _groupCount; group++)
		{
			for (var i = 0; i < count; i++)
			{
				if (_groupOf[i] == group)
					AbstractGraphPlacer.MoveGraph(model, target, lists.Get(components, i), 0, 0);
			}
		}
	}

	/// <summary><c>addComponent</c>: the component joins the first group it can, or a new one.</summary>
	private void AddComponent(RrkModel model, int components, int index, int[] extPortConnections)
	{
		var sides = extPortConnections[model.Lists.Get(components, index)];
		for (var group = 0; group < _groupCount; group++)
		{
			if (CanAdd(model, components, index, group, sides, extPortConnections))
			{
				_groupOf[index] = group;
				return;
			}
		}

		_groupOf[index] = _groupCount;
		_groupCount++;
	}

	/// <summary><c>ComponentGroup.canAdd</c>: whether the group holds no component with sides that conflict with <paramref name="sides"/>.</summary>
	private bool CanAdd(RrkModel model, int components, int count, int group, int sides, int[] extPortConnections)
	{
		for (var c = 0; c < Constraints.Length; c += 2)
		{
			if (Constraints[c] != sides)
				continue;
			if (Holds(model, components, count, group, Constraints[c + 1], extPortConnections))
				return false;
		}

		return true;
	}

	/// <summary>Whether one of the first <paramref name="count"/> components is in the group with exactly these sides.</summary>
	private bool Holds(RrkModel model, int components, int count, int group, int sides, int[] extPortConnections)
	{
		for (var i = 0; i < count; i++)
		{
			if (_groupOf[i] == group && extPortConnections[model.Lists.Get(components, i)] == sides)
				return true;
		}

		return false;
	}

	/// <summary>
	/// <c>placeComponents</c>: places each set of sides' components of the group as if alone, then moves them to their
	/// cell of the group's grid, and leaves the group's size in <c>_groupSizeX</c> and <c>_groupSizeY</c>.
	/// </summary>
	private void PlaceComponents(RrkModel model, int components, int group, double spacing, int[] extPortConnections)
	{
		var sizeX = _sizeX;
		var sizeY = _sizeY;
		PlaceInRows(model, components, group, SidesNone, spacing, extPortConnections);
		PlaceHorizontally(model, components, group, SidesNorth, spacing, extPortConnections);
		PlaceHorizontally(model, components, group, SidesSouth, spacing, extPortConnections);
		PlaceVertically(model, components, group, SidesWest, spacing, extPortConnections);
		PlaceVertically(model, components, group, SidesEast, spacing, extPortConnections);
		PlaceHorizontally(model, components, group, SidesNorthWest, spacing, extPortConnections);
		PlaceHorizontally(model, components, group, SidesNorthEast, spacing, extPortConnections);
		PlaceHorizontally(model, components, group, SidesSouthWest, spacing, extPortConnections);
		PlaceHorizontally(model, components, group, SidesEastSouth, spacing, extPortConnections);
		PlaceVertically(model, components, group, SidesEastWest, spacing, extPortConnections);
		PlaceHorizontally(model, components, group, SidesNorthSouth, spacing, extPortConnections);
		PlaceHorizontally(model, components, group, SidesNorthEastWest, spacing, extPortConnections);
		PlaceHorizontally(model, components, group, SidesEastSouthWest, spacing, extPortConnections);
		PlaceVertically(model, components, group, SidesNorthSouthWest, spacing, extPortConnections);
		PlaceVertically(model, components, group, SidesNorthEastSouth, spacing, extPortConnections);
		PlaceHorizontally(model, components, group, SidesNorthEastSouthWest, spacing, extPortConnections);

		var colLeftWidth = Maxd(sizeX[SidesNorthWest], sizeX[SidesWest], sizeX[SidesSouthWest], sizeX[SidesNorthSouthWest]);
		var colMidWidth = Maxd(sizeX[SidesNorth], sizeX[SidesNone], sizeX[SidesSouth], sizeX[SidesNorthEastSouthWest]);
		var colNsWidth = sizeX[SidesNorthSouth];
		var colRightWidth = Maxd(sizeX[SidesNorthEast], sizeX[SidesEast], sizeX[SidesEastSouth], sizeX[SidesNorthEastSouth]);
		var rowTopHeight = Maxd(sizeY[SidesNorthWest], sizeY[SidesNorth], sizeY[SidesNorthEast], sizeY[SidesNorthEastWest]);
		var rowMidHeight = Maxd(sizeY[SidesWest], sizeY[SidesNone], sizeY[SidesEast], sizeY[SidesNorthEastSouthWest]);
		var rowWeHeight = sizeY[SidesEastWest];
		var rowBottomHeight = Maxd(sizeY[SidesSouthWest], sizeY[SidesSouth], sizeY[SidesEastSouth], sizeY[SidesEastSouthWest]);

		Offset(model, components, group, SidesNone, colLeftWidth + colNsWidth, rowTopHeight + rowWeHeight, extPortConnections);
		Offset(model, components, group, SidesNorthEastSouthWest, colLeftWidth + colNsWidth, rowTopHeight + rowWeHeight, extPortConnections);
		Offset(model, components, group, SidesNorth, colLeftWidth + colNsWidth, 0.0, extPortConnections);
		Offset(model, components, group, SidesSouth, colLeftWidth + colNsWidth, rowTopHeight + rowWeHeight + rowMidHeight, extPortConnections);
		Offset(model, components, group, SidesWest, 0.0, rowTopHeight + rowWeHeight, extPortConnections);
		Offset(model, components, group, SidesEast, colLeftWidth + colNsWidth + colMidWidth, rowTopHeight + rowWeHeight, extPortConnections);
		Offset(model, components, group, SidesNorthEast, colLeftWidth + colNsWidth + colMidWidth, 0.0, extPortConnections);
		Offset(model, components, group, SidesSouthWest, 0.0, rowTopHeight + rowWeHeight + rowMidHeight, extPortConnections);
		Offset(model, components, group, SidesEastSouth, colLeftWidth + colNsWidth + colMidWidth, rowTopHeight + rowWeHeight + rowMidHeight, extPortConnections);
		Offset(model, components, group, SidesEastWest, 0.0, rowTopHeight, extPortConnections);
		Offset(model, components, group, SidesNorthSouth, colLeftWidth, 0.0, extPortConnections);
		Offset(model, components, group, SidesEastSouthWest, 0.0, rowTopHeight + rowWeHeight + rowMidHeight, extPortConnections);
		Offset(model, components, group, SidesNorthEastSouth, colLeftWidth + colNsWidth + colMidWidth, 0.0, extPortConnections);

		_groupSizeX = Maxd(colLeftWidth + colMidWidth + colNsWidth + colRightWidth, sizeX[SidesEastWest], sizeX[SidesNorthEastWest], sizeX[SidesEastSouthWest]);
		_groupSizeY = Maxd(rowTopHeight + rowMidHeight + rowWeHeight + rowBottomHeight, sizeY[SidesNorthSouth], sizeY[SidesNorthSouthWest], sizeY[SidesNorthEastSouth]);
	}

	/// <summary><c>placeComponentsHorizontally</c>: the group's components with these sides side by side.</summary>
	private void PlaceHorizontally(RrkModel model, int components, int group, int sides, double spacing, int[] extPortConnections)
	{
		var lists = model.Lists;
		var sizeX = 0.0;
		var sizeY = 0.0;
		for (var i = 0; i < lists.Count(components); i++)
		{
			var component = lists.Get(components, i);
			if (_groupOf[i] != group || extPortConnections[component] != sides)
				continue;
			AbstractGraphPlacer.OffsetGraph(model, component, sizeX, 0.0);
			sizeX += model.GraphWidth[component] + spacing;
			sizeY = JavaMath.Max(sizeY, model.GraphHeight[component]);
		}

		if (sizeY > 0.0)
			sizeY += spacing;
		_sizeX[sides] = sizeX;
		_sizeY[sides] = sizeY;
	}

	/// <summary><c>placeComponentsVertically</c>: the group's components with these sides one below the other.</summary>
	private void PlaceVertically(RrkModel model, int components, int group, int sides, double spacing, int[] extPortConnections)
	{
		var lists = model.Lists;
		var sizeX = 0.0;
		var sizeY = 0.0;
		for (var i = 0; i < lists.Count(components); i++)
		{
			var component = lists.Get(components, i);
			if (_groupOf[i] != group || extPortConnections[component] != sides)
				continue;
			AbstractGraphPlacer.OffsetGraph(model, component, 0.0, sizeY);
			sizeY += model.GraphHeight[component] + spacing;
			sizeX = JavaMath.Max(sizeX, model.GraphWidth[component]);
		}

		if (sizeX > 0.0)
			sizeX += spacing;
		_sizeX[sides] = sizeX;
		_sizeY[sides] = sizeY;
	}

	/// <summary><c>placeComponentsInRows</c>: the group's components with these sides in rows, as <see cref="SimpleRowGraphPlacer"/> places them.</summary>
	private void PlaceInRows(RrkModel model, int components, int group, int sides, double spacing, int[] extPortConnections)
	{
		var lists = model.Lists;
		var any = false;
		var maxRowWidth = 0.0;
		var totalArea = 0.0;
		for (var i = 0; i < lists.Count(components); i++)
		{
			var component = lists.Get(components, i);
			if (_groupOf[i] != group || extPortConnections[component] != sides)
				continue;
			any = true;
			maxRowWidth = JavaMath.Max(maxRowWidth, model.GraphWidth[component]);
			totalArea += model.GraphWidth[component] * model.GraphHeight[component];
		}

		if (!any)
		{
			_sizeX[sides] = 0.0;
			_sizeY[sides] = 0.0;
			return;
		}

		maxRowWidth = JavaMath.Max(maxRowWidth, JavaMath.Sqrt(totalArea) * SimpleRowGraphPlacer.DefaultAspectRatio);

		var xpos = 0.0;
		var ypos = 0.0;
		var highestBox = 0.0;
		var broadestRow = spacing;
		for (var i = 0; i < lists.Count(components); i++)
		{
			var component = lists.Get(components, i);
			if (_groupOf[i] != group || extPortConnections[component] != sides)
				continue;
			var width = model.GraphWidth[component];
			var height = model.GraphHeight[component];
			if (xpos + width > maxRowWidth)
			{
				xpos = 0;
				ypos += highestBox + spacing;
				highestBox = 0;
			}

			AbstractGraphPlacer.OffsetGraph(model, component, xpos, ypos);
			broadestRow = JavaMath.Max(broadestRow, xpos + width);
			highestBox = JavaMath.Max(highestBox, height);
			xpos += width + spacing;
		}

		_sizeX[sides] = broadestRow + spacing;
		_sizeY[sides] = ypos + highestBox + spacing;
	}

	private void Offset(RrkModel model, int components, int group, int sides, double offsetX, double offsetY, int[] extPortConnections)
	{
		var lists = model.Lists;
		for (var i = 0; i < lists.Count(components); i++)
		{
			var component = lists.Get(components, i);
			if (_groupOf[i] == group && extPortConnections[component] == sides)
				AbstractGraphPlacer.OffsetGraph(model, component, offsetX, offsetY);
		}
	}

	/// <summary><c>ElkMath.maxd</c> of four values: the largest above <c>-Double.MAX_VALUE</c>.</summary>
	private static double Maxd(double a, double b, double c, double d)
	{
		var max = -double.MaxValue;
		if (a > max)
			max = a;
		if (b > max)
			max = b;
		if (c > max)
			max = c;
		if (d > max)
			max = d;
		return max;
	}
}
