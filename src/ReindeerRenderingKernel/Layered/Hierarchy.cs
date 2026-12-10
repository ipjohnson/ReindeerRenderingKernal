// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

namespace SplashTheMusical.Layout.Layered;

/// <summary>
/// S9 of <c>docs/layered-layout/design.md</c>, nested graphs: the layering and ordering of a graph with clusters, and
/// the cluster's border. Each node with children is laid out as a <see cref="Run"/> of its own, after Sander (1996): its
/// children, a cluster among them as one node, and a port for each edge that crosses its border. A port of an edge that
/// enters the cluster sits in a layer of its own before the cluster's first layer, and a port of an edge that leaves it
/// in a layer of its own after its last. The probe file <c>clusters.txt</c> shows each rule: a node whose only edge
/// leaves the cluster is pulled to its last layer, a cluster is one node of its parent's layers, and the nodes no edge
/// joins to a port start at layer 0. The ports of a cluster take the order of the other ends of their edges in the
/// parent's run, and its layers are then swept between them as Forster (2002) sweeps a compound graph's levels.
/// </summary>
internal static class Hierarchy
{
	/// <summary>How an edge takes part in a run.</summary>
	public enum Kind
	{
		/// <summary>Between two children of the run.</summary>
		Between,

		/// <summary>From a port on the run's border, before its first layer, to a child.</summary>
		In,

		/// <summary>From a child to a port on the run's border, after its last layer.</summary>
		Out,
	}

	/// <summary>An edge of a <see cref="Run"/>, between two of its vertices.</summary>
	/// <param name="edge">The edge's index in <see cref="LayeredGraph.Edges"/>.</param>
	/// <param name="tail">The vertex the edge leaves: the port of an <see cref="Kind.In"/> edge.</param>
	/// <param name="head">The vertex the edge enters: the port of an <see cref="Kind.Out"/> edge.</param>
	public sealed class RunEdge(int edge, Kind kind, int tail, int head, int minLength)
	{
		public int Edge { get; } = edge;

		public Kind Kind { get; } = kind;

		public int Tail { get; } = tail;

		public int Head { get; } = head;

		/// <summary>The least number of layers the edge spans: 2 for an edge between children with a sized centre label.</summary>
		public int MinLength { get; } = minLength;

		/// <summary>Whether the edge runs from its head to its tail in the run's layers. A port's edge is never reversed.</summary>
		public bool Reversed { get; set; }

		public int From => Reversed ? Head : Tail;

		public int To => Reversed ? Tail : Head;

		/// <summary>The edge's dummy vertices, from <see cref="From"/>'s layer on, once <see cref="Order"/> has run.</summary>
		public List<int> Dummies { get; } = [];
	}

	/// <summary>
	/// The graph of one node's children. Its vertices are its children in model order, numbered from 0, then a port for
	/// each <see cref="Kind.In"/> or <see cref="Kind.Out"/> edge in edge order, then the dummies of
	/// <see cref="Order"/>.
	/// </summary>
	public sealed class Run
	{
		public Run(int container, LayeredDirection direction, List<int> children)
		{
			Container = container;
			Direction = direction;
			Children = children;
		}

		public int Container { get; }

		public LayeredDirection Direction { get; }

		public List<int> Children { get; }

		public List<RunEdge> Edges { get; } = [];

		/// <summary>The edge of each port, the port <c>Children.Count + i</c> for its index <c>i</c>.</summary>
		public List<RunEdge> Ports { get; } = [];

		/// <summary>The children and the ports.</summary>
		public int Vertices => Children.Count + Ports.Count;

		/// <summary>
		/// Each vertex's layer once <see cref="Layer"/> has run: a child's from 0, a port of an edge that enters -1, and a
		/// port of an edge that leaves <see cref="Height"/>.
		/// </summary>
		public int[] Layer { get; set; } = [];

		/// <summary>The number of layers the children take.</summary>
		public int Height { get; set; }

		/// <summary>The edge and the layer of each dummy, the vertex <c>Vertices + i</c> for its index <c>i</c>.</summary>
		public List<(RunEdge Edge, int Layer)> Dummies { get; } = [];

		/// <summary>
		/// The vertices of each layer across the run's direction once <see cref="Order"/> has run: the ports of the
		/// edges that enter, each layer of the children, and the ports of the edges that leave.
		/// </summary>
		public List<List<int>> Layers { get; } = [];

		public bool IsPort(int vertex) => vertex >= Children.Count && vertex < Vertices;

		public bool IsDummy(int vertex) => vertex >= Vertices;

