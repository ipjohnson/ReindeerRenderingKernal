// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>BKAlignedLayout.VDirection</c>: whether a layout of <see cref="BKNodePlacer"/> walks each layer from its
/// first node down or from its last node up. <see cref="None"/> is ELK's null, the balanced layout's.
/// </summary>
internal enum BKVDirection
{
	Down,
	Up,
	None,
}
