using SplashTheMusical.Common;
using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// The new engine's <see cref="HierarchicalPortOrthogonalEdgeRouter"/> on small graphs worked out by hand from ELK's
/// class, with the fixed port positions, ratios and the north and south external ports mermaid's graphs never have.
/// </summary>
public sealed class RrkHierarchicalRouteTests
{
	private static int[] Items(RrkModel model, int list) =>
		[.. Enumerable.Range(0, model.Lists.Count(list)).Select(index => model.Lists.Get(list, index))];

	private static (double X, double Y)[] Bends(RrkModel model, int edge) =>
		[.. Items(model, model.BendPoints(edge)).Select(p => (model.PointX[p], model.PointY[p]))];

	/// <summary>A graph of the layers, 100 by 60, with a top padding of 5, node spacing 20, edge spacing 10 and port spacing 10.</summary>
	private static (RrkScratch Scratch, RrkModel Model, int Graph, int[] Layers) Layered(int layers, PortConstraints constraints)
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var graph = model.AddGraph(-1);
		model.SetGraphPortConstraints(graph, constraints);
		model.GraphWidth[graph] = 100;
		model.GraphHeight[graph] = 60;
		model.GraphPadding[graph * 4 + RrkModel.Top] = 5;
		model.SetSpacing(graph, SpacingOption.NodeNode, 20);
		model.SetSpacing(graph, SpacingOption.EdgeEdge, 10);
		model.SetSpacing(graph, SpacingOption.PortPort, 10);
		var made = new int[layers];
		for (var i = 0; i < layers; i++)
		{
			made[i] = model.AddLayer(graph);
			model.Lists.Add(model.Layers(graph), made[i]);
		}

