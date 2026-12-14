
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// ELK's state before P5 across the layers, held from the recording on a flat call that the driver of
/// <see cref="ElkLayered"/> has laid out up to <see cref="LayerSweepCrossingMinimizer"/>, for <see cref="RrkTrackTests"/> and
/// <see cref="RrkRouteTests"/>.
/// </summary>
/// <remarks>
/// The driver gives ELK's layers, long-edge dummies and port sides. Self loops leave the graph, as
/// <c>SelfLoopPreProcessor</c> takes them out. A recorded route holds the anchor of each long-edge dummy, which
/// <c>LongEdgeJoiner</c> adds because mermaid sets <c>unnecessaryBendpoints</c>, and these are dropped from
/// <see cref="Routes"/>. Each real node's port's place across the layers is its recorded end, and each
/// dummy's ports lie where its edge's recorded route crosses the dummy's layer. A layer's span along the graph comes from
/// its real nodes' recorded boxes, or, for a layer without one, from the dummies' anchors and the centre labels between
/// its neighbours. A long-edge dummy's ports lie at its recorded anchor where the route has one for each such dummy.
/// Each layer holds its nodes, and each node its ports, in the order of their places, which
/// <c>BKNodePlacer</c> keeps, except on a crammed side, which <see cref="LabelAndNodeSizeProcessor"/> places backwards.
/// Every node's place across the layers is 0 and its ports' places are absolute. <see cref="LabelAndNodeSizeProcessor"/>
/// has sized the real nodes and placed their ports along the layers.
/// </remarks>
internal sealed class RrkHeldRoutes
{
	public readonly RrkCall Call;
	public readonly RrkModel Model;
	public readonly int Top;
	public readonly bool Horizontal;
	public readonly bool Mirrored;

	/// <summary>-1 where the internal direction runs against the recording's along the layers, else 1.</summary>
	public readonly double Sign;

	/// <summary>What the export adds to a place across the layers.</summary>
	public readonly double OffAcross;

	public readonly int LayerCount;
	public readonly Dictionary<int, int> LayerIndex = [];

	/// <summary>The pieces of each original edge, by the edge's index in the input, in layer order.</summary>
	public readonly Dictionary<int, List<int>> Pieces = [];

	/// <summary>Each original edge's recorded route in the internal direction, without its dummies' anchors.</summary>
	public readonly Dictionary<int, List<LayeredPoint>> Routes = [];

	/// <summary>The x of the vertical segments of each original edge's route, in the internal direction.</summary>
	public readonly Dictionary<int, List<double>> VerticalsOf = [];

	/// <summary>The place across the layers held for each port.</summary>
	public readonly Dictionary<int, double> Key = [];

	/// <summary>The number of nodes with a crammed side.</summary>
	public int Crammed;

	private readonly double[] _low;
	private readonly double[] _high;
	private readonly List<(double From, double To)> _inLayers = [];
	private readonly List<double> _gaps = [];
	private readonly Dictionary<int, List<LayeredPoint>> _anchors = [];

	private RrkHeldRoutes(RrkCall call, int top)
	{
		Call = call;
		Model = call.Scratch.Model;
		Top = top;
		var direction = Model.GraphDirection(top);
		Horizontal = direction is ReindeerRenderingKernel.Direction.Right or ReindeerRenderingKernel.Direction.Left;
		Mirrored = direction is ReindeerRenderingKernel.Direction.Left or ReindeerRenderingKernel.Direction.Up;
		Sign = Mirrored ? -1.0 : 1.0;
		OffAcross = ElkGraphLayoutTransferrer.OffsetY(Model, top) + 0.0;
		var layers = Model.Layers(top);
		LayerCount = Model.Lists.Count(layers);
		for (var l = 0; l < LayerCount; l++)
			LayerIndex[Model.Lists.Get(layers, l)] = l;
		_low = new double[LayerCount];
		_high = new double[LayerCount];
	}

	public double Across(LayeredPoint p) => Horizontal ? p.Y : p.X;

	public double Along(LayeredPoint p) => Horizontal ? p.X : p.Y;

	/// <summary>The index of the layer of the piece's source.</summary>
	public int LayerOf(int piece) => LayerIndex[Model.Layer(Model.PortNode(Model.Source(piece)))];

	/// <summary>The layer at <paramref name="index"/> of the graph's layers.</summary>
	public int LayerAt(int index) => Model.Lists.Get(Model.Layers(Top), index);

