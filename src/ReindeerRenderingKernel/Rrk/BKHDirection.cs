// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>BKAlignedLayout.HDirection</c>: whether a layout of <see cref="BKNodePlacer"/> walks the layers from the
/// first to the right or from the last to the left. <see cref="None"/> is ELK's null, the balanced layout's.
/// </summary>
internal enum BKHDirection
{
	Right,
	Left,
	None,
}
