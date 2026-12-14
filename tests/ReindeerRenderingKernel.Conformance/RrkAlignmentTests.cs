
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The four layouts of the new engine's <see cref="BKNodePlacer"/> on every recorded flat ELK call with a node, with the stages
/// before it held at ELK's state: the size of each layout <c>layered.nodePlacement.bk.fixedAlignment</c> computes alone
/// must be the size ELK logs for it, and the four layouts of one call must have the sizes ELK logs for its balanced run.
/// </summary>
/// <remarks>
/// ELK's state comes from its log and the recording. The layers and their order are those <c>BKNodePlacer</c> logs. An
/// edge whose source is in a later layer than its target is reversed, as <c>DepthFirstCycleBreaker</c> leaves it, and its
/// ports take the sides <c>PortSideProcessor</c> gives that. <see cref="LabelDummyInserter"/> puts a label dummy on each
/// edge with a centre label, and each dummy goes to the layer of the log's label dummies that its recorded label lies in,
/// as <c>LabelDummySwitcher</c> leaves it. Each edge is then split by a long edge dummy in each layer it crosses, as
/// <c>LongEdgeSplitter</c> splits it. The log names a dummy by its type and its index in its layer, so the dummies of a
/// layer take the log's places in the order their edges' recorded routes cross the layer. A self loop's ports take the
/// side of the node's box their recorded ends lie on, and the ports of each side are in the order of their recorded
/// ends, as <see cref="RrkSizeTests"/> holds them. <see cref="LabelAndNodeSizeProcessor"/>,
/// <see cref="InnermostNodeMarginCalculator"/> and <see cref="LabelSideSelector.ApplyLabelSide"/> then run. A node with
/// a self loop or an end label has its margins widened to cover the recorded bends and labels of its self loops and the
/// recorded boxes of its end labels, because <c>SelfLoopRouter</c> and <c>EndLabelPreprocessor</c>, which widen them in
/// ELK, are not ported yet.
/// </remarks>
public sealed class RrkAlignmentTests
{
	private const int MaxReported = 20;

	private static readonly (FixedAlignment Alignment, string Name)[] Alignments =
	[
		(FixedAlignment.RightDown, "RIGHTDOWN"),
		(FixedAlignment.RightUp, "RIGHTUP"),
		(FixedAlignment.LeftDown, "LEFTDOWN"),
		(FixedAlignment.LeftUp, "LEFTUP"),
	];

	[VerifyTest]
	public void EachAlignmentHasElksSizeOnEveryFlatCall()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		var problems = new List<string>();
		var stats = new Stats();
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (call.Input.Root.Children.Any(n => n.Children.Count > 0))
				continue;
			var graph = call.Fill();
			if (!graph.IsLayered(0) || call.Input.Root.Children.Count == 0)
				continue;
			stats.Calls++;
			if (!logs.TryGetValue((name, record.Number), out var log))
			{
				problems.Add($"{name} layout {record.Number}: no log");
				continue;
			}

