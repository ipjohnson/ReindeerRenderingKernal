// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

namespace SplashTheMusical.Layout.Layered;

/// <summary>
/// S5 of <c>docs/layered-layout/design.md</c>: the coordinates of every leaf and dummy once <see cref="Ordering"/> has
/// ordered the layers. Across the layout direction it is the balanced placement of Brandes and Köpf (2001), with the
/// size- and port-aware compaction and the edge straightening of Rüegg, Schulze, Carstens and von Hanxleden (2015), and
/// with each edge's ends at the ports of S4's rule rather than at the nodes' centres. Along it the layers follow each other with the spacing read from the recordings,
/// and a gap grows by a track for each run of jogging edges that cannot share one. The components of
/// <see cref="ConnectedComponents"/> share the layers, in the order <see cref="Ordering"/> gives them, and are placed in
/// one run: in <c>er/parser-erdiagram-044</c> a lone node follows another component's node of its layer by the node
/// spacing, though that component is wider in another layer.
/// </summary>
internal static class Placement
{
	/// <summary>The space between a node and a head or tail label of its edges along the layout direction.</summary>
	public const double EndLabelSpacing = 4;

	/// <summary>
	/// Sets <see cref="LayeredGraphNode.X"/> and <see cref="LayeredGraphNode.Y"/> of every node relative to its parent,
	/// and the size of the root and of each container, from the layers and dummies <see cref="Ordering"/> gave. The
	/// layout is the root's padding from the canvas's edges. A container's box is its children's grown by its padding and
	/// header, which S9 replaces.
	/// </summary>
	/// <returns>Where the layers' vertices are, which <see cref="Routing"/> routes the edges through.</returns>
	public static Geometry Run(LayeredGraph graph)
	{
		var root = graph.Nodes[LayeredGraph.Root];
		var options = root.Options!;
		var direction = options.Direction;
		var horizontal = direction is LayeredDirection.Right or LayeredDirection.Left;
		var spacing = new Spacing(options);
		var vertices = new Vertices(graph, horizontal);
		var buffers = graph.Buffers;

		var layers = buffers.PlacedLayers;
		layers.Clear();
		foreach (var layer in graph.Layers)
		{
			if (layer.Count > 0)
			{
				layers.Add(layer);
			}
		}

		var across = LayeredScratch.Cleared(ref buffers.AcrossStart, vertices.Count);
		var centre = LayeredScratch.Cleared(ref buffers.Centre, vertices.Count);
		var breadth = 0.0;
		if (layers.Count > 0)
		{
			var x = BrandesKopf.Run(layers, vertices, spacing, buffers);
			var (low, high) = Extent(layers, vertices, x);
			foreach (var layer in layers)
			{
				foreach (var v in layer)
				{
					centre[v] = x[v] - low;
					across[v] = centre[v] - (vertices.Across[v] / 2);
				}
			}

			breadth = high - low;
			vertices.Margins(centre);
		}

		var along = LayeredScratch.Cleared(ref buffers.AlongStart, vertices.Count);
		var gaps = LayeredScratch.Cleared(ref buffers.Gaps, Math.Max(0, layers.Count - 1));
		var spans = LayeredScratch.Cleared(ref buffers.Spans, layers.Count);
		var length = Along(layers, vertices, spacing, centre, along, gaps, spans, buffers);

		var padding = options.Padding ?? LayeredPadding.Default;
		var (width, height) = horizontal ? (length, breadth) : (breadth, length);
		root.Width = width + padding.Left + padding.Right;
		root.Height = height + padding.Top + padding.Bottom;
		root.X = 0;
		root.Y = 0;

		var absolute = LayeredScratch.Cleared(ref buffers.Absolute, graph.Nodes.Count);
		for (var node = 1; node < graph.Nodes.Count; node++)
		{
			if (!graph.IsLeaf(node))
			{
				continue;
			}

			var n = graph.Nodes[node];
			var (a, b) = (across[node], along[node]);
			absolute[node] = direction switch
			{
				LayeredDirection.Up => (padding.Left + a, padding.Top + length - b - n.Height),
				LayeredDirection.Right => (padding.Left + b, padding.Top + a),
				LayeredDirection.Left => (padding.Left + length - b - n.Width, padding.Top + a),
				_ => (padding.Left + a, padding.Top + b),
			};
		}

		SizeContainers(graph, absolute);
		for (var node = 1; node < graph.Nodes.Count; node++)
		{
			var parent = graph.Nodes[node].Parent;
			graph.Nodes[node].X = absolute[node].X - absolute[parent].X;
			graph.Nodes[node].Y = absolute[node].Y - absolute[parent].Y;
		}

		return new Geometry(vertices, layers, centre, along, gaps, spacing, direction, padding, length, spans);
	}

	/// <summary>The least and greatest coordinate across the layout direction that a vertex of the layers covers.</summary>
	private static (double Low, double High) Extent(List<List<int>> layers, Vertices vertices, double[] x)
	{
		var (low, high) = (double.PositiveInfinity, double.NegativeInfinity);
		foreach (var layer in layers)
		{
			foreach (var v in layer)
			{
				low = Math.Min(low, x[v] - (vertices.Across[v] / 2) - vertices.LoopsBefore(v) - vertices.Margin[v]);
				high = Math.Max(high, x[v] + (vertices.Across[v] / 2) + vertices.LoopsAfter(v) + vertices.Margin[v]);
			}
		}

		return (low, high);
	}

