// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace ReindeerRenderingKernel;

/// <summary>
/// The buffers a caller that lays out many graphs passes to each <see cref="RrkLayered.Run"/>: the engine's
/// <see cref="RrkScratch"/>, and the input's nodes and their index that the run fills. One instance serves one layout at
/// a time on one thread. A layout gives the same result with a new instance as with one used before.
/// </summary>
internal sealed class RrkBuffers
{
	public readonly RrkScratch Scratch = new RrkScratch();

	/// <summary>The input's nodes at their ids in <see cref="RrkScratch.Graph"/>.</summary>
	public readonly List<LayeredNode> Nodes = [];

	/// <summary>Each node's id in <see cref="RrkScratch.Graph"/> by its id in the input.</summary>
	public readonly Dictionary<string, int> Index = new(StringComparer.Ordinal);

	/// <summary>The nodes <see cref="RrkLayered.Fill(RrkGraph, LayeredInput, List{LayeredNode}, Dictionary{string, int}, Stack{ValueTuple{LayeredNode, int}})"/> has yet to add.</summary>
	public readonly Stack<(LayeredNode Node, int Parent)> Pending = new();

	/// <summary>Lets go of the last input's nodes, and keeps the collections' room and <see cref="Scratch"/>'s arrays.</summary>
	public void Release()
	{
		Nodes.Clear();
		Index.Clear();
		Pending.Clear();
	}
}
