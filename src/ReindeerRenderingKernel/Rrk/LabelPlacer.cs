// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.loops.routing.LabelPlacer</c>: gives the labels of each hyper loop of a holder a side of the
/// node, an alignment on it and their position along it. <see cref="OrthogonalSelfLoopRouter"/> sets their distance
/// from the node once the routing slots are known.
/// </summary>
/// <remarks>
/// <c>placeLabels</c> applies label management first when the graph has a label manager. Mermaid sets none, so
/// <c>manageLabels</c> is not ported.
/// </remarks>
internal sealed class LabelPlacer
{
	private readonly RrkScratch _scratch;
	private readonly RrkModel _model;
	private readonly RrkLists _deferred = new RrkLists();
	private readonly IntComparison _byLeftmostPortId;
	private readonly IntComparison _byLeftmostPortIdDescending;

	public LabelPlacer(RrkScratch scratch)
	{
		_scratch = scratch;
		_model = scratch.Model;
		_byLeftmostPortId = CompareByLeftmostPortId;
		_byLeftmostPortIdDescending = CompareByLeftmostPortIdDescending;
	}

	/// <summary>Places the labels of the holder's hyper loops, as <c>placeLabels</c>.</summary>
	public void PlaceLabels(int holder)
	{
		AssignSideAndAlignment(holder);
		var model = _model;
		var lists = model.Lists;
		var loops = model.SelfLoopHolders.SLHyperLoops(holder);
		for (var l = 0; l < lists.Count(loops); l++)
		{
			var slLoop = lists.Get(loops, l);
			if (model.SelfHyperLoops.SLLabels(slLoop) >= 0)
				ComputeCoordinates(slLoop);
		}
	}

	/// <summary>
	/// Gives each loop's labels a side and alignment by the loop's type. Under <c>SEQUENCED</c> ordering the one-sided
	/// loops on the north and south sides are gathered and aligned in pairs afterwards, as <c>assignSideAndAlignment</c>.
	/// </summary>
	private void AssignSideAndAlignment(int holder)
	{
		var model = _model;
		var lists = model.Lists;
		var hyperLoops = model.SelfHyperLoops;
		_deferred.Reset();
		var northernOneSidedSLLoops = -1;
		var southernOneSidedSLLoops = -1;
		var orderingStrategy = model.NodeSelfLoopOrdering(model.SelfLoopHolders.LNode(holder));
		var sequenced = orderingStrategy == SelfLoopOrderingStrategy.Sequenced;
		if (sequenced)
		{
			northernOneSidedSLLoops = _deferred.Create();
			southernOneSidedSLLoops = _deferred.Create();
		}

		var loops = model.SelfLoopHolders.SLHyperLoops(holder);
		for (var l = 0; l < lists.Count(loops); l++)
		{
			var slLoop = lists.Get(loops, l);
			if (hyperLoops.SLLabels(slLoop) < 0)
				continue;

			switch (hyperLoops.SelfLoopTypeOf(slLoop))
			{
				case SelfLoopType.OneSide:
					var loopSide = hyperLoops.FirstOccupiedPortSide(slLoop);
					if (sequenced && loopSide == PortSide.North)
						_deferred.Add(northernOneSidedSLLoops, slLoop);
					else if (sequenced && loopSide == PortSide.South)
						_deferred.Add(southernOneSidedSLLoops, slLoop);
					else
						AssignOneSidedSimpleSideAndAlignment(slLoop, loopSide);
					break;
				case SelfLoopType.TwoSidesCorner:
					AssignTwoSidesCornerSideAndAlignment(slLoop);
					break;
				case SelfLoopType.TwoSidesOpposing or SelfLoopType.ThreeSides:
					AssignTwoSidesOpposingAndThreeSidesSideAndAlignment(slLoop);
					break;
				case SelfLoopType.FourSides:
					AssignFourSidesSideAndAlignment(slLoop);
					break;
			}
		}

		if (northernOneSidedSLLoops >= 0)
		{
			if (_deferred.Count(northernOneSidedSLLoops) > 0)
				AssignOneSidedSequencedSideAndAlignment(northernOneSidedSLLoops, PortSide.North);
			if (_deferred.Count(southernOneSidedSLLoops) > 0)
				AssignOneSidedSequencedSideAndAlignment(southernOneSidedSLLoops, PortSide.South);
		}
	}