	/// <summary>
	/// Sets the start of each vertex along the layout direction, from 0, and returns the length of the layers. A layer is
	/// as long as its longest vertex. A shorter vertex sits against the side of the layer its edges leave from when it
	/// only has edges to the next layer, against the side they enter from when it only has edges from the previous one,
	/// and in the middle otherwise, as the probe files <c>layer-alignment.txt</c> and <c>port-alignment.txt</c> show. The
	/// gap between two layers is the layer spacing, or room for the tracks of the edges that jog between them, which
	/// starts and ends <see cref="Spacing.EdgeNodeBetweenLayers"/> from the layers. The gap before and after a layer
	/// grows by what its nodes' head and tail labels reach beyond it, as in <c>class/parser-classdiagram-036</c>. Each of
	/// <paramref name="gaps"/> is the stretch between two layers, past those labels, that holds the tracks, and each of
	/// <paramref name="spans"/> is a layer with those labels. A centre label's dummy is centred on its layer's span, as
	/// <see cref="Labels.Centred"/> gives. A node with a <see cref="Vertices.TrackSpacing"/> keeps the room
	/// <see cref="BorderMargin"/> gives on a side, which counts as part of the node in its layer. The gap beside a layer of
	/// a container's ports has no length, so the ports lie on the container's border, unless edges jog there. Then it holds
	/// their tracks as any gap does: in <c>usecase/e2e-usecase-nightly-check-02-system-boundaries</c> the two edges into
	/// <c>Process</c> jog 30 past <c>admin</c>'s ports, and <c>Process</c> starts 60 past them.
	/// </summary>
	private static double Along(List<List<int>> layers, Vertices vertices, Spacing spacing, double[] x, double[] along, (double Start, double End)[] gaps, (double Start, double End)[] spans, LayeredScratch buffers)
	{
		var edgeNode = spacing.EdgeNodeBetweenLayers;
		var start = 0.0;
		for (var i = 0; i < layers.Count; i++)
		{
			var (thickness, band) = (0.0, 0.0);
			foreach (var v in layers[i])
			{
				var margin = BorderMargin(vertices, v, upper: true, edgeNode);
				thickness = Math.Max(thickness, vertices.Along[v] + margin);
				band = Math.Max(band, margin);
			}

			var (before, after) = (0.0, 0.0);
			foreach (var v in layers[i])
			{
				var offset = Offset(vertices, v, thickness - band);
				before = Math.Max(before, vertices.Before[v] - offset);
				after = Math.Max(after, offset + vertices.Along[v] + vertices.After[v] - thickness);
			}

			var spanStart = start;
			start += before;
			start += thickness + after;
			spans[i] = (spanStart, start);
			foreach (var v in layers[i])
			{
				along[v] = vertices.IsDummy[v] && !vertices.IsEdge[v]
					? Labels.Centred(spans[i], vertices.Along[v])
					: spanStart + before + Offset(vertices, v, thickness - band);
			}

			if (i + 1 >= layers.Count)
			{
				continue;
			}

			var tracks = Routing.Tracks(buffers, Routing.Jogs(layers[i], vertices, x, buffers.Jogs), spacing.EdgeEdge);

			// A layer of ports lies on the run's edge, where the container's border is, unless edges jog beside it.
			if (tracks == 0 && (vertices.IsPort(layers[i][0]) || vertices.IsPort(layers[i + 1][0])))
			{
				gaps[i] = (start, start);
			}
			else
			{
				var last = 0.0;
				foreach (var v in layers[i + 1])
				{
					last = Math.Max(last, BorderMargin(vertices, v, upper: false, edgeNode));
				}

				var gap = (tracks > 0
					? Math.Max(spacing.BetweenLayers, (2 * edgeNode) + (Math.Max(0, tracks - 1) * spacing.EdgeEdge))
					: spacing.BetweenLayers) + last;
				gaps[i] = (start, start + gap - last);
				start += gap;
			}
		}

		return start;
	}

	/// <summary>
	/// Where a vertex starts in its layer along the layout direction, from the layer's start, in the first
	/// <paramref name="length"/> of the layer: against the side its edges leave from when it only has edges to the next
	/// layer, against the side they enter from when it only has edges from the previous one, and in the middle otherwise.
	/// </summary>
	private static double Offset(Vertices vertices, int v, double length)
	{
		var up = vertices.Up[v] is { Count: > 0 } || vertices.EnteredFromOutside[v];
		var down = vertices.Down[v] is { Count: > 0 } || vertices.LeftToOutside[v];
		return Math.Max(0, length - vertices.Along[v]) * (up == down ? 0.5 : down ? 1 : 0);
	}

	/// <summary>
	/// The room a node keeps free beside its layer on the side after it, when <paramref name="upper"/>, or before it: what
	/// its <see cref="Vertices.TrackSpacing"/> is more than the graph's <paramref name="edgeNode"/>, on a side with an
	/// edge that runs on inside it, as <see cref="Vertices.Inward"/> says. The room counts as part of the node when its
	/// layer is sized and the node aligned in it. In
	/// <c>state/e2e-state-diagram-pr-check-should-render-a-state-with-a-note-together-with-another-state</c> the note's
	/// group, 123 long in a layer 207 long, ends 10 before the layer's far side, and the edge from the note leaves it 30
	/// before the track of the gap. Where the node is the longest of its layer, the room adds 10 to the gap, as at the
	/// clusters of <c>flowchart/e2e-flowchart-nightly-check-redux-color-subgraphs-02-should-render-nested-subgraph-containers</c>
	/// and <c>-03-should-render-collapsed-subgraph-containers</c>.
	/// </summary>
	internal static double BorderMargin(Vertices vertices, int v, bool upper, double edgeNode) =>
		vertices.TrackSpacing[v] > 0 && vertices.Inward(v, upper) ? ClusterBorderMargin : 0;

	/// <summary>The room <see cref="BorderMargin"/> keeps beside a container.</summary>
	private const double ClusterBorderMargin = 10;

	/// <summary>
	/// Gives each node with children the box of its children grown by its padding, and by its header and
	/// <see cref="EdgeFreePlacement.HeaderSpacing"/> above them, in the root's coordinates.
	/// </summary>
	private static void SizeContainers(LayeredGraph graph, (double X, double Y)[] absolute)
	{
		for (var node = graph.Nodes.Count - 1; node > 0; node--)
		{
			var container = graph.Nodes[node];
			if (container.Children.Count == 0)
			{
				continue;
			}

			var (left, top, right, bottom) = (double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity);
			foreach (var child in container.Children)
			{
				var c = graph.Nodes[child];
				left = Math.Min(left, absolute[child].X);
				top = Math.Min(top, absolute[child].Y);
				right = Math.Max(right, absolute[child].X + c.Width);
				bottom = Math.Max(bottom, absolute[child].Y + c.Height);
			}

			var options = container.Options!;
			var padding = options.Padding ?? LayeredPadding.Default;
			var header = options.Header is { Height: > 0 } label ? label.Height + EdgeFreePlacement.HeaderSpacing : 0;
			absolute[node] = (left - padding.Left, top - padding.Top - header);
			container.Width = right - left + padding.Left + padding.Right;
			container.Height = bottom - top + padding.Top + header + padding.Bottom;
		}
	}

	/// <summary>The spacings of the root graph, from its base value where the graph gives none.</summary>
	internal sealed class Spacing(LayeredGraphOptions options)
	{
		/// <summary>Between two nodes of a layer, a centre label's dummy counted as a node.</summary>
		public double NodeNode { get; } = options.NodeNode ?? options.SpacingBase;

		/// <summary>Between a node and an edge's dummy in a layer.</summary>
		public double EdgeNode { get; } = options.SpacingBase / 2;

		/// <summary>Between two edges' dummies in a layer, and between two tracks of jogs.</summary>
		public double EdgeEdge { get; } = options.EdgeEdge ?? options.SpacingBase / 2;

		/// <summary>Between two layers when no edge jogs between them.</summary>
		public double BetweenLayers { get; } = options.SpacingBase;

		/// <summary>Between a layer and the first or last track of the jogs after it.</summary>
		public double EdgeNodeBetweenLayers { get; } = options.EdgeNodeBetweenLayers ?? options.SpacingBase / 2;
	}

