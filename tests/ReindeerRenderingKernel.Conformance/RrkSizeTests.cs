
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The new engine's node sizes, port positions and margins on every recorded flat ELK call, with the stages before
/// them and the placement after them held at ELK's state: <see cref="LabelAndNodeSizeProcessor"/>,
/// <see cref="InnermostNodeMarginCalculator"/>, <see cref="LayerSizeAndGraphHeightCalculator"/> and
/// <see cref="LGraphUtil.PlaceNodesHorizontally"/> must give every node's size and every route's ends exactly, and the
/// place of each node in its layer where only these stages set the layer's size.
/// </summary>
/// <remarks>
/// ELK's state comes from its log and the recording. The layers and their order, dummies included, are those
/// <c>BKNodePlacer</c> logs. An edge whose source is in a later layer than its target is reversed while the layers are
/// placed, as <c>DepthFirstCycleBreaker</c> leaves it, and its ports take the sides <c>PortSideProcessor</c> gives
/// that. A self loop's ports take the side of the node's box their recorded ends lie on. The ports of each side are in
/// the order of their recorded ends, which is what <c>LayerSweepCrossingMinimizer</c> leaves for the placement to
/// follow. A label dummy is as wide as its edge's centre label, matched by the order of the recorded labels along the
/// layers. Each node's place across the layers, where <c>BKNodePlacer</c> puts it, and the offset of each layer, where
/// <c>OrthogonalEdgeRouter</c> puts it, are solved from the recording. <see cref="EndLabelPreprocessor"/> widens the
/// margins of a node with an end label after <see cref="InnermostNodeMarginCalculator"/>, and
/// <see cref="EndLabelPostprocessor"/> places the end labels by the nodes' places. A node with a self loop has the
/// margins <c>SelfLoopRouter</c> gives it held from its loops' recorded bends and labels, and its layer is held from the
/// recording node by node. For <see cref="RrkEndLabelTests"/>, each dummy's place across the layers is held from its
/// recorded label or anchor, so <see cref="LayerSizeAndGraphHeightCalculator"/> gives the canvas across the layers.
/// </remarks>
public sealed class RrkSizeTests
{
	private const int MaxReported = 20;

	/// <summary>The cases whose ends across the layers no offset of the graph holds exactly, and their issue.</summary>
	private const string ExactFile = "Fixtures/rrk-exact.txt";

	/// <summary>How far an end across the layers may be from the recorded one where the offset is not held exactly.</summary>
	internal const int RoundingUnits = 4;

	/// <summary>The four class cases of #643: a class inside a namespace of the same id.</summary>
	private static readonly string[] SameIdClasses =
	[
		"class/fuzz-123fb30a7756c89b",
		"class/fuzz-19b221aa64829d0f",
		"class/fuzz-47c5685bbbc1348e",
		"class/fuzz-6f220ee96d5de966",
	];

	[VerifyTest]
	public void EveryFlatCallHasElksNodeSizesPortPositionsAndMargins()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		var problems = new List<string>();
		var rounded = new HashSet<string>(StringComparer.Ordinal);
		var stats = new Stats();
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (call.Input.Root.Children.Any(n => n.Children.Count > 0))
				continue;
			var graph = call.Fill();
			if (!graph.IsLayered(0))
				continue;
			stats.Calls++;
			if (!logs.TryGetValue((name, record.Number), out var log))
			{
				problems.Add($"{name} layout {record.Number}: no log");
				continue;
			}

