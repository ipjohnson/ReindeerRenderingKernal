// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

namespace SplashTheMusical.Layout.Layered;

/// <summary>
/// S3 of <c>docs/layered-layout/design.md</c>: the order of the vertices of each layer, by the layer sweeps of the
/// barycenter method of Sugiyama, Tagawa and Toda (1981). A long edge gets a dummy vertex in each layer it crosses.
/// Each layer starts in model order, the dummies after the leaves in edge order. Down and up sweeps alternate, and each
/// sorts a layer by the barycenter of its vertices' neighbours in the layer before. A vertex without neighbours there
/// keeps its index as its key. In a down sweep, equal keys put such a vertex first, then go in the model order of the
/// edges that join the vertices to the layer before, an edge with the same ends as an earlier one in that one's place,
/// then in model order. An up sweep leaves such a vertex in its slot,
/// sorts the others into the other slots, and keeps the layer's order on equal keys. Of the start order and the order
/// after each sweep, the last with the fewest crossings, counted by the bilayer method of Barth, Jünger and Mutzel
/// (2004), is kept. One run starts with a down sweep. When it ends with crossings, a second one breaks the down sweeps'
/// ties of edge order the other way, and wins with fewer crossings. A run that starts with an up sweep wins only with
/// fewer crossings than both. A link to a node whose edges end on nodes inside it, as <see cref="SeparateRuns"/> gives
/// them in <see cref="LayeredGraphEdge.SourceOffset"/> and <see cref="LayeredGraphEdge.TargetOffset"/>, counts the
/// place of the end's port on the node. Each component of <see cref="ConnectedComponents"/> is ordered on its own,
/// and the components follow each other in each layer in its order, but in a container's run the components that hold
/// a port are one, as ELK puts <c>Browse</c> before <c>Checkout</c>, both entered from <c>Customer</c>, in the
/// container <c>ordering</c> of <c>usecase/docs-usecase-023</c>. In a graph without
/// <see cref="LayeredGraph.ModelOrder"/>, an up sweep breaks ties in the reverse of model order. The rules are tuned
/// on the recordings, as <c>docs/layered-layout/design.md</c> records under S3.
/// </summary>
internal static class Ordering
{
	/// <summary>The sweeps of each run.</summary>
	public const int Sweeps = 8;

