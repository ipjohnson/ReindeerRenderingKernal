// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>p5edges.orthogonal.direction.BaseRoutingDirectionStrategy</c>: the methods
/// <see cref="OrthogonalRoutingGenerator"/> calls on the strategy of its <see cref="RoutingDirection"/>, as
/// <c>forRoutingDirection</c> picks it.
/// </summary>
/// <remarks>
/// <c>addJunctionPointIfNecessary</c> is left out. It marks a bend inside a segment that joins more than two ports, and
/// mermaid's input gives no port more than one edge, so none of its segments does.
/// </remarks>
internal static class BaseRoutingDirectionStrategy
{
	/// <summary>The port's coordinate on the segment's axis, as <c>getPortPositionOnHyperNode</c>.</summary>
	public static double PortPositionOnHyperNode(RoutingDirection direction, RrkModel model, int port) => direction switch
	{
		RoutingDirection.WestToEast => WestToEastRoutingStrategy.PortPositionOnHyperNode(model, port),
		RoutingDirection.NorthToSouth => NorthToSouthRoutingStrategy.PortPositionOnHyperNode(model, port),
		_ => SouthToNorthRoutingStrategy.PortPositionOnHyperNode(model, port),
	};

	/// <summary>The side of the source layer's ports the edges leave, as <c>getSourcePortSide</c>.</summary>
	public static PortSide SourcePortSide(RoutingDirection direction) => direction switch
	{
		RoutingDirection.WestToEast => WestToEastRoutingStrategy.SourcePortSide,
		RoutingDirection.NorthToSouth => NorthToSouthRoutingStrategy.SourcePortSide,
		_ => SouthToNorthRoutingStrategy.SourcePortSide,
	};

	/// <summary>The side of the target layer's ports the edges enter, as <c>getTargetPortSide</c>.</summary>
	public static PortSide TargetPortSide(RoutingDirection direction) => direction switch
	{
		RoutingDirection.WestToEast => WestToEastRoutingStrategy.TargetPortSide,
		RoutingDirection.NorthToSouth => NorthToSouthRoutingStrategy.TargetPortSide,
		_ => SouthToNorthRoutingStrategy.TargetPortSide,
	};

	/// <summary>Adds the bend points of the edges that leave the segment's ports, as <c>calculateBendPoints</c>.</summary>
	public static void CalculateBendPoints(RoutingDirection direction, RrkModel model, HyperEdgeSegments segments, int segment, double startPos, double edgeSpacing)
	{
		switch (direction)
		{
			case RoutingDirection.WestToEast:
				WestToEastRoutingStrategy.CalculateBendPoints(model, segments, segment, startPos, edgeSpacing);
				break;
			case RoutingDirection.NorthToSouth:
				NorthToSouthRoutingStrategy.CalculateBendPoints(model, segments, segment, startPos, edgeSpacing);
				break;
			default:
				SouthToNorthRoutingStrategy.CalculateBendPoints(model, segments, segment, startPos, edgeSpacing);
				break;
		}
	}

	public static void AddBend(RrkModel model, int edge, double x, double y) =>
		model.Lists.Add(model.BendPoints(edge), model.AddPoint(x, y));
}
