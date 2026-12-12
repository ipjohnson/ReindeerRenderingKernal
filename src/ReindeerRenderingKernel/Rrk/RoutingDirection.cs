// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>p5edges.orthogonal.direction.RoutingDirection</c>: the direction <see cref="OrthogonalRoutingGenerator"/>
/// routes in, which is not a graph's <see cref="Direction"/> and has no east to west.
/// </summary>
internal enum RoutingDirection
{
	WestToEast,
	NorthToSouth,
	SouthToNorth,
}