	/// <summary>
	/// Fills <see cref="LayeredGraph.Dummies"/> and <see cref="LayeredGraph.Layers"/>, and sets the order of every leaf
	/// and dummy, from the <see cref="LayeredGraphNode.Layer"/> of each leaf and the edges of
	/// <see cref="CycleBreaking.Ranked"/> from <see cref="LayeredGraphEdge.From"/> to <see cref="LayeredGraphEdge.To"/>.
	/// An edge whose ends are in one layer takes no part.
	/// </summary>
	/// <param name="ports">
	/// For the spikes of S9 in <c>docs/layered-layout/design.md</c>, the order of the graph's ports, or null. With
	/// <see cref="PortOrder.Ranks"/>, a component's first layer of <see cref="LayeredPort.In"/> ports and last layer of
	/// <see cref="LayeredPort.Out"/> ports start in the order of their ranks, and keep it through the sweeps when
	/// <see cref="PortOrder.Keep"/> says so. With <see cref="PortOrder.CountPorts"/>, the sweeps count crossings at the
	/// place of each link's port on a node with fixed ends.
	/// </param>
	/// <exception cref="LayeredException">An edge enters a layer before the one it leaves, so the layering has not run.</exception>
	public static void Run(LayeredGraph graph, PortOrder? ports = null)
	{
		var buffers = graph.Buffers;
		graph.Dummies.Clear();
		var nodes = graph.Nodes.Count;
		var height = 0;
		var ported = false;
		for (var node = 0; node < nodes; node++)
		{
			if (graph.IsLeaf(node))
			{
				height = Math.Max(height, graph.Nodes[node].Layer + 1);
				ported |= graph.Nodes[node].Port != LayeredPort.None;
			}
		}

		for (var e = 0; e < graph.Edges.Count; e++)
		{
			var edge = graph.Edges[e];
			edge.Dummies.Clear();
			if (!Chained(graph, edge))
			{
				continue;
			}

			var (from, to) = (graph.Nodes[edge.From].Layer, graph.Nodes[edge.To].Layer);
			for (var layer = from + 1; layer < to; layer++)
			{
				edge.Dummies.Add(nodes + graph.Dummies.Count);
				graph.Dummies.Add(new LayeredDummy(edge, layer));
			}
		}

		var vertices = nodes + graph.Dummies.Count;
		var up = LayeredScratch.Adjacency(ref buffers.OrderUp, vertices);
		var down = LayeredScratch.Adjacency(ref buffers.OrderDown, vertices);
		var linkUp = LayeredScratch.Sized(ref buffers.OrderLinkUp, vertices);
		Array.Fill(linkUp, int.MaxValue, 0, vertices);
		var used = 0;
		var anyFixed = false;
		for (var e = 0; e < graph.Edges.Count && !anyFixed; e++)
		{
			anyFixed = graph.Edges[e].SourceOffset is not null || graph.Edges[e].TargetOffset is not null;
		}

		var ends = anyFixed ? buffers.OrderEnds : null;
		ends?.Clear();
		for (var e = 0; e < graph.Edges.Count; e++)
		{
			var edge = graph.Edges[e];
			if (!Chained(graph, edge))
			{
				continue;
			}

			var tie = edge.Dummies.Count > 0 ? FirstParallel(graph, down[edge.From], edge.To, linkUp, e) : e;
			var (fromOffset, toOffset) = edge.Reversed ? (edge.TargetOffset, edge.SourceOffset) : (edge.SourceOffset, edge.TargetOffset);
			var previous = edge.From;
			for (var i = 0; i <= edge.Dummies.Count; i++)
			{
				var next = i < edge.Dummies.Count ? edge.Dummies[i] : edge.To;
				var below = LayeredScratch.Adjacent(down, previous, buffers.AdjacencyLists, ref used);
				below.Add(next);
				var above = LayeredScratch.Adjacent(up, next, buffers.AdjacencyLists, ref used);
				above.Add(previous);
				if (ends is not null && i == 0)
				{
					ends.Add(new EndLink(next, true, above.Count - 1, edge.From, fromOffset));
				}

				if (ends is not null && i == edge.Dummies.Count)
				{
					ends.Add(new EndLink(previous, false, below.Count - 1, edge.To, toOffset));
				}

				linkUp[next] = Math.Min(linkUp[next], tie);
				previous = next;
			}
		}

		var offsets = ends is null ? null : Offsets(buffers, up, down, nodes, vertices);

		var components = ConnectedComponents.Run(graph, LayeredGraph.Root, buffers);
		if (ported)
		{
			JoinPorted(graph, components);
		}

		var componentOf = LayeredScratch.Cleared(ref buffers.ComponentOf, vertices);
		for (var k = 0; k < components.Count; k++)
		{
			foreach (var child in components[k])
			{
				componentOf[child] = k;
			}
		}

		// The layers of component k are the lists k * height to k * height + height - 1.
		var lists = buffers.OrderLayers;
		for (var i = 0; i < components.Count * height; i++)
		{
			LayeredScratch.List(lists, i);
		}

		for (var node = 1; node < nodes; node++)
		{
			var parent = graph.Nodes[node].Parent;
			componentOf[node] = parent == LayeredGraph.Root ? componentOf[node] : componentOf[parent];
			if (graph.IsLeaf(node))
			{
				lists[(componentOf[node] * height) + graph.Nodes[node].Layer].Add(node);
			}
		}

		for (var d = 0; d < graph.Dummies.Count; d++)
		{
			var dummy = graph.Dummies[d];
			componentOf[nodes + d] = componentOf[dummy.Edge.From];
			lists[(componentOf[nodes + d] * height) + dummy.Layer].Add(nodes + d);
		}

		var position = LayeredScratch.Sized(ref buffers.OrderPosition, vertices);
		for (var layer = 0; layer < height; layer++)
		{
			if (layer < graph.Layers.Count)
			{
				graph.Layers[layer].Clear();
			}
			else
			{
				graph.Layers.Add([]);
			}
		}

		graph.Layers.RemoveRange(height, graph.Layers.Count - height);
		var view = buffers.OrderView;
		for (var k = 0; k < components.Count; k++)
		{
			view.Clear();
			for (var layer = 0; layer < height; layer++)
			{
				view.Add(lists[(k * height) + layer]);
			}

			var (fixedFirst, fixedLast) = ports is not { Ranks: { } ranks } given ? (false, false)
				: (Ranked(graph, view[0], LayeredPort.In, ranks) && given.Keep, Ranked(graph, view[^1], LayeredPort.Out, ranks) && given.Keep);
			Sweep(
				view,
				up,
				down,
				position,
				fixedFirst,
				fixedLast,
				offsets: offsets,
				reversedFrom: graph.ModelOrder ? int.MaxValue : nodes,
				linkUp: graph.ModelOrder ? linkUp : null,
				buffers: buffers,
				countPorts: ports?.CountPorts ?? false);
			for (var layer = 0; layer < height; layer++)
			{
				graph.Layers[layer].AddRange(view[layer]);
			}
		}

		view.Clear();
		foreach (var layer in graph.Layers)
		{
			for (var i = 0; i < layer.Count; i++)
			{
				if (layer[i] < nodes)
				{
					graph.Nodes[layer[i]].Order = i;
				}
				else
				{
					graph.Dummies[layer[i] - nodes].Order = i;
				}
			}
		}
	}

