// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>p5edges.orthogonal.direction.NorthToSouthRoutingStrategy</c>: edges leave the south side of the upper layer
/// and enter the north side of the lower one, a segment's coordinates are the ports' x, and its routing slot gives the
/// y of its horizontal part, counted down from the start.
/// </summary>
internal static class NorthToSouthRoutingStrategy
{
	public const PortSide SourcePortSide = PortSide.South;

	public const PortSide TargetPortSide = PortSide.North;

	/// <summary>The port's x in its graph, as <c>getPortPositionOnHyperNode</c>.</summary>
	public static double PortPositionOnHyperNode(RrkModel model, int port) =>
		model.NodeX[model.PortNode(port)] + model.PortX[port] + model.PortAnchorX[port];

	/// <summary>
	/// Adds the bend points of each edge that leaves a port of the segment and does not run straight: two at the
	/// segment's y, and two more where the segment was split, at its partner's y, as <c>calculateBendPoints</c>.
	/// </summary>
	public static void CalculateBendPoints(RrkModel model, HyperEdgeSegments segments, int segment, double startPos, double edgeSpacing)
	{
		if (segments.IsDummy(segment))
			return;
		var lists = model.Lists;
		var segmentY = startPos + segments.RoutingSlot(segment) * edgeSpacing;
		var ports = segments.Ports(segment);
		for (var p = 0; p < segments.Lists.Count(ports); p++)
		{
			var port = segments.Lists.Get(ports, p);
			var sourceX = model.AbsoluteAnchorX(port);
			var outgoing = model.Outgoing(port);
			for (var e = 0; e < lists.Count(outgoing); e++)
			{
				var edge = lists.Get(outgoing, e);
				if (model.IsSelfLoop(edge))
					continue;
				var targetX = model.AbsoluteAnchorX(model.Target(edge));
				if (JavaMath.Abs(sourceX - targetX) > OrthogonalRoutingGenerator.Tolerance)
				{
					var currentY = segmentY;
					BaseRoutingDirectionStrategy.AddBend(model, edge, sourceX, currentY);
					var splitPartner = segments.SplitPartner(segment);
					if (splitPartner >= 0)
					{
						var splitX = segments.ValueAt(segments.IncomingCoordinates(splitPartner), 0);
						BaseRoutingDirectionStrategy.AddBend(model, edge, splitX, currentY);
						currentY = startPos + segments.RoutingSlot(splitPartner) * edgeSpacing;
						BaseRoutingDirectionStrategy.AddBend(model, edge, splitX, currentY);
					}

					BaseRoutingDirectionStrategy.AddBend(model, edge, targetX, currentY);
				}
			}
		}
	}
}