	/// <summary>
	/// An east or west loop aligns its labels to the top of its topmost end, and a north or south one centres them, as
	/// <c>assignOneSidedSimpleSideAndAlignment</c>. The labels lose <c>edgeLabels.inline</c>.
	/// </summary>
	private void AssignOneSidedSimpleSideAndAlignment(int slLoop, PortSide loopSide)
	{
		var model = _model;
		var hyperLoops = model.SelfHyperLoops;
		ClearInline(slLoop);
		switch (loopSide)
		{
			case PortSide.East or PortSide.West:
				var topmostPort = hyperLoops.LeftmostPort(slLoop);
				var slPorts = model.SelfLoopPorts;
				if (model.PortY[slPorts.LPort(hyperLoops.RightmostPort(slLoop))] < model.PortY[slPorts.LPort(topmostPort)])
					topmostPort = hyperLoops.RightmostPort(slLoop);
				AssignLoopSideAndAlignment(slLoop, loopSide, SelfHyperLoopLabelsAlignment.Top, topmostPort);
				break;
			case PortSide.North or PortSide.South:
				AssignLoopSideAndAlignment(slLoop, loopSide, SelfHyperLoopLabelsAlignment.Center, -1);
				break;
		}
	}

	/// <summary>
	/// Sorts the loops of one side from left to right and aligns the labels of each pair from the outside in away from
	/// each other, and centres the labels of a loop left in the middle, as <c>assignOneSidedSequencedSideAndAlignment</c>.
	/// </summary>
	private void AssignOneSidedSequencedSideAndAlignment(int slLoops, PortSide portSide)
	{
		var model = _model;
		var lists = model.Lists;
		var hyperLoops = model.SelfHyperLoops;
		var holder = hyperLoops.SLHolder(_deferred.Get(slLoops, 0));
		var ports = model.Ports(model.SelfLoopHolders.LNode(holder));
		for (var i = 0; i < lists.Count(ports); i++)
			model.PortId[lists.Get(ports, i)] = i;

		_scratch.SortList(_deferred, slLoops, portSide == PortSide.North ? _byLeftmostPortId : _byLeftmostPortIdDescending);

		var leftSlLoopIdx = 0;
		var rightSlLoopIdx = _deferred.Count(slLoops) - 1;
		while (leftSlLoopIdx < rightSlLoopIdx)
		{
			var leftSlLoop = _deferred.Get(slLoops, leftSlLoopIdx);
			var rightSlLoop = _deferred.Get(slLoops, rightSlLoopIdx);
			var leftLoopAlignmentReference = portSide == PortSide.North ? hyperLoops.RightmostPort(leftSlLoop) : hyperLoops.LeftmostPort(leftSlLoop);
			var rightLoopAlignmentReference = portSide == PortSide.North ? hyperLoops.LeftmostPort(rightSlLoop) : hyperLoops.RightmostPort(rightSlLoop);
			AssignLoopSideAndAlignment(leftSlLoop, portSide, SelfHyperLoopLabelsAlignment.Right, leftLoopAlignmentReference);
			AssignLoopSideAndAlignment(rightSlLoop, portSide, SelfHyperLoopLabelsAlignment.Left, rightLoopAlignmentReference);
			leftSlLoopIdx++;
			rightSlLoopIdx--;
		}

		if (leftSlLoopIdx == rightSlLoopIdx)
			AssignLoopSideAndAlignment(_deferred.Get(slLoops, leftSlLoopIdx), portSide, SelfHyperLoopLabelsAlignment.Center, -1);
	}