	/// <summary>
	/// Joins the components of a container's run that hold a port into the first of them, because ELK orders them with
	/// the nodes outside the container, which join them. In <c>usecase/docs-usecase-023</c>, <c>Browse</c> comes before
	/// <c>Checkout</c>, both entered from <c>Customer</c>, though <c>Checkout</c>'s port comes first. A component
	/// without a port stays apart, as the lone note <c>note2</c> of
	/// <c>class/e2e-class-diagram-nightly-check-should-add-notes-in-namespaces</c> is the node spacing from the note
	/// beside it. When no edge joins two children, the components go in the children's model order instead, as
	/// <c>LayeredSeparateTests</c> holds for the container of <c>usecase/parser-usecase-019</c>.
	/// </summary>
	private static void JoinPorted(LayeredGraph graph, List<List<int>> components)
	{
		var own = false;
		for (var e = 0; e < graph.Edges.Count && !own; e++)
		{
			own = graph.Nodes[graph.Edges[e].Source].Port == LayeredPort.None && graph.Nodes[graph.Edges[e].Target].Port == LayeredPort.None;
		}

		if (!own)
		{
			// Each component holds one child, and the components go in the children's model order, which SeparateRuns
			// gives by their edges' outside ends.
			for (var k = 1; k < components.Count; k++)
			{
				var component = components[k];
				var j = k - 1;
				while (j >= 0 && Child(graph, components[j]) > Child(graph, component))
				{
					components[j + 1] = components[j];
					j--;
				}

				components[j + 1] = component;
			}

			return;
		}

		var first = -1;
		for (var k = 0; k < components.Count; k++)
		{
			var hasPort = false;
			foreach (var child in components[k])
			{
				hasPort |= graph.Nodes[child].Port != LayeredPort.None;
			}

			if (!hasPort)
			{
				continue;
			}

			if (first < 0)
			{
				first = k;
				continue;
			}

			components[first].AddRange(components[k]);
			components.RemoveAt(k);
			k--;
		}
	}

	/// <summary>
	/// Whether every vertex of <paramref name="layer"/> is a port of side <paramref name="side"/>, and if so sorts them by
	/// <paramref name="ranks"/>, stably, a NaN rank last.
	/// </summary>
	private static bool Ranked(LayeredGraph graph, List<int> layer, LayeredPort side, double[] ranks)
	{
		if (layer.Count == 0)
		{
			return false;
		}

		foreach (var vertex in layer)
		{
			if (vertex >= graph.Nodes.Count || graph.Nodes[vertex].Port != side)
			{
				return false;
			}
		}

		for (var i = 1; i < layer.Count; i++)
		{
			var vertex = layer[i];
			var j = i - 1;
			while (j >= 0 && Key(layer[j]) > Key(vertex))
			{
				layer[j + 1] = layer[j];
				j--;
			}

			layer[j + 1] = vertex;
		}

		return true;

		double Key(int vertex) => double.IsNaN(ranks[vertex]) ? double.PositiveInfinity : ranks[vertex];
	}

