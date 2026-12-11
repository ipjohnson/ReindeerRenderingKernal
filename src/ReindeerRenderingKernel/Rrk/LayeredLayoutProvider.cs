// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>LayeredLayoutProvider.layout</c>: imports one layout run of <see cref="RrkScratch.Graph"/> into the
/// scratch's model, lays it out with the driver of <see cref="ElkLayered"/> its root's hierarchy handling picks, and
/// writes the result back.
/// </summary>
internal static class LayeredLayoutProvider
{
	/// <summary>Lays out the run whose root is <paramref name="elkgraph"/> and returns its top-level graph in the model.</summary>
	public static int Layout(RrkScratch scratch, int elkgraph)
	{
		var elk = scratch.Graph;
		if (!elk.IsLayered(elkgraph))
			throw new InvalidOperationException("The run's root is laid out by another algorithm than ELK Layered.");
		var model = scratch.Model;
		model.Reset();
		var lgraph = scratch.Importer.ImportGraph(elk, model, elkgraph);
		if (elk.Hierarchy(elkgraph) == HierarchyHandling.IncludeChildren)
			scratch.Layered.DoCompoundLayout(model, lgraph);
		else
			scratch.Layered.DoLayout(model, lgraph);
		scratch.Transferrer.ApplyLayout(model, elk, lgraph);
		return lgraph;
	}
}
