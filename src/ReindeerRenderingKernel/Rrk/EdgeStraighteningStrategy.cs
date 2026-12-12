// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>EdgeStraighteningStrategy</c>, the option <c>layered.nodePlacement.bk.edgeStraightening</c>, which picks the
/// <see cref="ThresholdStrategy"/> of <see cref="BKCompactor"/>. mermaid does not set it, so ELK's default
/// <see cref="ImproveStraightness"/> holds.
/// </summary>
internal enum EdgeStraighteningStrategy
{
	None,
	ImproveStraightness,
}