	/// <summary>The least node of the component that is not a port, or <see cref="int.MaxValue"/> for none.</summary>
	private static int Child(LayeredGraph graph, List<int> component)
	{
		var least = int.MaxValue;
		foreach (var node in component)
		{
			if (graph.Nodes[node].Port == LayeredPort.None)
			{
				least = Math.Min(least, node);
			}
		}

		return least;
	}

	/// <summary>
	/// The edge order in which a long edge from a node to <paramref name="to"/> breaks a down sweep's ties: that of the
	/// first earlier edge with the same ends, else <paramref name="edge"/>. ELK keeps the dummies of
	/// <c>handshake --> closed</c> and the reversed <c>closed --> handshake</c> before <c>peered</c> in
	/// <c>state/gh-automerge-automerge-repo-swift-1</c>, though <c>handshake --> peered</c> comes between them.
	/// </summary>
	/// <param name="below">The links down from the edge's upper end so far, where the earlier edges' first dummies are.</param>
	private static int FirstParallel(LayeredGraph graph, List<int>? below, int to, int[] linkUp, int edge)
	{
		if (below is null)
		{
			return edge;
		}

		var nodes = graph.Nodes.Count;
		foreach (var vertex in below)
		{
			if (vertex >= nodes && graph.Dummies[vertex - nodes].Edge.To == to)
			{
				return linkUp[vertex];
			}
		}

		return edge;
	}

	/// <summary>Whether the edge joins two layers: it is ranked and its ends are in different layers.</summary>
	/// <exception cref="LayeredException">The edge enters a layer before the one it leaves.</exception>
	private static bool Chained(LayeredGraph graph, LayeredGraphEdge edge)
	{
		if (!CycleBreaking.Ranked(edge))
		{
			return false;
		}

		var (from, to) = (graph.Nodes[edge.From].Layer, graph.Nodes[edge.To].Layer);
		if (to < from)
		{
			throw new LayeredException($"The edge '{edge.Id}' enters layer {to} from layer {from}, so the leaves were not layered.");
		}

		return to != from;
	}

	/// <summary>
	/// What <see cref="Run"/> does with a run's ports: a rank for each node, a NaN rank last, or null for none; whether
	/// the sweeps keep the ranked order; and whether they count crossings at each port.
	/// </summary>
	internal readonly record struct PortOrder(double[]? Ranks, bool Keep, bool CountPorts = false);

	/// <summary>
	/// The link of an edge's end to the node <see cref="End"/>: the <see cref="Link"/>th entry of the up or down list of
	/// <see cref="Vertex"/>. <see cref="Offset"/> is the end's fixed offset, or null when the edge ends on the node itself.
	/// </summary>
	internal readonly record struct EndLink(int Vertex, bool Up, int Link, int End, double? Offset);