	/// <summary>Holds the call at ELK's state before P5 across the layers, or returns null with a problem where it cannot.</summary>
	public static RrkHeldRoutes? Hold(RrkCall call, int top, List<string> problems)
	{
		var held = new RrkHeldRoutes(call, top);
		return held.Hold(problems) ? held : null;
	}

	private bool Hold(List<string> problems)
	{
		var model = Model;
		var lists = model.Lists;
		for (var edge = 0; edge < model.EdgeCount; edge++)
		{
			if (model.Source(edge) >= 0 && model.IsSelfLoop(edge))
			{
				model.SetSource(edge, -1);
				model.SetTarget(edge, -1);
			}
		}

		// The along span of each layer's real nodes, in the internal direction.
		Array.Fill(_low, double.NaN);
		Array.Fill(_high, double.NaN);
		for (var node = 0; node < model.NodeCount; node++)
		{
			var origin = model.NodeOrigin(node);
			if (origin < 0 || model.Layer(node) < 0)
				continue;
			var box = Call.Recorded.Nodes[Call.Nodes[origin].Id];
			var (start, end) = Horizontal ? (box.X, box.X + box.Width) : (box.Y, box.Y + box.Height);
			var (a, b) = Mirrored ? (-end, -start) : (start, end);
			var l = LayerIndex[model.Layer(node)];
			_low[l] = double.IsNaN(_low[l]) ? a : Math.Min(_low[l], a);
			_high[l] = double.IsNaN(_high[l]) ? b : Math.Max(_high[l], b);
		}

		// Each original edge's pieces in the internal direction, and its recorded route turned the same way, without
		// the anchors of the long-edge dummies, which lie on a horizontal run between its neighbours.
		for (var edge = 0; edge < model.EdgeCount; edge++)
		{
			if (model.Source(edge) < 0 || model.EdgeOrigin(edge) < 0)
				continue;
			var origin = model.EdgeOrigin(edge);
			if (!Pieces.TryGetValue(origin, out var list))
				Pieces[origin] = list = [];
			list.Add(edge);
		}

		foreach (var (origin, list) in Pieces)
		{
			list.Sort((x, y) => LayerOf(x).CompareTo(LayerOf(y)));
			var input = Call.Input.Edges[origin];
			if (!Call.Recorded.Edges.TryGetValue(input.Id, out var route) || route.Points.Count < 2)
			{
				problems.Add($"{input.Id} has no recorded route");
				return false;
			}

			var all = model.IsReversed(list[0]) ? Enumerable.Reverse(route.Points).ToList() : [.. route.Points];
			var points = new List<LayeredPoint> { all[0] };
			var anchors = new List<LayeredPoint>();
			for (var i = 1; i < all.Count - 1; i++)
			{
				if (SameRun(all[i - 1], all[i]) && SameRun(all[i + 1], all[i]))
				{
					_inLayers.Add((Sign * Along(all[i]), Sign * Along(all[i])));
					anchors.Add(all[i]);
				}
				else
				{
					points.Add(all[i]);
				}
			}

			_anchors[origin] = anchors;

			points.Add(all[^1]);
			Routes[origin] = points;
			if (points.Count % 2 != 0)
			{
				problems.Add($"{input.Id} has a route of {points.Count} points without its dummies' anchors");
				return false;
			}

			var verticals = new List<double>();
			for (var i = 1; i + 1 < points.Count - 1; i += 2)
				verticals.Add(Sign * Along(points[i]));
			VerticalsOf[origin] = verticals;
			_gaps.AddRange(verticals);
			if (route.Labels.Count == input.Labels.Length)
			{
				for (var i = 0; i < input.Labels.Length; i++)
				{
					if (input.Labels[i].Placement != LabelPlacement.Center)
						continue;
					var box = route.Labels[i];
					var (from, to) = Horizontal ? (box.X, box.X + box.Width) : (box.Y, box.Y + box.Height);
					_inLayers.Add(Mirrored ? (-to, -from) : (from, to));
				}
			}
		}

		FillLayersWithoutRealNodes();
		SwitchLabelDummies();
		if (Misplaced.Count > 0)
		{
			problems.Add(Misplaced[0]);
			return false;
		}

		// A real node's port lies at its recorded end. Run r of a route lies at the y of its point 2r, after r vertical
		// segments, and the last run ends at the target.
		foreach (var (origin, list) in Pieces)
		{
			var points = Routes[origin];
			var verticals = VerticalsOf[origin];
			SetPort(model.Source(list[0]), Across(points[0]));
			SetPort(model.Target(list[^1]), Across(points[^1]));
			var anchors = _anchors[origin];
			var longEdgeDummies = 0;
			for (var p = 0; p + 1 < list.Count; p++)
				longEdgeDummies += model.TypeOf(model.PortNode(model.Target(list[p]))) == NodeType.LongEdge ? 1 : 0;
			var anchor = 0;
			for (var p = 0; p + 1 < list.Count; p++)
			{
				var dummy = model.PortNode(model.Target(list[p]));
				var l = LayerIndex[model.Layer(dummy)];
				var (from, to) = Span(l);
				var before = verticals.Count(v => v < from);
				if (verticals.Any(v => v >= from && v <= to))
				{
					problems.Add($"{Call.Input.Edges[origin].Id} turns where it crosses layer {l}");
					return false;
				}

				// A long-edge dummy has the y of its recorded anchor where the route has one for each. Any other dummy
				// right before a turn has the y of the turn's first bend, which can differ from the run's start in the
				// last bit, and any other the y where its run starts.
				var nextLayer = l + 1 < LayerCount ? Span(l + 1).From : double.PositiveInfinity;
				var y = before < verticals.Count && verticals[before] < nextLayer
					? Across(points[2 * before + 1])
					: Across(points[Math.Min(2 * before, points.Count - 1)]);
				if (model.TypeOf(dummy) == NodeType.LongEdge && anchors.Count == longEdgeDummies)
				{
					y = Across(anchors[anchor]);
					anchor++;
				}
				SetPort(model.Target(list[p]), y);
				SetPort(model.Source(list[p + 1]), y);
			}
		}

		// Each layer and each node's ports in the order of their places across the layers.
		for (var l = 0; l < LayerCount; l++)
		{
			var nodes = model.LayerNodes(LayerAt(l));
			var ordered = Items(model, nodes).Select((n, i) => (Node: n, Index: i, Key: NodeKey(n))).OrderBy(n => n.Key).ThenBy(n => n.Index).Select(n => n.Node).ToList();
			lists.Clear(nodes);
			foreach (var node in ordered)
			{
				lists.Add(nodes, node);
				model.NodeY[node] = 0;
				var ports = Items(model, model.Ports(node)).ToList();
				var sorted = ports.Where(p => model.Side(p) is not (PortSide.East or PortSide.West))
					.Concat(ports.Where(p => model.Side(p) == PortSide.East).OrderBy(p => model.PortY[p]))
					.Concat(ports.Where(p => model.Side(p) == PortSide.West).OrderByDescending(p => model.PortY[p]))
					.ToList();
				lists.Clear(model.Ports(node));
				foreach (var port in sorted)
					lists.Add(model.Ports(node), port);
			}
		}

		// LabelAndNodeSizeProcessor places a crammed side's ports backwards, so a side it steps backwards on runs
		// against their places in ELK's list. Its places across the layers give way to the held ones.
		var held = Enumerable.Range(0, model.PortCount).Select(p => (model.PortY[p], model.PortAnchorY[p])).ToList();
		new LabelAndNodeSizeProcessor().Process(model, Top);
		for (var node = 0; node < model.NodeCount; node++)
		{
			if (model.NodeOrigin(node) < 0 || model.Layer(node) < 0)
				continue;
			var ports = Items(model, model.Ports(node)).ToList();
			var east = ports.Where(p => model.Side(p) == PortSide.East).ToList();
			var west = ports.Where(p => model.Side(p) == PortSide.West).ToList();
			var turnEast = east.Count > 1 && model.PortY[east[0]] > model.PortY[east[^1]];
			var turnWest = west.Count > 1 && model.PortY[west[0]] < model.PortY[west[^1]];
			if (!turnEast && !turnWest)
				continue;
			Crammed++;
			var sorted = ports.Where(p => model.Side(p) is not (PortSide.East or PortSide.West))
				.Concat(turnEast ? Enumerable.Reverse(east) : east)
				.Concat(turnWest ? Enumerable.Reverse(west) : west)
				.ToList();
			lists.Clear(model.Ports(node));
			foreach (var port in sorted)
				lists.Add(model.Ports(node), port);
		}

		for (var port = 0; port < model.PortCount; port++)
			(model.PortY[port], model.PortAnchorY[port]) = held[port];
		for (var node = 0; node < model.NodeCount; node++)
			model.NodeY[node] = 0;
		return true;
	}

