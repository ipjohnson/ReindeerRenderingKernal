using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// The new engine's processors before crossing minimisation on small graphs: the splitting and joining of long edges,
/// label dummies, port sides, port lists, the model order sort with its comparators, in-layer constraints, and the
/// order <see cref="NetworkSimplexLayerer"/> puts nodes in layers. The conformance tests hold them to ELK's log.
/// </summary>
public sealed class RrkPreOrderTests
{
	private static int[] Items(RrkModel model, int list) =>
		[.. Enumerable.Range(0, model.Lists.Count(list)).Select(index => model.Lists.Get(list, index))];

	/// <summary>A graph of <paramref name="layers"/> layers, each in the graph's list of layers.</summary>
	private static (RrkModel Model, int Graph, int[] Layers) Layered(int layers) => Layered(new RrkScratch(), layers);

	/// <summary>A graph of <paramref name="layers"/> layers in the scratch's model, each in the graph's list of layers.</summary>
	private static (RrkModel Model, int Graph, int[] Layers) Layered(RrkScratch scratch, int layers)
	{
		var model = scratch.Model;
		var graph = model.AddGraph(-1);
		var made = new int[layers];
		for (var i = 0; i < layers; i++)
		{
			made[i] = model.AddLayer(graph);
			model.Lists.Add(model.Layers(graph), made[i]);
		}

		return (model, graph, made);
	}

	private static int Node(RrkModel model, int graph, int layer, int order)
	{
		var node = model.AddNode(graph);
		model.SetNodeModelOrder(node, order);
		model.SetPortConstraints(node, PortConstraints.Free);
		if (layer >= 0)
			model.SetLayer(node, layer);
		return node;
	}

	/// <summary>An edge between new ports of the two nodes, with the model order given.</summary>
	private static int Edge(RrkModel model, int from, int to, int order)
	{
		var source = model.AddPort();
		model.SetNode(source, from);
		var target = model.AddPort();
		model.SetNode(target, to);
		var edge = model.AddEdge();
		model.SetEdgeModelOrder(edge, order);
		model.SetSource(edge, source);
		model.SetTarget(edge, target);
		return edge;
	}

	[Test]
	public void SplitEdgeGivesTheDummyTheEdgesThicknessAndPortsAtHalfOfItRoundedDown()
	{
		var (model, graph, layers) = Layered(3);
		var a = Node(model, graph, layers[0], 0);
		var b = Node(model, graph, layers[2], 1);
		var edge = Edge(model, a, b, 7);
		model.EdgeThickness[edge] = 5;
		var head = model.AddLabel();
		model.SetLabelPlacement(head, EdgeLabelPlacement.Head);
		var centre = model.AddLabel();
		model.Lists.Add(model.EdgeLabels(edge), head);
		model.Lists.Add(model.EdgeLabels(edge), centre);
		var oldTarget = model.Target(edge);
		var dummy = model.AddNode(graph);

		var dummyEdge = LongEdgeSplitter.SplitEdge(model, edge, dummy);

		model.NodeHeight[dummy].Should().Be(5);
		var ports = Items(model, model.Ports(dummy));
		ports.Select(model.Side).Should().Equal([PortSide.West, PortSide.East]);
		ports.Select(p => model.PortY[p]).Should().Equal([2.0, 2.0]);
		model.Target(edge).Should().Be(ports[0]);
		model.Source(dummyEdge).Should().Be(ports[1]);
		model.Target(dummyEdge).Should().Be(oldTarget);
		model.EdgeModelOrder(dummyEdge).Should().Be(7);
		model.EdgeThickness[dummyEdge].Should().Be(5);
		Items(model, model.EdgeLabels(edge)).Should().Equal([centre]);
		Items(model, model.EdgeLabels(dummyEdge)).Should().Equal([head]);
		model.EndLabelEdge(head).Should().Be(edge);
		model.LongEdgeSource(dummy).Should().Be(model.Source(edge));
		model.LongEdgeTarget(dummy).Should().Be(oldTarget);
	}

	[Test]
	public void SplitEdgeMakesANegativeThicknessZero()
	{
		var (model, graph, layers) = Layered(3);
		var edge = Edge(model, Node(model, graph, layers[0], 0), Node(model, graph, layers[2], 1), 0);
		model.EdgeThickness[edge] = -3;
		var dummy = model.AddNode(graph);

		LongEdgeSplitter.SplitEdge(model, edge, dummy);

		model.EdgeThickness[edge].Should().Be(0);
		model.NodeHeight[dummy].Should().Be(0);
	}