	/// <summary>
	/// The offsets of <see cref="Sweep"/> for the links to a node with fixed ends, as on ports of one side of the node.
	/// The distinct fixed offsets of a side are ranked across the layout direction, and the links of edges that end on
	/// the node itself share one more port after them, as <see cref="Hierarchy"/> places a cluster's ports. A link to
	/// port p of k adds (p + 1) / (k + 1) - 1/2, and every other link adds 0. In
	/// <c>usecase/e2e-usecase-pr-check-themed-elements-default-theme</c>, <c>Normal</c> and <c>note-0</c> link to
	/// <c>Login</c>, above <c>Reset</c> in their container, and come before <c>Hollow</c>, which links to <c>Reset</c>.
	/// In <c>flowchart/parser-subgraph-038</c>, <c>a</c>, whose edge enters the container <c>B</c> to <c>c</c>, comes
	/// before <c>b</c>, whose edge ends on <c>B</c>, and in
	/// <c>flowchart/e2e-flowchart-visual-check-3-a-link-with-correct-arrowhead-to-a-subgraph</c> <c>P5</c>, whose edge
	/// leaves the container <c>P1.5</c> itself, comes after <c>P4</c> and <c>P6</c>.
	/// </summary>
	private static (List<double>? Up, List<double>? Down)[] Offsets(LayeredScratch buffers, List<int>?[] up, List<int>?[] down, int nodes, int vertices)
	{
		// Side Up of node n is slot 2n + 1 and the other side slot 2n. A slot holds its side's number plus one, or 0.
		var ends = buffers.OrderEnds;
		var sideOf = LayeredScratch.Cleared(ref buffers.OrderSideOf, 2 * nodes);
		var sides = 0;
		foreach (var end in ends)
		{
			if (end.Offset is { } offset)
			{
				var slot = (2 * end.End) + (end.Up ? 1 : 0);
				if (sideOf[slot] == 0)
				{
					LayeredScratch.List(buffers.OrderSideFixed, sides);
					sideOf[slot] = ++sides;
				}

				// The distinct offsets of the side, kept sorted.
				var known = buffers.OrderSideFixed[sideOf[slot] - 1];
				var at = 0;
				while (at < known.Count && known[at] < offset)
				{
					at++;
				}

				if (at == known.Count || !known[at].Equals(offset))
				{
					known.Insert(at, offset);
				}
			}
		}

		var own = LayeredScratch.Cleared(ref buffers.OrderSideOwn, sides);
		foreach (var end in ends)
		{
			if (end.Offset is null && sideOf[(2 * end.End) + (end.Up ? 1 : 0)] is > 0 and var side)
			{
				own[side - 1] = true;
			}
		}

		var offsets = LayeredScratch.Cleared(ref buffers.OrderOffsets, vertices);
		var used = 0;
		foreach (var end in ends)
		{
			var side = sideOf[(2 * end.End) + (end.Up ? 1 : 0)] - 1;
			if (side < 0)
			{
				continue;
			}

			var known = buffers.OrderSideFixed[side];
			var ports = known.Count + (own[side] ? 1 : 0);
			var port = ports - 1;
			if (end.Offset is { } offset)
			{
				port = 0;
				while (!known[port].Equals(offset))
				{
					port++;
				}
			}

			ref var pair = ref offsets[end.Vertex];
			var list = end.Up
				? pair.Up ??= Zeros(buffers.OrderOffsetLists, ref used, up[end.Vertex]!.Count)
				: pair.Down ??= Zeros(buffers.OrderOffsetLists, ref used, down[end.Vertex]!.Count);
			list[end.Link] = ((port + 1.0) / (ports + 1)) - 0.5;
		}

		return offsets;
	}

	/// <summary>A list of <paramref name="count"/> zeros, taken from the pool at <paramref name="used"/>.</summary>
	private static List<double> Zeros(List<List<double>> pool, ref int used, int count)
	{
		var list = LayeredScratch.List(pool, used++);
		for (var i = 0; i < count; i++)
		{
			list.Add(0);
		}

		return list;
	}

