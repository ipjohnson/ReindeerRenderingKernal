// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.loops.routing.OrthogonalSelfLoopRouter</c>: gives each self loop of a holder its bend points
/// round the node, relative to the node, in the routing slots <see cref="RoutingSlotAssigner"/> gave its hyper loop,
/// places the loop's labels beside their slot, and widens the node's margins to hold every bend point and label.
/// </summary>
/// <remarks>
/// The slots of a side lie <c>spacing.edgeEdge</c> apart from <c>spacing.nodeSelfLoop</c> past the node's margin, with
/// room for the tallest label of a slot on the north and south sides. The positions of each side's slots are a run of
/// <c>_positions</c> from <c>_positionStart</c> of the side. ELK's <c>modifyBendPoints</c> changes nothing here, and
/// its subclasses for polyline and spline routing are not ported, because mermaid routes orthogonally.
/// </remarks>
internal sealed class OrthogonalSelfLoopRouter
{
	private const int FirstLength = 16;
	private const int Sides = 4;
	private const int Clockwise = 0;
	private const int CounterClockwise = 1;

	private readonly RrkModel _model;
	private readonly int[] _positionStart = new int[Sides];
	private double[] _positions = new double[FirstLength];
	private double _marginTop;
	private double _marginBottom;
	private double _marginLeft;
	private double _marginRight;

	public OrthogonalSelfLoopRouter(RrkScratch scratch)
	{
		_model = scratch.Model;
	}

	/// <summary>Routes every self loop of the holder and places its labels, as <c>routeSelfLoops</c>.</summary>
	public void RouteSelfLoops(int holder)
	{
		var model = _model;
		var lists = model.Lists;
		var hyperLoops = model.SelfHyperLoops;
		var node = model.SelfLoopHolders.LNode(holder);
		var graph = model.NodeGraph(node);
		var edgeEdgeDistance = model.Spacing(graph, SpacingOption.EdgeEdge);
		var edgeLabelDistance = model.Spacing(graph, SpacingOption.EdgeLabel);
		var nodeSLDistance = model.Spacing(graph, SpacingOption.NodeSelfLoop);

		_marginTop = model.NodeMargin[node * 4 + RrkModel.Top];
		_marginBottom = model.NodeMargin[node * 4 + RrkModel.Bottom];
		_marginLeft = model.NodeMargin[node * 4 + RrkModel.Left];
		_marginRight = model.NodeMargin[node * 4 + RrkModel.Right];

		ComputeRoutingSlotPositions(holder, edgeEdgeDistance, edgeLabelDistance, nodeSLDistance);

		var slLoops = model.SelfLoopHolders.SLHyperLoops(holder);
		for (var l = 0; l < lists.Count(slLoops); l++)
		{
			var slLoop = lists.Get(slLoops, l);
			var slEdges = hyperLoops.SLEdges(slLoop);
			for (var e = 0; e < lists.Count(slEdges); e++)
			{
				var slEdge = lists.Get(slEdges, e);
				var lEdge = model.SelfLoopEdges.LEdge(slEdge);
				var routingDirection = ComputeEdgeRoutingDirection(slEdge);
				var bendPoints = model.BendPoints(lEdge);
				lists.Clear(bendPoints);
				ComputeOrthogonalBendPoints(slEdge, routingDirection, bendPoints);
				for (var b = 0; b < lists.Count(bendPoints); b++)
				{
					var point = lists.Get(bendPoints, b);
					UpdateNewNodeMargins(node, model.PointX[point], model.PointY[point]);
				}
			}

			var slLabels = hyperLoops.SLLabels(slLoop);
			if (slLabels >= 0)
			{
				PlaceLabels(slLoop, slLabels, edgeLabelDistance);
				UpdateNewNodeMarginsForLabels(node, slLabels);
			}
		}

		model.NodeMargin[node * 4 + RrkModel.Top] = _marginTop;
		model.NodeMargin[node * 4 + RrkModel.Bottom] = _marginBottom;
		model.NodeMargin[node * 4 + RrkModel.Left] = _marginLeft;
		model.NodeMargin[node * 4 + RrkModel.Right] = _marginRight;
	}