	[Test]
	public void TheSplitterLeavesTwoLayersAloneAndSplitsALongEdgeOncePerLayerItCrosses()
	{
		var (two, twoGraph, twoLayers) = Layered(2);
		Edge(two, Node(two, twoGraph, twoLayers[0], 0), Node(two, twoGraph, twoLayers[1], 1), 0);
		LongEdgeSplitter.Process(two, twoGraph);
		two.NodeCount.Should().Be(2);

		var (model, graph, layers) = Layered(4);
		var a = Node(model, graph, layers[0], 0);
		var b = Node(model, graph, layers[3], 1);
		var c = Node(model, graph, layers[1], 2);
		var edge = Edge(model, a, b, 0);
		Edge(model, a, c, 1);

		LongEdgeSplitter.Process(model, graph);

		var first = Items(model, model.LayerNodes(layers[1]));
		var second = Items(model, model.LayerNodes(layers[2]));
		first.Should().HaveCount(2);
		second.Should().HaveCount(1);
		model.TypeOf(first[1]).Should().Be(NodeType.LongEdge);
		model.TypeOf(second[0]).Should().Be(NodeType.LongEdge);
		model.NodePortConstraints(second[0]).Should().Be(PortConstraints.FixedPos);
		model.NodeOriginEdge(first[1]).Should().Be(edge);
		model.LongEdgeSource(second[0]).Should().Be(model.Source(edge));
		model.LongEdgeTarget(second[0]).Should().Be(model.LongEdgeTarget(first[1]));
		model.PortNode(model.LongEdgeTarget(second[0])).Should().Be(b);
	}

	[Test]
	public void TheJoinerJoinsTheEdgesOfEachLongEdgeWithTheirBendPointsAndTakesTheDummiesOut()
	{
		foreach (var unnecessary in new[] { true, false })
		{
			var (model, graph, layers) = Layered(3);
			model.SetUnnecessaryBendpoints(graph, unnecessary);
			var a = Node(model, graph, layers[0], 0);
			var b = Node(model, graph, layers[2], 1);
			var other = Node(model, graph, layers[1], 2);
			var before = Edge(model, other, b, 0);
			var edge = Edge(model, a, b, 1);
			var after = Edge(model, other, b, 2);
			var target = model.Target(edge);
			model.SetTarget(before, target);
			model.SetTarget(after, target);
			LongEdgeSplitter.Process(model, graph);
			var dummy = Items(model, model.LayerNodes(layers[1])).Single(n => model.TypeOf(n) == NodeType.LongEdge);
			model.NodeX[dummy] = 40;
			model.NodeY[dummy] = 3;
			var dummyEdge = Items(model, model.Outgoing(Items(model, model.Ports(dummy))[1]))[0];
			model.Lists.Add(model.BendPoints(edge), model.AddPoint(10, 1));
			model.Lists.Add(model.BendPoints(dummyEdge), model.AddPoint(70, 2));

			LongEdgeJoiner.Process(model, graph);

			Items(model, model.LayerNodes(layers[1])).Should().Equal([other]);
			model.Target(edge).Should().Be(target);
			Items(model, model.Incoming(target)).Should().Equal([before, after, edge]);
			model.Source(dummyEdge).Should().Be(-1);
			model.Target(dummyEdge).Should().Be(-1);
			var points = Items(model, model.BendPoints(edge)).Select(p => (model.PointX[p], model.PointY[p])).ToList();
			points.Should().Equal(unnecessary ? [(10.0, 1.0), (40.0, 3.0), (70.0, 2.0)] : [(10.0, 1.0), (70.0, 2.0)]);
		}
	}

	[Test]
	public void JoiningADummyWithoutAWestPortFails()
	{
		var (model, graph, layers) = Layered(1);
		var dummy = Node(model, graph, layers[0], -1);
		model.SetType(dummy, NodeType.LongEdge);
		var east = model.AddPort();
		model.SetSide(east, PortSide.East);
		model.SetNode(east, dummy);

		Throws<InvalidOperationException>(() => LongEdgeJoiner.JoinAt(model, dummy, false));
	}