	/// <summary>
	/// Where placement put the vertices of the layers, in coordinates across and along the layout direction from the
	/// root's padding, with the layers following each other along it from 0.
	/// </summary>
	/// <param name="Layers">The layers that hold a vertex.</param>
	/// <param name="Centre">The centre of each vertex across the layout direction.</param>
	/// <param name="Along">The start of each vertex along the layout direction.</param>
	/// <param name="Gaps">The stretch between each layer and the next that holds the tracks of the edges that jog there.</param>
	/// <param name="Length">The length of the layers along the layout direction.</param>
	/// <param name="Spans">
	/// The stretch each layer of <paramref name="Layers"/> takes along the layout direction, with the head and tail labels
	/// of its nodes.
	/// </param>
	internal sealed record Geometry(
		Vertices Vertices,
		List<List<int>> Layers,
		double[] Centre,
		double[] Along,
		(double Start, double End)[] Gaps,
		Spacing Spacing,
		LayeredDirection Direction,
		LayeredPadding Padding,
		double Length,
		(double Start, double End)[] Spans)
	{
		/// <summary>The point at <paramref name="across"/> and <paramref name="along"/> in the root's coordinates.</summary>
		public LayeredPoint Point(double across, double along) => Direction switch
		{
			LayeredDirection.Up => new(Padding.Left + across, Padding.Top + Length - along),
			LayeredDirection.Right => new(Padding.Left + along, Padding.Top + across),
			LayeredDirection.Left => new(Padding.Left + Length - along, Padding.Top + across),
			_ => new(Padding.Left + across, Padding.Top + along),
		};
	}

	/// <summary>A piece of an edge between two vertices of neighbouring layers, with its ends' ports.</summary>
	/// <param name="UpperOffset">Where the piece leaves <paramref name="Upper"/>, from its centre across the layout direction.</param>
	/// <remarks>A <see cref="LayeredScratch"/> keeps the links of a layout for the next one, which sets them again.</remarks>
	internal sealed class Link
	{
		public int Upper { get; private set; }

		public int Lower { get; private set; }

		/// <summary>The index of the link's edge in <see cref="LayeredGraph.Edges"/>.</summary>
		public int Edge { get; private set; }

		public double UpperOffset { get; set; }

		public double LowerOffset { get; set; }

		/// <summary>The link from <paramref name="upper"/> to <paramref name="lower"/>, with both offsets 0.</summary>
		public Link Set(int upper, int lower, int edge)
		{
			(Upper, Lower, Edge, UpperOffset, LowerOffset) = (upper, lower, edge, 0, 0);
			return this;
		}
	}

	/// <summary>The leaves and dummies of the graph's layers with their sizes and the links between them.</summary>
	internal sealed class Vertices
	{
		public Vertices(LayeredGraph graph, bool horizontal)
		{
			var nodes = graph.Nodes.Count;
			_nodes = nodes;
			_horizontal = horizontal;
			ModelOrder = graph.ModelOrder;
			PortInset = Ports.Inset(graph.Nodes[LayeredGraph.Root].Options!);
			Count = nodes + graph.Dummies.Count;
			var buffers = graph.Buffers;
			_buffers = buffers;
			Across = LayeredScratch.Cleared(ref buffers.Across, Count);
			Along = LayeredScratch.Cleared(ref buffers.Along, Count);
			Before = LayeredScratch.Cleared(ref buffers.Before, Count);
			After = LayeredScratch.Cleared(ref buffers.After, Count);
			Loops = LayeredScratch.Cleared(ref buffers.Loops, Count);
			_overhang = LayeredScratch.Cleared(ref buffers.Overhang, Count);
			Margin = LayeredScratch.Cleared(ref buffers.Margin, Count);
			IsDummy = LayeredScratch.Cleared(ref buffers.IsDummy, Count);
			IsEdge = LayeredScratch.Cleared(ref buffers.IsEdge, Count);
			Up = LayeredScratch.Adjacency(ref buffers.VertexUp, Count);
			Down = LayeredScratch.Adjacency(ref buffers.VertexDown, Count);
			Position = LayeredScratch.Cleared(ref buffers.Position, Count);
			Links = buffers.Links;
			Links.Clear();
			_endLabels = buffers.EndLabels;
			_endLabels.Clear();
			Edges = graph.Edges;
			Nodes = graph.Nodes;
			EnteredFromOutside = LayeredScratch.Cleared(ref buffers.EnteredFromOutside, Count);
			LeftToOutside = LayeredScratch.Cleared(ref buffers.LeftToOutside, Count);
			TrackSpacing = LayeredScratch.Cleared(ref buffers.TrackSpacing, Count);
			var lists = 0;
			var round = false;
			for (var node = 0; node < nodes; node++)
			{
				var n = graph.Nodes[node];
				(Across[node], Along[node]) = horizontal ? (n.Height, n.Width) : (n.Width, n.Height);
				(EnteredFromOutside[node], LeftToOutside[node], TrackSpacing[node]) = (n.EnteredFromOutside, n.LeftToOutside, n.TrackSpacing);
				if (horizontal)
				{
					_overhang[node] = n.LabelMargin;
				}
				else
				{
					Margin[node] = n.LabelMargin;
				}

				if (n.Port != LayeredPort.None)
				{
					IsDummy[node] = true;
					IsEdge[node] = true;
				}
			}

			for (var d = 0; d < graph.Dummies.Count; d++)
			{
				IsDummy[nodes + d] = true;
				IsEdge[nodes + d] = true;
			}

			for (var e = 0; e < graph.Edges.Count; e++)
			{
				var edge = graph.Edges[e];
				if (SelfLoops.Rounds(edge) && graph.IsLeaf(edge.Source))
				{
					round = true;
					continue;
				}

				if (SelfLoops.IsLoop(edge) && graph.IsLeaf(edge.Source))
				{
					var (label, sized, stack) = (-EndLabelSpacing, false, 0.0);
					for (var i = 0; i < edge.Labels.Length; i++)
					{
						var l = edge.Labels[i];
						if (Labels.Sized(l))
						{
							var size = horizontal ? l.Height : l.Width;
							label = !sized || size > label ? size : label;
							stack += horizontal ? l.Width : l.Height;
							sized = true;
						}
					}

					Loops[edge.Source] += SelfLoops.Distance(graph, edge.Source) + label + EndLabelSpacing;
					_overhang[edge.Source] = Math.Max(_overhang[edge.Source], (stack - Along[edge.Source]) / 2);
					continue;
				}

				if (edge.Dummies.Count == 0 && (!CycleBreaking.Ranked(edge) || graph.Nodes[edge.From].Layer == graph.Nodes[edge.To].Layer))
				{
					continue;
				}

				if (LabelDummy(edge) is { } labelled)
				{
					var label = CentreLabel(edge)!;
					IsEdge[labelled] = false;
					(Across[labelled], Along[labelled]) = horizontal ? (label.Height, label.Width) : (label.Width, label.Height);
				}

				var first = Links.Count;
				var previous = edge.From;
				for (var i = 0; i <= edge.Dummies.Count; i++)
				{
					var next = i < edge.Dummies.Count ? edge.Dummies[i] : edge.To;
					var link = Links.Count;
					if (link == buffers.LinkPool.Count)
					{
						buffers.LinkPool.Add(new Link());
					}

					Links.Add(buffers.LinkPool[link].Set(previous, next, e));
					LayeredScratch.Adjacent(Down, previous, buffers.LinkLists, ref lists).Add(link);
					LayeredScratch.Adjacent(Up, next, buffers.LinkLists, ref lists).Add(link);
					previous = next;
				}

				for (var i = 0; i < edge.Labels.Length; i++)
				{
					var label = edge.Labels[i];
					if (label.Placement == LabelPlacement.Center || (horizontal ? label.Width : label.Height) <= 0)
					{
						continue;
					}

					var end = label.Placement == LabelPlacement.Head ? edge.Head : edge.Tail;
					var upper = end == edge.From;
					_endLabels.Add((end, upper, upper ? first : Links.Count - 1, label));
				}
			}

			// A loop that runs round its node passes the side after it, which Loops holds as a negative room, when an edge enters it.
			for (var e = 0; round && e < graph.Edges.Count; e++)
			{
				var edge = graph.Edges[e];
				if (SelfLoops.Rounds(edge) && graph.IsLeaf(edge.Source))
				{
					var room = SelfLoops.Distance(graph, edge.Source) + SelfLoops.LabelAcross(edge, horizontal);
					Loops[edge.Source] += SelfLoops.After(this, edge.Source) ? -room : room;
				}
			}

			for (var node = 1; node < nodes; node++)
			{
				if (IsFree(node))
				{
					Margin[node] = graph.Nodes[LayeredGraph.Root].Options!.PortsSurrounding;
				}
			}

			Margins(null);

			foreach (var layer in graph.Layers)
			{
				for (var i = 0; i < layer.Count; i++)
				{
					Position[layer[i]] = i;
				}
			}

			Ports.Run(this);
		}

