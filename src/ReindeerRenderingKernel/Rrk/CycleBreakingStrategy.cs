// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace ReindeerRenderingKernel;

/// <summary>
/// ELK's <c>CycleBreakingStrategy</c>, the option <c>layered.cycleBreaking.strategy</c>, of the values RRK has:
/// <see cref="GreedyCycleBreaker"/>, ELK's default, or <see cref="DepthFirstCycleBreaker"/>, which mermaid sets.
/// </summary>
public enum CycleBreakingStrategy
{
	Greedy,
	DepthFirst,
}