	[Test]
	public void TheLabelDummyInserterSplitsEachEdgeWithACentreLabelWithADummyOfItsLabelsSize()
	{
		var (model, graph, _) = Layered(0);
		model.SetGraphDirection(graph, Direction.Down);
		model.SetSpacing(graph, SpacingOption.EdgeLabel, 2);
		model.SetSpacing(graph, SpacingOption.LabelLabel, 1);
		var a = Node(model, graph, -1, 0);
		var b = Node(model, graph, -1, 1);
		model.Lists.Add(model.LayerlessNodes(graph), a);
		model.Lists.Add(model.LayerlessNodes(graph), b);
		var labelled = Edge(model, a, b, 0);
		var plain = Edge(model, a, b, 1);
		var tail = model.AddLabel();
		model.SetLabelPlacement(tail, EdgeLabelPlacement.Tail);
		model.Lists.Add(model.EdgeLabels(plain), tail);
		var labels = new int[2];
		for (var i = 0; i < 2; i++)
		{
			labels[i] = model.AddLabel();
			model.LabelWidth[labels[i]] = 30 + i;
			model.LabelHeight[labels[i]] = 10 + i;
			model.Lists.Add(model.EdgeLabels(labelled), labels[i]);
		}

		new LabelDummyInserter().Process(model, graph);

		var layerless = Items(model, model.LayerlessNodes(graph));
		layerless.Should().HaveCount(3);
		var dummy = layerless[2];
		model.TypeOf(dummy).Should().Be(NodeType.Label);
		model.NodeOriginEdge(dummy).Should().Be(labelled);
		Items(model, model.RepresentedLabels(dummy)).Should().Equal(labels);
		Items(model, model.EdgeLabels(labelled)).Should().BeEmpty();
		model.NodeWidth[dummy].Should().Be(30 + 1 + 31 + 1 - 1);
		model.NodeHeight[dummy].Should().Be(11 + 2 + 1);
		Items(model, model.Ports(dummy)).Select(p => model.PortY[p]).Should().Equal([0.0, 0.0]);
	}

	[Test]
	public void PortSidesFollowTheNetFlowAndAFixedSideIsKept()
	{
		var (model, graph, layers) = Layered(2);
		var a = Node(model, graph, layers[0], 0);
		var b = Node(model, graph, layers[1], 1);
		var edge = Edge(model, a, b, 0);
		model.SetPortConstraints(b, PortConstraints.FixedSide);
		model.SetSide(model.Target(edge), PortSide.North);
		var free = model.AddPort();
		model.SetNode(free, b);

		PortSideProcessor.Process(model, graph);

		model.Side(model.Source(edge)).Should().Be(PortSide.East);
		model.NodePortConstraints(a).Should().Be(PortConstraints.FixedSide);
		model.Side(model.Target(edge)).Should().Be(PortSide.North);
		model.Side(free).Should().Be(PortSide.West);

		var dummy = model.AddNode(graph);
		model.SetExtPortSide(dummy, PortSide.South);
		var external = model.AddPort();
		model.SetPortDummy(external, dummy);
		PortSideProcessor.SetPortSide(model, external);
		model.Side(external).Should().Be(PortSide.South);
	}

	[Test]
	public void ThePortListSorterSortsBySideAndTurnsTheWestRunRoundButItsLastPort()
	{
		var scratch = new RrkScratch();
		var (model, graph, layers) = Layered(scratch, 1);
		var node = Node(model, graph, layers[0], 0);
		model.SetPortConstraints(node, PortConstraints.FixedSide);
		PortSide[] sides = [PortSide.West, PortSide.East, PortSide.West, PortSide.West, PortSide.East, PortSide.West];
		var ports = sides.Select(side =>
		{
			var port = model.AddPort();
			model.SetSide(port, side);
			model.SetNode(port, node);
			return port;
		}).ToArray();

		new PortListSorter(scratch).Process(graph);

		Items(model, model.Ports(node)).Should().Equal([ports[1], ports[4], ports[3], ports[2], ports[0], ports[5]]);
	}

	[Test]
	public void ThePortListSorterOrdersTheFixedPortsOfEachSideClockwise()
	{
		var scratch = new RrkScratch();
		var (model, graph, layers) = Layered(scratch, 1);
		var node = Node(model, graph, layers[0], 0);
		model.SetPortConstraints(node, PortConstraints.FixedPos);
		(PortSide Side, double X, double Y)[] places = [(PortSide.West, 0, 1), (PortSide.South, 1, 9), (PortSide.West, 0, 5), (PortSide.North, 4, 0), (PortSide.South, 6, 9), (PortSide.North, 2, 0)];
		var ports = places.Select(place =>
		{
			var port = model.AddPort();
			model.SetSide(port, place.Side);
			model.PortX[port] = place.X;
			model.PortY[port] = place.Y;
			model.SetNode(port, node);
			return port;
		}).ToArray();
		var sorter = new PortListSorter(scratch);

		sorter.Process(graph);

		Items(model, model.Ports(node)).Should().Equal([ports[5], ports[3], ports[4], ports[1], ports[2], ports[0]]);
		var undefined = model.AddPort();
		model.SetNode(undefined, node);
		Throws<InvalidOperationException>(() => sorter.CompareFixedOrderAndFixedPos(undefined, undefined));
	}