		/// <summary>The graph's <see cref="LayeredGraph.ModelOrder"/>.</summary>
		public bool ModelOrder { get; }

		/// <summary>Room for <see cref="Ports"/> to sort the <paramref name="count"/> links of one side of a node.</summary>
		public int[] PortOrder(int count) => LayeredScratch.Sized(ref _buffers.PortOrder, count);

		/// <summary>The graph's edges, which <see cref="Link.Edge"/> indexes.</summary>
		public IReadOnlyList<LayeredGraphEdge> Edges { get; }

		/// <summary>The graph's nodes, which a vertex below their count indexes.</summary>
		public IReadOnlyList<LayeredGraphNode> Nodes { get; }

		/// <summary>Each node's <see cref="LayeredGraphNode.EnteredFromOutside"/>.</summary>
		public bool[] EnteredFromOutside { get; }

		/// <summary>Each node's <see cref="LayeredGraphNode.LeftToOutside"/>.</summary>
		public bool[] LeftToOutside { get; }

		/// <summary>Each node's <see cref="LayeredGraphNode.TrackSpacing"/>, and 0 for a dummy.</summary>
		public double[] TrackSpacing { get; }

		/// <summary>
		/// Whether an edge on the side of the vertex after its layer, when <paramref name="upper"/>, or before it, runs on
		/// inside the vertex to a fixed end, as <see cref="LayeredGraphEdge.SourceOffset"/> and
		/// <see cref="LayeredGraphEdge.TargetOffset"/> give it. An edge that ends on a cluster's border does not, as the
		/// edge from <c>Active</c> to <c>SomethingElse</c> in <c>state/e2e-state-diagram-nightly-check-default-theme</c>.
		/// </summary>
		public bool Inward(int v, bool upper)
		{
			if ((upper ? Down[v] : Up[v]) is not { } side)
			{
				return false;
			}

			foreach (var l in side)
			{
				var edge = Edges[Links[l].Edge];
				var source = edge.SourceOnBorder ? null : edge.SourceOffset;
				var target = edge.TargetOnBorder ? null : edge.TargetOffset;
				var (from, to) = edge.Reversed ? (target, source) : (source, target);
				if ((upper ? from : to) is not null)
				{
					return true;
				}
			}

			return false;
		}

		/// <summary>The <see cref="Ports.Inset"/> of the graph's root.</summary>
		public double PortInset { get; }

		private readonly List<(int Node, bool Upper, int Link, LayeredLabel Label)> _endLabels;

		private readonly bool _horizontal;

		private readonly int _nodes;

		private readonly LayeredScratch _buffers;

		/// <summary>
		/// How far the labels of each leaf's self loops reach past it on both sides along the layout direction: half of
		/// what the longest stack of one loop's labels is longer than the node. In layout 3 of the probe file
		/// <c>labels.txt</c> the stack is 66 long beside a node 60 long, and the node's layer grows by 3 on each side.
		/// </summary>
		private readonly double[] _overhang;


		public int Count { get; }

		/// <summary>
		/// Sets <see cref="Before"/> and <see cref="After"/> from the head and tail labels of each side of each node, as
		/// <see cref="Labels.Stack"/> places them across from their ends: with <paramref name="centre"/>, the centre of
		/// each vertex across the layout direction, or as if no two of them overlapped when it is null.
		/// </summary>
		public void Margins(double[]? centre)
		{
			var horizontal = _horizontal;
			Array.Clear(Before, 0, Count);
			Array.Clear(After, 0, Count);

			// The labels of one side in the order of their first label, each side's in edge order, as GroupBy gives them.
			var done = LayeredScratch.Cleared(ref _buffers.EndLabelDone, _endLabels.Count);
			for (var s = 0; s < _endLabels.Count; s++)
			{
				if (done[s])
				{
					continue;
				}

				var (node, upper) = (_endLabels[s].Node, _endLabels[s].Upper);
				var count = 0;
				for (var l = s; l < _endLabels.Count; l++)
				{
					if (_endLabels[l].Node == node && _endLabels[l].Upper == upper)
					{
						done[l] = true;
						var (_, _, linkIndex, label) = _endLabels[l];
						var link = Links[linkIndex];
						var start = centre is null ? 0 : centre[node] + (upper ? link.UpperOffset : link.LowerOffset) + Labels.EndAcross;
						LayeredScratch.Grown(ref _buffers.StackItems, count + 1)[count++] =
							(start, horizontal ? label.Height : label.Width, horizontal ? label.Width : label.Height);
					}
				}

				var items = _buffers.StackItems.AsSpan(0, count);
				var offsets = LayeredScratch.Sized(ref _buffers.StackOffsets, count).AsSpan(0, count);
				if (centre is null)
				{
					offsets.Fill(EndLabelSpacing);
				}
				else
				{
					Labels.Stack(items, offsets);
				}

				var margin = 0.0;
				for (var i = 0; i < count; i++)
				{
					margin = Math.Max(margin, offsets[i] + items[i].Length);
				}

				if (upper)
				{
					After[node] = Math.Max(After[node], margin);
				}
				else
				{
					Before[node] = Math.Max(Before[node], margin);
				}
			}

			for (var v = 0; v < Count; v++)
			{
				Before[v] = Math.Max(Before[v], _overhang[v]);
				After[v] = Math.Max(After[v], _overhang[v]);
			}

			RoundMargins();
		}

