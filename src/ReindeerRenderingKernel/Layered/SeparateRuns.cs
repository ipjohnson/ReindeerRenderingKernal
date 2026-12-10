// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

namespace SplashTheMusical.Layout.Layered;

/// <summary>
/// S9 of <c>docs/layered-layout/design.md</c> for a nested graph whose edges each join two children of one node, or a
/// node to itself, so that no edge crosses a container's border. Each container is laid out as a run of its own first,
/// deepest first, with its own spacing, and then placed as one node of its parent's run, as Sander (1996) lays out a
/// compound graph's clusters bottom up. An edge that ends on a container ends on that node. Each run goes through S1 to
/// S8 as a flat graph. The root's run, and the run of an <see cref="LayeredHierarchy.IncludeChildren"/> container, keep
/// model order and lay out their components in shared layers, as on a flat graph, in the direction of the run they are
/// part of. A <see cref="LayeredHierarchy.SeparateChildren"/> container is laid out in its own direction without model
/// order, as <see cref="LayeredGraph.ModelOrder"/> says, and its components are each laid out alone and packed in rows
/// by <see cref="Hierarchy.Pack"/>, as the probe file <c>clusters.txt</c> and <c>state/docs-stateDiagram-017</c> show.
/// A container's box is its content's grown by <see cref="Hierarchy.Border"/>. An edge that runs on into an
/// <see cref="LayeredHierarchy.IncludeChildren"/> container to a node inside it meets the container across from that
/// node's centre, the node sits against the side of its layer the edge comes from, and the container keeps its own
/// <see cref="Placement.Spacing.EdgeNodeBetweenLayers"/> from the gap the edge crosses, as
/// <see cref="LayeredGraphEdge.TargetOffset"/>, <see cref="LayeredGraphNode.EnteredFromOutside"/> and
/// <see cref="LayeredGraphNode.TrackSpacing"/> say.
/// </summary>
internal static class SeparateRuns
{
	/// <summary>
	/// Whether the graph has a <see cref="LayeredHierarchy.SeparateChildren"/> container and <see cref="Fits"/> holds for
	/// it: the graphs rollout step 10 laid out and the stage measures of <c>ElkEngineEntries</c> hold to it.
	/// </summary>
	public static bool Applies(LayeredGraph graph)
	{
		var separate = false;
		for (var node = 1; node < graph.Nodes.Count && !separate; node++)
		{
			separate = graph.Nodes[node].Children.Count > 0 && graph.IsSeparate(node);
		}

		return separate && Fits(graph);
	}

	/// <summary>
	/// Whether <see cref="Ends"/> finds the run of every edge but those that <see cref="LeavesToHolder"/>, so that no edge
	/// crosses the border of a <see cref="LayeredHierarchy.SeparateChildren"/> container or reaches a container's child
	/// from inside it.
	/// </summary>
	public static bool Fits(LayeredGraph graph) => graph.Edges.All(e => LeavesToHolder(graph, e) || Ends(graph, e) is not null);

