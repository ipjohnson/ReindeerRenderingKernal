// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>FixedAlignment</c>, the option <c>layered.nodePlacement.bk.fixedAlignment</c>: one of the four layouts of
/// <see cref="BKNodePlacer"/> alone, or all four and their balanced combination.
/// </summary>
internal enum FixedAlignment
{
	None,
	LeftUp,
	RightUp,
	LeftDown,
	RightDown,
	Balanced,
}
