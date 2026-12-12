// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>p5edges.orthogonal.direction.WestToEastRoutingStrategy</c> with what it takes from
/// <c>BaseRoutingDirectionStrategy</c>: edges leave the east side of the left layer and enter the west side of the
/// right one, a segment's coordinates are the ports' y, and its routing slot gives the x of its vertical part.
/// </summary>
/// <remarks>
/// <c>addJunctionPointIfNecessary</c> is left out. It marks a bend inside a segment that joins more than two ports, and
/// mermaid's input gives no port more than one edge, so none of its segments does.
/// </remarks>
internal static class WestToEastRoutingStrategy
{
	public const PortSide SourcePortSide = PortSide.East;

	public const PortSide TargetPortSide = PortSide.West;

	/// <summary>The port's y in its graph, as <c>getPortPositionOnHyperNode</c>.</summary>
	public static double PortPositionOnHyperNode(RrkModel model, int port) =>
		model.NodeY[model.PortNode(port)] + model.PortY[port] + model.PortAnchorY[port];

	/// <summary>
	/// Adds the bend points of each edge that leaves a port of the segment and does not run straight: two at the
	/// segment's x, and two more where the segment was split, at its partner's x, as <c>calculateBendPoints</c>. A
	/// segment a split made is routed with its partner.
	/// </summary>
	public static void CalculateBendPoints(RrkModel model, HyperEdgeSegments segments, int segment, double startPos, double edgeSpacing)
	{
		if (segments.IsDummy(segment))
			return;
		var lists = model.Lists;
		var segmentX = startPos + segments.RoutingSlot(segment) * edgeSpacing;
		var ports = segments.Ports(segment);
		for (var p = 0; p < segments.Lists.Count(ports); p++)
		{
			var port = segments.Lists.Get(ports, p);
			var sourceY = model.AbsoluteAnchorY(port);
			var outgoing = model.Outgoing(port);
			for (var e = 0; e < lists.Count(outgoing); e++)
			{
				var edge = lists.Get(outgoing, e);
				if (model.IsSelfLoop(edge))
					continue;
				var targetY = model.AbsoluteAnchorY(model.Target(edge));
				if (JavaMath.Abs(sourceY - targetY) > OrthogonalRoutingGenerator.Tolerance)
				{
					var currentX = segmentX;
					AddBend(model, edge, currentX, sourceY);
					var splitPartner = segments.SplitPartner(segment);
					if (splitPartner >= 0)
					{
						var splitY = segments.ValueAt(segments.IncomingCoordinates(splitPartner), 0);
						AddBend(model, edge, currentX, splitY);
						currentX = startPos + segments.RoutingSlot(splitPartner) * edgeSpacing;
						AddBend(model, edge, currentX, splitY);
					}

					AddBend(model, edge, currentX, targetY);
				}
			}
		}
	}

	private static void AddBend(RrkModel model, int edge, double x, double y) =>
		model.Lists.Add(model.BendPoints(edge), model.AddPoint(x, y));
}
