using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// The new engine's node sizes, ports and margins on hand-built graphs: <see cref="LabelAndNodeSizeProcessor"/>,
/// <see cref="InnermostNodeMarginCalculator"/>, <see cref="LayerSizeAndGraphHeightCalculator"/> and
/// <see cref="LGraphUtil.PlaceNodesHorizontally"/>, with ELK's default spacings: 10 between ports and 1 between a port
/// and the inside of its node.
/// </summary>
public sealed class NodeSizesTests
{
	private static (RrkModel Model, int Graph, int Layer) Graph(double portsSurrounding)
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		model.SetGraphDirection(graph, Direction.Right);
		model.GraphPortsSurrounding[graph] = portsSurrounding;
		var layer = model.AddLayer(graph);
		model.Lists.Add(model.Layers(graph), layer);
		return (model, graph, layer);
	}

	private static int Node(RrkModel model, int graph, int layer, double width, double height)
	{
		var node = model.AddNode(graph);
		model.NodeWidth[node] = width;
		model.NodeHeight[node] = height;
		model.SetPortConstraints(node, PortConstraints.FixedSide);
		model.SetLayer(node, layer);
		return node;
	}

	private static int Port(RrkModel model, int node, PortSide side)
	{
		var port = model.AddPort();
		model.SetNode(port, node);
		model.SetSide(port, side);
		return port;
	}

	[VerifyTest]
	public void DistributedPortsShareTheSideLessTheSurroundingSpacing()
	{
		var (model, graph, layer) = Graph(12);
		var node = Node(model, graph, layer, 100, 58);
		var east = new[] { Port(model, node, PortSide.East), Port(model, node, PortSide.East) };
		var west = new[] { Port(model, node, PortSide.West), Port(model, node, PortSide.West) };

		new LabelAndNodeSizeProcessor().Process(model, graph);

		// The north cell's port spacing of 1 leaves 11 of the 12; (58 - 22 - 30) / 3 = 2 more between the ports.
		model.PortY[east[0]].Should().Be(23);
		model.PortY[east[1]].Should().Be(35);
		model.PortX[east[0]].Should().Be(100);
		model.PortY[west[1]].Should().Be(23);
		model.PortY[west[0]].Should().Be(35);
		model.PortX[west[0]].Should().Be(0);
		model.NodeWidth[node].Should().Be(100);
		model.NodeHeight[node].Should().Be(58);
	}

	[VerifyTest]
	public void PortsCrammedOntoASmallNodeStepBackwards()
	{
		var (model, graph, layer) = Graph(12);
		var node = Node(model, graph, layer, 100, 4);
		var ports = new[] { Port(model, node, PortSide.East), Port(model, node, PortSide.East) };

		new LabelAndNodeSizeProcessor().Process(model, graph);

		// 10 + (4 - 22 - 30) / 3 = -6 between the ports, the first at 11 - 6.
		model.PortY[ports[0]].Should().Be(5);
		model.PortY[ports[1]].Should().Be(-1);
	}

	[VerifyTest]
	public void CenteredPortsAndALonePortSitInTheMiddle()
	{
		var (model, graph, layer) = Graph(12);
		var centered = Node(model, graph, layer, 100, 58);
		model.SetPortAlignment(centered, PortAlignment.Center);
		var pair = new[] { Port(model, centered, PortSide.East), Port(model, centered, PortSide.East) };
		var lone = Node(model, graph, layer, 100, 58);
		var single = Port(model, lone, PortSide.East);
		var top = Node(model, graph, layer, 2, 2);
		var north = Port(model, top, PortSide.North);

		new LabelAndNodeSizeProcessor().Process(model, graph);

		model.PortY[pair[0]].Should().Be(24);
		model.PortY[pair[1]].Should().Be(34);
		model.PortY[single].Should().Be(29);

		// A north port of a node narrower than the surrounding spacing starts past its right side.
		model.PortX[north].Should().Be(12);
		model.PortY[north].Should().Be(0);
	}

	[VerifyTest]
	public void AnInsideLabelSizesItsNodeAsTheGridOfLabelCellsAsks()
	{
		var (model, graph, layer) = Graph(12);
		var node = Node(model, graph, layer, 0, 0);
		model.SetSizeConstraintBits(node, (1 << (int)SizeConstraint.NodeLabels) | (1 << (int)SizeConstraint.MinimumSize));
		model.NodeMinimumWidth[node] = 50;
		model.SetNodeLabelPlacementBits(node, (1 << (int)NodeLabelPlacement.HCenter) | (1 << (int)NodeLabelPlacement.VTop) | (1 << (int)NodeLabelPlacement.Inside));
		var label = model.AddLabel();
		model.LabelWidth[label] = 50;
		model.LabelHeight[label] = 50;
		model.Lists.Add(model.NodeLabels(node), label);

		var wide = Node(model, graph, layer, 0, 0);
		model.SetSizeConstraintBits(wide, (1 << (int)SizeConstraint.NodeLabels) | (1 << (int)SizeConstraint.MinimumSize));
		model.NodeMinimumWidth[wide] = 80;
		model.SetNodeLabelPlacementBits(wide, (1 << (int)NodeLabelPlacement.HCenter) | (1 << (int)NodeLabelPlacement.VTop) | (1 << (int)NodeLabelPlacement.Inside) | (1 << (int)NodeLabelPlacement.HPriority));
		var small = model.AddLabel();
		model.LabelWidth[small] = 10;
		model.LabelHeight[small] = 10;
		model.Lists.Add(model.NodeLabels(wide), small);

		new LabelAndNodeSizeProcessor().Process(model, graph);

		// The symmetrical grid gives the end row the begin row's 50, inside a padding of 5.
		model.NodeWidth[node].Should().Be(60);
		model.NodeHeight[node].Should().Be(110);
		model.LabelX[label].Should().Be(5);
		model.LabelY[label].Should().Be(5);

		// The minimum width binds, and the minimum height of 0 counts as ELK's 20.
		model.NodeWidth[wide].Should().Be(80);
		model.NodeHeight[wide].Should().Be(30);
		model.LabelX[small].Should().Be(35);
	}

	[VerifyTest]
	public void OnlyNormalNodesAreSized()
	{
		var (model, graph, layer) = Graph(12);
		var dummy = Node(model, graph, layer, 0, 1);
		model.SetType(dummy, NodeType.LongEdge);
		var port = Port(model, dummy, PortSide.East);
		model.PortY[port] = 7;

		new LabelAndNodeSizeProcessor().Process(model, graph);

		model.PortY[port].Should().Be(7);
	}

	[VerifyTest]
	public void TheCalculatorRefusesWhatMermaidDoesNotGive()
	{
		var (model, graph, layer) = Graph(12);
		var unsided = Node(model, graph, layer, 10, 10);
		var port = model.AddPort();
		model.SetNode(port, unsided);
		Throws<ArgumentException>(() => new LabelAndNodeSizeProcessor().Process(model, graph));

		var (fixedModel, fixedGraph, fixedLayer) = Graph(12);
		var positioned = Node(fixedModel, fixedGraph, fixedLayer, 10, 10);
		fixedModel.SetPortConstraints(positioned, PortConstraints.FixedRatio);
		Throws<InvalidOperationException>(() => new LabelAndNodeSizeProcessor().Process(fixedModel, fixedGraph));

		var (portsModel, portsGraph, portsLayer) = Graph(12);
		var byPorts = Node(portsModel, portsGraph, portsLayer, 10, 10);
		portsModel.SetSizeConstraintBits(byPorts, 1 << (int)SizeConstraint.Ports);
		Throws<InvalidOperationException>(() => new LabelAndNodeSizeProcessor().Process(portsModel, portsGraph));

		var (outsideModel, outsideGraph, outsideLayer) = Graph(12);
		var outside = Node(outsideModel, outsideGraph, outsideLayer, 10, 10);
		outsideModel.SetNodeLabelPlacementBits(outside, (1 << (int)NodeLabelPlacement.HCenter) | (1 << (int)NodeLabelPlacement.VTop) | (1 << (int)NodeLabelPlacement.Outside));
		var label = outsideModel.AddLabel();
		outsideModel.Lists.Add(outsideModel.NodeLabels(outside), label);
		Throws<InvalidOperationException>(() => new LabelAndNodeSizeProcessor().Process(outsideModel, outsideGraph));
	}

	[VerifyTest]
	public void MarginsCoverPortsAndLabelsPastTheNode()
	{
		var (model, graph, layer) = Graph(12);
		var node = Node(model, graph, layer, 2, 2);
		model.NodeX[node] = 3.5;
		model.NodeY[node] = -1;
		var port = Port(model, node, PortSide.North);
		model.PortX[port] = 12;
		model.PortY[port] = -0.0;
		var labelled = Node(model, graph, layer, 10, 10);
		var label = model.AddLabel();
		model.LabelX[label] = -5;
		model.LabelY[label] = 2;
		model.LabelWidth[label] = 20;
		model.LabelHeight[label] = 12;
		model.Lists.Add(model.NodeLabels(labelled), label);
		var dummy = Node(model, graph, layer, 0, 1);
		model.SetType(dummy, NodeType.Label);

		new InnermostNodeMarginCalculator().Process(model, graph);

		Margins(model, node).Should().Equal([0.0, 0.0, 0.0, 10.0]);
		Margins(model, labelled).Should().Equal([0.0, 4.0, 5.0, 5.0]);
		Margins(model, dummy).Should().Equal([0.0, 0.0, 0.0, 0.0]);
	}

	private static double[] Margins(RrkModel model, int node) => [.. model.NodeMargin.AsSpan(node * 4, 4).ToArray()];

	[VerifyTest]
	public void LayersAreSizedByTheirNodesAndTheGraphSpansThem()
	{
		var (model, graph, first) = Graph(12);
		var a = Node(model, graph, first, 10, 10);
		model.NodeY[a] = 5;
		model.NodeMargin[a * 4 + RrkModel.Top] = 1;
		model.NodeMargin[a * 4 + RrkModel.Left] = 1;
		model.NodeMargin[a * 4 + RrkModel.Right] = 2;
		var b = Node(model, graph, first, 20, 10);
		model.NodeY[b] = 30;
		model.NodeMargin[b * 4 + RrkModel.Bottom] = 3;
		var empty = model.AddLayer(graph);
		model.Lists.Add(model.Layers(graph), empty);
		var second = model.AddLayer(graph);
		model.Lists.Add(model.Layers(graph), second);
		var port = Node(model, graph, second, 0, 0);
		model.SetType(port, NodeType.ExternalPort);
		model.NodeY[port] = -4;
		model.GraphOffsetY[graph] = 1;

		LayerSizeAndGraphHeightCalculator.Process(model, graph);

		model.LayerWidth[first].Should().Be(20);
		model.LayerHeight[first].Should().Be(39);
		model.LayerWidth[empty].Should().Be(0);
		model.LayerHeight[second].Should().Be(24);
		model.GraphHeight[graph].Should().Be(59);
		model.GraphOffsetY[graph].Should().Be(17);

		var (lone, loneGraph, _) = Graph(0);
		LayerSizeAndGraphHeightCalculator.Process(lone, loneGraph);
		lone.GraphHeight[loneGraph].Should().Be(0);
	}

	[VerifyTest]
	public void NodesSitInTheirLayerByTheShareOfTheirOutgoingPorts()
	{
		var (model, graph, layer) = Graph(0);
		var source = Node(model, graph, layer, 20, 10);
		var target = Node(model, graph, layer, 20, 10);
		var through = Node(model, graph, layer, 40, 10);
		var alone = Node(model, graph, layer, 30, 10);
		model.NodeMargin[target * 4 + RrkModel.Left] = 4;
		model.NodeMargin[source * 4 + RrkModel.Right] = 6;
		var elsewhere = Node(model, graph, model.AddLayer(graph), 1, 1);
		Edge(model, source, elsewhere);
		Edge(model, elsewhere, target);
		Edge(model, through, elsewhere);
		Edge(model, elsewhere, through);
		model.LayerWidth[layer] = 100;

		LGraphUtil.PlaceNodesHorizontally(model, layer, 7);

		model.NodeX[source].Should().Be(7 + 100 - 20 - 6);
		model.NodeX[target].Should().Be(7 + 4);
		model.NodeX[through].Should().Be(7 + 30);
		model.NodeX[alone].Should().Be(7 + 35);
	}

	private static void Edge(RrkModel model, int source, int target)
	{
		var edge = model.AddEdge();
		model.SetSource(edge, Port(model, source, PortSide.East));
		model.SetTarget(edge, Port(model, target, PortSide.West));
	}

	[VerifyTest]
	public void TheImportGivesNodesTheirSizeAndPortOptions()
	{
		var scratch = new RrkScratch();
		var elk = scratch.Graph;
		var root = elk.AddNode(-1, 0, 0);
		elk.SetPortsSurrounding(root, 12);
		var sized = elk.AddNode(root, 0, 0);
		elk.SetMinimumSize(sized, 50, 0);
		var centered = elk.AddNode(root, 10, 10);
		elk.SetCenterPorts(centered, true);

		var model = scratch.Model;
		model.Reset();
		var top = scratch.Importer.ImportGraph(elk, model, root);

		model.GraphPortsSurrounding[top].Should().Be(12);
		var lsized = scratch.Importer.LNodeOf(sized);
		model.HasSizeConstraint(lsized, SizeConstraint.MinimumSize).Should().BeTrue();
		model.HasSizeConstraint(lsized, SizeConstraint.NodeLabels).Should().BeTrue();
		model.NodePortConstraints(lsized).Should().Be(PortConstraints.Free);
		var lcentered = scratch.Importer.LNodeOf(centered);
		model.SizeConstraintBits(lcentered).Should().Be(0);
		model.NodePortAlignment(lcentered).Should().Be(PortAlignment.Center);
		model.NodePortAlignment(lsized).Should().Be(PortAlignment.Distributed);
	}
}