		/// <summary>
		/// Grows <see cref="Before"/> and <see cref="After"/> of each node with self loops that run round it by
		/// <see cref="SelfLoops.Distance"/> for each loop, as in the probe file <c>container-loop.txt</c>. On the side after
		/// the layer the loops also pass the room <see cref="BorderMargin"/> keeps, which counts as part of the layer.
		/// </summary>
		private void RoundMargins()
		{
			for (var e = 0; e < Edges.Count; e++)
			{
				var edge = Edges[e];
				if (!SelfLoops.Rounds(edge) || edge.Source >= _nodes)
				{
					continue;
				}

				var (v, room) = (edge.Source, 0.0);
				for (var o = 0; o < Edges.Count; o++)
				{
					room += SelfLoops.Rounds(Edges[o]) && Edges[o].Source == v ? SelfLoops.Distance(Nodes, v) : 0;
				}

				Before[v] = Math.Max(Before[v], room);
				After[v] = Math.Max(After[v], room + BorderMargin(this, v, upper: true, 0));
			}
		}

		/// <summary>Each vertex's size across the layout direction.</summary>
		public double[] Across { get; }

		/// <summary>Each vertex's size along the layout direction.</summary>
		public double[] Along { get; }

		/// <summary>
		/// The room each node's head and tail labels take along the layout direction on the side of its layer its
		/// edges come from.
		/// </summary>
		public double[] Before { get; }

		/// <summary>The room each node's head and tail labels take on the side of its layer its edges leave from.</summary>
		public double[] After { get; }

		/// <summary>
		/// The room each node's self loops take across the layout direction on the side of the node that comes first:
		/// <see cref="SelfLoops.Distance"/> for each loop, and its widest label's size and <see cref="EndLabelSpacing"/>
		/// when it has a sized label, as in <c>er/parser-erdiagram-004</c>. A loop that <see cref="SelfLoops.Rounds"/>
		/// takes <see cref="SelfLoops.Distance"/> and its widest label's size on the side it passes, and a negative room
		/// is on the side after the node. <see cref="LoopsBefore"/> and <see cref="LoopsAfter"/> read it.
		/// </summary>
		public double[] Loops { get; }

		/// <summary>The room of <see cref="Loops"/> on the side of the node that comes first.</summary>
		public double LoopsBefore(int v) => Math.Max(0, Loops[v]);

		/// <summary>The room of <see cref="Loops"/> on the side of the node that comes after it.</summary>
		public double LoopsAfter(int v) => Math.Max(0, -Loops[v]);

		/// <summary>
		/// The room each node keeps free on both sides across the layout direction: its
		/// <see cref="LayeredGraphNode.LabelMargin"/>, or the graph's <see cref="LayeredGraphOptions.PortsSurrounding"/>
		/// for a port that <see cref="IsFree"/>.
		/// </summary>
		public double[] Margin { get; }

		/// <summary>Whether the vertex is a dummy, of an edge or of its centre label, or a <see cref="LayeredGraphNode.Port"/>.</summary>
		public bool[] IsDummy { get; }

		/// <summary>Whether the vertex is a <see cref="LayeredGraphNode.Port"/>: a node placed as a dummy.</summary>
		public bool IsPort(int v) => v < _nodes && IsDummy[v];

		/// <summary>
		/// Whether the vertex is a <see cref="LayeredGraphNode.Port"/> that no link joins: where an edge that ends on the
		/// run's container meets its border, which <see cref="SeparateRuns"/> adds.
		/// </summary>
		public bool IsFree(int v) => IsPort(v) && Up[v] is not { Count: > 0 } && Down[v] is not { Count: > 0 };

		/// <summary>Whether the vertex is the dummy of an edge, not of a label.</summary>
		public bool[] IsEdge { get; }

		public List<Link> Links { get; }

		/// <summary>The links that enter each vertex from the layer before.</summary>
		public List<int>?[] Up { get; }

		/// <summary>The links that leave each vertex to the layer after.</summary>
		public List<int>?[] Down { get; }

		/// <summary>Each vertex's place in its layer.</summary>
		public int[] Position { get; }

		/// <summary>
		/// The dummy that carries the edge's sized centre label: the middle one of its dummies, the earlier of the two
		/// middle ones when they are even, counted from <see cref="LayeredGraphEdge.From"/>. ELK puts the label there on
		/// all 102 edges of the flat recordings with two dummies or more, reversed or not.
		/// </summary>
		public static int? LabelDummy(LayeredGraphEdge edge)
		{
			if (edge.Dummies.Count == 0)
			{
				return null;
			}

			for (var i = 0; i < edge.Labels.Length; i++)
			{
				if (Labels.TakesALayer(edge.Labels[i]))
				{
					return edge.Dummies[(edge.Dummies.Count - 1) / 2];
				}
			}

			return null;
		}

		/// <summary>The edge's first centre label, or null.</summary>
		private static LayeredLabel? CentreLabel(LayeredGraphEdge edge)
		{
			for (var i = 0; i < edge.Labels.Length; i++)
			{
				if (edge.Labels[i].Placement == LabelPlacement.Center)
				{
					return edge.Labels[i];
				}
			}

			return null;
		}

		/// <summary>
		/// The space between two neighbours of a layer. Two dummies, of edges or labels, are as far apart as two edges,
		/// as the centre labels of <c>er/e2e-er-diagram-visual-check-er-diagram-with-all-relationship-types-neo-look-neo-theme</c>
		/// are. A label's dummy and a node are as far apart as two nodes, as in the probe file <c>label-layer.txt</c>. Two
		/// ports of a container's run are half its base value apart, whatever its <see cref="LayeredGraphOptions.EdgeEdge"/>:
		/// the edges into <c>Process</c> cross <c>admin</c>'s border 12 apart in
		/// <c>usecase/e2e-usecase-nightly-check-02-system-boundaries</c>, and probes of <c>agentflow/docs-agentflow-002</c>
		/// give 12 at a base of 24 and 20 at a base of 40 with an <c>edgeEdge</c> of 5 or 20.
		/// </summary>
		public double Space(int a, int b, Spacing spacing) =>
			IsPort(a) && IsPort(b) ? spacing.EdgeNode
			: IsDummy[a] && IsDummy[b] ? spacing.EdgeEdge : IsEdge[a] || IsEdge[b] ? spacing.EdgeNode : spacing.NodeNode;
	}

