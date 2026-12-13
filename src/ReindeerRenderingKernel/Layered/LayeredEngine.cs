// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

using SplashTheMusical.Layout.Dagre;
using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Layout.Layered;

/// <summary>
/// The layered layout engine of <c>docs/layered-layout/design.md</c>, which reproduces the layouts mermaid.js gets from
/// ELK's layered algorithm. Each stage is a static class whose entry point reads and writes a
/// <see cref="LayeredGraph"/>: <see cref="ConnectedComponents"/> (S0), <see cref="CycleBreaking"/> (S1),
/// <see cref="Layering"/> (S2), <see cref="Ordering"/> (S3), <see cref="Ports"/> (S4), <see cref="Placement"/> (S5),
/// <see cref="Routing"/> (S6), <see cref="SelfLoops"/> (S7), <see cref="Labels"/> (S8), <see cref="Hierarchy"/> and
/// <see cref="SeparateRuns"/> (S9), and <see cref="EdgeFreePlacement"/>. A graph without edges goes to
/// <see cref="EdgeFreePlacement"/>, a flat graph through S1 to S8, and a nested graph whose every edge stays in one
/// container's run or runs from a node to a container that holds it, as <see cref="SeparateRuns.Fits"/> says, to
/// <see cref="SeparateRuns"/>. The few graphs left, with an edge across the border of a
/// <see cref="LayeredHierarchy.SeparateChildren"/> container or from a container to a node inside it, go through S1 to
/// S8 as if flat, with each edge on the leaves <see cref="LayeredGraph.LeafOf"/> gives: 2 of the recorded calls, which
/// ELK lays out otherwise. A graph with a node whose algorithm is <c>elk.box</c> goes to <see cref="RrkBoxRuns"/>, which
/// lays out each part ELK Layered lays out here.
/// </summary>
internal static class LayeredEngine
{
	/// <summary>
	/// Lays out <paramref name="input"/>. Deterministic, and holds no state between calls. The result is the same with
	/// and without <paramref name="scratch"/>.
	/// </summary>
	/// <param name="scratch">
	/// The caller's buffers, which the engine reuses, as the dagre port does, or null for new ones. One instance serves
	/// one layout at a time.
	/// </param>
	/// <param name="check">
	/// Ticked in the stages' loops, as the dagre port ticks it, so that its callback can stop the layout by throwing.
	/// Null for none.
	/// </param>
	/// <exception cref="LayeredException">The graph is one <see cref="LayeredGraph.Build"/> refuses.</exception>
	public static LayeredLayout Run(LayeredInput input, DagreScratch? scratch = null, LayoutCheck? check = null)
	{
		if (RrkBoxRuns.Applies(input))
		{
			return RrkBoxRuns.Run(input, scratch, check);
		}

		var graph = LayeredGraph.Build(input, scratch);
		var buffers = graph.Buffers;
		buffers.Check = check ?? LayoutCheck.None;
		try
		{
			if (graph.Edges.Count == 0)
			{
				EdgeFreePlacement.Run(graph);
			}
			else if (Hierarchy.IsNested(graph) && SeparateRuns.Fits(graph))
			{
				SeparateRuns.Run(graph);
			}
			else
			{
				SeparateRuns.Flat(graph);
			}

			return graph.ToLayout();
		}
		finally
		{
			buffers.Check = LayoutCheck.None;
		}
	}
}