	/// <summary>The number of label dummies <see cref="LabelDummySwitcher"/> moved to another layer.</summary>
	public int Switched;

	/// <summary>The label dummies <see cref="LabelDummySwitcher"/> left in a layer that its edge's recorded centre label does not lie in.</summary>
	public readonly List<string> Misplaced = [];

	/// <summary>
	/// Runs <see cref="LabelDummySwitcher"/>, which moves each label dummy to the middle layer of its edge, and notes each
	/// label dummy whose layer does not hold the middle of its edge's recorded centre label.
	/// </summary>
	private void SwitchLabelDummies()
	{
		var model = Model;
		var layerBefore = new Dictionary<int, int>();
		for (var node = 0; node < model.NodeCount; node++)
		{
			if (model.TypeOf(node) == NodeType.Label && model.Layer(node) >= 0)
				layerBefore[node] = model.Layer(node);
		}

		new LabelDummySwitcher().Process(model, Top);
		foreach (var (node, layer) in layerBefore)
		{
			if (model.Layer(node) != layer)
				Switched++;
			var origin = model.EdgeOrigin(model.NodeOriginEdge(node));
			var input = Call.Input.Edges[origin];
			var centre = Array.FindIndex(input.Labels, l => l.Placement == LabelPlacement.Center);
			if (centre < 0 || !Call.Recorded.Edges.TryGetValue(input.Id, out var route) || route.Labels.Count != input.Labels.Length)
				continue;
			var box = route.Labels[centre];
			var middle = Sign * (Horizontal ? box.X + box.Width / 2 : box.Y + box.Height / 2);
			var l = LayerIndex[model.Layer(node)];
			var (from, to) = Span(l);
			if (middle < from || middle > to)
				Misplaced.Add($"{input.Id} has its label dummy in layer {l}, which its recorded label does not lie in");
		}
	}

