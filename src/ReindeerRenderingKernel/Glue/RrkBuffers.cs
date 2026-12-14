// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Layout.Dagre;
using SplashTheMusical.Layout.Layered;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// The new engine's buffers in a <see cref="DagreScratch"/>'s engine slot: its <see cref="RrkScratch"/>, and the input's
/// nodes and their index that <see cref="RrkLayered.Run"/> fills.
/// </summary>
internal sealed class RrkBuffers : IEngineScratch
{
	public readonly RrkScratch Scratch = new RrkScratch();

	/// <summary>The input's nodes at their ids in <see cref="RrkScratch.Graph"/>.</summary>
	public readonly List<LayeredNode> Nodes = [];

	/// <summary>Each node's id in <see cref="RrkScratch.Graph"/> by its id in the input.</summary>
	public readonly Dictionary<string, int> Index = new(StringComparer.Ordinal);

	/// <summary>The nodes <see cref="RrkLayered.Fill(RrkGraph, LayeredInput, List{LayeredNode}, Dictionary{string, int}, Stack{ValueTuple{LayeredNode, int}})"/> has yet to add.</summary>
	public readonly Stack<(LayeredNode Node, int Parent)> Pending = new();

	public long Size => Nodes.Capacity + Index.EnsureCapacity(0) + Pending.EnsureCapacity(0);

	public bool HoldsNoGraph => Nodes.Count == 0;

	public void Release()
	{
		Nodes.Clear();
		Index.Clear();
		Pending.Clear();
	}
}

internal static class RrkBuffersExtensions
{
	extension(DagreScratch scratch)
	{
		/// <summary>The new engine's buffers, made when a layout first asks, or null for an instance that keeps nothing or whose slot holds another engine's.</summary>
		public RrkBuffers? Rrk => scratch.Engine(static () => new RrkBuffers());
	}
}