	/// <summary>
	/// Whether the edge runs from a node to a container that holds it, as <c>a --> myFlow</c> does in
	/// <c>agentflow/parser-agentflow-flow-self-reference-001</c>. ELK lays the container out as if the edge were not
	/// there, puts the node at the far side of its layer as for an edge to the next layer, and runs the edge straight
	/// on from it to the container's far border.
	/// </summary>
	public static bool LeavesToHolder(LayeredGraph graph, LayeredGraphEdge edge)
	{
		for (var node = graph.Nodes[edge.Source].Parent; node >= 0; node = graph.Nodes[node].Parent)
		{
			if (node == edge.Target)
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// The run that holds the edge and the children of it that stand for the edge's ends: the parent of a self loop's
	/// node, else the node whose different children hold the two ends. An end may lie inside an
	/// <see cref="LayeredHierarchy.IncludeChildren"/> container, as the note of a state lies inside its group in
	/// <c>state/e2e-state-diagram-nightly-check-default-theme</c>, and the edge then ends on that container in the run.
	/// Null when an end lies inside a <see cref="LayeredHierarchy.SeparateChildren"/> container or one end holds the other.
	/// </summary>
	public static (int Run, int Tail, int Head)? Ends(LayeredGraph graph, LayeredGraphEdge edge)
	{
		if (edge.Source == edge.Target)
		{
			return (graph.Nodes[edge.Source].Parent, edge.Source, edge.Source);
		}

		var run = graph.Nodes[edge.Source].Parent;
		while (run >= 0 && graph.ChildOf(run, edge.Target) < 0)
		{
			run = graph.Nodes[run].Parent;
		}

		if (run < 0)
		{
			return null;
		}

		var (tail, head) = (graph.ChildOf(run, edge.Source), graph.ChildOf(run, edge.Target));
		if (tail == head || !Included(graph, tail, edge.Source) || !Included(graph, head, edge.Target))
		{
			return null;
		}

		return (run, tail, head);
	}

	/// <summary>Whether every container from <paramref name="end"/> up to <paramref name="child"/>, without <paramref name="end"/>, includes its children.</summary>
	private static bool Included(LayeredGraph graph, int child, int end)
	{
		for (var node = graph.Nodes[end].Parent; end != child; end = node, node = graph.Nodes[node].Parent)
		{
			if (graph.IsSeparate(node))
			{
				return false;
			}
		}

		return true;
	}

	/// <summary>
	/// Lays out every run, deepest first, and sets the box of every node relative to its parent and the route of every
	/// edge in the coordinates of the run it is in. A route that ends on a container for an end inside it goes on to that
	/// end along its last segment. An edge that <see cref="LeavesToHolder"/> is in no run, and its route is in the
	/// coordinates of its target.
	/// </summary>
	/// <param name="arrange">
	/// What takes the place of S1 to S3 in each run with an edge, or null for the stages. The stage measures give ELK's
	/// layers and order through it, the layers of a run's ports included.
	/// </param>
	/// <param name="portOrder">
	/// For the spikes of S9 in <c>docs/layered-layout/design.md</c>: given a run, the root's included, before its stages,
	/// what <see cref="Ordering.Run"/> does with the run's ports, or null. Null for the engine's own order.
	/// </param>
	/// <exception cref="LayeredException">An edge is one <see cref="Ends"/> finds no run for.</exception>
	public static void Run(LayeredGraph graph, Action<LayeredGraph>? arrange = null, Func<LayeredGraph, Ordering.PortOrder?>? portOrder = null)
	{
		var edgesOf = new List<(LayeredGraphEdge Edge, int Tail, int Head)>?[graph.Nodes.Count];
		var crossingsOf = new List<Crossing>?[graph.Nodes.Count];
		var crossings = new Dictionary<(LayeredGraphEdge Edge, int Container), Crossing>();
		List<LayeredGraphEdge>? toHolders = null;
		foreach (var edge in graph.Edges)
		{
			if (LeavesToHolder(graph, edge))
			{
				for (var n = edge.Source; n != edge.Target; n = graph.Nodes[n].Parent)
				{
					graph.Nodes[n].LeftToOutside = true;
				}

				(toHolders ??= []).Add(edge);
				continue;
			}

			var (run, tail, head) = Ends(graph, edge) ?? throw new LayeredException($"The edge '{edge.Id}' crosses the border of a container laid out on its own.");
			(edgesOf[run] ??= []).Add((edge, tail, head));
			for (var n = edge.Target; n != head; n = graph.Nodes[n].Parent)
			{
				graph.Nodes[n].EnteredFromOutside = true;
				var crossing = new Crossing(edge, LayeredPort.In, n);
				(crossingsOf[graph.Nodes[n].Parent] ??= []).Add(crossing);
				crossings[(edge, graph.Nodes[n].Parent)] = crossing;
			}

			for (var n = edge.Source; n != tail; n = graph.Nodes[n].Parent)
			{
				graph.Nodes[n].LeftToOutside = true;
				var crossing = new Crossing(edge, LayeredPort.Out, n);
				(crossingsOf[graph.Nodes[n].Parent] ??= []).Add(crossing);
				crossings[(edge, graph.Nodes[n].Parent)] = crossing;
			}
		}

		// The ports of the edges that end on a container itself. Each is in crossings under the container, its Inner.
		List<Crossing>?[]? freeOf = null;
		for (var run = 0; run < graph.Nodes.Count; run++)
		{
			if (edgesOf[run] is not { } runEdges)
			{
				continue;
			}

			foreach (var (edge, tail, head) in runEdges)
			{
				if (edge.Source == edge.Target)
				{
					continue;
				}

				if (head == edge.Target && FreeSide(crossingsOf[head], LayeredPort.In))
				{
					var free = new Crossing(edge, LayeredPort.In, head);
					((freeOf ??= new List<Crossing>?[graph.Nodes.Count])[head] ??= []).Add(free);
					crossings[(edge, head)] = free;
				}

				if (tail == edge.Source && FreeSide(crossingsOf[tail], LayeredPort.Out))
				{
					var free = new Crossing(edge, LayeredPort.Out, tail);
					((freeOf ??= new List<Crossing>?[graph.Nodes.Count])[tail] ??= []).Add(free);
					crossings[(edge, tail)] = free;
				}
			}
		}

		for (var node = graph.Nodes.Count - 1; node >= 0; node--)
		{
			if (graph.Nodes[node].Children.Count > 0)
			{
				LayOut(graph, node, edgesOf[node] ?? [], crossingsOf[node] ?? [], freeOf?[node], crossings, arrange, portOrder);
			}
		}

		if (toHolders is not null)
		{
			foreach (var edge in toHolders)
			{
				ToHolder(graph, edge);
			}
		}

		for (var run = 0; run < graph.Nodes.Count; run++)
		{
			if (edgesOf[run] is not { } runEdges)
			{
				continue;
			}

			foreach (var (edge, tail, head) in runEdges)
			{
				if (edge.Route is not { Points.Count: >= 2 } route || (tail == edge.Source && head == edge.Target))
				{
					continue;
				}

				var points = route.Points.ToList();
				var k = head;
				while (k != edge.Target && Inner(graph, crossings, edge, k, run) is { } piece)
				{
					points.AddRange(piece);
					k = crossings[(edge, k)].Inner;
				}

				if (k != edge.Target)
				{
					points.Add(Inside(graph, run, edge.Target, points[^2], points[^1]));
				}

				k = tail;
				while (k != edge.Source && Inner(graph, crossings, edge, k, run) is { } piece)
				{
					points.InsertRange(0, piece);
					k = crossings[(edge, k)].Inner;
				}

				if (k != edge.Source)
				{
					points.Insert(0, Inside(graph, run, edge.Source, points[1], points[0]));
				}

				edge.Route = route with { Points = points };
			}
		}
	}

	/// <summary>
	/// Whether an edge that ends on an <see cref="LayeredHierarchy.IncludeChildren"/> container, on the side
	/// <paramref name="side"/>, meets the container at a port of the container's run of its own: when edges from inside
	/// cross the container's border only on the other side. In <c>agentflow/docs-agentflow-002</c> the edge from
	/// <c>writer</c> ends on <c>reviewer</c>, whose child <c>ok</c> has an edge out of it, and ELK meets <c>reviewer</c>
	/// at the left of <c>ok</c>, not at its centre, as <c>Placement.BrandesKopf.PlaceFree</c> says, and <c>reviewer</c>
	/// keeps its <see cref="LayeredGraphOptions.PortsSurrounding"/> free before the port. Without such crossings the end
	/// is spread over the side as on a leaf, and with crossings on its side it follows them, as <see cref="Ports"/> says.
	/// </summary>
	private static bool FreeSide(List<Crossing>? crossings, LayeredPort side)
	{
		if (crossings is not { Count: > 0 })
		{
			return false;
		}

		foreach (var crossing in crossings)
		{
			if (crossing.Side == side)
			{
				return false;
			}
		}

		return true;
	}

	/// <summary>
	/// Where an edge runs through the run of a container whose border it crosses, from the container's
	/// <see cref="LayeredPort.In"/> port to the child that holds its end, or from that child to the
	/// <see cref="LayeredPort.Out"/> port.
	/// </summary>
	/// <param name="Inner">The container's child that holds the edge's end.</param>
	private sealed class Crossing(LayeredGraphEdge edge, LayeredPort side, int inner)
	{
		public LayeredGraphEdge Edge { get; } = edge;

		public LayeredPort Side { get; } = side;

		public int Inner { get; } = inner;

		/// <summary>The port in the container's coordinates, once the container's run is laid out.</summary>
		public LayeredPoint Port { get; set; }

		/// <summary>The route between the port and the child in the container's coordinates, from the edge's source end.</summary>
		public IReadOnlyList<LayeredPoint>? Route { get; set; }
	}

	/// <summary>
	/// The edge's route through the run of <paramref name="container"/> in the coordinates of <paramref name="run"/>, or
	/// null when the container's run did not route it.
	/// </summary>
	private static LayeredPoint[]? Inner(LayeredGraph graph, Dictionary<(LayeredGraphEdge Edge, int Container), Crossing> crossings, LayeredGraphEdge edge, int container, int run)
	{
		if (!crossings.TryGetValue((edge, container), out var crossing) || crossing.Route is not { Count: >= 2 } route)
		{
			return null;
		}

		var (x, y) = (0.0, 0.0);
		for (var n = container; n != run; n = graph.Nodes[n].Parent)
		{
			(x, y) = (x + graph.Nodes[n].X, y + graph.Nodes[n].Y);
		}

		return [.. route.Select(p => new LayeredPoint(p.X + x, p.Y + y))];
	}

	/// <summary>
	/// Routes an edge that <see cref="LeavesToHolder"/> in its target's coordinates: from the middle of its source's side
	/// that faces along the layout direction, straight on to the target's border, as
	/// <c>agentflow/parser-agentflow-flow-self-reference-003</c> shows.
	/// </summary>
	private static void ToHolder(LayeredGraph graph, LayeredGraphEdge edge)
	{
		var (x, y) = (0.0, 0.0);
		for (var n = edge.Source; n != edge.Target; n = graph.Nodes[n].Parent)
		{
			(x, y) = (x + graph.Nodes[n].X, y + graph.Nodes[n].Y);
		}

		var (node, holder) = (graph.Nodes[edge.Source], graph.Nodes[edge.Target]);
		var (centreX, centreY) = (x + (node.Width / 2), y + (node.Height / 2));
		LayeredPoint[] points = graph.DirectionOf(edge.Target) switch
		{
			LayeredDirection.Up => [new(centreX, y), new(centreX, 0)],
			LayeredDirection.Right => [new(x + node.Width, centreY), new(holder.Width, centreY)],
			LayeredDirection.Left => [new(x, centreY), new(0, centreY)],
			_ => [new(centreX, y + node.Height), new(centreX, holder.Height)],
		};
		edge.Route = new LayeredRoute(holder.Id, points, new LayeredBox[edge.Labels.Length]);
	}

	/// <summary>
	/// Puts the <see cref="LayeredPort.In"/> ports of a container's run in a layer of their own before every other
	/// node's, and its <see cref="LayeredPort.Out"/> ports in one after them, once its nodes have their layers.
	/// </summary>
	public static void PortLayers(LayeredGraph graph)
	{
		var (low, high, entered) = (int.MaxValue, int.MinValue, false);
		for (var node = 1; node < graph.Nodes.Count; node++)
		{
			var n = graph.Nodes[node];
			if (n.Port == LayeredPort.None)
			{
				(low, high) = (Math.Min(low, n.Layer), Math.Max(high, n.Layer));
			}
			else
			{
				entered |= n.Port == LayeredPort.In;
			}
		}

		if (low > high)
		{
			(low, high) = (0, -1);
		}

		var shift = entered ? 1 : 0;
		for (var node = 1; node < graph.Nodes.Count; node++)
		{
			var n = graph.Nodes[node];
			n.Layer = n.Port switch
			{
				LayeredPort.In => 0,
				LayeredPort.Out => high - low + shift + 1,
				_ => n.Layer - low + shift,
			};
		}
	}

	/// <summary>
	/// Where a route that reaches <paramref name="end"/> from <paramref name="before"/> meets the border of the node
	/// <paramref name="node"/> inside its run's child: on along the segment to the node's side that faces it.
	/// </summary>
	private static LayeredPoint Inside(LayeredGraph graph, int run, int node, LayeredPoint before, LayeredPoint end)
	{
		var (x, y) = (0.0, 0.0);
		for (var n = node; n != run; n = graph.Nodes[n].Parent)
		{
			(x, y) = (x + graph.Nodes[n].X, y + graph.Nodes[n].Y);
		}

		var box = graph.Nodes[node];
		return Math.Abs(before.X - end.X) < Math.Abs(before.Y - end.Y)
			? new LayeredPoint(end.X, end.Y > before.Y ? y : y + box.Height)
			: new LayeredPoint(end.X > before.X ? x : x + box.Width, end.Y);
	}

	private static void LayOut(
		LayeredGraph graph,
		int container,
		List<(LayeredGraphEdge Edge, int Tail, int Head)> edges,
		List<Crossing> ports,
		List<Crossing>? free,
		Dictionary<(LayeredGraphEdge Edge, int Container), Crossing> crossings,
		Action<LayeredGraph>? arrange,
		Func<LayeredGraph, Ordering.PortOrder?>? portOrder)
	{
		var node = graph.Nodes[container];
		var options = node.Options!;
		var children = node.Children;
		var packed = container != LayeredGraph.Root && graph.IsSeparate(container);
		List<List<int>> groups = packed ? ConnectedComponents.Run(graph, container)
			: container != LayeredGraph.Root && edges.Count == 0 ? [ByOutsideEnds(graph, container)]
			: [children];
		var direction = graph.DirectionOf(container);
		var horizontal = direction is LayeredDirection.Right or LayeredDirection.Left;
		var flatOptions = container == LayeredGraph.Root
			? options
			: options with { Direction = direction, Padding = new LayeredPadding(0, 0, 0, 0), MinimumSize = null, Header = null };
		var parts = new List<(LayeredGraph Graph, List<int> Nodes, List<(LayeredGraphEdge Edge, int Tail, int Head)> Edges, List<Crossing> Ports)>(groups.Count);
		var sizes = new List<(double Across, double Along)>(groups.Count);
		foreach (var group in groups)
		{
			var members = group.ToHashSet();
			var own = edges.Where(e => members.Contains(e.Tail)).ToList();
			// Edges from one node outside to containers inside share one port in ELK, as mergeHierarchyEdges says, so the
			// containers tie and keep their model order: in flowchart/mermaider-spec-flowchart-nested-subgraphs Inner2 stays
			// before Inner1, though the edge from LB to Inner1 comes first. Edges to leaves keep their edge order, as the
			// edges from internet to router and nat of flowchart/e2e-flowchart-visual-check-53-handle-nested-subgraphs-with-edges-in-and-out do.
			static int Outside(Crossing c) => c.Side == LayeredPort.In ? c.Edge.Source : c.Edge.Target;
			List<Crossing> crossed = packed ? [] : [.. ports
				.Select((c, i) => (Crossing: c, Index: i, Group: ports.FindIndex(q => q.Side == c.Side && Outside(q) == Outside(c))))
				.OrderBy(p => p.Group)
				.ThenBy(p => ports.All(q => q.Side != p.Crossing.Side || Outside(q) != Outside(p.Crossing) || !graph.IsLeaf(q.Inner)) ? p.Crossing.Inner : p.Index)
				.Select(p => p.Crossing)];

			// EdgeFreePlacement spaces a root's children by the base value, and ELK spaces those of a container in its
			// parent's run by the node spacing, as in flowchart/e2e-flowchart-visual-check-3258-should-render-subgraphs-with-large-nodespacing-and-rankspacing.
			var partOptions = own.Count == 0 && crossed.Count == 0 && !packed && container != LayeredGraph.Root
				? flatOptions with { SpacingBase = options.NodeNode ?? options.SpacingBase }
				: flatOptions;
			IReadOnlyList<LayeredNode> nodes = [.. group.Select(c => Leaf(graph.Nodes[c])), .. crossed.Select((_, p) => new LayeredNode(PortId(p), 0, 0, []))];
			if (free is not null)
			{
				nodes = [.. nodes, .. Ports(crossed.Count, free.Count)];
			}

			var input = new LayeredInput(
				new LayeredNode(node.Id, 0, 0, nodes, partOptions),
				[
					.. own.Select(e => new LayeredEdge(e.Edge.Id, graph.Nodes[e.Tail].Id, graph.Nodes[e.Head].Id, e.Edge.Labels)),
					.. crossed.Select((c, p) => c.Side == LayeredPort.In
						? new LayeredEdge(c.Edge.Id, PortId(p), graph.Nodes[c.Inner].Id, [])
						: new LayeredEdge(c.Edge.Id, graph.Nodes[c.Inner].Id, PortId(p), [])),
				]);
			var part = LayeredGraph.Build(input, graph.Scratch);
			part.Buffers.Check = graph.Buffers.Check;
			for (var i = 0; i < group.Count; i++)
			{
				part.Nodes[i + 1].EnteredFromOutside = graph.Nodes[group[i]].EnteredFromOutside;
				part.Nodes[i + 1].LeftToOutside = graph.Nodes[group[i]].LeftToOutside;
				var child = graph.Nodes[group[i]];
				var included = child.Children.Count > 0 && !graph.IsSeparate(group[i]);
				part.Nodes[i + 1].TrackSpacing = included ? new Placement.Spacing(child.Options!).EdgeNodeBetweenLayers : 0;
				part.Nodes[i + 1].PortSpacing = included ? new Placement.Spacing(child.Options!).EdgeNode : 0;
				part.Nodes[i + 1].LabelMargin = child.Options?.Header is { } header ? Math.Max(0, (header.Width - child.Width) / 2) : 0;
			}

			for (var i = 0; i < own.Count; i++)
			{
				var (edge, tail, head) = own[i];
				part.Edges[i].SourceOffset = tail == edge.Source ? Border(graph, crossings, edge, tail, horizontal) : Offset(graph, crossings, edge, tail, edge.Source, horizontal);
				part.Edges[i].TargetOffset = head == edge.Target ? Border(graph, crossings, edge, head, horizontal) : Offset(graph, crossings, edge, head, edge.Target, horizontal);
				part.Edges[i].SourceOnLeaf = graph.IsLeaf(edge.Source);
				part.Edges[i].TargetOnLeaf = graph.IsLeaf(edge.Target);
				part.Edges[i].SourceOnBorder = tail == edge.Source && part.Edges[i].SourceOffset is not null;
				part.Edges[i].TargetOnBorder = head == edge.Target && part.Edges[i].TargetOffset is not null;
			}

			RoundLoops(graph, crossings, own, part, horizontal);
			for (var p = 0; p < (free?.Count ?? 0); p++)
			{
				part.Nodes[group.Count + crossed.Count + 1 + p].Port = free![p].Side;
			}

			for (var p = 0; p < crossed.Count; p++)
			{
				var c = crossed[p];
				part.Nodes[group.Count + 1 + p].Port = c.Side;
				var end = c.Side == LayeredPort.In ? c.Edge.Target : c.Edge.Source;
				double? offset = c.Inner == end ? null : Offset(graph, crossings, c.Edge, c.Inner, end, horizontal);
				if (c.Side == LayeredPort.In)
				{
					part.Edges[own.Count + p].TargetOffset = offset;
					part.Edges[own.Count + p].TargetOnLeaf = graph.IsLeaf(end);
				}
				else
				{
					part.Edges[own.Count + p].SourceOffset = offset;
					part.Edges[own.Count + p].SourceOnLeaf = graph.IsLeaf(end);
				}
			}

			if (part.Edges.Count == 0)
			{
				EdgeFreePlacement.Run(part);
			}
			else
			{
				Flat(part, arrange, portOrder?.Invoke(part));
			}

			var root = part.Nodes[LayeredGraph.Root];
			parts.Add((part, group, own, crossed));
			sizes.Add(horizontal ? (root.Height, root.Width) : (root.Width, root.Height));
		}

		double originX = 0, originY = 0;
		(double Across, double Along)[] offsets = [(0, 0)];
		if (container != LayeredGraph.Root)
		{
			var (places, across, along) = Hierarchy.Pack(sizes, options.SpacingBase);
			offsets = places;
			var box = Hierarchy.Border(options, direction, across, along);
			(node.Width, node.Height, originX, originY) = box;
			for (var g = 0; g < parts.Count; g++)
			{
				var (a, b) = offsets[g];
				var (partAcross, partAlong) = sizes[g];
				offsets[g] = direction switch
				{
					LayeredDirection.Up => (originX + a, originY + along - b - partAlong),
					LayeredDirection.Right => (originX + b, originY + a),
					LayeredDirection.Left => (originX + along - b - partAlong, originY + a),
					_ => (originX + a, originY + b),
				};
			}
		}
		else
		{
			var root = parts[0].Graph.Nodes[LayeredGraph.Root];
			(node.Width, node.Height) = (root.Width, root.Height);
		}

		for (var g = 0; g < parts.Count; g++)
		{
			var (part, members, own, crossed) = parts[g];
			var (dx, dy) = offsets[g];
			for (var i = 0; i < members.Count; i++)
			{
				var placed = part.Nodes[i + 1];
				(graph.Nodes[members[i]].X, graph.Nodes[members[i]].Y) = (placed.X + dx, placed.Y + dy);
			}

			for (var p = 0; p < crossed.Count; p++)
			{
				var port = part.Nodes[members.Count + 1 + p];
				crossed[p].Port = new LayeredPoint(port.X + dx, port.Y + dy);
				crossed[p].Route = part.Edges[own.Count + p].Route is { } inner ? [.. inner.Points.Select(q => new LayeredPoint(q.X + dx, q.Y + dy))] : null;
			}

			for (var p = 0; p < (free?.Count ?? 0); p++)
			{
				var port = part.Nodes[members.Count + crossed.Count + 1 + p];
				free![p].Port = new LayeredPoint(port.X + dx, port.Y + dy);
			}

			for (var i = 0; i < own.Count; i++)
			{
				if (part.Edges[i].Route is { } route)
				{
					own[i].Edge.Route = dx == 0 && dy == 0 ? route : route with
					{
						Points = [.. route.Points.Select(p => new LayeredPoint(p.X + dx, p.Y + dy))],
						Labels = [.. route.Labels.Select(l => l is { Width: 0, Height: 0, X: 0, Y: 0 } ? l : l with { X = l.X + dx, Y = l.Y + dy })],
					};
				}
			}
		}
	}

	/// <summary>
	/// Fixes the ends of each self loop of an <see cref="LayeredHierarchy.IncludeChildren"/> container whose run has a
	/// port, that is whose border an edge crosses, so that <see cref="SelfLoops"/> routes the loop round the container,
	/// as ELK does in <c>state/e2e-state-diagram-v2-pr-check-v2-a-compound-state-should-be-able-to-link-to-itself</c> and
	/// the probe file <c>container-loop.txt</c>. A loop of a container without such an edge stays on one side. On a side
	/// with ports, the loops' ends follow the last port, half the container's base value apart. On a side without, they
	/// are as far apart, centred halfway between the start of the container's content and the other side's last loop
	/// end: a child 40, 136 or 300 wide puts a lone end 16, 40 or 81 past the padding.
	/// </summary>
	private static void RoundLoops(LayeredGraph graph, Dictionary<(LayeredGraphEdge Edge, int Container), Crossing> crossings, List<(LayeredGraphEdge Edge, int Tail, int Head)> own, LayeredGraph part, bool horizontal)
	{
		for (var i = 0; i < own.Count; i++)
		{
			var container = own[i].Edge.Source;
			if (own[i].Edge.Target != container || part.Edges[i].SourceOffset is not null || graph.Nodes[container].Children.Count == 0 || graph.IsSeparate(container))
			{
				continue;
			}

			double? lastIn = null, lastOut = null;
			foreach (var ((_, c), crossing) in crossings)
			{
				if (c != container)
				{
					continue;
				}

				var at = horizontal ? crossing.Port.Y : crossing.Port.X;
				if (crossing.Side == LayeredPort.In)
				{
					lastIn = Math.Max(lastIn ?? at, at);
				}
				else
				{
					lastOut = Math.Max(lastOut ?? at, at);
				}
			}

			if (lastIn is null && lastOut is null)
			{
				continue;
			}

			var k = 0;
			for (var j = i; j < own.Count; j++)
			{
				k += own[j].Edge.Source == container && own[j].Edge.Target == container ? 1 : 0;
			}

			var node = graph.Nodes[container];
			var options = node.Options!;
			var padding = options.Padding ?? LayeredPadding.Default;
			var start = horizontal
				? padding.Top + (options.Header is { Height: > 0 } header ? header.Height + EdgeFreePlacement.HeaderSpacing : 0)
				: padding.Left;
			var spacing = new Placement.Spacing(options).EdgeNode;
			var middle = (horizontal ? node.Height : node.Width) / 2;
			double End(double? last, double? other, int n) => last is { } l
				? l + ((n + 1) * spacing)
				: start + ((other!.Value + (k * spacing) - start) / 2) - ((k - 1) * spacing / 2) + (n * spacing);
			for (int j = i, n = 0; j < own.Count; j++)
			{
				if (own[j].Edge.Source == container && own[j].Edge.Target == container)
				{
					part.Edges[j].SourceOffset = End(lastOut, lastIn, n) - middle;
					part.Edges[j].TargetOffset = End(lastIn, lastOut, n) - middle;
					n++;
				}
			}
		}
	}

	/// <summary>
	/// Where an edge that ends on <paramref name="container"/> itself meets it in its parent's run, from the container's
	/// centre across the layout direction, when <see cref="FreeSide"/> gave it a port of the container's run. Null otherwise.
	/// </summary>
	private static double? Border(LayeredGraph graph, Dictionary<(LayeredGraphEdge Edge, int Container), Crossing> crossings, LayeredGraphEdge edge, int container, bool horizontal)
	{
		if (graph.Nodes[container].Children.Count == 0 || !crossings.TryGetValue((edge, container), out var border) || border.Inner != container)
		{
			return null;
		}

		var node = graph.Nodes[container];
		return horizontal ? border.Port.Y - (node.Height / 2) : border.Port.X - (node.Width / 2);
	}

	/// <summary>
	/// Where an edge to <paramref name="end"/>, inside the <see cref="LayeredHierarchy.IncludeChildren"/> container
	/// <paramref name="container"/>, meets the container in its parent's run: at the container's port of the edge, or
	/// across from the end's centre when the container's run gave none. The offset is from the container's centre across
	/// the layout direction.
	/// </summary>
	private static double Offset(LayeredGraph graph, Dictionary<(LayeredGraphEdge Edge, int Container), Crossing> crossings, LayeredGraphEdge edge, int container, int end, bool horizontal)
	{
		if (crossings.TryGetValue((edge, container), out var crossing) && crossing.Route is not null)
		{
			var outer = graph.Nodes[container];
			return horizontal ? crossing.Port.Y - (outer.Height / 2) : crossing.Port.X - (outer.Width / 2);
		}

		return Offset(graph, container, end, horizontal);
	}

	/// <summary>
	/// Where an edge to <paramref name="end"/> meets <paramref name="container"/> across from the end's centre, as the
	/// edge runs straight on into the container in ELK's layouts of <c>flowchart/e2e-conf-and-directives-pr-check-no-config-use-default</c>.
	/// </summary>
	private static double Offset(LayeredGraph graph, int container, int end, bool horizontal)
	{
		var (x, y) = (0.0, 0.0);
		for (var n = end; n != container; n = graph.Nodes[n].Parent)
		{
			(x, y) = (x + graph.Nodes[n].X, y + graph.Nodes[n].Y);
		}

		var (box, outer) = (graph.Nodes[end], graph.Nodes[container]);
		return horizontal ? y + (box.Height / 2) - (outer.Height / 2) : x + (box.Width / 2) - (outer.Width / 2);
	}

	/// <summary>
	/// The children of an <see cref="LayeredHierarchy.IncludeChildren"/> container without edges of its own, in the
	/// order ELK's sweeps give them with the parent's layers. Only the edges that enter the container count, or the edges
	/// that leave it when none enters, as a sweep reads one neighbouring layer. The children without such an edge go
	/// first, then the others by the barycenter of their edges' ends outside, each end at its rank in model order among
	/// the container's outside ends, and ties in model order. In <c>usecase/parser-usecase-011</c> and
	/// <c>usecase/parser-usecase-012</c> the lone <c>Logout</c> comes before <c>Login</c>, in
	/// <c>usecase/parser-usecase-019</c> <c>Login</c>, linked to <c>User</c> and <c>Admin</c>, comes after
	/// <c>Logout</c> and <c>Register</c>, linked to <c>User</c> alone, and in
	/// <c>flowchart/e2e-flowchart-visual-check-3-a-link-with-correct-arrowhead-to-a-subgraph</c> the lone <c>P2.5</c>
	/// comes before <c>P2</c> and <c>P3</c>.
	/// </summary>
	private static List<int> ByOutsideEnds(LayeredGraph graph, int container)
	{
		var children = graph.Nodes[container].Children;
		var edges = graph.Edges;
		var (entered, left) = (false, false);
		for (var e = 0; e < edges.Count; e++)
		{
			var (source, target) = (graph.ChildOf(container, edges[e].Source), graph.ChildOf(container, edges[e].Target));
			entered |= target >= 0 && source < 0;
			left |= source >= 0 && target < 0;
		}

		if (!entered && !left)
		{
			return children;
		}

		// The rank of each outside end, plus one, in model order among the counted edges' outside ends.
		var buffers = graph.Buffers;
		var rank = LayeredScratch.Cleared(ref buffers.OutsideRank, graph.Nodes.Count);
		for (var e = 0; e < edges.Count; e++)
		{
			if (Counted(graph, container, edges[e], entered) is var (_, outside) && outside >= 0)
			{
				rank[outside] = 1;
			}
		}

		for (int node = 0, next = 0; node < graph.Nodes.Count; node++)
		{
			rank[node] = rank[node] == 0 ? 0 : ++next;
		}

		var count = children.Count;
		var slot = LayeredScratch.Sized(ref buffers.ChildSlot, graph.Nodes.Count);
		var sum = LayeredScratch.Cleared(ref buffers.ChildSum, count);
		var ends = LayeredScratch.Cleared(ref buffers.ChildEnds, count);
		for (var i = 0; i < count; i++)
		{
			slot[children[i]] = i;
		}

		for (var e = 0; e < edges.Count; e++)
		{
			if (Counted(graph, container, edges[e], entered) is var (child, outside) && outside >= 0)
			{
				sum[slot[child]] += rank[outside] - 1;
				ends[slot[child]]++;
			}
		}

		// A stable insertion sort by key, a child without counted ends first.
		var order = LayeredScratch.Sized(ref buffers.ChildOrder, count);
		for (var i = 0; i < count; i++)
		{
			var key = Key(i);
			var j = i - 1;
			while (j >= 0 && Key(order[j]) > key)
			{
				order[j + 1] = order[j];
				j--;
			}

			order[j + 1] = i;
		}

		var result = buffers.ChildrenInOrder;
		result.Clear();
		for (var i = 0; i < count; i++)
		{
			result.Add(children[order[i]]);
		}

		return result;

		double Key(int i) => ends[i] == 0 ? -1 : sum[i] / ends[i];
	}

	/// <summary>
	/// The child of <paramref name="container"/> and the outside end of an edge that enters it when
	/// <paramref name="entered"/>, or that leaves it otherwise, and (-1, -1) for any other edge.
	/// </summary>
	private static (int Child, int Outside) Counted(LayeredGraph graph, int container, LayeredGraphEdge edge, bool entered)
	{
		var (source, target) = (graph.ChildOf(container, edge.Source), graph.ChildOf(container, edge.Target));
		return entered
			? target >= 0 && source < 0 ? (target, edge.Source) : (-1, -1)
			: source >= 0 && target < 0 ? (source, edge.Target) : (-1, -1);
	}

	/// <summary>The child as a leaf of its parent's run: a container with the size its own run gave it.</summary>
	private static LayeredNode Leaf(LayeredGraphNode node) => new(node.Id, node.Width, node.Height, [], null, node.FirstLayer, node.CenterPorts);

	/// <summary>The <paramref name="count"/> ports of a container's run from the <paramref name="first"/>th on.</summary>
	private static IEnumerable<LayeredNode> Ports(int first, int count)
	{
		for (var p = first; p < first + count; p++)
		{
			yield return new LayeredNode(PortId(p), 0, 0, []);
		}
	}

	/// <summary>The id of the <paramref name="index"/>th port of a container's run, which no node of the input has.</summary>
	private static string PortId(int index) => "\0port\0" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);

	/// <summary>S1 to S8 on a flat graph, with <paramref name="arrange"/> in the place of S1 to S3 when it is given.</summary>
	/// <param name="ports">The order <see cref="Ordering.Run"/> gives the graph's ports, or null for its own.</param>
	public static void Flat(LayeredGraph graph, Action<LayeredGraph>? arrange = null, Ordering.PortOrder? ports = null)
	{
		if (arrange is null)
		{
			CycleBreaking.Run(graph);
			Layering.Run(graph);
			PortLayers(graph);
			Ordering.Run(graph, ports);
		}
		else
		{
			arrange(graph);
		}

		var geometry = Placement.Run(graph);
		Routing.Run(graph, geometry);
		SelfLoops.Run(graph, geometry);
		Labels.Run(graph, geometry);
	}
}