	private int CompareByLeftmostPortId(int slLoop1, int slLoop2) => JavaMath.CompareInt(LeftmostPortId(slLoop1), LeftmostPortId(slLoop2));

	private int CompareByLeftmostPortIdDescending(int slLoop1, int slLoop2) => JavaMath.CompareInt(LeftmostPortId(slLoop2), LeftmostPortId(slLoop1));

	private int LeftmostPortId(int slLoop)
	{
		var model = _model;
		return model.PortId[model.SelfLoopPorts.LPort(model.SelfHyperLoops.LeftmostPort(slLoop))];
	}

	/// <summary>Aligns the labels to the end of the trunk on the north or the south side, as <c>assignTwoSidesCornerSideAndAlignment</c>.</summary>
	private void AssignTwoSidesCornerSideAndAlignment(int slLoop)
	{
		var model = _model;
		var hyperLoops = model.SelfHyperLoops;
		var slPorts = model.SelfLoopPorts;
		var leftmostPort = hyperLoops.LeftmostPort(slLoop);
		var rightmostPort = hyperLoops.RightmostPort(slLoop);
		var leftmostPortSide = model.Side(slPorts.LPort(leftmostPort));
		var rightmostPortSide = model.Side(slPorts.LPort(rightmostPort));
		ClearInline(slLoop);
		if (leftmostPortSide == PortSide.North)
			AssignLoopSideAndAlignment(slLoop, PortSide.North, SelfHyperLoopLabelsAlignment.Left, leftmostPort);
		else if (rightmostPortSide == PortSide.North)
			AssignLoopSideAndAlignment(slLoop, PortSide.North, SelfHyperLoopLabelsAlignment.Right, rightmostPort);
		else if (leftmostPortSide == PortSide.South)
			AssignLoopSideAndAlignment(slLoop, PortSide.South, SelfHyperLoopLabelsAlignment.Right, leftmostPort);
		else if (rightmostPortSide == PortSide.South)
			AssignLoopSideAndAlignment(slLoop, PortSide.South, SelfHyperLoopLabelsAlignment.Left, rightmostPort);
	}

	/// <summary>
	/// Centres the labels on a side the loop covers whole, or aligns them on the north side, or centres inline labels on
	/// the east or west side, by the side the loop does not occupy, as <c>assignTwoSidesOpposingAndThreeSidesSideAndAlignment</c>.
	/// </summary>
	private void AssignTwoSidesOpposingAndThreeSidesSideAndAlignment(int slLoop)
	{
		var model = _model;
		var hyperLoops = model.SelfHyperLoops;
		var hasInlineLabels = HasInlineLabels(slLoop);
		if (!hyperLoops.OccupiesPortSide(slLoop, PortSide.North))
		{
			AssignLoopSideAndAlignment(slLoop, PortSide.South, SelfHyperLoopLabelsAlignment.Center, -1);
		}
		else if (!hyperLoops.OccupiesPortSide(slLoop, PortSide.South))
		{
			AssignLoopSideAndAlignment(slLoop, PortSide.North, SelfHyperLoopLabelsAlignment.Center, -1);
		}
		else if (!hyperLoops.OccupiesPortSide(slLoop, PortSide.West))
		{
			AssignLoopSideAndAlignment(
				slLoop,
				hasInlineLabels ? PortSide.East : PortSide.North,
				hasInlineLabels ? SelfHyperLoopLabelsAlignment.Center : SelfHyperLoopLabelsAlignment.Left,
				hasInlineLabels ? -1 : hyperLoops.LeftmostPort(slLoop));
		}
		else if (!hyperLoops.OccupiesPortSide(slLoop, PortSide.East))
		{
			AssignLoopSideAndAlignment(
				slLoop,
				hasInlineLabels ? PortSide.West : PortSide.North,
				hasInlineLabels ? SelfHyperLoopLabelsAlignment.Center : SelfHyperLoopLabelsAlignment.Right,
				hasInlineLabels ? -1 : hyperLoops.RightmostPort(slLoop));
		}
	}