	[Test]
	public void SortByInputModelSortsALayerByModelOrderAndPortsOutgoingFirstByEdgeOrder()
	{
		var scratch = new RrkScratch();
		var (model, graph, layers) = Layered(scratch, 2);
		var (first, second) = (layers[0], layers[1]);
		var c = Node(model, graph, first, 2);
		var a = Node(model, graph, first, 0);
		var x = Node(model, graph, second, 4);
		var y = Node(model, graph, second, 3);
		var late = Edge(model, a, x, 5);
		var early = Edge(model, a, y, 1);
		var incoming = Edge(model, y, a, 9);
		PortSideProcessor.Process(model, graph);
		var sorter = new SortByInputModelProcessor(scratch);

		sorter.StartTrace();
		sorter.Process(graph);
		sorter.StopTrace();

		Items(model, model.LayerNodes(first)).Should().Equal([a, c]);
		Items(model, model.LayerNodes(second)).Should().Equal([y, x]);
		Items(model, model.Ports(a)).Should().Equal([model.Source(early), model.Source(late), model.Target(incoming)]);
		model.LayerId[second].Should().Be(1);
		sorter.TraceNodeCount.Should().Be(4);
		sorter.TraceNode(0).Should().Be(a);
		sorter.TracePortCount(0).Should().Be(3);
		var start = sorter.TraceFirstPort(0);
		sorter.TraceOtherPort(start).Should().Be(model.Target(early));
		sorter.TraceOtherNodeIndex(start).Should().Be(1);
		sorter.TraceOtherPortIndex(start).Should().Be(0);
	}

	[Test]
	public void ADummyIsSortedByThePlaceOfItsSourceInThePreviousLayer()
	{
		var scratch = new RrkScratch();
		var (model, graph, layers) = Layered(scratch, 3);
		var a = Node(model, graph, layers[0], 0);
		var b = Node(model, graph, layers[0], 1);
		var near = Node(model, graph, layers[1], 2);
		var far = Node(model, graph, layers[2], 3);
		Edge(model, a, far, 0);
		Edge(model, b, near, 1);
		LongEdgeSplitter.Process(model, graph);
		PortSideProcessor.Process(model, graph);
		new PortListSorter(scratch).Process(graph);
		var dummy = Items(model, model.LayerNodes(layers[1]))[1];

		new SortByInputModelProcessor(scratch).Process(graph);

		Items(model, model.LayerNodes(layers[1])).Should().Equal([dummy, near]);
		model.LongEdgeTargetNode(Items(model, model.Ports(a))[0]).Should().Be(far);
	}

	[Test]
	public void GetTargetNodeFollowsDummiesToTheEndOfTheLongEdge()
	{
		var (model, graph, layers) = Layered(4);
		var a = Node(model, graph, layers[0], 0);
		var b = Node(model, graph, layers[3], 1);
		var edge = Edge(model, a, b, 0);
		LongEdgeSplitter.Process(model, graph);

		SortByInputModelProcessor.GetTargetNode(model, model.Source(edge)).Should().Be(b);

		var dangling = model.AddNode(graph);
		model.SetType(dangling, NodeType.ExternalPort);
		var c = Node(model, graph, layers[0], 2);
		var toDangling = Edge(model, c, dangling, 1);
		SortByInputModelProcessor.GetTargetNode(model, model.Source(toDangling)).Should().Be(-1);
	}

	[Test]
	public void TheInLayerConstraintProcessorMovesTopNodesUpAndBottomNodesToTheEnd()
	{
		var (model, graph, layers) = Layered(1);
		var nodes = Enumerable.Range(0, 5).Select(i => Node(model, graph, layers[0], i)).ToArray();
		model.SetInLayerConstraint(nodes[0], InLayerConstraint.Top);
		model.SetInLayerConstraint(nodes[1], InLayerConstraint.Bottom);
		model.SetInLayerConstraint(nodes[3], InLayerConstraint.Top);

		new InLayerConstraintProcessor().Process(model, graph);

		Items(model, model.LayerNodes(layers[0])).Should().Equal([nodes[0], nodes[3], nodes[2], nodes[4], nodes[1]]);
	}