	/// <summary>
	/// Runs from the start order: one whose first sweep goes down; with <paramref name="linkUp"/>, when that run ends with
	/// crossings, one whose down sweeps break ties of <paramref name="linkUp"/> in reverse; and one whose first sweep goes
	/// up. Each later run's order wins only when it has fewer crossings than the orders before it. The vertex numbers
	/// are the model order that breaks ties. The reversed run fits
	/// <c>requirement/e2e-requirement-pr-check-sample</c> and the seven other not-so-simple requirement cases, where ELK
	/// puts <c>contains</c> before <c>traces</c>, both from <c>test_req</c>, and has no crossing where model order
	/// leaves one.
	/// </summary>
	/// <param name="fixedFirst">Whether the first layer keeps its order, as the ports on a cluster's border do.</param>
	/// <param name="fixedLast">Whether the last layer keeps its order.</param>
	/// <param name="offsets">
	/// For each vertex, what each link of <paramref name="up"/> and <paramref name="down"/> adds to its neighbour's place
	/// in a barycenter, between -1/2 and 1: the place of the link's port among the neighbour's ports. Null for none.
	/// </param>
	/// <param name="reversedFrom">
	/// The first dummy vertex when ties between dummies go in the reverse of their edge order, as in a graph without
	/// <see cref="LayeredGraph.ModelOrder"/>, or <see cref="int.MaxValue"/> when every tie goes in model order. Below
	/// <see cref="int.MaxValue"/>, ties between leaves in an up sweep also go in the reverse of model order, as ELK puts
	/// <c>State3</c> before <c>State2</c> between a fork and a join in the separate container <c>TV</c> of
	/// <c>state/e2e-state-diagram-pr-check-should-render-forks-in-composit-states</c>, and two or three sources of one
	/// node, or branches that join again, come last first in the probe file <c>separate-ties.txt</c>.
	/// </param>
	/// <param name="linkUp">
	/// For each vertex, the first edge in model order that joins it to the layer above. A down sweep breaks ties by it,
	/// after the vertices without a neighbour above, and an up sweep by the layer's order, leaving each vertex without
	/// a neighbour below in its slot, as ELK leaves <c>note-0</c> after <c>Literal</c> and <c>Quoted</c> in
	/// <c>usecase/e2e-usecase-nightly-check-04-labels-and-notes</c>. Null to break every tie by the vertex numbers.
	/// </param>
	/// <param name="buffers">The arrays the sweeps work in, or null for new ones.</param>
	/// <param name="countPorts">Whether the crossings that pick the kept order are counted at the places of <paramref name="offsets"/>.</param>
	internal static void Sweep(
		List<List<int>> order,
		List<int>?[] up,
		List<int>?[] down,
		int[] position,
		bool fixedFirst = false,
		bool fixedLast = false,
		(List<double>? Up, List<double>? Down)[]? offsets = null,
		int reversedFrom = int.MaxValue,
		int[]? linkUp = null,
		LayeredScratch? buffers = null,
		bool countPorts = false)
	{
		buffers ??= new LayeredScratch();
		var layers = order.Count;
		var starts = LayeredScratch.Sized(ref buffers.LayerStarts, layers + 1);
		var total = 0;
		for (var layer = 0; layer < layers; layer++)
		{
			starts[layer] = total;
			total += order[layer].Count;
		}

		starts[layers] = total;
		var first = LayeredScratch.Sized(ref buffers.SweepFirst, total);
		var other = LayeredScratch.Sized(ref buffers.SweepOther, total);
		for (var layer = 0; layer < layers; layer++)
		{
			order[layer].CopyTo(first, starts[layer]);
		}

		Array.Copy(first, other, total);
		var third = linkUp is null ? null : LayeredScratch.Sized(ref buffers.SweepThird, total);
		if (third is not null)
		{
			Array.Copy(first, third, total);
		}

		var sweep = new Sweeper(buffers, starts, layers, up, down, position, fixedFirst, fixedLast, offsets, reversedFrom, linkUp, countPorts && offsets is not null);
		var (won, least) = (first, sweep.From(first, upFirst: false));
		if (third is not null && least > 0 && sweep.From(third, upFirst: false, reverseTies: true) is var reversed && reversed < least)
		{
			(won, least) = (third, reversed);
		}

		if (sweep.From(other, upFirst: true) < least)
		{
			won = other;
		}
		for (var layer = 0; layer < layers; layer++)
		{
			var list = order[layer];
			for (var i = 0; i < list.Count; i++)
			{
				list[i] = won[starts[layer] + i];
			}
		}
	}

	/// <summary>The crossings of the links between each pair of neighbouring layers.</summary>
	public static long Crossings(List<List<int>> order, List<int>?[] down, int[] position)
	{
		var buffers = new LayeredScratch();
		var starts = new int[order.Count + 1];
		for (var layer = 0; layer < order.Count; layer++)
		{
			starts[layer + 1] = starts[layer] + order[layer].Count;
		}

		var flat = order.SelectMany(l => l).ToArray();
		return new Sweeper(buffers, starts, order.Count, down, down, position, false, false, null, int.MaxValue, null, false).Crossings(flat);
	}