		/// <summary>The vertex of a child node.</summary>
		public int VertexOf(int node) => Children.IndexOf(node);
	}

	/// <summary>Whether the graph has a node with children other than the root.</summary>
	public static bool IsNested(LayeredGraph graph)
	{
		for (var node = 1; node < graph.Nodes.Count; node++)
		{
			if (graph.Nodes[node].Children.Count > 0)
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// A run for each node with children, the root first and then in model order. An edge is in the run of each node
	/// that holds one of its ends below it and not both in one child: between the children that hold its ends, or from
	/// or to a port when the other end is outside. An edge that ends on a cluster ends on it in its parent's run and
	/// enters its own run through a port. A self loop is in no run.
	/// </summary>
	public static List<Run> Runs(LayeredGraph graph)
	{
		var runs = new List<Run>();
		for (var node = 0; node < graph.Nodes.Count; node++)
		{
			if (graph.Nodes[node].Children.Count == 0)
			{
				continue;
			}

			var run = new Run(node, graph.DirectionOf(node), graph.Nodes[node].Children);
			var vertex = new Dictionary<int, int>(run.Children.Count);
			for (var i = 0; i < run.Children.Count; i++)
			{
				vertex[run.Children[i]] = i;
			}

			for (var e = 0; e < graph.Edges.Count; e++)
			{
				var edge = graph.Edges[e];
				var (s, t) = (graph.ChildOf(node, edge.Source), graph.ChildOf(node, edge.Target));
				if (s >= 0 && t >= 0)
				{
					if (s != t)
					{
						run.Edges.Add(new RunEdge(e, Kind.Between, vertex[s], vertex[t], Layering.MinimumLength(edge)));
					}
				}
				else if (s >= 0)
				{
					var port = new RunEdge(e, Kind.Out, vertex[s], run.Children.Count + run.Ports.Count, 1);
					run.Ports.Add(port);
					run.Edges.Add(port);
				}
				else if (t >= 0)
				{
					var port = new RunEdge(e, Kind.In, run.Children.Count + run.Ports.Count, vertex[t], 1);
					run.Ports.Add(port);
					run.Edges.Add(port);
				}
			}

			runs.Add(run);
		}

		return runs;
	}

	/// <summary>
	/// S1 on each run: <see cref="CycleBreaking.Reverse"/> on the edges between its children, sources first in model
	/// order.
	/// </summary>
	public static void BreakCycles(LayeredGraph graph, List<Run> runs)
	{
		foreach (var run in runs)
		{
			var between = run.Edges.Where(e => e.Kind == Kind.Between).ToList();
			var reversed = CycleBreaking.Reverse(
				run.Children.Count,
				_ => true,
				[.. between.Select(e => (e.Tail, e.Head))],
				v => graph.Nodes[run.Children[v]].FirstLayer);
			for (var i = 0; i < between.Count; i++)
			{
				between[i].Reversed = reversed[i];
			}
		}
	}

	/// <summary>
	/// S2 on each run, from the orientation of its edges: <see cref="Layering.RankPart"/> on each part its edges join.
	/// The ports of a run are pinned: those of the edges that enter to a layer before every child, and those of the
	/// edges that leave to a layer after every child of the whole run, so they pull the children they join towards the
	/// border. A part no port joins starts at layer 0. Sets <see cref="Run.Layer"/>, <see cref="Run.Height"/> and the
	/// <see cref="LayeredGraphNode.Layer"/> of every child.
	/// </summary>
	public static void Layer(LayeredGraph graph, List<Run> runs)
	{
		graph.Scratch?.Start();
		foreach (var run in runs)
		{
			LayerRun(graph, run);
		}
	}

	private static void LayerRun(LayeredGraph graph, Run run)
	{
		var n = run.Children.Count;
		var (top, bottom) = (n, n + 1);
		var parent = new int[n + 2];
		for (var i = 0; i < parent.Length; i++)
		{
			parent[i] = i;
		}

		int Find(int i)
		{
			while (parent[i] != i)
			{
				parent[i] = parent[parent[i]];
				i = parent[i];
			}

			return i;
		}

		void Union(int a, int b)
		{
			var (ra, rb) = (Find(a), Find(b));
			if (ra != rb)
			{
				parent[Math.Max(ra, rb)] = Math.Min(ra, rb);
			}
		}

		// A port stands for the border it sits on: every port of entering edges is the vertex top, every other one bottom.
		int Rankable(int vertex, RunEdge edge) => vertex < n ? vertex : edge.Kind == Kind.In ? top : bottom;
		foreach (var edge in run.Edges)
		{
			Union(Rankable(edge.From, edge), Rankable(edge.To, edge));
		}

		var layer = new int[run.Vertices];
		var height = 0;
		var ported = run.Ports.Count > 0;
		if (ported)
		{
			Union(top, bottom);
		}

		var portPart = ported ? Find(top) : -1;

		var parts = new Dictionary<int, List<int>>();
		for (var v = 0; v < n; v++)
		{
			var root = Find(v);
			if (!parts.TryGetValue(root, out var members))
			{
				parts[root] = members = [];
			}

			members.Add(v);
		}

		var edgesOf = run.Edges.ToLookup(e => Find(Rankable(e.From, e)));
		foreach (var (root, members) in parts)
		{
			if (root == portPart)
			{
				continue;
			}

			var rank = Rank(graph, run, members, edgesOf[root], ported: false, 0);
			for (var i = 0; i < members.Count; i++)
			{
				layer[members[i]] = rank[i];
				height = Math.Max(height, rank[i] + 1);
			}
		}

		if (ported)
		{
			var members = parts.TryGetValue(portPart, out var list) ? list : [];
			var rank = Rank(graph, run, members, edgesOf[portPart], ported: true, height);
			for (var i = 0; i < members.Count; i++)
			{
				layer[members[i]] = rank[i];
				height = Math.Max(height, rank[i] + 1);
			}

			foreach (var port in run.Ports)
			{
				layer[port.Kind == Kind.In ? port.Tail : port.Head] = port.Kind == Kind.In ? -1 : height;
			}
		}

		for (var v = 0; v < n; v++)
		{
			graph.Nodes[run.Children[v]].Layer = layer[v];
		}

		run.Layer = layer;
		run.Height = height;
	}

	/// <summary>
	/// The layers of the child vertices <paramref name="members"/> of one part, from 0. When the part holds the ports,
	/// those of entering edges are one vertex every child of the part follows, by an edge of weight 0, and the others one
	/// vertex every child precedes, at least <paramref name="height"/> layers after the first child layer, so that it
	/// follows the parts ranked before.
	/// </summary>
	private static int[] Rank(LayeredGraph graph, Run run, List<int> members, IEnumerable<RunEdge> edges, bool ported, int height)
	{
		var n = members.Count;
		var local = new Dictionary<int, int>(n);
		for (var i = 0; i < n; i++)
		{
			local[members[i]] = i;
		}

		// The port vertices of the part: top, which the ports of entering edges share, and bottom.
		var (top, bottom) = (n, n + 1);
		var part = new List<Layering.RankEdge>();
		foreach (var edge in edges)
		{
			var from = edge.Kind == Kind.In ? top : local[edge.From];
			var to = edge.Kind == Kind.Out ? bottom : local[edge.To];
			part.Add(new Layering.RankEdge(from, to, edge.MinLength, 1));
		}

		var count = ported ? n + 2 : n;
		if (ported)
		{
			for (var i = 0; i < n; i++)
			{
				part.Add(new Layering.RankEdge(n, i, 1, 0));
				part.Add(new Layering.RankEdge(i, n + 1, 1, 0));
			}

			part.Add(new Layering.RankEdge(n, n + 1, height + 1, 0));
		}
		else if (part.Count == 0)
		{
			return new int[n];
		}

		var rank = Layering.RankPart(graph.Buffers, graph.Scratch, count, part);
		var shift = ported ? rank[n] + 1 : 0;
		var result = new int[n];
		for (var i = 0; i < n; i++)
		{
			result[i] = graph.Nodes[run.Children[members[i]]].FirstLayer ? 0 : rank[i] - shift;
		}

		return result;
	}

	/// <summary>
	/// S3 on each run, from the layers of <see cref="Layer"/>. Each edge that spans more than one layer gets a dummy in
	/// each layer between its ends. A cluster is sized from its run's layers first, as <see cref="Size"/> gives it. Then
	/// the runs are ordered from the root down. The ports of a cluster's run keep the order across the layout direction
	/// of their edges' vertices in the parent's run, and the run's other layers are swept between them by
	/// <see cref="Ordering.Sweep"/>. The children of a run laid out on its own and without ports are ordered by
	/// component, as <see cref="Ordering"/> orders a flat graph. Sets <see cref="Run.Layers"/>, <see cref="Run.Dummies"/>
	/// and the <see cref="LayeredGraphNode.Order"/> of every child.
	/// </summary>
	public static void Order(LayeredGraph graph, List<Run> runs)
	{
		foreach (var run in runs)
		{
			AddDummies(run);
		}

		Size(graph, runs);
		var runOf = new Dictionary<int, Run>(runs.Count);
		foreach (var run in runs)
		{
			runOf[run.Container] = run;
		}

		var arranged = new Dictionary<int, Arrangement>(runs.Count);
		for (var pass = 0; pass < Passes; pass++)
		{
			var centres = new Dictionary<int, double[]>(runs.Count);
			foreach (var run in runs)
			{
				var keys = new double[run.Ports.Count];
				if (run.Container != LayeredGraph.Root && runOf.TryGetValue(graph.Nodes[run.Container].Parent, out var parent))
				{
					var across = centres[parent.Container];
					var self = parent.VertexOf(run.Container);
					for (var p = 0; p < run.Ports.Count; p++)
					{
						var edge = parent.Edges.FirstOrDefault(e => e.Edge == run.Ports[p].Edge);
						keys[p] = edge is null ? p : across[edge.Tail == self ? edge.Head : edge.Tail];
					}
				}

				OrderRun(graph, run, keys, runOf, arranged);
				var arrangement = Arrange(graph, run);
				centres[run.Container] = arrangement.Centre;
				arranged[run.Container] = arrangement;
			}
		}
	}

	/// <summary>
	/// How often <see cref="Order"/> orders the runs from the root down. The second pass knows the order inside each
	/// cluster, so its ports take their places on its border.
	/// </summary>
	public const int Passes = 2;

	/// <summary>
	/// The place of each port of a cluster on one side, between 0 and 1, by the edge's index in <see cref="Run.Edges"/>
	/// of the parent: the ports of edges that cross the border in the order of their ends inside, and then the ports of
	/// edges that end on the cluster itself, each in edge order. In <c>flowchart/parser-subgraph-038</c> and
	/// <c>flowchart/parser-subgraph-040</c>, which give one graph in two model orders, <c>a</c>, whose edge enters
	/// <c>B</c>, comes before <c>b</c>, whose edge ends on <c>B</c>, both times. In
	/// <c>flowchart/e2e-flowchart-pr-check-3-layout-elk-subgraphs</c>, <c>Backend</c> comes before <c>Auth</c> because the
	/// edge to <c>Backend</c> leaves <c>Frontend</c> first.
	/// </summary>
	private static Dictionary<RunEdge, double> PortPlaces(Run cluster, Arrangement? inside, List<RunEdge> edges)
	{
		var keyed = new List<(RunEdge Edge, double Key, int Index)>(edges.Count);
		for (var i = 0; i < edges.Count; i++)
		{
			var port = cluster.Ports.FirstOrDefault(p => p.Edge == edges[i].Edge);
			var key = double.PositiveInfinity;
			if (port is not null)
			{
				var inner = port.Dummies.Count > 0 ? (port.Kind == Kind.In ? port.Dummies[0] : port.Dummies[^1]) : port.Kind == Kind.In ? port.To : port.From;
				key = inside?.Centre[inner] ?? 0;
			}

			keyed.Add((edges[i], key, edges[i].Edge));
		}

		keyed.Sort(static (a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : a.Index.CompareTo(b.Index));
		var places = new Dictionary<RunEdge, double>(keyed.Count, ReferenceEqualityComparer.Instance);
		for (var i = 0; i < keyed.Count; i++)
		{
			places[keyed[i].Edge] = (double)i / keyed.Count;
		}

		return places;
	}

	private static void AddDummies(Run run)
	{
		run.Dummies.Clear();
		foreach (var edge in run.Edges)
		{
			edge.Dummies.Clear();
			var (from, to) = (run.Layer[edge.From], run.Layer[edge.To]);
			for (var layer = from + 1; layer < to; layer++)
			{
				edge.Dummies.Add(run.Vertices + run.Dummies.Count);
				run.Dummies.Add((edge, layer));
			}
		}
	}

	/// <summary>
	/// The vertex that stands for each vertex of a run in its ordering: itself, or for a port the first port of an edge
	/// with the same end outside the run on the same border. As the option reference says of
	/// <c>layered.mergeHierarchyEdges</c>, the edges that cross a border share as few points as they can. In
	/// <c>flowchart/mermaider-spec-flowchart-nested-subgraphs</c> the edges from <c>LB</c> into <c>Outer</c> share one, so
	/// <c>Inner1</c> and <c>Inner2</c> tie and keep their model order.
	/// </summary>
	private static int[] SharedPorts(LayeredGraph graph, Run run)
	{
		var shared = new int[run.Vertices];
		var first = new Dictionary<(Kind, int), int>();
		for (var v = 0; v < run.Vertices; v++)
		{
			shared[v] = v;
			if (!run.IsPort(v))
			{
				continue;
			}

			var port = run.Ports[v - run.Children.Count];
			var edge = graph.Edges[port.Edge];
			var outside = port.Kind == Kind.In ? edge.Source : edge.Target;
			if (!first.TryAdd((port.Kind, outside), v))
			{
				shared[v] = first[(port.Kind, outside)];
			}
		}

		return [.. shared, .. Enumerable.Range(run.Vertices, run.Dummies.Count)];
	}

	private static void OrderRun(LayeredGraph graph, Run run, double[] portKeys, Dictionary<int, Run> runOf, Dictionary<int, Arrangement> arranged)
	{
		var vertices = run.Vertices + run.Dummies.Count;
		var up = new List<int>?[vertices];
		var down = new List<int>?[vertices];
		var upEdges = new List<RunEdge>?[vertices];
		var downEdges = new List<RunEdge>?[vertices];
		var shared = SharedPorts(graph, run);
		foreach (var edge in run.Edges)
		{
			if (run.Layer[edge.From] >= run.Layer[edge.To])
			{
				continue;
			}

			var previous = shared[edge.From];
			foreach (var next in edge.Dummies.Append(shared[edge.To]))
			{
				(down[previous] ??= []).Add(next);
				(downEdges[previous] ??= []).Add(edge);
				(up[next] ??= []).Add(previous);
				(upEdges[next] ??= []).Add(edge);
				previous = next;
			}
		}

		(List<double>? Up, List<double>? Down)[]? offsets = null;
		for (var k = 0; k < run.Children.Count; k++)
		{
			if (!runOf.TryGetValue(run.Children[k], out var cluster))
			{
				continue;
			}

			var inside = arranged.GetValueOrDefault(cluster.Container);
			offsets ??= new (List<double>?, List<double>?)[vertices];
			foreach (var below in (bool[])[true, false])
			{
				var links = below ? downEdges[k] : upEdges[k];
				var neighbours = below ? down[k] : up[k];
				if (links is null || neighbours is null)
				{
					continue;
				}

				var places = PortPlaces(cluster, inside, links);
				for (var i = 0; i < links.Count; i++)
				{
					var w = neighbours[i];
					var (wLinks, wNeighbours) = below ? (upEdges[w]!, up[w]!) : (downEdges[w]!, down[w]!);
					ref var own = ref offsets[w];
					var list = below ? (own.Up ??= [.. wLinks.Select(_ => 0.0)]) : (own.Down ??= [.. wLinks.Select(_ => 0.0)]);
					for (var j = 0; j < wLinks.Count; j++)
					{
						if (wNeighbours[j] == k && ReferenceEquals(wLinks[j], links[i]))
						{
							list[j] = places[links[i]];
						}
					}
				}
			}
		}

		var n = run.Children.Count;
		var groups = run.Ports.Count == 0 && graph.IsSeparate(run.Container)
			? ConnectedComponents.Run(graph, run.Container, graph.Buffers).Select(k => k.Select(run.VertexOf).ToHashSet()).ToList()
			: [Enumerable.Range(0, n).ToHashSet()];
		var groupOf = new int[vertices];
		for (var g = 0; g < groups.Count; g++)
		{
			foreach (var v in groups[g])
			{
				groupOf[v] = g;
			}
		}

		for (var d = 0; d < run.Dummies.Count; d++)
		{
			var from = run.Dummies[d].Edge.From;
			groupOf[run.Vertices + d] = from < n ? groupOf[from] : groupOf[run.Dummies[d].Edge.To];
		}

		var count = run.Height + 2;
		var orders = new List<List<int>>[groups.Count];
		for (var g = 0; g < groups.Count; g++)
		{
			orders[g] = [.. Enumerable.Range(0, count).Select(_ => new List<int>())];
		}

		for (var v = 0; v < n; v++)
		{
			orders[groupOf[v]][run.Layer[v] + 1].Add(v);
		}

		for (var d = 0; d < run.Dummies.Count; d++)
		{
			orders[groupOf[run.Vertices + d]][run.Dummies[d].Layer + 1].Add(run.Vertices + d);
		}

		var ports = Enumerable.Range(n, run.Ports.Count).Where(v => shared[v] == v).OrderBy(v => portKeys[v - n]).ThenBy(v => v).ToList();
		var position = new int[vertices];
		run.Layers.Clear();
		for (var layer = 0; layer < count; layer++)
		{
			run.Layers.Add([]);
		}

		foreach (var order in orders)
		{
			order[0].AddRange(ports.Where(v => run.Layer[v] < 0));
			order[^1].AddRange(ports.Where(v => run.Layer[v] >= run.Height));
			ports.Clear();
			Ordering.Sweep(order, up, down, position, fixedFirst: true, fixedLast: true, offsets: offsets, buffers: graph.Buffers);
			for (var layer = 0; layer < count; layer++)
			{
				run.Layers[layer].AddRange(order[layer]);
			}
		}

		foreach (var layer in run.Layers)
		{
			for (var i = 0; i < layer.Count; i++)
			{
				if (layer[i] < n)
				{
					graph.Nodes[run.Children[layer[i]]].Order = i;
				}
			}
		}
	}

	/// <summary>
	/// The size of each cluster from its run's content as <see cref="Arrange"/> lays it out, deepest first, by
	/// <see cref="Border"/>.
	/// </summary>
	public static void Size(LayeredGraph graph, List<Run> runs)
	{
		for (var r = runs.Count - 1; r >= 0; r--)
		{
			var run = runs[r];
			var content = Arrange(graph, run);
			var node = graph.Nodes[run.Container];
			var box = Border(node.Options!, run.Direction, content.Across, content.Along);
			(node.Width, node.Height) = (box.Width, box.Height);
		}
	}

	/// <summary>
	/// The box of a node with children whose content is <paramref name="across"/> wide across
	/// <paramref name="direction"/> and <paramref name="along"/> long along it: grown by its padding, by its header's
	/// height and <see cref="EdgeFreePlacement.HeaderSpacing"/> above the content when the header is higher than 0, and
	/// to its minimum size around the content. Returns the box's size and where the content starts in it.
	/// </summary>
	public static (double Width, double Height, double X, double Y) Border(LayeredGraphOptions options, LayeredDirection direction, double across, double along)
	{
		var horizontal = direction is LayeredDirection.Right or LayeredDirection.Left;
		var padding = options.Padding ?? LayeredPadding.Default;
		var header = options.Header is { Height: > 0 } label ? label.Height + EdgeFreePlacement.HeaderSpacing : 0;
		var (contentWidth, contentHeight) = horizontal ? (along, across) : (across, along);
		var width = contentWidth + padding.Left + padding.Right;
		var height = contentHeight + padding.Top + header + padding.Bottom;
		var x = padding.Left;
		if (options.MinimumSize is { } minimum)
		{
			if (width < minimum.Width)
			{
				x += (minimum.Width - width) / 2;
				width = minimum.Width;
			}

			height = Math.Max(height, minimum.Height);
		}

		return (width, height, x, padding.Top + header);
	}

	/// <summary>
	/// The aspect ratio of the rows <see cref="Arrange"/> packs components in. It fits the probe of 2 to 9 boxes 100
	/// square, which ELK packs 2, 2 + 1, 2 + 2, 3 + 2, 3 + 3 and 4 + 4 + 1, and the regions of
	/// <c>state/docs-stateDiagram-017</c>.
	/// </summary>
	public const double AspectRatio = 1.6;

	/// <summary>Where <see cref="Arrange"/> puts each vertex of a run, in its content's coordinates across and along the run's direction.</summary>
	private sealed class Arrangement(int count)
	{
		/// <summary>Each vertex's centre across the run's direction, from the content's start.</summary>
		public double[] Centre { get; } = new double[count];

		/// <summary>Each child's start along the run's direction, from the content's start.</summary>
		public double[] Start { get; } = new double[count];

		public double Across { get; set; }

		public double Along { get; set; }
	}

	/// <summary>
	/// The size of a run's content across and along its direction, and where each vertex sits in it. A layer is as long
	/// as its longest vertex, the layers follow each other <see cref="Placement.Spacing.BetweenLayers"/> apart, and a
	/// shorter child sits at the side of its layer its edges face. A layer's vertices sit side by side in their order,
	/// or in model order when the run is not ordered yet, the layer centred on the widest. The components of a node
	/// with <see cref="LayeredHierarchy.SeparateChildren"/> are each laid out alone, as the probe file
	/// <c>clusters.txt</c> shows, and packed in rows <see cref="LayeredGraphOptions.SpacingBase"/> apart, each row as
	/// many components as fit in <see cref="AspectRatio"/> times the root of their total area, or the widest.
	/// </summary>
	private static Arrangement Arrange(LayeredGraph graph, Run run)
	{
		var options = graph.Nodes[run.Container].Options!;
		var spacing = new Placement.Spacing(options);
		var total = run.Vertices + run.Dummies.Count;
		var result = new Arrangement(total);
		var layers = run.Layers.Count == run.Height + 2
			? [.. run.Layers.Skip(1).Take(run.Height)]
			: Enumerable.Range(0, run.Height).Select(_ => new List<int>()).ToList();
		if (run.Layers.Count != run.Height + 2)
		{
			foreach (var v in Enumerable.Range(0, run.Children.Count).Concat(Enumerable.Range(run.Vertices, run.Dummies.Count)))
			{
				layers[LayerOf(run, v)].Add(v);
			}
		}

		var groupOf = new int[total];
		var groups = 1;
		if (run.Container != LayeredGraph.Root && graph.IsSeparate(run.Container))
		{
			var components = ConnectedComponents.Run(graph, run.Container, graph.Buffers);
			groups = components.Count;
			for (var g = 0; g < components.Count; g++)
			{
				foreach (var child in components[g])
				{
					groupOf[run.VertexOf(child)] = g;
				}
			}

			for (var d = 0; d < run.Dummies.Count; d++)
			{
				var edge = run.Dummies[d].Edge;
				groupOf[run.Vertices + d] = groupOf[edge.From < run.Children.Count ? edge.From : edge.To];
			}
		}

		var enters = new bool[run.Vertices];
		var leaves = new bool[run.Vertices];
		foreach (var edge in run.Edges)
		{
			if (run.Layer[edge.From] != run.Layer[edge.To])
			{
				leaves[edge.From] = true;
				enters[edge.To] = true;
			}
		}

		var sizes = new (double Across, double Along)[groups];
		for (var g = 0; g < groups; g++)
		{
			var thickness = new double[run.Height];
			var widths = new double[run.Height];
			var last = -1;
			for (var l = 0; l < run.Height; l++)
			{
				var previous = -1;
				foreach (var v in layers[l])
				{
					if (groupOf[v] != g)
					{
						continue;
					}

					var (across, along) = SizeOf(graph, run, v);
					thickness[l] = Math.Max(thickness[l], along);
					widths[l] += (previous >= 0 ? Space(run, previous, v, spacing) : 0) + across;
					previous = v;
					last = l;
				}
			}

			var width = widths.DefaultIfEmpty(0).Max();
			var start = 0.0;
			for (var l = 0; l <= last; l++)
			{
				var cursor = (width - widths[l]) / 2;
				var previous = -1;
				foreach (var v in layers[l])
				{
					if (groupOf[v] != g)
					{
						continue;
					}

					var (across, along) = SizeOf(graph, run, v);
					cursor += previous >= 0 ? Space(run, previous, v, spacing) : 0;
					result.Centre[v] = cursor + (across / 2);
					cursor += across;
					previous = v;
					var free = thickness[l] - along;
					var outward = v < run.Vertices && leaves[v] && !enters[v];
					var inward = v < run.Vertices && enters[v] && !leaves[v];
					result.Start[v] = start + (outward ? free : inward ? 0 : free / 2);
				}

				start += thickness[l] + (l < last ? spacing.BetweenLayers : 0);
			}

			sizes[g] = (width, last < 0 ? 0 : start);
		}

		if (groups == 1)
		{
			(result.Across, result.Along) = sizes[0];
		}
		else
		{
			var (offsets, packedAcross, packedAlong) = Pack(sizes, options.SpacingBase);
			(result.Across, result.Along) = (packedAcross, packedAlong);
			for (var v = 0; v < total; v++)
			{
				if (v < run.Children.Count || run.IsDummy(v))
				{
					result.Centre[v] += offsets[groupOf[v]].Across;
					result.Start[v] += offsets[groupOf[v]].Along;
				}
			}
		}

		foreach (var ports in run.Ports.Count == 0 ? [] : new[] { run.Layers.FirstOrDefault(), run.Layers.LastOrDefault() })
		{
			for (var i = 0; i < (ports?.Count ?? 0); i++)
			{
				result.Centre[ports![i]] = (i + 0.5) / ports.Count * result.Across;
			}
		}

		return result;
	}

	/// <summary>
	/// Packs the components of a <see cref="LayeredHierarchy.SeparateChildren"/> container, each of the given size
	/// across and along the container's direction, in rows <paramref name="spacing"/> apart, each component at the start
	/// of its row along the direction. A row takes components while its width stays within <see cref="AspectRatio"/>
	/// times the root of their total area, or the widest. Returns where each component starts and the size of the whole.
	/// </summary>
	public static ((double Across, double Along)[] Offsets, double Across, double Along) Pack(IReadOnlyList<(double Across, double Along)> sizes, double spacing)
	{
		var offsets = new (double Across, double Along)[sizes.Count];
		if (sizes.Count == 0)
		{
			return (offsets, 0, 0);
		}

		var limit = Math.Max(sizes.Max(s => s.Across), Math.Sqrt(sizes.Sum(s => s.Across * s.Along)) * AspectRatio);
		var (across, along, row, width, inRow) = (0.0, 0.0, 0.0, 0.0, 0);
		for (var g = 0; g < sizes.Count; g++)
		{
			if (inRow > 0 && across + spacing + sizes[g].Across > limit)
			{
				along += row + spacing;
				(across, row, inRow) = (0, 0, 0);
			}

			across += inRow > 0 ? spacing : 0;
			offsets[g] = (across, along);
			across += sizes[g].Across;
			row = Math.Max(row, sizes[g].Along);
			width = Math.Max(width, across);
			inRow++;
		}

		return (offsets, width, along + row);
	}

	private static int LayerOf(Run run, int vertex) => vertex < run.Vertices ? run.Layer[vertex] : run.Dummies[vertex - run.Vertices].Layer;

	/// <summary>Whether the dummy carries its edge's sized centre label: the middle one of the edge's dummies, as <see cref="Placement.Vertices.LabelDummy"/> picks it.</summary>
	private static LayeredLabel? LabelOf(LayeredGraph graph, Run run, int vertex)
	{
		if (!run.IsDummy(vertex))
		{
			return null;
		}

		var edge = run.Dummies[vertex - run.Vertices].Edge;
		return edge.Kind == Kind.Between && edge.MinLength > 1 && edge.Dummies[(edge.Dummies.Count - 1) / 2] == vertex
			? graph.Edges[edge.Edge].Labels.First(Labels.TakesALayer)
			: null;
	}

	/// <summary>A vertex's size across and along the run's direction: a child's box, a label's, or nothing for a port or a dummy.</summary>
	private static (double Across, double Along) SizeOf(LayeredGraph graph, Run run, int vertex)
	{
		var horizontal = run.Direction is LayeredDirection.Right or LayeredDirection.Left;
		if (vertex < run.Children.Count)
		{
			var node = graph.Nodes[run.Children[vertex]];
			return horizontal ? (node.Height, node.Width) : (node.Width, node.Height);
		}

		return LabelOf(graph, run, vertex) is { } label ? (horizontal ? (label.Height, label.Width) : (label.Width, label.Height)) : (0, 0);
	}

	private static double Space(Run run, int a, int b, Placement.Spacing spacing)
	{
		var (edgeA, edgeB) = (run.Children.Count <= a, run.Children.Count <= b);
		return edgeA && edgeB ? spacing.EdgeEdge : edgeA || edgeB ? spacing.EdgeNode : spacing.NodeNode;
	}

	/// <summary>
	/// A first placement of every node, the stand-in for S5 on a nested graph: each run's layers follow each other
	/// <see cref="Placement.Spacing.BetweenLayers"/> apart along its direction, each node at the side of its layer its
	/// edges face as <see cref="Placement"/> puts a shorter node, and each layer's vertices side by side across it, the
	/// layer centred on the run's content. Sets the <see cref="LayeredGraphNode.X"/> and <see cref="LayeredGraphNode.Y"/>
	/// of every node relative to its parent.
	/// </summary>
	public static void Sketch(LayeredGraph graph, List<Run> runs)
	{
		foreach (var run in runs)
		{
			var container = graph.Nodes[run.Container];
			var content = Arrange(graph, run);
			var box = Border(container.Options!, run.Direction, content.Across, content.Along);
			for (var v = 0; v < run.Children.Count; v++)
			{
				var node = graph.Nodes[run.Children[v]];
				var (across, along) = SizeOf(graph, run, v);
				var a = content.Start[v];
				var c = content.Centre[v] - (across / 2);
				(node.X, node.Y) = run.Direction switch
				{
					LayeredDirection.Up => (box.X + c, box.Y + content.Along - a - along),
					LayeredDirection.Right => (box.X + a, box.Y + c),
					LayeredDirection.Left => (box.X + content.Along - a - along, box.Y + c),
					_ => (box.X + c, box.Y + a),
				};
			}
		}
	}
}
