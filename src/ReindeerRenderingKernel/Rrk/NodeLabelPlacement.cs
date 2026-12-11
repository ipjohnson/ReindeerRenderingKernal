// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>NodeLabelPlacement</c>, in its order. A node holds a set of them as the bits <c>1 &lt;&lt; placement</c> of
/// <see cref="RrkModel.NodeLabelPlacementBits"/>, and no bit is ELK's unset property.
/// </summary>
internal enum NodeLabelPlacement
{
	HLeft,
	HCenter,
	HRight,
	VTop,
	VCenter,
	VBottom,
	Inside,
	Outside,
	HPriority,
}