	/// <summary>
	/// Clockwise or counter-clockwise: by the ports' ids on one side, by the sides' order on neighbouring sides, and by
	/// the sides the hyper loop occupies, clockwise first, on opposite sides, as <c>computeEdgeRoutingDirection</c>.
	/// </summary>
	private int ComputeEdgeRoutingDirection(int slEdge)
	{
		var model = _model;
		var slEdges = model.SelfLoopEdges;
		var sourceLPort = model.SelfLoopPorts.LPort(slEdges.SLSource(slEdge));
		var sourcePortSide = model.Side(sourceLPort);
		var targetLPort = model.SelfLoopPorts.LPort(slEdges.SLTarget(slEdge));
		var targetPortSide = model.Side(targetLPort);
		if (sourcePortSide == targetPortSide)
			return model.PortId[sourceLPort] < model.PortId[targetLPort] ? Clockwise : CounterClockwise;
		if (PortSides.Right(sourcePortSide) == targetPortSide)
			return Clockwise;
		if (PortSides.Left(sourcePortSide) == targetPortSide)
			return CounterClockwise;
		return model.SelfHyperLoops.OccupiesPortSide(slEdges.SLHyperLoop(slEdge), PortSides.Right(sourcePortSide)) ? Clockwise : CounterClockwise;
	}

	/// <summary>
	/// Sets the labels' distance from the node beside their routing slot on their side, past <c>spacing.edgeLabel</c>
	/// unless a label is inline, as <c>placeLabels</c>.
	/// </summary>
	private void PlaceLabels(int slLoop, int slLabels, double edgeLabelDistance)
	{
		var model = _model;
		var lists = model.Lists;
		var labels = model.SelfLoopLabels;
		var labelSide = labels.Side(slLabels);
		var labelPosition = Position(labelSide, model.SelfHyperLoops.RoutingSlot(slLoop, labelSide));
		var inline = false;
		var lLabels = labels.LLabels(slLabels);
		for (var i = 0; i < lists.Count(lLabels); i++)
		{
			if (model.IsInline(lists.Get(lLabels, i)))
			{
				inline = true;
				break;
			}
		}

		if (inline)
			edgeLabelDistance = 0;

		switch (labelSide)
		{
			case PortSide.North:
				labelPosition -= edgeLabelDistance + labels.SizeY[slLabels];
				labels.PositionY[slLabels] = labelPosition;
				break;
			case PortSide.South:
				labelPosition += edgeLabelDistance;
				labels.PositionY[slLabels] = labelPosition;
				break;
			case PortSide.West:
				labelPosition -= edgeLabelDistance + labels.SizeX[slLabels];
				labels.PositionX[slLabels] = labelPosition;
				break;
			case PortSide.East:
				labelPosition += edgeLabelDistance;
				labels.PositionX[slLabels] = labelPosition;
				break;
		}
	}

	/// <summary>Widens the new margins to hold the point, relative to the node, as <c>updateNewNodeMargins</c> of a bend point.</summary>
	private void UpdateNewNodeMargins(int node, double x, double y)
	{
		var model = _model;
		_marginLeft = JavaMath.Max(_marginLeft, -x);
		_marginRight = JavaMath.Max(_marginRight, x - model.NodeWidth[node]);
		_marginTop = JavaMath.Max(_marginTop, -y);
		_marginBottom = JavaMath.Max(_marginBottom, y - model.NodeHeight[node]);
	}

	/// <summary>Widens the new margins to hold the labels' box, as <c>updateNewNodeMargins</c> of the labels.</summary>
	private void UpdateNewNodeMarginsForLabels(int node, int slLabels)
	{
		var labels = _model.SelfLoopLabels;
		var x = labels.PositionX[slLabels];
		var y = labels.PositionY[slLabels];
		UpdateNewNodeMargins(node, x, y);
		x += labels.SizeX[slLabels];
		y += labels.SizeY[slLabels];
		UpdateNewNodeMargins(node, x, y);
	}