			var found = new List<string>();
			Score(call, log, stats, found);
			if (found.Count > 0)
			{
				stats.Missed++;
				problems.Add($"{name} layout {record.Number}: {string.Join("; ", found.Take(3))}");
			}
		}

		stats.Calls.Should().BeGreaterThan(0);
		stats.Exact.Should().BeGreaterThan(0);
		(stats.Missed * 100).Should().BeLessThanOrEqualTo(stats.Calls, $"{stats.Missed} of {stats.Calls} flat calls miss an alignment, more than 1%");
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{stats.Missed} of {stats.Calls} flat calls miss an alignment; {stats}");
	}

	internal sealed class Stats
	{
		public int Calls;
		public int Missed;
		public int Exact;
		public int LongEdgeDummies;
		public int LabelDummies;
		public int HeldMargins;
		public int Marked;

		public override string ToString() =>
			$"{Exact} alignments exact, {LongEdgeDummies} long edge dummies, {LabelDummies} label dummies, {HeldMargins} nodes with margins held for self loops or end labels, {Marked} edges marked as type 1 conflicts";
	}

	/// <summary>Holds the call at ELK's state before <c>BKNodePlacer</c>, builds each layout and compares its size with the log's.</summary>
	private static void Score(RrkCall call, ElkLog log, Stats stats, List<string> problems)
	{
		var scratch = call.Scratch;
		var model = scratch.Model;
		var top = Hold(call, log, stats, problems);
		if (top < 0)
			return;

		var placer = scratch.Layered.NodePlacer;
		var balanced = log.Tasks.Select(t => t.Placement).FirstOrDefault(p => p is not null && p.Graph == call.Input.Root.Id);
		if (log.Fixed.Count != Alignments.Length || balanced is null || balanced.Sizes.Count != Alignments.Length)
		{
			problems.Add($"the log has {log.Fixed.Count} fixed alignments and {balanced?.Sizes.Count ?? 0} sizes of the balanced run");
			return;
		}

		for (var i = 0; i < Alignments.Length; i++)
		{
			var (alignment, alignmentName) = Alignments[i];
			placer.PlaceLayouts(model, top, alignment);
			var size = placer.Layout(0).LayoutSize();
			var logged = log.Fixed.Single(f => f.Alignment == alignmentName).Size;
			if (size == logged)
				stats.Exact++;
			else
				problems.Add($"{alignmentName} is {size}, not {logged}");
		}

		placer.PlaceLayouts(model, top, FixedAlignment.Balanced);
		for (var i = 0; i < Alignments.Length; i++)
		{
			var size = placer.Layout(i).LayoutSize();
			var logged = balanced.Sizes[i];
			if (logged.Alignment != Alignments[i].Name)
				problems.Add($"the balanced run logs {logged.Alignment} as its layout {i}");
			else if (size != logged.Size)
				problems.Add($"{logged.Alignment} of the balanced run is {size}, not {logged.Size}");
		}

		for (var edge = 0; edge < model.EdgeCount; edge++)
			stats.Marked += placer.IsMarked(edge) ? 1 : 0;
	}

	/// <summary>Puts the call's root graph in ELK's state before <c>BKNodePlacer</c> and returns it, or -1 with the reason in <paramref name="problems"/>.</summary>
	internal static int Hold(RrkCall call, ElkLog log, Stats stats, List<string> problems)
	{
		var scratch = call.Scratch;
		var graph = scratch.Graph;
		var model = scratch.Model;
		var lists = model.Lists;
		model.Reset();
		var top = scratch.Importer.ImportGraph(graph, model, 0);
		new GraphConfigurator().PrepareGraphForLayout(model, top);
		var direction = model.GraphDirection(top);
		var horizontal = direction is ReindeerRenderingKernel.Direction.Right or ReindeerRenderingKernel.Direction.Left;
		var mirrored = direction is ReindeerRenderingKernel.Direction.Left or ReindeerRenderingKernel.Direction.Up;
		var rootId = call.Input.Root.Id;

		var realNodes = RrkSizeTests.Items(model, model.LayerlessNodes(top)).ToList();
		foreach (var lnode in realNodes)
		{
			foreach (var port in RrkSizeTests.Items(model, model.Ports(lnode)))
			{
				var edge = RrkSizeTests.EdgeOf(model, port);
				if (model.IsSelfLoop(edge))
					model.SetSide(port, RrkSizeTests.SideOfEnd(call, model, edge, port));
			}
		}

		new GraphTransformer().Process(model, top, GraphTransformerMode.ToInputDirection);

		var layers = RrkSizeTests.Layers(log, rootId);
		if (layers is null)
		{
			problems.Add("the log has no layers of the root");
			return -1;
		}

		var layerOf = new Dictionary<int, int>();
		foreach (var lnode in realNodes)
		{
			var id = call.Nodes[model.NodeOrigin(lnode)].Id;
			var l = layers.ToList().FindIndex(layer => layer.Any(n => n.Id == id));
			if (l < 0)
			{
				problems.Add($"the log has no layer of {id}");
				return -1;
			}

			layerOf[lnode] = l;
		}

		// The edges P1 reversed, and the sides PortSideProcessor gives their ports.
		var edgeCount = model.EdgeCount;
		for (var edge = 0; edge < edgeCount; edge++)
		{
			if (model.IsSelfLoop(edge))
				continue;
			var (from, to) = (layerOf[model.PortNode(model.Source(edge))], layerOf[model.PortNode(model.Target(edge))]);
			if (from == to)
			{
				problems.Add($"the edge {call.Input.Edges[model.EdgeOrigin(edge)].Id} joins two nodes of layer {from}");
				return -1;
			}

			if (from > to)
				model.Reverse(edge);
			model.SetSide(model.Source(edge), PortSide.East);
			model.SetSide(model.Target(edge), PortSide.West);
		}

		new LabelDummyInserter().Process(model, top);
		var dummies = new Dictionary<int, List<(double Across, int Node, NodeType Type)>>();
		if (!PlaceLabelDummies(call, model, top, layers, mirrored, horizontal, layerOf, dummies, problems))
			return -1;
		stats.LabelDummies += layerOf.Count - realNodes.Count;

		if (!SplitLongEdges(call, model, top, horizontal, layerOf, layers, dummies, stats, problems))
			return -1;

		for (var l = 0; l < layers.Count; l++)
		{
			var layer = model.AddLayer(top);
			lists.Add(model.Layers(top), layer);
			var waiting = dummies.TryGetValue(l, out var list) ? list.OrderBy(d => d.Across).ToList() : [];
			foreach (var entry in layers[l])
			{
				int lnode;
				if (entry.Id is { } id)
				{
					lnode = realNodes.Find(n => call.Nodes[model.NodeOrigin(n)].Id == id);
				}
				else
				{
					var type = entry.DummyType == "label" ? NodeType.Label : NodeType.LongEdge;
					var index = waiting.FindIndex(d => d.Type == type);
					if (index < 0)
					{
						problems.Add($"layer {l} of the log has more {entry.DummyType} dummies than edges cross it");
						return -1;
					}

					lnode = waiting[index].Node;
					waiting.RemoveAt(index);
				}

				lists.Remove(model.LayerlessNodes(top), lnode);
				model.SetLayer(lnode, layer);
			}

			if (waiting.Count > 0)
			{
				problems.Add($"{waiting.Count} dummies of layer {l} have no place in the log");
				return -1;
			}
		}

		if (lists.Count(model.LayerlessNodes(top)) > 0)
		{
			problems.Add($"{lists.Count(model.LayerlessNodes(top))} nodes are in no logged layer");
			return -1;
		}

		foreach (var lnode in realNodes)
			RrkSizeTests.OrderPorts(call, model, lnode, horizontal, mirrored, afterPlacement: false);
		var calculator = new LabelAndNodeSizeProcessor();
		calculator.Process(model, top);
		if (realNodes.Where(n => RrkSizeTests.OrderPorts(call, model, n, horizontal, mirrored, afterPlacement: true)).ToList().Count > 0)
			calculator.Process(model, top);
		new InnermostNodeMarginCalculator().Process(model, top);
		stats.HeldMargins += HoldMargins(call, model, realNodes, horizontal, mirrored);

		foreach (var layer in RrkSizeTests.Items(model, model.Layers(top)))
		{
			foreach (var lnode in RrkSizeTests.Items(model, model.LayerNodes(layer)))
			{
				if (model.TypeOf(lnode) == NodeType.Label && LabelSideSelector.ApplyLabelSide(model, lnode, LabelSide.Below) != LabelSide.Inline)
				{
					problems.Add("a label dummy's labels are not inline");
					return -1;
				}
			}
		}

		return top;
	}

	/// <summary>
	/// Puts each label dummy in the layer of the log's label dummies its edge's recorded centre label lies in: the labels
	/// taken in their order along the layers and the log's label dummies in layer order. Records each dummy's place
	/// across the layers, where its edge's recorded route crosses its layer.
	/// </summary>
	private static bool PlaceLabelDummies(
		RrkCall call, RrkModel model, int top, IReadOnlyList<IReadOnlyList<ElkLogNode>> layers, bool mirrored, bool horizontal,
		Dictionary<int, int> layerOf, Dictionary<int, List<(double Across, int Node, NodeType Type)>> dummies, List<string> problems)
	{
		var graph = call.Scratch.Graph;
		var labelDummies = new List<(double Along, double Center, int Node, LayeredRoute Route)>();
		foreach (var lnode in RrkSizeTests.Items(model, model.LayerlessNodes(top)))
		{
			if (model.TypeOf(lnode) != NodeType.Label)
				continue;
			var edge = model.NodeOriginEdge(lnode);
			var origin = model.EdgeOrigin(edge);
			var label = model.Lists.Get(model.RepresentedLabels(lnode), 0);
			var route = call.Recorded.Edges[call.Input.Edges[origin].Id];
			var box = route.Labels[model.LabelOrigin(label) - graph.EdgeFirstLabel(origin)];
			var center = horizontal ? box.X + box.Width / 2 : box.Y + box.Height / 2;
			labelDummies.Add((mirrored ? -center : center, center, lnode, route));
		}

		var slots = new List<int>();
		for (var l = 0; l < layers.Count; l++)
			slots.AddRange(layers[l].Where(n => n.DummyType == "label").Select(_ => l));
		if (slots.Count != labelDummies.Count)
		{
			problems.Add($"{labelDummies.Count} centre labels for {slots.Count} label dummies");
			return false;
		}

		var ordered = labelDummies.OrderBy(d => d.Along).ToList();
		for (var i = 0; i < ordered.Count; i++)
		{
			var (_, center, lnode, route) = ordered[i];
			var across = AcrossAt(route, center, horizontal);
			if (double.IsNaN(across))
			{
				problems.Add($"the route of {call.Input.Edges[model.EdgeOrigin(model.NodeOriginEdge(lnode))].Id} does not cross the layer of its label");
				return false;
			}

			layerOf[lnode] = slots[i];
			Add(dummies, slots[i], (across, lnode, NodeType.Label));
		}

		return true;
	}

	/// <summary>
	/// Splits each edge that spans more than one layer with a long edge dummy in each layer between its ends, as
	/// <c>LongEdgeSplitter</c> does, and records each dummy's place across the layers, where its edge's recorded route
	/// crosses the layer at the middle of a recorded box of the layer.
	/// </summary>
	private static bool SplitLongEdges(
		RrkCall call, RrkModel model, int top, bool horizontal, Dictionary<int, int> layerOf,
		IReadOnlyList<IReadOnlyList<ElkLogNode>> layers, Dictionary<int, List<(double Across, int Node, NodeType Type)>> dummies,
		Stats stats, List<string> problems)
	{
		var middles = LayerMiddles(call, model, top, horizontal, layerOf, layers.Count);
		var edgeCount = model.EdgeCount;
		for (var edge = 0; edge < edgeCount; edge++)
		{
			if (model.IsSelfLoop(edge))
				continue;
			var from = layerOf[model.PortNode(model.Source(edge))];
			var to = layerOf[model.PortNode(model.Target(edge))];
			var route = call.Recorded.Edges[call.Input.Edges[model.EdgeOrigin(edge)].Id];
			var segment = edge;
			for (var l = from + 1; l < to; l++)
			{
				if (double.IsNaN(middles[l]))
				{
					problems.Add($"layer {l} has no recorded box");
					return false;
				}

				var across = AcrossAt(route, middles[l], horizontal);
				if (double.IsNaN(across))
				{
					problems.Add($"the route of {call.Input.Edges[model.EdgeOrigin(edge)].Id} does not cross layer {l}");
					return false;
				}

				var dummy = model.AddNode(top);
				model.SetType(dummy, NodeType.LongEdge);
				model.SetNodeOriginEdge(dummy, segment);
				model.SetPortConstraints(dummy, PortConstraints.FixedPos);
				model.Lists.Add(model.LayerlessNodes(top), dummy);
				segment = LongEdgeSplitter.SplitEdge(model, segment, dummy);
				layerOf[dummy] = l;
				Add(dummies, l, (across, dummy, NodeType.LongEdge));
				stats.LongEdgeDummies++;
			}
		}

		return true;
	}

	/// <summary>The middle along the layers of a recorded node box of each layer, or of a label box where it has no node, or NaN.</summary>
	private static double[] LayerMiddles(RrkCall call, RrkModel model, int top, bool horizontal, Dictionary<int, int> layerOf, int layerCount)
	{
		var graph = call.Scratch.Graph;
		var middles = Enumerable.Repeat(double.NaN, layerCount).ToArray();
		foreach (var lnode in RrkSizeTests.Items(model, model.LayerlessNodes(top)))
		{
			LayeredBox box;
			if (model.NodeOrigin(lnode) >= 0)
			{
				box = call.Recorded.Nodes[call.Nodes[model.NodeOrigin(lnode)].Id];
			}
			else if (model.TypeOf(lnode) == NodeType.Label && double.IsNaN(middles[layerOf[lnode]]))
			{
				var origin = model.EdgeOrigin(model.NodeOriginEdge(lnode));
				var label = model.Lists.Get(model.RepresentedLabels(lnode), 0);
				box = call.Recorded.Edges[call.Input.Edges[origin].Id].Labels[model.LabelOrigin(label) - graph.EdgeFirstLabel(origin)];
			}
			else
			{
				continue;
			}

			middles[layerOf[lnode]] = horizontal ? box.X + box.Width / 2 : box.Y + box.Height / 2;
		}

		return middles;
	}

	private static void Add(Dictionary<int, List<(double Across, int Node, NodeType Type)>> dummies, int layer, (double, int, NodeType) dummy)
	{
		if (!dummies.TryGetValue(layer, out var list))
			dummies[layer] = list = [];
		list.Add(dummy);
	}

	/// <summary>
	/// Where the route runs across the layers at <paramref name="along"/>: on the segment of the route that runs along
	/// the layers there, or NaN. An orthogonal route turns only between layers, so a place inside a layer is on such a
	/// segment. The two ends of such a segment may differ in the last place, as ELK's sums leave them.
	/// </summary>
	private static double AcrossAt(LayeredRoute route, double along, bool horizontal)
	{
		var points = route.Points;
		for (var i = 0; i + 1 < points.Count; i++)
		{
			var (a0, c0) = horizontal ? (points[i].X, points[i].Y) : (points[i].Y, points[i].X);
			var (a1, c1) = horizontal ? (points[i + 1].X, points[i + 1].Y) : (points[i + 1].Y, points[i + 1].X);
			if (Math.Abs(c0 - c1) <= 1e-9 * Math.Max(1.0, Math.Abs(c0)) && Math.Min(a0, a1) <= along && along <= Math.Max(a0, a1))
				return c0;
		}

		return double.NaN;
	}

	/// <summary>
	/// Widens the margins of each node with a self loop or an end label to cover what its self loops' recorded bends and
	/// labels and its end labels' recorded boxes reach past its recorded box, turned to the internal direction. Without
	/// <paramref name="endLabels"/>, only the self loops count. Returns the number of nodes it widened.
	/// </summary>
	internal static int HoldMargins(RrkCall call, RrkModel model, List<int> realNodes, bool horizontal, bool mirrored, bool endLabels = true)
	{
		var graph = call.Scratch.Graph;
		var reach = new Dictionary<int, List<LayeredBox>>();
		for (var edge = 0; edge < model.EdgeCount; edge++)
		{
			var origin = model.EdgeOrigin(edge);
			if (origin < 0 || !call.Recorded.Edges.TryGetValue(call.Input.Edges[origin].Id, out var route))
				continue;
			if (model.IsSelfLoop(edge))
			{
				var node = model.PortNode(model.Source(edge));
				for (var i = 1; i < route.Points.Count - 1; i++)
					Reach(reach, node, new LayeredBox(route.Points[i].X, route.Points[i].Y, 0, 0));
				foreach (var label in RrkSizeTests.Items(model, model.EdgeLabels(edge)))
					Reach(reach, node, route.Labels[model.LabelOrigin(label) - graph.EdgeFirstLabel(origin)]);
				continue;
			}

			if (!endLabels)
				continue;
			foreach (var label in RrkSizeTests.Items(model, model.EdgeLabels(edge)))
			{
				var placement = model.LabelPlacement(label);
				if (placement is not (EdgeLabelPlacement.Head or EdgeLabelPlacement.Tail))
					continue;
				var node = model.PortNode(placement == EdgeLabelPlacement.Head ? model.Target(edge) : model.Source(edge));
				Reach(reach, node, route.Labels[model.LabelOrigin(label) - graph.EdgeFirstLabel(origin)]);
			}
		}

		foreach (var (node, boxes) in reach)
		{
			var box = call.Recorded.Nodes[call.Nodes[model.NodeOrigin(node)].Id];
			var left = boxes.Max(b => box.X - b.X);
			var right = boxes.Max(b => b.X + b.Width - (box.X + box.Width));
			var up = boxes.Max(b => box.Y - b.Y);
			var down = boxes.Max(b => b.Y + b.Height - (box.Y + box.Height));
			var (top, bottom, before, after) = horizontal
				? (up, down, mirrored ? right : left, mirrored ? left : right)
				: (left, right, mirrored ? down : up, mirrored ? up : down);
			Widen(model, node, RrkModel.Top, top);
			Widen(model, node, RrkModel.Bottom, bottom);
			Widen(model, node, RrkModel.Left, before);
			Widen(model, node, RrkModel.Right, after);
		}

		return reach.Count(r => realNodes.Contains(r.Key));
	}

	private static void Reach(Dictionary<int, List<LayeredBox>> reach, int node, LayeredBox box)
	{
		if (!reach.TryGetValue(node, out var list))
			reach[node] = list = [];
		list.Add(box);
	}

	private static void Widen(RrkModel model, int node, int side, double margin)
	{
		if (margin > model.NodeMargin[node * 4 + side])
			model.NodeMargin[node * 4 + side] = margin;
	}
}