	[Test]
	public void ReverseTurnsAnEdgeRoundWithItsEndLabelsAndBendPoints()
	{
		var (model, graph, layers) = Layered(2);
		var edge = Edge(model, Node(model, graph, layers[0], 0), Node(model, graph, layers[1], 1), 0);
		var (source, target) = (model.Source(edge), model.Target(edge));
		var head = model.AddLabel();
		model.SetLabelPlacement(head, EdgeLabelPlacement.Head);
		var tail = model.AddLabel();
		model.SetLabelPlacement(tail, EdgeLabelPlacement.Tail);
		model.Lists.Add(model.EdgeLabels(edge), head);
		model.Lists.Add(model.EdgeLabels(edge), tail);
		var points = new[] { model.AddPoint(1, 0), model.AddPoint(2, 0), model.AddPoint(3, 0) };
		foreach (var point in points)
			model.Lists.Add(model.BendPoints(edge), point);

		model.Reverse(edge);

		model.Source(edge).Should().Be(target);
		model.Target(edge).Should().Be(source);
		Items(model, model.Outgoing(target)).Should().Equal([edge]);
		Items(model, model.Incoming(source)).Should().Equal([edge]);
		model.IsReversed(edge).Should().BeTrue();
		model.LabelPlacement(head).Should().Be(EdgeLabelPlacement.Tail);
		model.LabelPlacement(tail).Should().Be(EdgeLabelPlacement.Head);
		Items(model, model.BendPoints(edge)).Should().Equal([points[2], points[1], points[0]]);
		model.Reverse(edge);
		model.IsReversed(edge).Should().BeFalse();
	}

	[Test]
	public void TransitiveOrderingRemembersWhatFollowsFromEachDecisionAndForgetsItOnClear()
	{
		var ordering = new TransitiveOrdering();
		ordering.Ensure(40);
		for (var i = 1; i < 40; i++)
			ordering.Update(i, i - 1);

		ordering.Count.Should().Be(40);
		ordering.IsBigger(39, 0).Should().BeTrue();
		ordering.IsSmaller(0, 39).Should().BeTrue();
		ordering.IsBigger(0, 39).Should().BeFalse();
		ordering.Clear();
		ordering.Count.Should().Be(0);
		ordering.IsBigger(39, 0).Should().BeFalse();
	}

	[Test]
	public void NodesEnterTheirLayersByComponentLargestFirstAndInDepthFirstOrder()
	{
		var (model, graph, _) = Layered(0);
		var lone = Node(model, graph, -1, 0);
		var a = Node(model, graph, -1, 1);
		var b = Node(model, graph, -1, 2);
		var c = Node(model, graph, -1, 3);
		foreach (var node in new[] { lone, a, b, c })
			model.Lists.Add(model.LayerlessNodes(graph), node);
		Edge(model, c, a, 0);
		Edge(model, b, c, 1);
		var layerOf = new int[model.NodeCount];
		layerOf[a] = 1;
		layerOf[c] = 0;
		layerOf[b] = 1;

		new NetworkSimplexLayerer().PutInLayers(model, graph, layerOf);

		var layers = Items(model, model.Layers(graph));
		Items(model, model.LayerNodes(layers[0])).Should().Equal([c, lone]);
		Items(model, model.LayerNodes(layers[1])).Should().Equal([a, b]);
		Items(model, model.LayerlessNodes(graph)).Should().BeEmpty();
	}

	[Test]
	public void AComponentOfFortyNodesPutsItsLeavesLastInTheReverseOrderOfTheirRemoval()
	{
		var (model, graph, _) = Layered(0);
		var nodes = Enumerable.Range(0, 40).Select(i => Node(model, graph, -1, i)).ToArray();
		foreach (var node in nodes)
			model.Lists.Add(model.LayerlessNodes(graph), node);
		for (var i = 1; i < 40; i++)
			Edge(model, nodes[i - 1], nodes[i], i);
		var layerer = new NetworkSimplexLayerer();

		var count = layerer.OrderNodes(model, graph);

		var order = Enumerable.Range(0, count).Select(layerer.OrderedNode).ToList();
		int[] expected = [20, 19, 21, 18, 22, 17, 23, 16, 24, 15, 25, 14, 26, 13, 27, 12, 28, 11, 29, 10, 30, 9, 31, 8, 32, 7, 33, 6, 34, 5, 35, 4, 36, 3, 37, 2, 38, 1, 39, 0];
		order.Should().Equal([.. expected.Select(i => nodes[i])]);
	}
}