	/// <summary>
	/// The position of each routing slot of each side, away from the node, with room between the north and south slots
	/// for their tallest labels, as <c>computeRoutingSlotPositions</c>.
	/// </summary>
	private void ComputeRoutingSlotPositions(int holder, double edgeEdgeDistance, double edgeLabelDistance, double nodeSLDistance)
	{
		var holders = _model.SelfLoopHolders;
		var total = 0;
		for (var side = (int)PortSide.North; side <= (int)PortSide.West; side++)
		{
			_positionStart[side - 1] = total;
			total += holders.RoutingSlotCount(holder, (PortSide)side);
		}

		_positions = RrkScratch.GrowDoubles(_positions, total);
		Array.Fill(_positions, 0.0, 0, total);

		InitializeWithMaxLabelHeight(holder, PortSide.North);
		InitializeWithMaxLabelHeight(holder, PortSide.South);

		ComputePositions(holder, PortSide.North, edgeEdgeDistance, edgeLabelDistance, nodeSLDistance);
		ComputePositions(holder, PortSide.East, edgeEdgeDistance, edgeLabelDistance, nodeSLDistance);
		ComputePositions(holder, PortSide.South, edgeEdgeDistance, edgeLabelDistance, nodeSLDistance);
		ComputePositions(holder, PortSide.West, edgeEdgeDistance, edgeLabelDistance, nodeSLDistance);
	}

	/// <summary>Sets each slot of the side to the height of its tallest label, as <c>initializeWithMaxLabelHeight</c>.</summary>
	private void InitializeWithMaxLabelHeight(int holder, PortSide portSide)
	{
		var model = _model;
		var lists = model.Lists;
		var hyperLoops = model.SelfHyperLoops;
		var labels = model.SelfLoopLabels;
		var slLoops = model.SelfLoopHolders.SLHyperLoops(holder);
		for (var l = 0; l < lists.Count(slLoops); l++)
		{
			var slLoop = lists.Get(slLoops, l);
			var slLabels = hyperLoops.SLLabels(slLoop);
			if (slLabels >= 0 && labels.Side(slLabels) == portSide)
			{
				var index = _positionStart[(int)portSide - 1] + hyperLoops.RoutingSlot(slLoop, portSide);
				_positions[index] = JavaMath.Max(_positions[index], labels.SizeY[slLabels]);
			}
		}
	}

	/// <summary>Places the side's slots outwards from its baseline, each past the largest label of the one before, as <c>computePositions</c>.</summary>
	private void ComputePositions(int holder, PortSide portSide, double edgeEdgeDistance, double edgeLabelDistance, double nodeSelfLoopDistance)
	{
		var currPos = ComputeBaselinePosition(holder, portSide, nodeSelfLoopDistance);
		var factor = portSide == PortSide.North || portSide == PortSide.West ? -1.0 : 1.0;
		var start = _positionStart[(int)portSide - 1];
		var count = _model.SelfLoopHolders.RoutingSlotCount(holder, portSide);
		for (var slot = 0; slot < count; slot++)
		{
			var largestLabelSize = _positions[start + slot];
			if (largestLabelSize > 0)
				largestLabelSize += edgeLabelDistance;
			_positions[start + slot] = currPos;
			currPos += factor * (largestLabelSize + edgeEdgeDistance);
		}
	}

	/// <summary>The offset from the node's corner past its margin and <c>spacing.nodeSelfLoop</c> on the side, as <c>computeBaselinePosition</c>.</summary>
	private double ComputeBaselinePosition(int holder, PortSide portSide, double nodeSelfLoopDistance)
	{
		var model = _model;
		var node = model.SelfLoopHolders.LNode(holder);
		var margin = model.NodeMargin;
		switch (portSide)
		{
			case PortSide.North:
				return -margin[node * 4 + RrkModel.Top] - nodeSelfLoopDistance;
			case PortSide.East:
				return model.NodeWidth[node] + margin[node * 4 + RrkModel.Right] + nodeSelfLoopDistance;
			case PortSide.South:
				return model.NodeHeight[node] + margin[node * 4 + RrkModel.Bottom] + nodeSelfLoopDistance;
			case PortSide.West:
				return -margin[node * 4 + RrkModel.Left] - nodeSelfLoopDistance;
			default:
				return -1;
		}
	}

	private double Position(PortSide portSide, int routingSlot) => _positions[_positionStart[(int)portSide - 1] + routingSlot];

	/// <summary>The bend at the source's slot, those at the corners and the bend at the target's slot, as <c>computeOrthogonalBendPoints</c>.</summary>
	private void ComputeOrthogonalBendPoints(int slEdge, int routingDirection, int bendPoints)
	{
		var slEdges = _model.SelfLoopEdges;
		AddOuterBendPoint(slEdge, slEdges.SLSource(slEdge), bendPoints);
		AddCornerBendPoints(slEdge, routingDirection, bendPoints);
		AddOuterBendPoint(slEdge, slEdges.SLTarget(slEdge), bendPoints);
	}