	/// <summary>
	/// The four alignments of Brandes and Köpf (2001): the type 1 conflicts of their algorithm 1, the vertical alignment
	/// of their algorithm 2, and their balanced combination, the four aligned to the narrowest and each vertex at the
	/// average of its two median coordinates. The compaction is the one of Rüegg, Schulze, Carstens and von Hanxleden
	/// (2015), section 4, as <see cref="Compactor"/> says. A block aligns the ports of the links that join it, not the
	/// centres of its vertices, as in layout 2 of the probe file <c>port-alignment.txt</c>, where <c>b</c> sits over
	/// <c>e</c>'s second end rather than its centre.
	/// </summary>
	internal static class BrandesKopf
	{
		/// <summary>The centre of each vertex of <paramref name="layers"/> across the layout direction.</summary>
		public static double[] Run(List<List<int>> layers, Vertices vertices, Spacing spacing, LayeredScratch buffers)
		{
			var position = vertices.Position;
			var conflicts = Conflicts(layers, vertices, position, buffers);
			var results = buffers.Alignments;
			for (var index = 0; index < 4; index++)
			{
				var (down, leftward) = (index < 2, index % 2 == 0);
				Align(layers, vertices, spacing, position, conflicts, down, leftward, buffers, LayeredScratch.Cleared(ref results[index], vertices.Count));
			}

			Span<(double Low, double High)> widths = stackalloc (double, double)[4];
			for (var i = 0; i < 4; i++)
			{
				widths[i] = Extent(layers, vertices, results[i]);
			}

			var smallest = 0;
			for (var i = 1; i < 4; i++)
			{
				if (widths[i].High - widths[i].Low < widths[smallest].High - widths[smallest].Low)
				{
					smallest = i;
				}
			}

			for (var i = 0; i < 4; i++)
			{
				var shift = i % 2 == 0 ? widths[smallest].Low - widths[i].Low : widths[smallest].High - widths[i].High;
				foreach (var layer in layers)
				{
					foreach (var v in layer)
					{
						results[i][v] += shift;
					}
				}
			}

			var x = LayeredScratch.Cleared(ref buffers.BalancedX, vertices.Count);
			Span<double> four = stackalloc double[4];
			foreach (var layer in layers)
			{
				foreach (var v in layer)
				{
					for (var i = 0; i < 4; i++)
					{
						four[i] = results[i][v];
					}

					four.Sort();
					x[v] = (four[1] + four[2]) / 2;
				}
			}

			return x;
		}

		/// <summary>
		/// The links that cross an inner segment, a link between two dummies, and are not one: the type 1 conflicts of
		/// algorithm 1 of Brandes and Köpf.
		/// </summary>
		private static bool[] Conflicts(List<List<int>> layers, Vertices vertices, int[] position, LayeredScratch buffers)
		{
			var marked = LayeredScratch.Cleared(ref buffers.Conflicts, vertices.Links.Count);
			for (var i = 0; i + 1 < layers.Count; i++)
			{
				var (upper, lower) = (layers[i], layers[i + 1]);
				var k0 = 0;
				var scan = 0;
				for (var l1 = 0; l1 < lower.Count; l1++)
				{
					buffers.Check.Tick();
					var inner = -1;
					if (vertices.Up[lower[l1]] is { } entering)
					{
						foreach (var link in entering)
						{
							if (Inner(vertices, link))
							{
								inner = link;
								break;
							}
						}
					}

					if (l1 != lower.Count - 1 && inner < 0)
					{
						continue;
					}

					var k1 = inner >= 0 ? position[vertices.Links[inner].Upper] : upper.Count - 1;
					for (; scan <= l1; scan++)
					{
						if (vertices.Up[lower[scan]] is not { } links)
						{
							continue;
						}

						foreach (var link in links)
						{
							var k = position[vertices.Links[link].Upper];
							if ((k < k0 || k > k1) && !Inner(vertices, link))
							{
								marked[link] = true;
							}
						}
					}

					k0 = k1;
				}
			}

			return marked;
		}

		/// <summary>Whether the link is an inner segment: it joins two dummies.</summary>
		private static bool Inner(Vertices vertices, int link) => vertices.IsDummy[vertices.Links[link].Upper] && vertices.IsDummy[vertices.Links[link].Lower];

		/// <summary>
		/// One alignment: <paramref name="down"/> aligns each vertex with a median neighbour in the layer before it, else
		/// in the layer after it, and <paramref name="leftward"/> takes the layers from their first vertex, else from
		/// their last. Writes the centre of each vertex to <paramref name="result"/>.
		/// </summary>
		private static void Align(List<List<int>> layers, Vertices vertices, Spacing spacing, int[] position, bool[] conflicts, bool down, bool leftward, LayeredScratch buffers, double[] result)
		{
			var sign = leftward ? 1 : -1;
			var count = vertices.Count;
			var root = LayeredScratch.Cleared(ref buffers.Root, count);
			var align = LayeredScratch.Cleared(ref buffers.Align, count);
			var offset = LayeredScratch.Cleared(ref buffers.Offset, count);
			var place = LayeredScratch.Cleared(ref buffers.Place, count);
			foreach (var layer in layers)
			{
				for (var i = 0; i < layer.Count; i++)
				{
					var v = layer[i];
					(root[v], align[v], offset[v]) = (v, v, 0);
					place[v] = leftward ? i : layer.Count - 1 - i;
				}
			}

			for (var step = 0; step < layers.Count; step++)
			{
				var layer = layers[down ? step : layers.Count - 1 - step];
				var r = -1;
				for (var j = 0; j < layer.Count; j++)
				{
					buffers.Check.Tick();
					var v = layer[leftward ? j : layer.Count - 1 - j];
					var links = down ? vertices.Up[v] : vertices.Down[v];
					if (links is not { Count: > 0 })
					{
						continue;
					}

					// A stable sort by the place of the other end, then by the port there.
					var sorted = LayeredScratch.Sized(ref buffers.Sorted, links.Count);
					for (var i = 0; i < links.Count; i++)
					{
						var link = links[i];
						var k = i - 1;
						while (k >= 0 && Compare(vertices, place, down, sign, sorted[k], link) > 0)
						{
							sorted[k + 1] = sorted[k];
							k--;
						}

						sorted[k + 1] = link;
					}

					var middle = (links.Count - 1) / 2.0;
					for (var m = (int)Math.Floor(middle); m <= (int)Math.Ceiling(middle); m++)
					{
						var link = sorted[m];
						var u = Other(vertices, down, link);
						if (align[v] == v && r < place[u] && !conflicts[link])
						{
							align[u] = v;
							root[v] = root[u];
							align[v] = root[v];
							offset[v] = offset[u] + (sign * OtherOffset(vertices, down, link)) - (sign * OwnOffset(vertices, down, link));
							r = place[u];
						}
					}
				}
			}

			var compactor = new Compactor(layers, vertices, spacing, root, align, offset, place, sign, down, leftward, buffers);
			compactor.Run(result);
		}

		/// <summary>
		/// The horizontal compaction of one alignment, in the alignment's coordinates, where a layer runs from the vertex
		/// <paramref name="place"/> puts first: section 4 of Rüegg, Schulze, Carstens and von Hanxleden (2015). A block's
		/// coordinate is its root's centre, and each vertex sits at its block's coordinate plus its offset, their Algorithm
		/// 1's inner shift measured from the root's centre. <see cref="PlaceBlock"/> is their Algorithm 2 with the
		/// threshold of Algorithm 3, <see cref="ShiftClasses"/> moves each class as the erratum of Brandes, Walter and Zink
		/// (2020) does, and <see cref="PostProcess"/> straightens the links Algorithm 3 queued.
		/// </summary>
		private struct Compactor(List<List<int>> layers, Vertices vertices, Spacing spacing, int[] root, int[] align, double[] offset, int[] place, int sign, bool down, bool leftward, LayeredScratch buffers)
		{
			private const byte Started = 1;

			private const byte Done = 2;