	/// <summary>The sweeps of one call of <see cref="Sweep"/> on the layers <c>starts[i]</c> to <c>starts[i + 1]</c> of an order.</summary>
	private readonly struct Sweeper(
		LayeredScratch buffers,
		int[] starts,
		int layers,
		List<int>?[] up,
		List<int>?[] down,
		int[] position,
		bool fixedFirst,
		bool fixedLast,
		(List<double>? Up, List<double>? Down)[]? offsets,
		int reversedFrom,
		int[]? linkUp,
		bool countPorts)
	{
		/// <summary>
		/// <see cref="Sweeps"/> sweeps that alternate from <paramref name="upFirst"/>'s direction. The last order with the
		/// fewest crossings, the start order among them, is kept in <paramref name="order"/>. Returns its crossings.
		/// </summary>
		public long From(int[] order, bool upFirst, bool reverseTies = false)
		{
			var total = starts[layers];
			var best = LayeredScratch.Sized(ref buffers.SweepBest, total);
			Array.Copy(order, best, total);
			var bestCrossings = Crossings(order);
			for (var sweep = 0; sweep < Sweeps; sweep++)
			{
				var downward = sweep % 2 == (upFirst ? 1 : 0);
				for (var step = 1; step < layers; step++)
				{
					var layer = downward ? step : layers - 1 - step;
					if ((fixedFirst && layer == 0) || (fixedLast && layer == layers - 1))
					{
						continue;
					}

					var before = downward ? layer - 1 : layer + 1;
					for (var i = starts[before]; i < starts[before + 1]; i++)
					{
						position[order[i]] = i - starts[before];
					}

					var neighbours = downward ? up : down;
					var (start, count) = (starts[layer], starts[layer + 1] - starts[layer]);
					var keys = LayeredScratch.Sized(ref buffers.Keys, count);
					for (var i = 0; i < count; i++)
					{
						buffers.Check.Tick();
						var vertex = order[start + i];
						var key = (double)i;
						if (neighbours[vertex] is { Count: > 0 } adjacent)
						{
							var sum = 0.0;
							var added = offsets?[vertex] is { } own ? (downward ? own.Up : own.Down) : null;
							for (var a = 0; a < adjacent.Count; a++)
							{
								sum += position[adjacent[a]] + (added?[a] ?? 0);
							}

							key = sum / adjacent.Count;
						}

						// The vertex numbers are the model order: leaves in pre-order, then dummies in edge order, or
						// dummies in the reverse of edge order from reversedFrom on, where an up sweep also reverses the leaves.
						var tie = vertex >= reversedFrom ? int.MaxValue - (vertex - reversedFrom)
							: !downward && reversedFrom != int.MaxValue ? -vertex
							: vertex;
						var link = linkUp is null ? int.MaxValue : !downward ? i : neighbours[vertex] is { Count: > 0 } ? linkUp[vertex] : -1;
						if (reverseTies && downward)
						{
							link = link < 0 ? int.MinValue : -link;
						}
						keys[i] = (key, link, tie, vertex);
					}

					keys.AsSpan(0, count).Sort(static (a, b) =>
						a.Key != b.Key ? a.Key.CompareTo(b.Key) : a.Link != b.Link ? a.Link.CompareTo(b.Link) : a.Tie.CompareTo(b.Tie));
					if (!downward && linkUp is not null)
					{
						var next = 0;
						for (var i = 0; i < count; i++)
						{
							if (neighbours[order[start + i]] is { Count: > 0 })
							{
								while (neighbours[keys[next].Vertex] is not { Count: > 0 })
								{
									next++;
								}

								order[start + i] = keys[next++].Vertex;
							}
						}
					}
					else
					{
						for (var i = 0; i < count; i++)
						{
							order[start + i] = keys[i].Vertex;
						}
					}
				}

				var crossings = Crossings(order);
				if (crossings <= bestCrossings)
				{
					bestCrossings = crossings;
					Array.Copy(order, best, total);
				}
			}

			Array.Copy(best, order, total);
			return bestCrossings;
		}

		/// <summary>The crossings of the links between each pair of neighbouring layers.</summary>
		public long Crossings(int[] order)
		{
			if (countPorts)
			{
				return PortCrossings(order);
			}

			long crossings = 0;
			for (var layer = 0; layer + 1 < layers; layer++)
			{
				var (upper, lower) = (starts[layer], starts[layer + 1]);
				var lowerCount = starts[layer + 2] - lower;
				for (var i = 0; i < lowerCount; i++)
				{
					position[order[lower + i]] = i;
				}

				var links = 0;
				for (var i = 0; i < lower - upper; i++)
				{
					buffers.Check.Tick();
					if (down[order[upper + i]] is not { } next)
					{
						continue;
					}

					var array = LayeredScratch.Grown(ref buffers.CrossLinks, links + next.Count);
					foreach (var w in next)
					{
						array[links++] = (i, position[w]);
					}
				}

				crossings += BilayerCrossings(buffers, links, lowerCount);
			}

			return crossings;
		}

		/// <summary>
		/// The crossings of the links between each pair of neighbouring layers, each end of a link at its vertex's place
		/// plus the offset of its port, so that two links to different ports of one node cross when their other ends
		/// are in the other order. Counted pair by pair.
		/// </summary>
		private long PortCrossings(int[] order)
		{
			long crossings = 0;
			var links = new List<(double Upper, double Lower)>();
			for (var layer = 0; layer + 1 < layers; layer++)
			{
				var (upper, lower) = (starts[layer], starts[layer + 1]);
				var lowerCount = starts[layer + 2] - lower;
				for (var i = 0; i < lowerCount; i++)
				{
					position[order[lower + i]] = i;
				}

				links.Clear();
				for (var i = 0; i < lower - upper; i++)
				{
					var source = order[upper + i];
					if (down[source] is not { } next)
					{
						continue;
					}

					for (var b = 0; b < next.Count; b++)
					{
						var target = next[b];
						var upperKey = (double)i;
						if (offsets![target].Up is { } added && up[target] is { } above)
						{
							var earlier = 0;
							for (var k = 0; k < b; k++)
							{
								earlier += next[k] == target ? 1 : 0;
							}

							for (var a = 0; a < above.Count; a++)
							{
								if (above[a] == source && earlier-- == 0)
								{
									upperKey += added[a];
									break;
								}
							}
						}

						links.Add((upperKey, position[target] + (offsets[source].Down?[b] ?? 0)));
					}
				}

				for (var x = 0; x < links.Count; x++)
				{
					for (var y = x + 1; y < links.Count; y++)
					{
						var (p, q) = (links[x], links[y]);
						crossings += (p.Upper < q.Upper && p.Lower > q.Lower) || (p.Upper > q.Upper && p.Lower < q.Lower) ? 1 : 0;
					}
				}
			}

			return crossings;
		}
	}

	/// <summary>
	/// The crossings of the links between two layers by the accumulator tree of Barth, Jünger and Mutzel (2004),
	/// section 2: the links sorted by their upper end, then their lower end, and the inversions of their lower ends.
	/// </summary>
	private static long BilayerCrossings(LayeredScratch buffers, int count, int lowerCount)
	{
		if (count < 2)
		{
			return 0;
		}

		var links = buffers.CrossLinks.AsSpan(0, count);
		links.Sort(static (a, b) => a.Upper != b.Upper ? a.Upper.CompareTo(b.Upper) : a.Lower.CompareTo(b.Lower));
		var first = 1;
		while (first < lowerCount)
		{
			first *= 2;
		}

		var tree = LayeredScratch.Cleared(ref buffers.Tree, (2 * first) - 1);
		first--;
		long crossings = 0;
		foreach (var (_, lower) in links)
		{
			var index = lower + first;
			tree[index]++;
			while (index > 0)
			{
				if (index % 2 == 1)
				{
					crossings += tree[index + 1];
				}

				index = (index - 1) / 2;
				tree[index]++;
			}
		}

		return crossings;
	}
}
