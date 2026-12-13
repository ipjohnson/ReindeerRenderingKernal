// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>LayerSweepCrossingMinimizer.CrossMinType</c>: the heuristic a layer sweep orders with. P3 sweeps with the
/// barycenter heuristic and the processor <see cref="LayoutProcessor.TwoSidedGreedySwitch"/> with the two-sided greedy
/// switch. Mermaid's options choose neither <c>ONE_SIDED_GREEDY_SWITCH</c> nor <c>MEDIAN</c>, which are not ported.
/// </summary>
internal enum CrossMinType
{
	Barycenter,
	TwoSidedGreedySwitch,
}