	/// <summary>
	/// Centres the labels on the south side when the loop's leftmost port is on the north side, and on the north side
	/// otherwise, as <c>assignFourSidesSideAndAlignment</c>, which reads the leftmost port's side for its rightmost too.
	/// </summary>
	private void AssignFourSidesSideAndAlignment(int slLoop)
	{
		var model = _model;
		var hyperLoops = model.SelfHyperLoops;
		var leftmostPortSide = model.Side(model.SelfLoopPorts.LPort(hyperLoops.LeftmostPort(slLoop)));
		var rightmostPortSide = model.Side(model.SelfLoopPorts.LPort(hyperLoops.LeftmostPort(slLoop)));
		ClearInline(slLoop);
		if (leftmostPortSide == PortSide.North || rightmostPortSide == PortSide.North)
			AssignLoopSideAndAlignment(slLoop, PortSide.South, SelfHyperLoopLabelsAlignment.Center, -1);
		else
			AssignLoopSideAndAlignment(slLoop, PortSide.North, SelfHyperLoopLabelsAlignment.Center, -1);
	}

	/// <summary>Gives the loop's labels the side, alignment and reference port, as <c>assignSideAndAlignment</c> of a loop.</summary>
	private void AssignLoopSideAndAlignment(int slLoop, PortSide side, SelfHyperLoopLabelsAlignment alignment, int alignmentReference)
	{
		var model = _model;
		var slLabels = model.SelfHyperLoops.SLLabels(slLoop);
		var labels = model.SelfLoopLabels;
		labels.SetSide(slLabels, side);
		labels.SetAlignment(slLabels, alignment);
		labels.SetAlignmentReferenceSLPort(slLabels, alignmentReference);
	}

	/// <summary>Takes <c>edgeLabels.inline</c> off the loop's labels, as ELK sets it to null, which reads as its default, false.</summary>
	private void ClearInline(int slLoop)
	{
		var model = _model;
		var lists = model.Lists;
		var labels = model.SelfLoopLabels.LLabels(model.SelfHyperLoops.SLLabels(slLoop));
		for (var i = 0; i < lists.Count(labels); i++)
			model.SetInline(lists.Get(labels, i), false);
	}

	private bool HasInlineLabels(int slLoop)
	{
		var model = _model;
		var lists = model.Lists;
		var labels = model.SelfLoopLabels.LLabels(model.SelfHyperLoops.SLLabels(slLoop));
		for (var i = 0; i < lists.Count(labels); i++)
		{
			if (model.IsInline(lists.Get(labels, i)))
				return true;
		}

		return false;
	}

	/// <summary>Sets the labels' position along their side from their alignment, as <c>computeCoordinates</c>.</summary>
	private void ComputeCoordinates(int slLoop)
	{
		var model = _model;
		var labels = model.SelfLoopLabels;
		var slLabels = model.SelfHyperLoops.SLLabels(slLoop);
		var alignRef = labels.AlignmentReferenceSLPort(slLabels);
		var lPort = alignRef >= 0 ? model.SelfLoopPorts.LPort(alignRef) : -1;
		switch (labels.Alignment(slLabels))
		{
			case SelfHyperLoopLabelsAlignment.Center:
				var node = model.SelfLoopHolders.LNode(model.SelfHyperLoops.SLHolder(slLoop));
				labels.PositionX[slLabels] = (model.NodeWidth[node] - labels.SizeX[slLabels]) / 2;
				break;
			case SelfHyperLoopLabelsAlignment.Left:
				labels.PositionX[slLabels] = model.PortX[lPort] + model.PortAnchorX[lPort];
				break;
			case SelfHyperLoopLabelsAlignment.Right:
				labels.PositionX[slLabels] = model.PortX[lPort] + model.PortAnchorX[lPort] - labels.SizeX[slLabels];
				break;
			case SelfHyperLoopLabelsAlignment.Top:
				labels.PositionY[slLabels] = model.PortY[lPort] + model.PortAnchorY[lPort];
				break;
		}
	}
}