			private int[] _layerOf = [];
			private int[] _sink = [];
			private double[] _shift = [];
			private double[] _x = [];
			private byte[] _placed = [];
			private int _queued;
			private int _constraints;

			/// <summary>
			/// Writes the centre of each vertex to <paramref name="result"/>. The roots are placed in the layers' order from
			/// the first layer, whichever way the alignment runs, and in each layer in the alignment's order. Taking the layers
			/// from the alignment's first layer instead loses the four
			/// <c>state/e2e-state-diagram-v2-nightly-check-basic-states-neo-look-*</c> cases,
			/// <c>flowchart/mermaider-agentdriver-mcp-1</c> and <c>er/mermaider-db-erd-25-release-notes</c>, because which
			/// blocks are placed decides which thresholds a block gets.
			/// </summary>
			public void Run(double[] result)
			{
				var count = vertices.Count;
				_layerOf = LayeredScratch.Sized(ref buffers.VertexLayer, count);
				_sink = LayeredScratch.Sized(ref buffers.Sink, count);
				_shift = LayeredScratch.Sized(ref buffers.Shift, count);
				_x = LayeredScratch.Sized(ref buffers.BlockX, count);
				_placed = LayeredScratch.Cleared(ref buffers.Placed, count);
				var first = LayeredScratch.Sized(ref buffers.FirstConstraint, count);
				var pending = LayeredScratch.Cleared(ref buffers.PendingConstraints, count);
				LayeredScratch.Sized(ref buffers.StraightenQueue, 2 * count);
				LayeredScratch.Sized(ref buffers.ClassConstraints, count);
				(_queued, _constraints) = (0, 0);
				for (var i = 0; i < layers.Count; i++)
				{
					foreach (var v in layers[i])
					{
						_layerOf[v] = i;
						_sink[v] = v;
						_shift[v] = double.PositiveInfinity;
						first[v] = -1;
					}
				}

				foreach (var layer in layers)
				{
					for (var j = 0; j < layer.Count; j++)
					{
						var v = layer[leftward ? j : layer.Count - 1 - j];
						if (root[v] == v)
						{
							PlaceBlock(v);
						}
					}
				}

				ShiftClasses(first, pending);
				PostProcess();
				PlaceFree(layers, vertices, spacing, root, offset, _x, sign, leftward);
				foreach (var layer in layers)
				{
					foreach (var v in layer)
					{
						result[v] = sign * (_x[root[v]] + offset[v]);
					}
				}
			}

			/// <summary>
			/// Moves each class by its shift. A class that is beside no class with a higher sink keeps its place, and each
			/// other class sits as close to the classes beside it as their separations allow, those classes' own shifts
			/// counted. Algorithm 2 keeps the least separation alone, which can put two classes on top of each other, as the
			/// erratum of Brandes, Walter and Zink (2020) shows. The shifts are resolved in a topological order of the classes,
			/// from those that no constraint moves.
			/// </summary>
			private readonly void ShiftClasses(int[] first, int[] pending)
			{
				var constraints = buffers.ClassConstraints;
				for (var k = 0; k < _constraints; k++)
				{
					var to = constraints[k].To;
					constraints[k].Next = first[to];
					first[to] = k;
					pending[constraints[k].From]++;
				}

				var queue = LayeredScratch.Sized(ref buffers.ClassQueue, vertices.Count);
				var queued = 0;
				foreach (var layer in layers)
				{
					foreach (var v in layer)
					{
						if (root[v] == v && _sink[v] == v && pending[v] == 0)
						{
							queue[queued++] = v;
						}
					}
				}

				for (var next = 0; next < queued; next++)
				{
					buffers.Check.Tick();
					var sink = queue[next];
					var shift = _shift[sink] < double.PositiveInfinity ? _shift[sink] : 0;
					_shift[sink] = shift;
					for (var k = first[sink]; k >= 0; k = constraints[k].Next)
					{
						var from = constraints[k].From;
						_shift[from] = Math.Min(_shift[from], shift + constraints[k].Slack);
						if (--pending[from] == 0)
						{
							queue[queued++] = from;
						}
					}
				}

				foreach (var layer in layers)
				{
					foreach (var v in layer)
					{
						if (root[v] == v && _shift[_sink[v]] < double.PositiveInfinity)
						{
							_x[v] += _shift[_sink[v]];
						}
					}
				}
			}

			/// <summary>The vertex before <paramref name="w"/> in its layer in the alignment's order, or -1.</summary>
			private readonly int Pred(int w)
			{
				var layer = layers[_layerOf[w]];
				var p = place[w];
				return p == 0 ? -1 : layer[leftward ? p - 1 : layer.Count - p];
			}

			/// <summary>The vertex after <paramref name="w"/> in its layer in the alignment's order, or -1.</summary>
			private readonly int Succ(int w)
			{
				var layer = layers[_layerOf[w]];
				var p = place[w] + 1;
				return p == layer.Count ? -1 : layer[leftward ? p : layer.Count - 1 - p];
			}

			/// <summary>How far apart the centres of <paramref name="a"/> and the vertex after it, <paramref name="b"/>, are at least.</summary>
			private readonly double Separation(int a, int b) =>
				((vertices.Across[a] + vertices.Across[b]) / 2) + vertices.Margin[a] + vertices.Margin[b] + vertices.Space(a, b, spacing)
				+ (leftward ? vertices.LoopsBefore(b) + vertices.LoopsAfter(a) : vertices.LoopsBefore(a) + vertices.LoopsAfter(b));

			/// <summary>Where the link meets <paramref name="v"/>, from its centre, in the alignment's direction.</summary>
			private readonly double Port(int link, int v)
			{
				var l = vertices.Links[link];
				return sign * (l.Upper == v ? l.UpperOffset : l.LowerOffset);
			}

			private readonly int OtherEnd(int link, int v) => vertices.Links[link].Upper == v ? vertices.Links[link].Lower : vertices.Links[link].Upper;

			/// <summary>
			/// Algorithm 2 with Algorithm 3's threshold, without recursion: a frame per block being placed. A block sits as
			/// close after the blocks before its vertices in their layers as their sizes, inner shifts and separations allow,
			/// and no closer than its threshold. A block before it in another class gives a constraint on that class's shift.
			/// </summary>
			private void PlaceBlock(int start)
			{
				if (_placed[start] != 0)
				{
					return;
				}

				var depth = 0;
				_placed[start] = Started;
				_x[start] = 0;
				var frames = LayeredScratch.Grown(ref buffers.PlaceFrames, depth + 1);
				frames[depth++] = (start, start, true, double.NegativeInfinity, false);
				while (depth > 0)
				{
					buffers.Check.Tick();
					ref var f = ref frames[depth - 1];
					var (v, w) = (f.V, f.W);
					var n = Pred(w);
					if (n >= 0)
					{
						var u = root[n];
						if (!f.Returned)
						{
							f.Returned = true;
							if (_placed[u] == 0)
							{
								_placed[u] = Started;
								_x[u] = 0;
								frames = LayeredScratch.Grown(ref buffers.PlaceFrames, depth + 1);
								frames[depth++] = (u, u, true, double.NegativeInfinity, false);
								continue;
							}
						}

						f.Threshold = Threshold(v, w, f.Threshold);
						if (_sink[v] == v)
						{
							_sink[v] = _sink[u];
						}

						var separation = Separation(n, w);
						if (_sink[v] != _sink[u])
						{
							buffers.ClassConstraints[_constraints++] = (_sink[u], _sink[v], _x[v] + offset[w] - _x[u] - offset[n] - separation, -1);
						}
						else
						{
							var s = Math.Max(f.Threshold, _x[u] + offset[n] + separation - offset[w]);
							_x[v] = f.Initial ? s : Math.Max(_x[v], s);
							f.Initial = false;
						}
					}
					else
					{
						f.Threshold = Threshold(v, w, f.Threshold);
					}

					f.W = align[w];
					f.Returned = false;
					if (f.W == v)
					{
						_placed[v] = Done;
						depth--;
					}
				}
			}

