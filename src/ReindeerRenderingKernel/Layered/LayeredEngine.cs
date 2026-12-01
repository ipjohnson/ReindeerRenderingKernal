using SplashTheMusical.Layout.Dagre;

namespace SplashTheMusical.Layout.Layered;

/// <summary>
/// The layered layout engine of <c>docs/layered-layout/design.md</c>, which reproduces the layouts mermaid.js gets from
/// ELK's layered algorithm. Each stage is a static class whose entry point reads and writes a
/// <see cref="LayeredGraph"/>: <see cref="ConnectedComponents"/> (S0), <see cref="CycleBreaking"/> (S1),
/// <see cref="Layering"/> (S2), <see cref="Ordering"/> (S3), <see cref="Ports"/> (S4), <see cref="Placement"/> (S5),
/// <see cref="Routing"/> (S6), <see cref="SelfLoops"/> (S7), <see cref="Labels"/> (S8) and <see cref="EdgeFreePlacement"/> so far.
/// The rollout steps of the design add the stages a graph with edges still needs: nested graphs and their assembly.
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
	/// <exception cref="LayeredException">
	/// The graph is one <see cref="LayeredGraph.Build"/> refuses, or it has an edge, which no stage lays out yet.
	/// </exception>
	public static LayeredLayout Run(LayeredInput input, DagreScratch? scratch = null)
	{
		var graph = LayeredGraph.Build(input, scratch);
		if (graph.Edges.Count > 0)
		{
			throw new LayeredException($"The engine does not lay out edges yet, and the graph has {graph.Edges.Count}.");
		}

		EdgeFreePlacement.Run(graph);
		return graph.ToLayout();
	}
}
