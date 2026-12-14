// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace ReindeerRenderingKernel;

/// <summary>
/// The buffers a caller that lays out many graphs passes to each <see cref="RrkLayout.Layout(ElkNode, RrkBuffers?, RrkCheck?)"/>:
/// the engine's arrays, and the collections that index the graph. One instance serves one layout at a time on one
/// thread. A layout gives the same result with a new instance as with one used before.
/// </summary>
public sealed class RrkBuffers
{
	internal readonly RrkGraphBuilder Builder = new RrkGraphBuilder();

	/// <summary>The graph's nodes at their indices in <see cref="Builder"/>.</summary>
	internal readonly List<ElkNode> Nodes = [];

	/// <summary>The graph's edges at their indices in <see cref="Builder"/>.</summary>
	internal readonly List<ElkEdge> Edges = [];

	/// <summary>Each node's index in <see cref="Builder"/> by its id.</summary>
	internal readonly Dictionary<string, int> Index = new(StringComparer.Ordinal);

	internal readonly HashSet<string> EdgeIds = new(StringComparer.Ordinal);

	/// <summary>The nodes the reader has yet to add, so that a deep tree takes no deep stack.</summary>
	internal readonly Stack<(ElkNode Node, int Parent)> Pending = new();

	internal RrkScratch Scratch => Builder.Scratch;

	/// <summary>Lets go of the last graph's objects, and keeps the collections' room and the engine's arrays.</summary>
	public void Release()
	{
		Builder.Clear();
		Nodes.Clear();
		Edges.Clear();
		Index.Clear();
		EdgeIds.Clear();
		Pending.Clear();
	}
}
