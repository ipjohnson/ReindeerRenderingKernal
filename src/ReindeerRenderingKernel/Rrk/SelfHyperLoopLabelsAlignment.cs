// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.loops.SelfHyperLoopLabels.Alignment</c>, in its order: how a self loop's labels align on their
/// side. <see cref="Top"/> is for the east and west sides, the others for the north and south sides.
/// </summary>
internal enum SelfHyperLoopLabelsAlignment
{
	Center,
	Left,
	Right,
	Top,
}
