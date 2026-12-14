// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>RectangleStripOverlapRemover.OverlapRemovalDirection</c>, in its order: the way rectangles move to remove
/// their overlaps. <see cref="Up"/> and <see cref="Down"/> remove horizontal overlaps, <see cref="Left"/> and
/// <see cref="Right"/> vertical ones.
/// </summary>
internal enum OverlapRemovalDirection
{
	Up,
	Down,
	Left,
	Right,
}