		return (scratch, model, graph, made);
	}

	private static int Node(RrkModel model, int graph, int layer, double x, double y, NodeType type = NodeType.Normal)
	{
		var node = model.AddNode(graph);
		model.SetType(node, type);
		model.SetPortConstraints(node, PortConstraints.Free);
		model.SetLayer(node, layer);
		model.NodeX[node] = x;
		model.NodeY[node] = y;
		return node;
	}

	private static int ExternalPort(RrkModel model, int graph, int layer, PortSide side, double x, double y)
	{
		var dummy = Node(model, graph, layer, x, y, NodeType.ExternalPort);
		model.SetExtPortSide(dummy, side);
		return dummy;
	}

	private static int Port(RrkModel model, int node, PortSide side, double x = 0, double y = 0)
	{
		var port = model.AddPort();
		model.SetNode(port, node);
		model.SetSide(port, side);
		model.PortX[port] = x;
		model.PortY[port] = y;
		return port;
	}

	private static int Edge(RrkModel model, int source, int target, params (double X, double Y)[] bends)
	{
		var edge = model.AddEdge();
		model.SetSource(edge, source);
		model.SetTarget(edge, target);
		foreach (var (x, y) in bends)
			model.Lists.Add(model.BendPoints(edge), model.AddPoint(x, y));
		return edge;
	}

	private static void Route(RrkScratch scratch, int graph) =>
		new HierarchicalPortOrthogonalEdgeRouter(scratch).Process(graph, new JavaRandom(1));

	[VerifyTest]
	public void WestAndEastDummiesMoveToTheBorderAndTheirEdgesLoseTheirSlant()
	{
		var (scratch, model, graph, layers) = Layered(3, PortConstraints.Free);
		model.GraphPadding[graph * 4 + RrkModel.Left] = 3;
		model.GraphPadding[graph * 4 + RrkModel.Right] = 4;
		model.GraphOffsetX[graph] = 2;
		model.GraphOffsetY[graph] = 1;
		var west = ExternalPort(model, graph, layers[0], PortSide.West, 7, 20);
		var node = Node(model, graph, layers[1], 30, 10);
		var east = ExternalPort(model, graph, layers[2], PortSide.East, 80, 30);
		var into = Edge(model, Port(model, west, PortSide.East), Port(model, node, PortSide.West, 0, 12), (15, 25), (15, 22));
		var outOf = Edge(model, Port(model, node, PortSide.East, 20, 12), Port(model, east, PortSide.West), (60, 22), (60, 33));
		var straight = Edge(model, Port(model, node, PortSide.East, 20, 4), Port(model, east, PortSide.West));

		Route(scratch, graph);

		// West: -offset.x - padding.left. East: width + padding.right - offset.x. Their y and the graph's height stay.
		model.NodeX[west].Should().Be(-5);
		model.NodeX[east].Should().Be(102);
		model.NodeY[west].Should().Be(20);
		model.NodeY[east].Should().Be(30);
		model.GraphHeight[graph].Should().Be(60);
		model.NodeX[node].Should().Be(30);

		// The bend next to a dummy takes the y of its port's absolute anchor. The bend next to the node keeps its own.
		VerifyEquivalent(Bends(model, into), new[] { (15.0, 20.0), (15.0, 22.0) });
		VerifyEquivalent(Bends(model, outOf), new[] { (60.0, 22.0), (60.0, 30.0) });
		Bends(model, straight).Should().BeEmpty();
	}

	[VerifyTest]
	public void FixedPositionsPlaceEastDummiesAlongTheSideAndGrowTheGraphToHoldThem()
	{
		var (scratch, model, graph, layers) = Layered(2, PortConstraints.FixedPos);
		model.GraphPadding[graph * 4 + RrkModel.Bottom] = 6;
		model.GraphOffsetY[graph] = 1;
		Node(model, graph, layers[0], 0, 0);
		var inside = ExternalPort(model, graph, layers[1], PortSide.East, 80, 0);
		var below = ExternalPort(model, graph, layers[1], PortSide.East, 80, 0);
		foreach (var (dummy, position) in new[] { (inside, 40.0), (below, 70.0) })
		{
			model.NodePortRatioOrPosition[dummy] = position;
			model.NodePortAnchorY[dummy] = 2;
			model.NodeExtPortHeight[dummy] = 8;
		}

		Route(scratch, graph);

		// The actual height is 60 + 5 + 6 = 71. The second port needs 70 - 2 + 8 = 76, so the graph grows by 5.
		model.NodeY[inside].Should().Be(40 - 2 - 5 - 1);
		model.NodeY[below].Should().Be(70 - 2 - 5 - 1);
		model.GraphHeight[graph].Should().Be(65);
		model.NodeX[inside].Should().Be(100);
	}

	[VerifyTest]
	public void AFixedRatioPlacesAWestDummyByTheGraphsActualHeight()
	{
		var (scratch, model, graph, layers) = Layered(2, PortConstraints.FixedRatio);
		var west = ExternalPort(model, graph, layers[0], PortSide.West, 0, 0);
		Node(model, graph, layers[1], 30, 0);
		model.NodePortRatioOrPosition[west] = 0.5;
		model.NodePortAnchorY[west] = 2;
		model.NodeExtPortHeight[west] = 8;

		Route(scratch, graph);

		// 65 * 0.5 - 2 = 30.5 from the border, 25.5 in the content area. It needs 38.5 of the 65, so nothing grows.
		model.NodeY[west].Should().Be(25.5);
		model.NodeX[west].Should().Be(0);
		model.GraphHeight[graph].Should().Be(60);
	}

	[VerifyTest]
	public void ANorthDummyComesBackAboveTheGraphWithItsEdgeRoutedOverTheTop()
	{
		var (scratch, model, graph, layers) = Layered(2, PortConstraints.FixedSide);
		var a = Node(model, graph, layers[0], 0, 0);
		var b = Node(model, graph, layers[1], 50, 40);
		var north = ExternalPort(model, graph, layers[1], PortSide.North, 0, 0);
		model.SetOriginPort(north, model.AddPort());
		model.NodePortAnchorX[north] = 3;
		var northPort = Port(model, north, PortSide.South);
		var edge = Edge(model, Port(model, a, PortSide.East, 20, 10), northPort);

		new HierarchicalPortConstraintProcessor(scratch).Process(graph);
		var stand = model.PortNode(model.Target(edge));
		stand.Should().NotBe(north);
		model.NodeX[stand] = 50;
		model.NodeY[stand] = 10;

		Route(scratch, graph);

		// The dummy is at the mean x of the ports it is joined to, 50, less its anchor, 3. The one segment from 50 to 47
		// takes one slot at -20, the node spacing above the graph, so the offset and the height grow by 20.
		model.Target(edge).Should().Be(northPort);
		model.NodeX[north].Should().Be(47);
		model.GraphOffsetY[graph].Should().Be(20);
		model.GraphHeight[graph].Should().Be(80);
		VerifyEquivalent(Bends(model, edge), new[] { (50.0, 10.0), (50.0, -20.0), (47.0, -20.0) });

		// The dummy made in its stead leaves the layers, and the restored dummy goes to the top border in the last layer.
		VerifyEquivalent(Items(model, model.LayerNodes(layers[1])), new[] { b, north });
		model.Layer(stand).Should().Be(-1);
		model.NodeY[north].Should().Be(-20 - 5);
		model.Side(northPort).Should().Be(PortSide.South);
	}

	[VerifyTest]
	public void ASouthDummyHandsItsOutgoingEdgeTheReversedRouteBelowTheGraph()
	{
		var (scratch, model, graph, layers) = Layered(2, PortConstraints.FixedSide);
		model.SetGraphSizeConstraintBits(graph, 1 << (int)SizeConstraint.PortLabels);
		var stand = ExternalPort(model, graph, layers[0], PortSide.South, 30, 15);
		var b = Node(model, graph, layers[1], 60, 15);
		var south = model.AddNode(graph);
		model.SetType(south, NodeType.ExternalPort);
		model.SetExtPortSide(south, PortSide.South);
		model.NodeWidth[south] = 4;
		model.NodePortAnchorX[south] = 1;
		var southPort = Port(model, south, PortSide.North, -2);
		model.SetExtPortReplacedDummy(stand, south);
		Port(model, stand, PortSide.West);
		var edge = Edge(model, Port(model, stand, PortSide.East), Port(model, b, PortSide.West), (45, 15));
		var replaced = model.Lists.Create();
		model.Lists.Add(replaced, south);
		model.SetExtPortReplacedDummies(graph, replaced);

		Route(scratch, graph);

		// The port 2 left of the dummy's box gives it a margin of 2 on the left.
		model.NodeMargin[south * 4 + RrkModel.Left].Should().Be(2);
		model.Side(southPort).Should().Be(PortSide.North);

		// The dummy is at 30 - 1 = 29, its port at 27. The segment from 30 to 27 takes one slot at 60 + 20 below the
		// graph, which grows by 20. The edge leaves the restored dummy along the route reversed, then the stand-in's port.
		model.NodeX[south].Should().Be(29);
		model.GraphHeight[graph].Should().Be(80);
		model.Source(edge).Should().Be(southPort);
		VerifyEquivalent(Bends(model, edge), new[] { (27.0, 80.0), (30.0, 80.0), (30.0, 15.0), (45.0, 15.0) });
		model.Layer(stand).Should().Be(-1);
		VerifyEquivalent(Items(model, model.LayerNodes(layers[1])), new[] { b, south });
		model.NodeY[south].Should().Be(80);
	}

	[VerifyTest]
	[Row(false, 40.0, 54.0)]
	[Row(true, 56.0, 42.0)]
	public void NorthDummiesMoveApartInTheOrderOfTheirPlacesOrOfTheirPositions(bool fixedOrder, double first, double second)
	{
		var (scratch, model, graph, layers) = Layered(1, fixedOrder ? PortConstraints.FixedOrder : PortConstraints.FixedSide);
		var replaced = model.Lists.Create();
		var dummies = new int[2];
		for (var i = 0; i < 2; i++)
		{
			var stand = ExternalPort(model, graph, layers[0], PortSide.North, 40 + 2 * i, 0);
			var north = model.AddNode(graph);
			model.SetType(north, NodeType.ExternalPort);
			model.SetExtPortSide(north, PortSide.North);
			model.NodeWidth[north] = 4;
			model.NodePortRatioOrPosition[north] = 20 - 10 * i;
			Port(model, north, PortSide.South);
			model.SetExtPortReplacedDummy(stand, north);
			Port(model, stand, PortSide.West);
			Port(model, stand, PortSide.East);
			model.Lists.Add(replaced, north);
			dummies[i] = north;
		}

		model.SetExtPortReplacedDummies(graph, replaced);

		Route(scratch, graph);

		// By place, the second follows the first at 40 + 4 + 10. By position the second comes first, at 42, and the
		// first follows at 42 + 4 + 10.
		model.NodeX[dummies[0]].Should().Be(first);
		model.NodeX[dummies[1]].Should().Be(second);
	}
}