	/// <summary>A layer's along span, or for a layer without a real node the space between its neighbours that have one.</summary>
	public (double From, double To) Span(int l)
	{
		if (!double.IsNaN(_low[l]))
			return (_low[l], _high[l]);
		var from = double.NegativeInfinity;
		for (var i = l - 1; i >= 0 && double.IsNegativeInfinity(from); i--)
			from = double.IsNaN(_high[i]) ? from : _high[i];
		var to = double.PositiveInfinity;
		for (var i = l + 1; i < LayerCount && double.IsPositiveInfinity(to); i++)
			to = double.IsNaN(_low[i]) ? to : _low[i];
		return (from, to);
	}

	// ELK's export can give an end and the bend beside it on one run ends a unit in the last place apart.
	private bool SameRun(LayeredPoint p, LayeredPoint q) => Math.Abs(Across(p) - Across(q)) <= 1e-9 * Math.Max(1.0, Math.Abs(Across(q)));

	private void SetPort(int port, double across)
	{
		Model.PortAnchorY[port] = 0;
		var offAcross = OffAcross;
		Model.PortY[port] = RrkCall.Solve(y => 0.0 + 0.0 + y + 0.0 + offAcross, across, across - offAcross);
		Key[port] = Model.PortY[port];
	}

	// The span of each run of layers without a real node, from the dummies' anchors and the centre labels between its
	// neighbours, where they fall into as many groups between the vertical segments as the run has layers.
	private void FillLayersWithoutRealNodes()
	{
		var l = 0;
		while (l < LayerCount)
		{
			if (!double.IsNaN(_low[l]))
			{
				l++;
				continue;
			}

			var first = l;
			while (l < LayerCount && double.IsNaN(_low[l]))
				l++;
			var from = first > 0 ? _high[first - 1] : double.NegativeInfinity;
			var to = l < LayerCount ? _low[l] : double.PositiveInfinity;
			var groups = new List<(double From, double To)>();
			foreach (var item in _inLayers.Where(i => i.From > from && i.To < to).OrderBy(i => i.From))
			{
				if (groups.Count > 0 && !_gaps.Any(g => g > groups[^1].To && g < item.From))
					groups[^1] = (groups[^1].From, Math.Max(groups[^1].To, item.To));
				else
					groups.Add(item);
			}

			if (groups.Count != l - first)
				continue;
			for (var i = 0; i < groups.Count; i++)
				(_low[first + i], _high[first + i]) = groups[i];
		}
	}

	private double NodeKey(int node)
	{
		var origin = Model.NodeOrigin(node);
		if (origin >= 0)
		{
			var box = Call.Recorded.Nodes[Call.Nodes[origin].Id];
			return Horizontal ? box.Y : box.X;
		}

		foreach (var port in Items(Model, Model.Ports(node)))
		{
			if (Key.TryGetValue(port, out var y))
				return y + OffAcross;
		}

		return double.NaN;
	}

	public static IEnumerable<int> Items(RrkModel model, int list)
	{
		for (var i = 0; i < model.Lists.Count(list); i++)
			yield return model.Lists.Get(list, i);
	}
}
