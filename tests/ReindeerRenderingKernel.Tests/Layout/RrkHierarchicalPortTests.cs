using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// The new engine's <see cref="InvertedPortProcessor"/>, <see cref="HierarchicalPortConstraintProcessor"/>,
/// <see cref="HierarchicalPortDummySizeProcessor"/>, <see cref="HierarchicalPortPositionProcessor"/> and
/// <see cref="HyperedgeDummyMerger"/> on small graphs worked out by hand from ELK's classes, with the port constraints and
/// hyperedges mermaid's graphs never have.
/// </summary>
public sealed class RrkHierarchicalPortTests
{
	private static int[] Items(RrkModel model, int list) =>
		[.. Enumerable.Range(0, model.Lists.Count(list)).Select(index => model.Lists.Get(list, index))];

	private static (RrkScratch Scratch, RrkModel Model, int Graph, int[] Layers) Layered(int layers)
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var graph = model.AddGraph(-1);
		var made = new int[layers];
		for (var i = 0; i < layers; i++)
		{
			made[i] = model.AddLayer(graph);
			model.Lists.Add(model.Layers(graph), made[i]);
		}

		return (scratch, model, graph, made);
	}

	private static int Node(RrkModel model, int graph, int layer, NodeType type = NodeType.Normal)
	{
		var node = model.AddNode(graph);
		model.SetType(node, type);
		model.SetPortConstraints(node, PortConstraints.Free);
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

	private static int Edge(RrkModel model, int source, int target)
	{
		var edge = model.AddEdge();
		model.SetSource(edge, source);
		model.SetTarget(edge, target);
		return edge;
	}

	/// <summary>An external port dummy of the side in the layer, standing for <paramref name="origin"/>.</summary>
	private static int ExternalPort(RrkModel model, int graph, int layer, PortSide side, int origin)
	{
		var dummy = Node(model, graph, layer, NodeType.ExternalPort);
		model.SetExtPortSide(dummy, side);
		model.SetOriginPort(dummy, origin);
		return dummy;
	}

	[VerifyTest]
	public void AnEdgeIntoAnEastPortAndOneOutOfAWestPortRunThroughDummiesInTheNodesLayer()
	{
		// a in layer 0, the container c in layer 1 with fixed sides, b in layer 2: a → c's east port, c's west port → b.
		var (_, model, graph, layers) = Layered(3);
		var a = Node(model, graph, layers[0]);
		var c = Node(model, graph, layers[1]);
		model.SetPortConstraints(c, PortConstraints.FixedSide);
		var b = Node(model, graph, layers[2]);
		var aOut = Port(model, a, PortSide.East);
		var cEast = Port(model, c, PortSide.East);
		var cWest = Port(model, c, PortSide.West);
		var cLoop = Port(model, c, PortSide.East);
		var bIn = Port(model, b, PortSide.West);
		var into = Edge(model, aOut, cEast);
		var outOf = Edge(model, cWest, bIn);
		var loop = Edge(model, cWest, cLoop);
		model.SetEdgeModelOrder(into, 4);
		var head = model.AddLabel();
		model.SetLabelPlacement(head, EdgeLabelPlacement.Head);
		var centre = model.AddLabel();
		model.Lists.Add(model.EdgeLabels(into), centre);
		model.Lists.Add(model.EdgeLabels(into), head);

		new InvertedPortProcessor().Process(model, graph);

		// The east port's dummy comes first, as the node's east input ports are done before its west output ports.
		var nodes = Items(model, model.LayerNodes(layers[1]));
		nodes.Length.Should().Be(3);
		nodes[0].Should().Be(c);
		var east = nodes[1];
		var west = nodes[2];
		model.TypeOf(east).Should().Be(NodeType.LongEdge);
		model.NodePortConstraints(east).Should().Be(PortConstraints.FixedPos);
		model.NodeOriginEdge(east).Should().Be(into);
		var eastPorts = Items(model, model.Ports(east));
		VerifyEquivalent(eastPorts.Select(model.Side).ToArray(), new[] { PortSide.West, PortSide.East });
		model.Target(into).Should().Be(eastPorts[0]);
		var eastEdge = model.Lists.Get(model.Outgoing(eastPorts[1]), 0);
		model.Target(eastEdge).Should().Be(cEast);
		model.EdgeModelOrder(eastEdge).Should().Be(4);
		model.LongEdgeSource(east).Should().Be(aOut);
		model.LongEdgeTarget(east).Should().Be(cEast);
		VerifyEquivalent(Items(model, model.EdgeLabels(into)), new[] { centre });
		VerifyEquivalent(Items(model, model.EdgeLabels(eastEdge)), new[] { head });
		model.EndLabelEdge(head).Should().Be(into);

		var westPorts = Items(model, model.Ports(west));
		model.Source(outOf).Should().Be(cWest);
		model.Target(outOf).Should().Be(westPorts[0]);
		var westEdge = model.Lists.Get(model.Outgoing(westPorts[1]), 0);
		model.Target(westEdge).Should().Be(bIn);
		model.LongEdgeSource(west).Should().Be(cWest);
		model.LongEdgeTarget(west).Should().Be(bIn);

		// The self loop and the free nodes keep their edges.
		model.Source(loop).Should().Be(cWest);
		model.Target(loop).Should().Be(cLoop);
		model.Lists.Count(model.LayerNodes(layers[0])).Should().Be(1);
		model.Lists.Count(model.LayerNodes(layers[2])).Should().Be(1);
	}

	[VerifyTest]
	public void ADummyOfTheLastLayerJoinsItAfterTheLoop()
	{
		var (_, model, graph, layers) = Layered(2);
		var a = Node(model, graph, layers[0]);
		var c = Node(model, graph, layers[1]);
		model.SetPortConstraints(c, PortConstraints.FixedSide);
		var edge = Edge(model, Port(model, a, PortSide.East), Port(model, c, PortSide.East));

		new InvertedPortProcessor().Process(model, graph);

		var nodes = Items(model, model.LayerNodes(layers[1]));
		nodes.Length.Should().Be(2);
		model.NodeOriginEdge(nodes[1]).Should().Be(edge);
	}

	[VerifyTest]
	public void AFixedOrderChainsTheWestAndEastDummiesByTheirPortsPositions()
	{
		var (scratch, model, graph, layers) = Layered(2);
		model.SetGraphPortConstraints(graph, PortConstraints.FixedOrder);
		var normal = Node(model, graph, layers[0]);
		var w30 = ExternalPort(model, graph, layers[0], PortSide.West, 0);
		var w10 = ExternalPort(model, graph, layers[0], PortSide.West, 1);
		var north = ExternalPort(model, graph, layers[0], PortSide.North, 2);
		var w20 = ExternalPort(model, graph, layers[0], PortSide.West, 3);
		model.NodePortRatioOrPosition[w30] = 30;
		model.NodePortRatioOrPosition[w10] = 10;
		model.NodePortRatioOrPosition[north] = 15;
		model.NodePortRatioOrPosition[w20] = 20;
		var e2 = ExternalPort(model, graph, layers[1], PortSide.East, 4);
		var e1 = ExternalPort(model, graph, layers[1], PortSide.East, 5);
		model.NodePortRatioOrPosition[e2] = 2;
		model.NodePortRatioOrPosition[e1] = 1;

		new HierarchicalPortConstraintProcessor(scratch).Process(graph);

		VerifyEquivalent(Items(model, model.InLayerSuccessors(w10)), new[] { w20 });
		VerifyEquivalent(Items(model, model.InLayerSuccessors(w20)), new[] { w30 });
		model.InLayerSuccessors(w30).Should().Be(-1);
		model.InLayerSuccessors(north).Should().Be(-1);
		model.InLayerSuccessors(normal).Should().Be(-1);
		VerifyEquivalent(Items(model, model.InLayerSuccessors(e1)), new[] { e2 });
		// A fixed order fixes the sides too: no node is connected to the north dummy, so none is made, and it leaves.
		VerifyEquivalent(Items(model, model.LayerNodes(layers[0])), new[] { normal, w30, w10, w20 });
		model.Layer(north).Should().Be(-1);
		VerifyEquivalent(Items(model, model.ExtPortReplacedDummies(graph)), new[] { north });
	}

	[VerifyTest]
	public void FreePortsLeaveTheDummiesAsTheyAre()
	{
		var (scratch, model, graph, layers) = Layered(1);
		model.SetGraphPortConstraints(graph, PortConstraints.Free);
		var north = ExternalPort(model, graph, layers[0], PortSide.North, 0);

		new HierarchicalPortConstraintProcessor(scratch).Process(graph);

		model.Layer(north).Should().Be(layers[0]);
		model.ExtPortReplacedDummies(graph).Should().Be(-1);
	}

	[VerifyTest]
	public void ANorthDummyIsReplacedByADummyInTheLayersNextToItsNodes()
	{
		// a in layer 0 → north dummy n in layer 1 → b in layer 2, and n → d in layer 0 by an edge that runs back.
		var (scratch, model, graph, layers) = Layered(3);
		model.SetGraphPortConstraints(graph, PortConstraints.FixedSide);
		var a = Node(model, graph, layers[0]);
		var origin = model.AddPort();
		var n = ExternalPort(model, graph, layers[1], PortSide.North, origin);
		model.SetInLayerConstraint(n, InLayerConstraint.Top);
		model.NodePortRatioOrPosition[n] = 7;
		var b = Node(model, graph, layers[2]);
		var nIn = Port(model, n, PortSide.West);
		var nOut = Port(model, n, PortSide.East);
		var toN = Edge(model, Port(model, a, PortSide.East), nIn);
		var fromN = Edge(model, nOut, Port(model, b, PortSide.West));
		var c = Node(model, graph, layers[0]);
		var inLayer = Edge(model, nOut, Port(model, c, PortSide.West));

		new HierarchicalPortConstraintProcessor(scratch).Process(graph);

		// c's edge comes from the layer before layer 0, which is a new first layer.
		var allLayers = Items(model, model.Layers(graph));
		allLayers.Length.Should().Be(4);
		var first = model.Lists.Get(model.LayerNodes(allLayers[0]), 0);
		model.PortNode(model.Source(inLayer)).Should().Be(first);

		// The new dummy of a and b is one, as both look it up in the map of layer 1. ELK inserts the new first layer
		// before it adds the other lists, so the list of layer 1 goes to the layer at index 1 of the new list, the old
		// layer 0.
		var replacement = model.PortNode(model.Target(toN));
		model.PortNode(model.Source(fromN)).Should().Be(replacement);
		model.Layer(replacement).Should().Be(allLayers[1]);
		model.Layer(n).Should().Be(-1);
		model.TypeOf(replacement).Should().Be(NodeType.ExternalPort);
		model.ExtPortReplacedDummy(replacement).Should().Be(n);
		model.OriginPort(replacement).Should().Be(origin);
		model.ExtPortSide(replacement).Should().Be(PortSide.North);
		model.NodeInLayerConstraint(replacement).Should().Be(InLayerConstraint.Top);
		model.NodePortRatioOrPosition[replacement].Should().Be(7);
		model.NodePortConstraints(replacement).Should().Be(PortConstraints.FixedPos);
		model.NodeAlignment(replacement).Should().Be(Alignment.Center);
		VerifyEquivalent(Items(model, model.Ports(replacement)).Select(model.Side).ToArray(), new[] { PortSide.West, PortSide.East });
		VerifyEquivalent(Items(model, model.ExtPortReplacedDummies(graph)), new[] { n });
	}

	[VerifyTest]
	public void NorthDummiesWidenAndSouthDummiesNarrowByTwiceTheEdgeSpacingBetweenLayers()
	{
		var (_, model, graph, layers) = Layered(1);
		model.SetSpacing(graph, SpacingOption.EdgeEdgeBetweenLayers, 10);
		var north = new[] { 0, 1, 2 }.Select(i => ExternalPort(model, graph, layers[0], PortSide.North, i)).ToArray();
		var west = ExternalPort(model, graph, layers[0], PortSide.West, 3);
		var south = new[] { 4, 5 }.Select(i => ExternalPort(model, graph, layers[0], PortSide.South, i)).ToArray();
		model.NodeWidth[west] = 3;
		var eastPort = Port(model, north[2], PortSide.East);
		var westPort = Port(model, north[2], PortSide.West);
		model.PortX[westPort] = 1;

		new HierarchicalPortDummySizeProcessor().Process(model, graph);

		VerifyEquivalent(north.Select(n => model.NodeWidth[n]).ToArray(), new[] { 0.0, 20, 40 });
		VerifyEquivalent(south.Select(n => model.NodeWidth[n]).ToArray(), new[] { 20.0, 0 });
		model.PortX[eastPort].Should().Be(40);
		model.PortX[westPort].Should().Be(1);
		model.NodeWidth[west].Should().Be(3);
		model.NodeAlignment(north[0]).Should().Be(Alignment.Center);
		model.NodeAlignment(south[1]).Should().Be(Alignment.Center);
		model.NodeAlignment(west).Should().Be(Alignment.Automatic);
	}

	[VerifyTest]
	[Row((int)PortConstraints.FixedPos, 40.0, 30.0)]
	[Row((int)PortConstraints.FixedRatio, 0.5, 46.0)]
	[Row((int)PortConstraints.FixedOrder, 40.0, 1.0)]
	[Row((int)PortConstraints.Free, 40.0, 1.0)]
	public void FixedPositionsAndRatiosMoveTheWestAndEastDummies(int constraints, double ratioOrPosition, double y)
	{
		// Height 100 with padding 5 and 7: a ratio of 0.5 is 56. Less the anchor 2, the top padding 5 and the offset 3.
		var (_, model, graph, layers) = Layered(3);
		model.SetGraphPortConstraints(graph, (PortConstraints)constraints);
		model.GraphHeight[graph] = 100;
		model.GraphPadding[graph * 4 + RrkModel.Top] = 5;
		model.GraphPadding[graph * 4 + RrkModel.Bottom] = 7;
		model.GraphOffsetY[graph] = 3;
		var west = ExternalPort(model, graph, layers[0], PortSide.West, 0);
		var east = ExternalPort(model, graph, layers[2], PortSide.East, 1);
		var north = ExternalPort(model, graph, layers[0], PortSide.North, 2);
		var middle = ExternalPort(model, graph, layers[1], PortSide.West, 3);
		foreach (var dummy in new[] { west, east, north, middle })
		{
			model.NodePortRatioOrPosition[dummy] = ratioOrPosition;
			model.NodePortAnchorY[dummy] = 2;
			model.NodeY[dummy] = 1;
		}

		HierarchicalPortPositionProcessor.Process(model, graph);

		model.NodeY[west].Should().Be(y);
		model.NodeY[east].Should().Be(y);
		model.NodeY[north].Should().Be(1);
		model.NodeY[middle].Should().Be(1);
	}

	[VerifyTest]
	public void AnExternalPortDummyOfAFixedOrderKeepsItsPortsPlaceAndAFixedRatioIsRefused()
	{
		var model = new RrkScratch().Model;
		var graph = model.AddGraph(-1);

		var west = LGraphUtil.CreateExternalPortDummy(model, 0, PortConstraints.FixedPos, PortSide.West, 0, 4, 9, 2, 6, Direction.Right, graph);
		var north = LGraphUtil.CreateExternalPortDummy(model, 0, PortConstraints.FixedOrder, PortSide.North, 0, 4, 9, 2, 6, Direction.Right, graph);
		var free = LGraphUtil.CreateExternalPortDummy(model, 0, PortConstraints.FixedSide, PortSide.East, 0, 4, 9, 2, 6, Direction.Right, graph);

		model.NodePortRatioOrPosition[west].Should().Be(9);
		model.NodePortRatioOrPosition[north].Should().Be(4);
		model.NodePortRatioOrPosition[free].Should().Be(0);
		model.NodePortAnchorX[west].Should().Be(0);
		model.NodePortAnchorY[west].Should().Be(3);
		model.NodePortAnchorX[north].Should().Be(1);
		model.NodePortAnchorY[north].Should().Be(0);
		Throws<InvalidOperationException>(() =>
			LGraphUtil.CreateExternalPortDummy(model, 0, PortConstraints.FixedRatio, PortSide.West, 0, 4, 9, 2, 6, Direction.Right, graph));
	}

	/// <summary>Two long edge dummies side by side in layer 1, each on its own edge from <c>source</c> to a node of layer 2.</summary>
	private static (RrkModel Model, int Graph, int Layer, int First, int Second, int Source) Hyperedge(bool sharedSource)
	{
		var (_, model, graph, layers) = Layered(3);
		var a = Node(model, graph, layers[0]);
		var source = Port(model, a, PortSide.East);
		var other = sharedSource ? source : Port(model, Node(model, graph, layers[0]), PortSide.East);
		var first = LongEdge(model, graph, layers[1], source, Port(model, Node(model, graph, layers[2]), PortSide.West));
		var second = LongEdge(model, graph, layers[1], other, Port(model, Node(model, graph, layers[2]), PortSide.West));
		return (model, graph, layers[1], first, second, source);
	}

	private static int LongEdge(RrkModel model, int graph, int layer, int source, int target)
	{
		var dummy = Node(model, graph, layer, NodeType.LongEdge);
		var input = Port(model, dummy, PortSide.West);
		var output = Port(model, dummy, PortSide.East);
		Edge(model, source, input);
		Edge(model, output, target);
		model.SetLongEdgeSource(dummy, source);
		model.SetLongEdgeTarget(dummy, target);
		return dummy;
	}

	[VerifyTest]
	public void TwoDummiesOfOneHyperedgeMergeIntoTheFirst()
	{
		var (model, graph, layer, first, second, source) = Hyperedge(sharedSource: true);
		var secondPorts = Items(model, model.Ports(second));
		var secondOut = model.Lists.Get(model.Outgoing(secondPorts[1]), 0);
		var firstPorts = Items(model, model.Ports(first));

		new HyperedgeDummyMerger().Process(model, graph);

		VerifyEquivalent(Items(model, model.LayerNodes(layer)), new[] { first });
		model.Lists.Count(model.Incoming(firstPorts[0])).Should().Be(2);
		model.Source(secondOut).Should().Be(firstPorts[1]);
		model.Lists.Count(model.Incoming(secondPorts[0])).Should().Be(0);
		model.LongEdgeSource(first).Should().Be(source);
		model.LongEdgeTarget(first).Should().Be(-1);

		// Every port of the hyperedge has one number.
		model.PortId[source].Should().Be(model.PortId[firstPorts[1]]);
	}

	[VerifyTest]
	public void DummiesOfTwoHyperedgesStayApart()
	{
		var (model, graph, layer, first, second, _) = Hyperedge(sharedSource: false);

		new HyperedgeDummyMerger().Process(model, graph);

		VerifyEquivalent(Items(model, model.LayerNodes(layer)), new[] { first, second });
	}

	[VerifyTest]
	[Row(true, true, true)]
	[Row(false, true, false)]
	[Row(true, false, false)]
	public void DummiesWithLabelDummiesMergeOnTheirSourceOnlyBeforeTheLabels(bool firstBefore, bool secondBefore, bool merged)
	{
		var (model, graph, layer, first, second, _) = Hyperedge(sharedSource: true);
		model.SetLongEdgeHasLabelDummies(first, true);
		model.SetLongEdgeBeforeLabelDummy(first, firstBefore);
		model.SetLongEdgeHasLabelDummies(second, true);
		model.SetLongEdgeBeforeLabelDummy(second, secondBefore);

		new HyperedgeDummyMerger().Process(model, graph);

		model.Lists.Count(model.LayerNodes(layer)).Should().Be(merged ? 1 : 2);
	}
}
