// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

namespace SplashTheMusical.Layout.Layered;

/// <summary>
/// S0 of <c>docs/layered-layout/design.md</c>: the children of a graph laid out on its own, grouped into the connected
/// components of the edges between them, in the order the components follow each other across the layout direction.
/// </summary>
internal static class ConnectedComponents
{
	/// <summary>
	/// The children of <paramref name="container"/> by component, each in model order. A component's place is the
	/// least model index of its leaves that no edge enters, or of all its leaves when every one has an incoming edge.
	/// An edge connects the children that hold its ends. A self loop enters no leaf.
	/// </summary>
	public static List<List<int>> Run(LayeredGraph graph, int container) => Run(graph, container, new LayeredScratch());

	/// <summary>
	/// <see cref="Run(LayeredGraph, int)"/> in the lists of <paramref name="buffers"/>, which the next call with them
	/// fills again, so a caller reads the result before it runs a stage again.
	/// </summary>
	internal static List<List<int>> Run(LayeredGraph graph, int container, LayeredScratch buffers)
	{
		var children = graph.Nodes[container].Children;
		var nodes = graph.Nodes.Count;
		var slot = LayeredScratch.Sized(ref buffers.Slot, nodes);
		for (var i = 0; i < children.Count; i++)
		{
			slot[children[i]] = i;
		}

		var parent = LayeredScratch.Sized(ref buffers.ComponentParent, children.Count);
		for (var i = 0; i < children.Count; i++)
		{
			parent[i] = i;
		}

		var entered = LayeredScratch.Cleared(ref buffers.EnteredNodes, nodes);
		for (var e = 0; e < graph.Edges.Count; e++)
		{
			var edge = graph.Edges[e];
			if (edge.Source != edge.Target)
			{
				entered[edge.Target] = true;
			}

			var a = graph.ChildOf(container, edge.Source);
			var b = graph.ChildOf(container, edge.Target);
			if (a >= 0 && b >= 0)
			{
				var (ra, rb) = (Find(parent, slot[a]), Find(parent, slot[b]));
				if (ra != rb)
				{
					parent[Math.Max(ra, rb)] = Math.Min(ra, rb);
				}
			}
		}

		// The groups in the order their roots first appear, each with its place.
		var groupOf = LayeredScratch.Sized(ref buffers.GroupOf, children.Count);
		var places = LayeredScratch.Sized(ref buffers.Places, children.Count);
		var groups = 0;
		for (var i = 0; i < children.Count; i++)
		{
			var root = Find(parent, i);
			if (root == i)
			{
				groupOf[i] = groups;
				LayeredScratch.List(buffers.Groups, groups);
				places[groups++] = (int.MaxValue, int.MaxValue);
			}

			var group = groupOf[root];
			buffers.Groups[group].Add(children[i]);
			var (source, any) = places[group];
			var stack = buffers.LeafStack;
			stack.Clear();
			stack.Add(children[i]);
			while (stack.Count > 0)
			{
				var current = stack[^1];
				stack.RemoveAt(stack.Count - 1);
				var below = graph.Nodes[current].Children;
				if (below.Count == 0)
				{
					any = Math.Min(any, current);
					if (!entered[current])
					{
						source = Math.Min(source, current);
					}
				}

				for (var c = below.Count - 1; c >= 0; c--)
				{
					stack.Add(below[c]);
				}
			}

			places[group] = (source, any);
		}

		// A stable sort by place, then by first child, as the groups' places and first children all differ.
		var order = LayeredScratch.Sized(ref buffers.GroupOrder, groups);
		for (var g = 0; g < groups; g++)
		{
			var key = Place(places[g]);
			var first = buffers.Groups[g][0];
			var j = g - 1;
			while (j >= 0 && (Place(places[order[j]]) > key || (Place(places[order[j]]) == key && buffers.Groups[order[j]][0] > first)))
			{
				order[j + 1] = order[j];
				j--;
			}

			order[j + 1] = g;
		}

		var result = buffers.Components;
		result.Clear();
		for (var g = 0; g < groups; g++)
		{
			result.Add(buffers.Groups[order[g]]);
		}

		return result;
	}

	private static int Place((int Source, int Any) place) => place.Source != int.MaxValue ? place.Source : place.Any;

	private static int Find(int[] parent, int i)
	{
		while (parent[i] != i)
		{
			parent[i] = parent[parent[i]];
			i = parent[i];
		}

		return i;
	}
}