			/// <summary>
			/// Algorithm 3's <c>calculate_threshold</c> at <paramref name="w"/>, a vertex of the block of <paramref name="v"/>,
			/// given the block's <paramref name="threshold"/> so far.
			/// </summary>
			private double Threshold(int v, int w, double threshold)
			{
				if (v == w)
				{
					threshold = Threshold(w, incoming: true);
				}

				if (double.IsNegativeInfinity(threshold) && align[w] == v)
				{
					threshold = Threshold(w, incoming: false);
				}

				return threshold;
			}

			/// <summary>
			/// Where the block of <paramref name="w"/>, its root or its last vertex, sits for its first link to the layer the
			/// alignment comes from, when <paramref name="incoming"/>, or to the next layer, to run straight: the first in edge
			/// order whose other end's block is placed, or negative infinity. A block counts as placed once
			/// <see cref="PlaceBlock"/> has finished it, which gives ELK's boxes in <c>flowchart/mermaider-agentdriver-work-1</c>,
			/// where counting a block from its start does not. When no other end is placed, the first link is queued for
			/// <see cref="PostProcess"/>.
			/// </summary>
			private double Threshold(int w, bool incoming)
			{
				var links = incoming == down ? vertices.Up[w] : vertices.Down[w];
				if (links is not { Count: > 0 })
				{
					return double.NegativeInfinity;
				}

				foreach (var link in links)
				{
					var o = OtherEnd(link, w);
					if (_placed[root[o]] == Done)
					{
						return _x[root[o]] + offset[o] + Port(link, o) - offset[w] - Port(link, w);
					}
				}

				buffers.StraightenQueue[_queued++] = (w, links[0]);
				return double.NegativeInfinity;
			}

			/// <summary>
			/// Algorithm 3's <c>post_process</c>: in the order they were queued, the block of each queued link moves to run the
			/// link straight, or as far towards that as the vertices beside the block's vertices in their layers leave room. A
			/// block with a vertex at the end of its layer on the side it would move to stays: moving it outward gave other
			/// boxes than ELK's in the four neo-look state cases, <c>flowchart/mermaider-rfc-build-flow</c> and
			/// <c>flowchart/mermaider-agentdriver-mcp-1</c>.
			/// </summary>
			private readonly void PostProcess()
			{
				for (var i = 0; i < _queued; i++)
				{
					buffers.Check.Tick();
					var (w, link) = buffers.StraightenQueue[i];
					var r = root[w];
					var o = OtherEnd(link, w);
					var move = _x[root[o]] + offset[o] + Port(link, o) - (_x[r] + offset[w] + Port(link, w));
					var room = double.PositiveInfinity;
					var z = r;
					do
					{
						var beside = move > 0 ? Succ(z) : Pred(z);
						if (move == 0 || beside < 0)
						{
							room = 0;
							break;
						}

						var gap = move > 0
							? _x[root[beside]] + offset[beside] - (_x[r] + offset[z]) - Separation(z, beside)
							: _x[r] + offset[z] - (_x[root[beside]] + offset[beside]) - Separation(beside, z);
						room = Math.Min(room, gap);
						z = align[z];
					}
					while (z != r);

					room = Math.Max(0, room);
					_x[r] += Math.Abs(move) < room ? move : Math.Sign(move) * room;
				}
			}
		}

		/// <summary>
		/// Places the ports of a layer of <see cref="Vertices.IsFree"/> ports, the first or the last layer of a container's
		/// run, at the left of the block of the next layer's first vertex in the alignment's direction, and the others
		/// <see cref="Spacing.EdgeNode"/> apart on from it in that direction. The balanced result centres a side's free ports
		/// on the left of that block when the four alignments give it one place. In <c>agentflow/docs-agentflow-002</c> the
		/// edge from <c>writer</c> meets <c>reviewer</c> at the left of <c>ok</c>, and probes of it with two and three such
		/// edges put their ends 12 apart round that point. A probe with a node beside <c>check</c> puts the end halfway
		/// between that node's left and <c>ok</c>'s, the blocks of the first vertex from either side, and the end of the
		/// edge from <c>one</c> to <c>two</c> of <c>flowchart/docs-flowchart-101</c> lands where ELK's does.
		/// </summary>
		private static void PlaceFree(List<List<int>> layers, Vertices vertices, Spacing spacing, int[] root, double[] offset, double[] xs, int sign, bool leftward)
		{
			for (var i = 0; i < layers.Count; i++)
			{
				var layer = layers[i];
				var next = i == 0 ? 1 : i - 1;
				if (!vertices.IsFree(layer[0]) || next >= layers.Count)
				{
					continue;
				}

				var neighbour = layers[next];
				var block = root[leftward ? neighbour[0] : neighbour[^1]];
				var left = double.PositiveInfinity;
				foreach (var other in layers)
				{
					foreach (var v in other)
					{
						if (root[v] == block)
						{
							left = Math.Min(left, (sign * (xs[block] + offset[v])) - (vertices.Across[v] / 2));
						}
					}
				}

				for (var j = 0; j < layer.Count; j++)
				{
					xs[layer[leftward ? j : layer.Count - 1 - j]] = sign * (left + (sign * j * spacing.EdgeNode));
				}
			}
		}

		/// <summary>The order of two links by the place of their other ends, then by <paramref name="sign"/> times their ports there.</summary>
		private static int Compare(Vertices vertices, int[] place, bool down, int sign, int a, int b)
		{
			var (placeA, placeB) = (place[Other(vertices, down, a)], place[Other(vertices, down, b)]);
			return placeA != placeB ? placeA.CompareTo(placeB) : (sign * OtherOffset(vertices, down, a)).CompareTo(sign * OtherOffset(vertices, down, b));
		}

		private static int Other(Vertices vertices, bool down, int link) => down ? vertices.Links[link].Upper : vertices.Links[link].Lower;

		private static double OtherOffset(Vertices vertices, bool down, int link) => down ? vertices.Links[link].UpperOffset : vertices.Links[link].LowerOffset;

		private static double OwnOffset(Vertices vertices, bool down, int link) => down ? vertices.Links[link].LowerOffset : vertices.Links[link].UpperOffset;
	}
}