			var found = new List<string>();
			if (!Score(call, log, stats, found))
				rounded.Add(name);
			if (found.Count > 0)
			{
				stats.Failed++;
				problems.Add($"{name} layout {record.Number}: {string.Join("; ", found.Take(3))}");
			}
		}

		var listed = ListedCases();
		problems.AddRange(rounded.Except(listed).Order(StringComparer.Ordinal).Select(c => $"{c} holds its ends across the layers only to their rounding, and {ExactFile} does not list it"));
		problems.AddRange(listed.Except(rounded).Order(StringComparer.Ordinal).Select(c => $"{c} is listed in {ExactFile} and is exact: remove it"));
		stats.Calls.Should().BeGreaterThan(0);
		stats.Ports.Should().BeGreaterThan(0);
		stats.Placed.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{stats.Failed} of {stats.Calls} flat calls differ, {rounded.Count} held to their rounding; {stats}");
	}

	/// <summary>The cases of <see cref="ExactFile"/> under its issue line of #720: each line without a leading '#' and without a space.</summary>
	private static HashSet<string> ListedCases()
	{
		var cases = new HashSet<string>(StringComparer.Ordinal);
		var under = false;
		foreach (var line in File.ReadLines(Path.Combine(CorpusCheck.RepositoryRoot, "tests", "ReindeerRenderingKernel.Conformance", ExactFile)))
		{
			if (line.Length == 0 || line[0] == '#')
				continue;
			if (line.Contains(' ', StringComparison.Ordinal))
				under = line.StartsWith("bug #720 the ends across the layers ", StringComparison.Ordinal);
			else if (under)
				cases.Add(line);
		}

		return cases;
	}

	[VerifyTest]
	[Row("class/fuzz-123fb30a7756c89b")]
	[Row("class/fuzz-19b221aa64829d0f")]
	[Row("class/fuzz-47c5685bbbc1348e")]
	[Row("class/fuzz-6f220ee96d5de966")]
	public void TheClassOfANamespaceOfTheSameIdIsSized60By110(string name)
	{
		SameIdClasses.Should().Contain(name);
		var record = ElkRecords.Read(Path.Combine(CorpusCheck.CorpusRoot, name + ".elk.txt")).Single();
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		var classNode = FillSameIdCall(graph, record.Input);
		var classId = record.Input.Nodes[classNode].Id;

		var model = scratch.Model;
		model.Reset();
		scratch.Importer.ImportGraph(graph, model, 0);
		var lnode = scratch.Importer.LNodeOf(classNode);
		var lgraph = model.NodeGraph(lnode);
		var transformer = new GraphTransformer();
		transformer.Process(model, lgraph, GraphTransformerMode.ToInputDirection);
		var layer = model.AddLayer(lgraph);
		model.Lists.Add(model.Layers(lgraph), layer);
		foreach (var node in Items(model, model.LayerlessNodes(lgraph)).ToList())
		{
			model.Lists.Remove(model.LayerlessNodes(lgraph), node);
			model.SetLayer(node, layer);
		}

		new LabelAndNodeSizeProcessor().Process(model, lgraph);
		transformer.Process(model, lgraph, GraphTransformerMode.ToInternalLtr);

		model.NodeWidth[lnode].Should().Be(60);
		model.NodeHeight[lnode].Should().Be(110);
		var recorded = record.Output.Places.Last(p => p.Id == classId);
		model.NodeWidth[lnode].Should().Be(recorded.Width);
		model.NodeHeight[lnode].Should().Be(recorded.Height);
		var label = model.Lists.Get(model.NodeLabels(lnode), 0);
		var recordedLabel = record.Output.Labels.Last(l => l.OwnerKind == "node" && l.Owner == classId);
		model.LabelX[label].Should().Be(recordedLabel.X);
		model.LabelY[label].Should().Be(recordedLabel.Y);
	}

	/// <summary>
	/// Fills the graph from a call whose class has its namespace's id. A node's parent is the last node of its parent's
	/// id added before it, and the options and labels of an id are the last node's of that id, the class's, as the
	/// recording keeps one set of them for the id. Returns the class's node.
	/// </summary>
	private static int FillSameIdCall(RrkGraph graph, ElkInput input)
	{
		graph.Reset();
		var last = new Dictionary<string, int>(StringComparer.Ordinal);
		for (var i = 0; i < input.Nodes.Count; i++)
		{
			var node = input.Nodes[i];
			var id = graph.AddNode(node.Parent is null ? -1 : last[node.Parent], node.Width ?? 0, node.Height ?? 0);
			id.Should().Be(i);
			last[node.Id] = id;
		}

		var classNode = -1;
		foreach (var option in input.Options.Where(o => o.OwnerKind == "node" && !o.IsProperty))
		{
			var node = last[option.Owner];
			switch (option.Key)
			{
				case "elk.direction":
					graph.SetDirection(node, option.Value switch
					{
						"UP" => ReindeerRenderingKernel.Direction.Up,
						"RIGHT" => ReindeerRenderingKernel.Direction.Right,
						"LEFT" => ReindeerRenderingKernel.Direction.Left,
						_ => ReindeerRenderingKernel.Direction.Down,
					});
					break;
				case "nodeSize.minimum" when !graph.HasChildren(node):
					var pair = option.Value.Trim('(', ')').Split(',');
					graph.SetMinimumSize(node, double.Parse(pair[0], System.Globalization.CultureInfo.InvariantCulture), double.Parse(pair[1], System.Globalization.CultureInfo.InvariantCulture));
					classNode = node;
					break;
			}
		}

		var label = input.Labels.Single(l => l.OwnerKind == "node" && last[l.Owner] == classNode);
		graph.SetNodeLabel(classNode, label.Width ?? 0, label.Height ?? 0);
		return classNode;
	}

	internal sealed class Stats
	{
		public int Calls;
		public int Failed;
		public int Nodes;
		public int Ports;
		public int Placed;
		public int HeldLayers;
		public int LabelDummies;
		public int Rounded;

		public override string ToString() =>
			$"{Nodes} node sizes, {Ports} route ends, {Placed} nodes placed in their layers, {HeldLayers} layers held for self loops, {LabelDummies} label dummies, {Rounded} calls held across the layers to the rounding of their ends";
	}

	/// <summary>
	/// Holds the call at ELK's state round the stage, runs the stage and compares its result with the recording. Returns
	/// false when no offset of the graph holds the ends across the layers exactly, and they are compared to within
	/// <see cref="RoundingUnits"/> units in the last place. <paramref name="endLabels"/>, when given, compares the end
	/// label boxes and the canvas across the layers.
	/// </summary>
	internal static bool Score(RrkCall call, ElkLog log, Stats stats, List<string> problems, RrkEndLabelScore? endLabels = null)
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
		var offAlong = horizontal ? ElkGraphLayoutTransferrer.OffsetX(model, top) : ElkGraphLayoutTransferrer.OffsetY(model, top);
		var offAcross = horizontal ? ElkGraphLayoutTransferrer.OffsetY(model, top) : ElkGraphLayoutTransferrer.OffsetX(model, top);
		var rootId = call.Input.Root.Id;
		var rootBox = call.Recorded.Nodes[rootId];

		// Self loops keep the side their recorded ends lie on, set before the graph is turned to the internal direction.
		var realNodes = Items(model, model.LayerlessNodes(top)).ToList();
		if (realNodes.Count == 0)
			return true;
		foreach (var lnode in realNodes)
		{
			foreach (var port in Items(model, model.Ports(lnode)))
			{
				var edge = EdgeOf(model, port);
				if (model.IsSelfLoop(edge))
					model.SetSide(port, SideOfEnd(call, model, edge, port));
			}
		}

		var transformer = new GraphTransformer();
		transformer.Process(model, top, GraphTransformerMode.ToInputDirection);

		var layers = Layers(log, rootId);
		if (layers is null)
		{
			problems.Add("the log has no layers of the root");
			return true;
		}

		var layerOf = new Dictionary<int, int>();
		var labelDummies = new List<(int Layer, int Node)>();
		var longEdgeDummies = new Dictionary<int, List<int>>();
		var layerIds = new List<int>();
		for (var l = 0; l < layers.Count; l++)
		{
			var layer = model.AddLayer(top);
			lists.Add(model.Layers(top), layer);
			layerIds.Add(layer);
			foreach (var entry in layers[l])
			{
				int lnode;
				if (entry.Id is { } id)
				{
					var index = call.Nodes.FindIndex(n => n.Id == id);
					lnode = index < 0 ? -1 : scratch.Importer.LNodeOf(index);
					if (lnode < 0)
					{
						problems.Add($"the logged node {id} is not in the run");
						return true;
					}

					lists.Remove(model.LayerlessNodes(top), lnode);
				}
				else
				{
					lnode = model.AddNode(top);
					switch (entry.DummyType)
					{
						case "long_edge":
							model.SetType(lnode, NodeType.LongEdge);
							if (!longEdgeDummies.TryGetValue(l, out var inLayer))
								longEdgeDummies[l] = inLayer = [];
							inLayer.Add(lnode);
							break;
						case "label":
							model.SetType(lnode, NodeType.Label);
							labelDummies.Add((l, lnode));
							break;
						default:
							problems.Add($"the log has a dummy of type {entry.DummyType}");
							return true;
					}
				}

				model.SetLayer(lnode, layer);
				layerOf[lnode] = l;
			}
		}

		if (lists.Count(model.LayerlessNodes(top)) > 0)
		{
			problems.Add($"{lists.Count(model.LayerlessNodes(top))} nodes are in no logged layer");
			return true;
		}

		var dummyLabels = new Dictionary<int, (int Edge, int Label)>();
		if (!SizeLabelDummies(call, model, mirrored, horizontal, labelDummies, dummyLabels, problems))
			return true;
		stats.LabelDummies += labelDummies.Count;

		// The sides PortSideProcessor gives, with the edges P1 reversed.
		var reversed = new List<int>();
		for (var edge = 0; edge < model.EdgeCount; edge++)
		{
			if (model.IsSelfLoop(edge))
				continue;
			var source = model.Source(edge);
			var target = model.Target(edge);
			var backwards = layerOf[model.PortNode(source)] > layerOf[model.PortNode(target)];
			if (layerOf[model.PortNode(source)] == layerOf[model.PortNode(target)])
			{
				problems.Add($"the edge {call.Input.Edges[model.EdgeOrigin(edge)].Id} joins two nodes of one layer");
				return true;
			}

			model.SetSide(source, backwards ? PortSide.West : PortSide.East);
			model.SetSide(target, backwards ? PortSide.East : PortSide.West);
			if (backwards)
				reversed.Add(edge);
		}

		// Each side's ports in the order of their recorded ends, turned where the placement steps backwards.
		foreach (var lnode in realNodes)
			OrderPorts(call, model, lnode, horizontal, mirrored, afterPlacement: false);
		var calculator = new LabelAndNodeSizeProcessor();
		calculator.Process(model, top);
		var turned = realNodes.Where(n => OrderPorts(call, model, n, horizontal, mirrored, afterPlacement: true)).ToList();
		if (turned.Count > 0)
			calculator.Process(model, top);
		new InnermostNodeMarginCalculator().Process(model, top);

		// SelfLoopRouter, which runs before EndLabelPreprocessor, widens the margins of a node with a self loop to its
		// loops' bends and labels, which are held from the recording.
		RrkAlignmentTests.HoldMargins(call, model, realNodes, horizontal, mirrored, endLabels: false);

		// SelfLoopPreProcessor takes self loops out of the graph and SelfLoopPortRestorer puts back only their ports, so
		// EndLabelPreprocessor sees no edge at a self loop's port.
		var selfLoops = new List<(int Edge, int Source, int Target)>();
		for (var edge = 0; edge < model.EdgeCount; edge++)
		{
			if (!model.IsSelfLoop(edge))
				continue;
			selfLoops.Add((edge, model.Source(edge), model.Target(edge)));
			model.SetSource(edge, -1);
			model.SetTarget(edge, -1);
		}

		new EndLabelPreprocessor().Process(scratch, top);
		foreach (var (edge, source, target) in selfLoops)
		{
			model.SetSource(edge, source);
			model.SetTarget(edge, target);
		}

		var held = HeldNodes(model, realNodes);
		var ends = RecordedEnds(call, model, realNodes, horizontal);
		foreach (var edge in reversed)
			Reverse(model, edge);
		LayerSizeAndGraphHeightCalculator.Process(model, top);
		var padding = top * 4;
		var acrossSize = horizontal ? rootBox.Height : rootBox.Width;
		var alongSize = horizontal ? rootBox.Width : rootBox.Height;
		model.GraphHeight[top] = Solve(
			h => { model.GraphHeight[top] = h; return model.ActualHeight(top); },
			acrossSize,
			acrossSize - model.GraphPadding[padding + RrkModel.Top] - model.GraphPadding[padding + RrkModel.Bottom],
			false);
		model.GraphWidth[top] = Solve(
			w => { model.GraphWidth[top] = w; return model.ActualWidth(top); },
			alongSize,
			alongSize - model.GraphPadding[padding + RrkModel.Left] - model.GraphPadding[padding + RrkModel.Right],
			false);
		var along = new Along(model, model.GraphWidth[top], mirrored, offAlong);

		// OrthogonalEdgeRouter's offset of each layer: one for the layer, or one for each node of a held layer.
		for (var l = 0; l < layerIds.Count; l++)
		{
			var layer = layerIds[l];
			var nodes = Items(model, model.LayerNodes(layer)).Where(n => model.NodeOrigin(n) >= 0).ToList();
			LGraphUtil.PlaceNodesHorizontally(model, layer, 0.0);
			if (nodes.Count == 0)
				continue;
			var xpos = nodes.ToDictionary(n => n, n => model.NodeX[n]);
			if (nodes.Any(held.Contains))
			{
				stats.HeldLayers++;
				foreach (var lnode in nodes)
					model.NodeX[lnode] = along.Offset(call, [lnode], xpos, ends, horizontal) + xpos[lnode];
				continue;
			}

			var offset = along.Offset(call, nodes, xpos, ends, horizontal);
			LGraphUtil.PlaceNodesHorizontally(model, layer, offset);
			stats.Placed += nodes.Count;
		}

		foreach (var edge in reversed)
			Reverse(model, edge);

		// LayerSizeAndGraphHeightCalculator's offset across the layers moves BKNodePlacer's places, which ELK does not
		// log, so one offset for the graph and a place for each node are found that give every recorded box and end.
		var across = Across(call, model, realNodes, ends, horizontal, offAcross, (int)acrossSize + 64);
		model.GraphOffsetY[top] = across.Offset;
		stats.Rounded += across.Fits ? 0 : 1;
		foreach (var lnode in realNodes)
			model.NodeY[lnode] = across.Places[lnode];

		// LayerSizeAndGraphHeightCalculator gives the canvas across the layers from these places, the dummies' and the
		// margins.
		var canvas = double.NaN;
		if (endLabels is not null && HoldDummies(call, model, layerIds, layerOf, longEdgeDummies, dummyLabels, horizontal, across.Offset + offAcross, endLabels.Problems))
		{
			var (offsetAcross, heightAcross) = (model.GraphOffsetY[top], model.GraphHeight[top]);
			LayerSizeAndGraphHeightCalculator.Process(model, top);
			canvas = model.ActualHeight(top);
			(model.GraphOffsetY[top], model.GraphHeight[top]) = (offsetAcross, heightAcross);
		}

		new EndLabelSorter(scratch).Process(top);
		new EndLabelPostprocessor(scratch).Process(top);

		transformer.Process(model, top, GraphTransformerMode.ToInternalLtr);
		foreach (var lnode in realNodes)
		{
			model.SetLayer(lnode, -1);
			lists.Add(model.LayerlessNodes(top), lnode);
		}

		scratch.Transferrer.ApplyLayout(model, graph, top);
		var layout = call.Export();

		foreach (var lnode in realNodes)
		{
			stats.Nodes++;
			var id = call.Nodes[model.NodeOrigin(lnode)].Id;
			var (recorded, own) = (call.Recorded.Nodes[id], layout.Nodes[id]);
			if (model.NodeWidth[lnode] != recorded.Width || model.NodeHeight[lnode] != recorded.Height)
				problems.Add($"{id} is {model.NodeWidth[lnode]} by {model.NodeHeight[lnode]}, not {recorded.Width} by {recorded.Height}");
			if (own.X != recorded.X || own.Y != recorded.Y)
				problems.Add($"{id} is at ({own.X}, {own.Y}), not ({recorded.X}, {recorded.Y})");
		}

		endLabels?.Compare(call, layout, horizontal, across.Fits, canvas, acrossSize);

		foreach (var edge in call.Input.Edges)
		{
			if (!call.Recorded.Edges.TryGetValue(edge.Id, out var route) || route.Points.Count < 2)
				continue;
			var points = layout.Edges[edge.Id].Points;
			stats.Ports += 2;
			if (!SameEnd(points[0], route.Points[0], horizontal, across.Fits))
				problems.Add($"{edge.Id} starts at ({points[0].X}, {points[0].Y}), not ({route.Points[0].X}, {route.Points[0].Y})");
			if (!SameEnd(points[^1], route.Points[^1], horizontal, across.Fits))
				problems.Add($"{edge.Id} ends at ({points[^1].X}, {points[^1].Y}), not ({route.Points[^1].X}, {route.Points[^1].Y})");
		}

		return across.Fits;
	}

	/// <summary>
	/// Whether the end is the recorded one: exactly along the layers, and across them exactly where the graph's offset
	/// is held, or else to within <see cref="RoundingUnits"/> units in the last place.
	/// </summary>
	internal static bool SameEnd(LayeredPoint own, LayeredPoint recorded, bool horizontal, bool exact)
	{
		var (ownAlong, ownAcross) = horizontal ? (own.X, own.Y) : (own.Y, own.X);
		var (along, across) = horizontal ? (recorded.X, recorded.Y) : (recorded.Y, recorded.X);
		if (ownAlong != along)
			return false;
		if (exact)
			return ownAcross == across;
		var low = across;
		var high = across;
		for (var i = 0; i < RoundingUnits; i++)
		{
			low = Math.BitDecrement(low);
			high = Math.BitIncrement(high);
		}

		return ownAcross >= low && ownAcross <= high;
	}

	/// <summary>The layers of the root that <c>BKNodePlacer</c> logs, or, where it logs one list, those after <c>SortByInputModelProcessor</c>.</summary>
	internal static IReadOnlyList<IReadOnlyList<ElkLogNode>>? Layers(ElkLog log, string rootId)
	{
		var placement = log.Tasks.Select(t => t.Placement).FirstOrDefault(p => p is not null && p.Graph == rootId && p.IsSplit);
		if (placement is not null)
			return placement.Order;
		return log.Tasks.Select(t => t.Sorted).FirstOrDefault(s => s is not null && s.Graph == rootId)?.Layers;
	}

	/// <summary>
	/// Sizes each label dummy as its edge's centre label, the labels taken in their recorded order along the layers and
	/// the dummies in layer order.
	/// </summary>
	private static bool SizeLabelDummies(
		RrkCall call, RrkModel model, bool mirrored, bool horizontal, List<(int Layer, int Node)> dummies,
		Dictionary<int, (int Edge, int Label)> dummyLabels, List<string> problems)
	{
		var graph = call.Scratch.Graph;
		var labels = new List<(double Along, int Edge, int Label)>();
		for (var edge = 0; edge < model.EdgeCount; edge++)
		{
			if (model.IsSelfLoop(edge))
				continue;
			var centre = Items(model, model.EdgeLabels(edge)).Where(l => model.LabelPlacement(l) == EdgeLabelPlacement.Center).ToList();
			if (centre.Count == 0)
				continue;
			if (centre.Count > 1)
			{
				problems.Add("an edge has more than one centre label");
				return false;
			}

			var origin = model.EdgeOrigin(edge);
			var box = call.Recorded.Edges[call.Input.Edges[origin].Id].Labels[model.LabelOrigin(centre[0]) - graph.EdgeFirstLabel(origin)];
			var along = horizontal ? box.X + box.Width / 2 : box.Y + box.Height / 2;
			labels.Add((mirrored ? -along : along, edge, centre[0]));
		}

		if (labels.Count != dummies.Count)
		{
			problems.Add($"{labels.Count} centre labels for {dummies.Count} label dummies");
			return false;
		}

		var ordered = labels.OrderBy(l => l.Along).ToList();
		var top = model.NodeGraph(dummies.Count > 0 ? dummies[0].Node : 0);
		var edgeLabelSpacing = model.Spacing(top, SpacingOption.EdgeLabel);
		var labelLabelSpacing = model.Spacing(top, SpacingOption.LabelLabel);
		for (var i = 0; i < dummies.Count; i++)
		{
			var (_, edge, label) = ordered[i];
			var node = dummies[i].Node;
			dummyLabels[node] = (edge, label);
			model.NodeWidth[node] = model.LabelWidth[label];

			// LabelDummyInserter's height of a dummy of one label, less what LabelSideSelector takes off an inline one.
			var thickness = model.EdgeThickness[edge];
			var height = horizontal
				? 0.0 + (model.LabelHeight[label] + labelLabelSpacing) + (edgeLabelSpacing - labelLabelSpacing + thickness)
				: Math.Max(0.0, model.LabelHeight[label]) + (edgeLabelSpacing + thickness);
			height -= edgeLabelSpacing;
			height -= thickness;
			model.NodeHeight[node] = height;
		}

		return true;
	}

	/// <summary>
	/// Holds each dummy's place across the layers at ELK's, solved from the recording: a label dummy's from its centre
	/// label's box, which <c>LabelDummyRemover</c> puts at the dummy's top, or in a vertical layout in the middle of its
	/// height, and a long-edge dummy's from the anchor of its port in its edge's route, which <c>LongEdgeJoiner</c> adds.
	/// The long-edge dummies of a layer are matched with the edges that cross the layer without a label dummy there, both
	/// in their order across the layers, where each route crosses the middle of a recorded box of the layer. Returns false
	/// with the reason in <paramref name="problems"/> where a dummy cannot be held.
	/// </summary>
	private static bool HoldDummies(
		RrkCall call, RrkModel model, List<int> layerIds, Dictionary<int, int> layerOf, Dictionary<int, List<int>> longEdgeDummies,
		Dictionary<int, (int Edge, int Label)> dummyLabels, bool horizontal, double offset, List<string> problems)
	{
		var graph = call.Scratch.Graph;
		var labelLayer = new Dictionary<int, int>();
		foreach (var (dummy, (edge, label)) in dummyLabels)
		{
			labelLayer[edge] = layerOf[dummy];
			var origin = model.EdgeOrigin(edge);
			var box = call.Recorded.Edges[call.Input.Edges[origin].Id].Labels[model.LabelOrigin(label) - graph.EdgeFirstLabel(origin)];
			var target = horizontal ? box.Y : box.X;
			var h = model.NodeHeight[dummy];
			var lh = model.LabelHeight[label];
			var y = horizontal
				? Solve(y => y + offset, target, target - offset, false)
				: Solve(y => y + (h - lh) / 2 + offset, target, target - (h - lh) / 2 - offset, false);
			if (double.IsNaN(y))
			{
				problems.Add($"no place of the label dummy of {call.Input.Edges[origin].Id} gives its recorded label");
				return false;
			}

			model.NodeY[dummy] = y;
		}

		for (var l = 0; l < layerIds.Count; l++)
		{
			var dummies = longEdgeDummies.TryGetValue(l, out var list) ? list : [];
			var crossing = new List<int>();
			for (var edge = 0; edge < model.EdgeCount; edge++)
			{
				if (model.Source(edge) < 0 || model.IsSelfLoop(edge))
					continue;
				var (a, b) = (layerOf[model.PortNode(model.Source(edge))], layerOf[model.PortNode(model.Target(edge))]);
				if (Math.Min(a, b) < l && l < Math.Max(a, b) && !(labelLayer.TryGetValue(edge, out var at) && at == l))
					crossing.Add(edge);
			}

			if (crossing.Count != dummies.Count)
			{
				problems.Add($"layer {l} has {dummies.Count} long-edge dummies in the log and {crossing.Count} edges cross it without a label dummy");
				return false;
			}

			if (dummies.Count == 0)
				continue;
			var middle = LayerMiddle(call, model, layerIds[l], dummyLabels, horizontal);
			if (double.IsNaN(middle))
			{
				problems.Add($"layer {l} has long-edge dummies and no recorded box");
				return false;
			}

			var anchors = new List<(double Across, int Edge)>();
			foreach (var edge in crossing)
			{
				var route = call.Recorded.Edges[call.Input.Edges[model.EdgeOrigin(edge)].Id];
				var anchor = AnchorAt(route, middle, horizontal);
				if (double.IsNaN(anchor))
				{
					problems.Add($"the route of {call.Input.Edges[model.EdgeOrigin(edge)].Id} has no anchor in layer {l}");
					return false;
				}

				anchors.Add((anchor, edge));
			}

			var ordered = anchors.OrderBy(a => a.Across).ToList();
			for (var i = 0; i < dummies.Count; i++)
			{
				var (across, edge) = ordered[i];
				var dummy = dummies[i];
				var thickness = model.EdgeThickness[edge];
				var portY = Math.Floor(thickness / 2);
				model.NodeHeight[dummy] = thickness;
				var y = Solve(y => 0.0 + y + portY + 0.0 + offset, across, across - offset - portY, false);
				if (double.IsNaN(y))
				{
					problems.Add($"no place of the long-edge dummy of {call.Input.Edges[model.EdgeOrigin(edge)].Id} in layer {l} gives its recorded anchor");
					return false;
				}

				model.NodeY[dummy] = y;
			}
		}

		return true;
	}

	/// <summary>The middle along the layers of the recorded box of a real node of the layer, or of the label of a label dummy of it, or NaN.</summary>
	private static double LayerMiddle(RrkCall call, RrkModel model, int layer, Dictionary<int, (int Edge, int Label)> dummyLabels, bool horizontal)
	{
		var graph = call.Scratch.Graph;
		var middle = double.NaN;
		foreach (var node in Items(model, model.LayerNodes(layer)))
		{
			LayeredBox box;
			if (model.NodeOrigin(node) >= 0)
			{
				box = call.Recorded.Nodes[call.Nodes[model.NodeOrigin(node)].Id];
			}
			else if (dummyLabels.TryGetValue(node, out var entry) && double.IsNaN(middle))
			{
				var origin = model.EdgeOrigin(entry.Edge);
				box = call.Recorded.Edges[call.Input.Edges[origin].Id].Labels[model.LabelOrigin(entry.Label) - graph.EdgeFirstLabel(origin)];
			}
			else
			{
				continue;
			}

			middle = horizontal ? box.X + box.Width / 2 : box.Y + box.Height / 2;
			if (model.NodeOrigin(node) >= 0)
				break;
		}

		return middle;
	}

	/// <summary>
	/// The place across the layers of the route's anchor nearest <paramref name="along"/> on the run that crosses it, a
	/// point between two neighbours on the same run, or NaN.
	/// </summary>
	private static double AnchorAt(LayeredRoute route, double along, bool horizontal)
	{
		var points = route.Points;
		var best = double.NaN;
		var distance = double.PositiveInfinity;
		for (var i = 1; i + 1 < points.Count; i++)
		{
			var (a, c) = horizontal ? (points[i].X, points[i].Y) : (points[i].Y, points[i].X);
			var before = horizontal ? points[i - 1].Y : points[i - 1].X;
			var after = horizontal ? points[i + 1].Y : points[i + 1].X;
			if (!SameAcross(before, c) || !SameAcross(after, c))
				continue;
			var (from, to) = (horizontal ? Math.Min(points[i - 1].X, points[i + 1].X) : Math.Min(points[i - 1].Y, points[i + 1].Y),
				horizontal ? Math.Max(points[i - 1].X, points[i + 1].X) : Math.Max(points[i - 1].Y, points[i + 1].Y));
			if (along < from || along > to || Math.Abs(a - along) >= distance)
				continue;
			best = c;
			distance = Math.Abs(a - along);
		}

		return best;
	}

	private static bool SameAcross(double p, double q) => Math.Abs(p - q) <= 1e-9 * Math.Max(1.0, Math.Abs(q));

	/// <summary>
	/// Puts each side's ports of the node in the order the placement meets them, the north and east sides in list order
	/// and the south and west sides in reverse: rising with their recorded ends, or, after a placement that stepped
	/// backwards on a side, falling with them. Returns whether it turned a side.
	/// </summary>
	internal static bool OrderPorts(RrkCall call, RrkModel model, int lnode, bool horizontal, bool mirrored, bool afterPlacement)
	{
		var lists = model.Lists;
		var ports = Items(model, model.Ports(lnode)).ToList();
		var turned = false;
		var order = new List<int>();
		foreach (var side in new[] { PortSide.North, PortSide.East, PortSide.South, PortSide.West })
		{
			var onSide = ports.Where(p => model.Side(p) == side).ToList();
			var vertical = side is PortSide.East or PortSide.West;
			var rising = side is PortSide.North or PortSide.East;
			var met = rising ? onSide : Enumerable.Reverse(onSide).ToList();
			if (!afterPlacement)
			{
				met = [.. onSide.OrderBy(p => End(call, model, p, horizontal, mirrored, vertical))];
			}
			else if (met.Count > 1 && Placed(model, met[0], vertical) > Placed(model, met[^1], vertical))
			{
				met = [.. onSide.OrderByDescending(p => End(call, model, p, horizontal, mirrored, vertical))];
				turned = true;
			}

			order.AddRange(rising ? met : Enumerable.Reverse(met));
		}

		foreach (var port in order)
			lists.Remove(model.Ports(lnode), port);
		foreach (var port in order)
			lists.Add(model.Ports(lnode), port);
		return turned;
	}

	private static double Placed(RrkModel model, int port, bool vertical) => vertical ? model.PortY[port] : model.PortX[port];

	/// <summary>
	/// The recorded end of the port's edge along its side in the internal direction: across the layers for an east or
	/// west port, and along them, turned where the layers run backwards, for a north or south port.
	/// </summary>
	private static double End(RrkCall call, RrkModel model, int port, bool horizontal, bool mirrored, bool vertical)
	{
		var edge = EdgeOf(model, port);
		var route = call.Recorded.Edges[call.Input.Edges[model.EdgeOrigin(edge)].Id];
		var point = (model.Source(edge) == port) != model.IsReversed(edge) ? route.Points[0] : route.Points[^1];
		var across = horizontal ? point.Y : point.X;
		var along = horizontal ? point.X : point.Y;
		return vertical ? across : mirrored ? -along : along;
	}

	/// <summary>The side of its node's recorded box the recorded end of a self loop's port lies on, before the graph is turned.</summary>
	internal static PortSide SideOfEnd(RrkCall call, RrkModel model, int edge, int port)
	{
		var route = call.Recorded.Edges[call.Input.Edges[model.EdgeOrigin(edge)].Id];
		var point = model.Source(edge) == port ? route.Points[0] : route.Points[^1];
		var box = call.Recorded.Nodes[call.Nodes[model.NodeOrigin(model.PortNode(port))].Id];
		var distances = new (PortSide Side, double Distance)[]
		{
			(PortSide.North, Math.Abs(point.Y - box.Y)),
			(PortSide.South, Math.Abs(point.Y - (box.Y + box.Height))),
			(PortSide.West, Math.Abs(point.X - box.X)),
			(PortSide.East, Math.Abs(point.X - (box.X + box.Width))),
		};
		return distances.MinBy(d => d.Distance).Side;
	}

	/// <summary>The nodes whose margins a processor this test does not run widens: those with a self loop.</summary>
	private static HashSet<int> HeldNodes(RrkModel model, List<int> nodes)
	{
		var held = new HashSet<int>();
		foreach (var lnode in nodes)
		{
			foreach (var port in Items(model, model.Ports(lnode)))
			{
				var edge = EdgeOf(model, port);
				if (model.IsSelfLoop(edge))
					held.Add(lnode);
			}
		}

		return held;
	}

	internal static int EdgeOf(RrkModel model, int port) =>
		model.Lists.Count(model.Outgoing(port)) > 0 ? model.Lists.Get(model.Outgoing(port), 0) : model.Lists.Get(model.Incoming(port), 0);

	/// <summary>Turns the edge round, as <c>LEdge.reverse</c> does without collector ports.</summary>
	private static void Reverse(RrkModel model, int edge)
	{
		var source = model.Source(edge);
		var target = model.Target(edge);
		model.SetSource(edge, -1);
		model.SetTarget(edge, -1);
		model.SetSource(edge, target);
		model.SetTarget(edge, source);
	}

	/// <summary>
	/// The double near <paramref name="guess"/> for which <paramref name="f"/>, rising or falling, gives
	/// <paramref name="target"/>, found a step of one unit in the last place at a time, or NaN when there is none.
	/// </summary>
	private static double Solve(Func<double, double> f, double target, double guess, bool decreasing)
	{
		var x = guess;
		for (var step = 0; step < 64; step++)
		{
			var y = f(x);
			if (y == target)
				return x;
			x = (y < target) != decreasing ? Math.BitIncrement(x) : Math.BitDecrement(x);
		}

		return double.NaN;
	}

	/// <summary>The recorded end of each port's edge at that port, along the layers and across them.</summary>
	private static Dictionary<int, (double Along, double Across)> RecordedEnds(RrkCall call, RrkModel model, List<int> nodes, bool horizontal)
	{
		var ends = new Dictionary<int, (double, double)>();
		foreach (var lnode in nodes)
		{
			foreach (var port in Items(model, model.Ports(lnode)))
			{
				var edge = EdgeOf(model, port);
				if (!call.Recorded.Edges.TryGetValue(call.Input.Edges[model.EdgeOrigin(edge)].Id, out var route) || route.Points.Count < 2)
					continue;
				var point = model.Source(edge) == port ? route.Points[0] : route.Points[^1];
				ends[port] = horizontal ? (point.X, point.Y) : (point.Y, point.X);
			}
		}

		return ends;
	}

	/// <summary>
	/// The export's arithmetic along the layers, from a node's internal place to its recorded box and its ports' ends:
	/// the post-processing <see cref="GraphTransformer"/> mirrors it for <c>LEFT</c> and <c>UP</c>, then
	/// <see cref="ElkGraphLayoutTransferrer"/> adds the graph's offset and padding.
	/// </summary>
	private sealed class Along(RrkModel model, double width, bool mirrored, double offset)
	{
		/// <summary>
		/// The layer offset near the one that puts the first node's box at its recorded place for which every node's box
		/// and every port's end along the layers is the recorded one, or that first one when there is none.
		/// </summary>
		public double Offset(RrkCall call, List<int> nodes, Dictionary<int, double> xpos, Dictionary<int, (double Along, double Across)> ends, bool horizontal)
		{
			var first = nodes[0];
			var target = Recorded(call, first, horizontal);
			var w = model.NodeWidth[first];
			var solved = Solve(
				o => Box(o + xpos[first], w),
				target,
				mirrored ? width - w - (target - offset) - xpos[first] : target - offset - xpos[first],
				mirrored);
			if (double.IsNaN(solved))
				return 0.0;
			var candidate = solved;
			for (var step = 0; step < 33; step++)
			{
				candidate = Nudge(solved, step);
				if (nodes.All(n => Fits(call, n, candidate + xpos[n], ends, horizontal)))
					return candidate;
			}

			return solved;
		}

		private bool Fits(RrkCall call, int lnode, double x, Dictionary<int, (double Along, double Across)> ends, bool horizontal)
		{
			var w = model.NodeWidth[lnode];
			if (Box(x, w) != Recorded(call, lnode, horizontal))
				return false;
			foreach (var port in Items(model, model.Ports(lnode)))
			{
				if (ends.TryGetValue(port, out var end) && End(x, w, port) != end.Along)
					return false;
			}

			return true;
		}

		private double Box(double x, double w) => (mirrored ? width - w - x : x) + offset;

		private double End(double x, double w, int port)
		{
			if (!mirrored)
				return 0.0 + x + model.PortX[port] + model.PortAnchorX[port] + offset;
			var mirroredX = width - w - x;
			var portX = w - model.PortWidth[port] - model.PortX[port];
			var anchorX = model.PortWidth[port] - model.PortAnchorX[port];
			return 0.0 + mirroredX + portX + anchorX + offset;
		}

		private double Recorded(RrkCall call, int lnode, bool horizontal)
		{
			var box = call.Recorded.Nodes[call.Nodes[model.NodeOrigin(lnode)].Id];
			return horizontal ? box.X : box.Y;
		}
	}

	/// <summary>
	/// The graph's offset across the layers and each node's place across them for which every node's box and every
	/// port's end across the layers is the recorded one: the offset tried at 0 and then at each whole number out to
	/// <paramref name="reach"/> either way, and each place at the few doubles that put the node's box at its recorded
	/// place. When none fits, the offset 0 with the places that put the boxes right.
	/// </summary>
	private static (double Offset, Dictionary<int, double> Places, bool Fits) Across(
		RrkCall call, RrkModel model, List<int> nodes, Dictionary<int, (double Along, double Across)> ends, bool horizontal, double padding, int reach)
	{
		var places = new Dictionary<int, double>();
		for (var k = 0; k <= 2 * reach; k++)
		{
			var shift = k % 2 == 0 ? k / 2 : -(k + 1) / 2;
			var offset = shift + padding;
			places.Clear();
			var fits = true;
			foreach (var lnode in nodes)
			{
				var box = call.Recorded.Nodes[call.Nodes[model.NodeOrigin(lnode)].Id];
				var target = horizontal ? box.Y : box.X;
				var guess = target - offset;
				var found = false;
				for (var step = 0; step < 9 && !found; step++)
				{
					var y = Nudge(guess, step);
					if (y + offset != target)
						continue;
					found = Items(model, model.Ports(lnode)).All(p =>
						!ends.TryGetValue(p, out var end) || 0.0 + y + model.PortY[p] + model.PortAnchorY[p] + offset == end.Across);
					if (found)
						places[lnode] = y;
				}

				if (!found)
				{
					fits = false;
					break;
				}
			}

			if (fits)
				return (shift, places, true);
		}

		places.Clear();
		foreach (var lnode in nodes)
		{
			var box = call.Recorded.Nodes[call.Nodes[model.NodeOrigin(lnode)].Id];
			var target = horizontal ? box.Y : box.X;
			places[lnode] = Solve(y => y + padding, target, target - padding, false);
		}

		return (0.0, places, false);
	}

	/// <summary>The value <paramref name="step"/> places from <paramref name="value"/> in the order 0, 1, -1, 2, -2 and so on, in units in the last place.</summary>
	private static double Nudge(double value, int step)
	{
		var x = value;
		var count = (step + 1) / 2;
		for (var i = 0; i < count; i++)
			x = step % 2 == 1 ? Math.BitIncrement(x) : Math.BitDecrement(x);
		return x;
	}

	internal static IEnumerable<int> Items(RrkModel model, int list)
	{
		for (var i = 0; i < model.Lists.Count(list); i++)
			yield return model.Lists.Get(list, i);
	}
}
