// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

using SplashTheMusical.Layout.Dagre;
using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Layout.Layered;

/// <summary>
/// The layered layout engine, which lays out a graph as mermaid.js gets it from ELK: the port of ELK's layered
/// algorithm of <c>docs/layered-layout/elk-port-design.md</c> in the folder <c>Rrk</c>, run whole by
/// <see cref="RrkLayered.Run"/>, with a node whose algorithm is <c>elk.box</c> laid out by its
/// <see cref="BoxLayoutProvider"/>.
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
	/// Ticked in the engine's loops and between its processors, as the dagre port ticks it, so that its callback can stop
	/// the layout by throwing. Null for none.
	/// </param>
	/// <exception cref="LayeredException">
	/// The input is one <see cref="RrkLayered.Run"/> refuses, or the graph needs a part of ELK the port does not have.
	/// </exception>
	public static LayeredLayout Run(LayeredInput input, DagreScratch? scratch = null, LayoutCheck? check = null) =>
		RrkLayered.Run(input, scratch, check);
}