	/// <summary>The point in the loop's slot on the port's side opposite the port's anchor, as <c>addOuterBendPoint</c>.</summary>
	private void AddOuterBendPoint(int slEdge, int slPort, int bendPoints)
	{
		var model = _model;
		var slLoop = model.SelfLoopEdges.SLHyperLoop(slEdge);
		var lPort = model.SelfLoopPorts.LPort(slPort);
		var portSide = model.Side(lPort);
		var position = Position(portSide, model.SelfHyperLoops.RoutingSlot(slLoop, portSide));
		var horizontal = portSide == PortSide.North || portSide == PortSide.South;
		var x = horizontal ? 0.0 : position;
		var y = horizontal ? position : 0.0;
		var anchorX = model.PortX[lPort] + model.PortAnchorX[lPort];
		var anchorY = model.PortY[lPort] + model.PortAnchorY[lPort];
		if (horizontal)
			x += anchorX;
		else
			y += anchorY;
		model.Lists.Add(bendPoints, model.AddPoint(x, y));
	}

	/// <summary>
	/// A point at each corner the loop passes from the source's side to the target's in its direction, from the slots of
	/// the two sides, moved by half the labels' size on the labels' side when the edge's labels are inline, as
	/// <c>addCornerBendPoints</c>.
	/// </summary>
	private void AddCornerBendPoints(int slEdge, int routingDirection, int bendPoints)
	{
		var model = _model;
		var slEdges = model.SelfLoopEdges;
		var hyperLoops = model.SelfHyperLoops;
		var lSourcePort = model.SelfLoopPorts.LPort(slEdges.SLSource(slEdge));
		var lTargetPort = model.SelfLoopPorts.LPort(slEdges.SLTarget(slEdge));
		var targetSide = model.Side(lTargetPort);
		if (model.Side(lSourcePort) == targetSide)
			return;

		var slLoop = slEdges.SLHyperLoop(slEdge);
		var labelSide = PortSide.Undefined;
		var labelWidth = 0.0;
		var labelHeight = 0.0;
		var inline = slEdges.IsInline(slEdge);
		var slLabels = hyperLoops.SLLabels(slLoop);
		var adjust = inline && slLabels >= 0;
		if (adjust)
		{
			labelSide = slEdges.LabelSide(slEdge);
			labelWidth = model.SelfLoopLabels.SizeX[slLabels];
			labelHeight = model.SelfLoopLabels.SizeY[slLabels];
		}

		var currPortSide = model.Side(lSourcePort);
		while (currPortSide != targetSide)
		{
			var nextPortSide = routingDirection == Clockwise ? PortSides.Right(currPortSide) : PortSides.Left(currPortSide);
			var currPosition = Position(currPortSide, hyperLoops.RoutingSlot(slLoop, currPortSide));
			var nextPosition = Position(nextPortSide, hyperLoops.RoutingSlot(slLoop, nextPortSide));
			var currHorizontal = currPortSide == PortSide.North || currPortSide == PortSide.South;
			var nextHorizontal = nextPortSide == PortSide.North || nextPortSide == PortSide.South;
			var currX = currHorizontal ? 0.0 : currPosition;
			var currY = currHorizontal ? currPosition : 0.0;
			var nextX = nextHorizontal ? 0.0 : nextPosition;
			var nextY = nextHorizontal ? nextPosition : 0.0;
			if (adjust && labelSide != PortSide.Undefined)
			{
				if (currPortSide == labelSide)
				{
					switch (labelSide)
					{
						case PortSide.North:
							currY -= labelHeight / 2;
							break;
						case PortSide.South:
							currY += labelHeight / 2;
							break;
						case PortSide.West:
							currX -= labelWidth / 2;
							break;
						case PortSide.East:
							currX += labelWidth / 2;
							break;
					}
				}
				else if (nextPortSide == labelSide)
				{
					switch (labelSide)
					{
						case PortSide.North:
							nextY -= labelHeight / 2;
							break;
						case PortSide.South:
							nextY += labelHeight / 2;
							break;
						case PortSide.West:
							nextX -= labelWidth / 2;
							break;
						case PortSide.East:
							nextX += labelWidth / 2;
							break;
					}
				}
			}

			model.Lists.Add(bendPoints, model.AddPoint(currX + nextX, currY + nextY));
			currPortSide = nextPortSide;
		}
	}
}
