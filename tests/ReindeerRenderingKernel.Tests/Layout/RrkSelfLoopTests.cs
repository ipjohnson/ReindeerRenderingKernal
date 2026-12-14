using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// The new engine's self loop ports: <see cref="SelfLoopPreProcessor"/> with <see cref="SelfLoopHolder"/>, which gathers
/// a node's self loops into hyper loops and hides their ports, and <see cref="SelfLoopPortRestorer"/> with
/// <see cref="PortSideAssigner"/> and <see cref="PortRestorer"/>, which give the hidden ports sides and put them back
/// among the node's other ports. <see cref="SelfLoopRouter"/> then routes the loops round the node with their labels,
/// and <see cref="SelfLoopPostProcessor"/> puts them back on their ports. Each expectation follows ELK's rules for the
/// strategy it names, and the routes are worked out by hand from ELK's code.
/// </summary>
public sealed class RrkSelfLoopTests
{
	/// <summary>One node in one layer of a graph, with ports and edges made in the order a test asks for.</summary>
	private sealed class Node
	{
		public readonly RrkScratch Scratch = new();
		public readonly int Graph;
		public readonly int Id;
		public readonly int Other;

		public Node(PortConstraints constraints = PortConstraints.Free, Direction direction = Direction.Right)
		{
			var model = Model;
			Graph = model.AddGraph(-1);
			model.SetGraphDirection(Graph, direction);
			model.SetSpacing(Graph, SpacingOption.EdgeEdge, 10);
			model.SetSpacing(Graph, SpacingOption.EdgeLabel, 2);
			model.SetSpacing(Graph, SpacingOption.NodeSelfLoop, 10);
			model.SetSpacing(Graph, SpacingOption.LabelLabel, 1);
			model.NewGraphRandom(Graph, 1);
			Id = model.AddNode(Graph);
			Other = model.AddNode(Graph);
			model.Lists.Add(model.LayerlessNodes(Graph), Id);
			model.Lists.Add(model.LayerlessNodes(Graph), Other);
			model.SetPortConstraints(Id, constraints);
			model.SetOriginalPortConstraints(Id, constraints);
		}

		public RrkModel Model => Scratch.Model;

		public int Port(PortSide side = PortSide.Undefined, int node = -1)
		{
			var port = Model.AddPort();
			Model.SetSide(port, side);
			Model.SetNode(port, node < 0 ? Id : node);
			return port;
		}

		public int Edge(int source, int target)
		{
			var edge = Model.AddEdge();
			Model.SetSource(edge, source);
			Model.SetTarget(edge, target);
			return edge;
		}

		/// <summary>Hides the self loops, puts both nodes in one layer and restores the ports, as the driver runs the two around P3.</summary>
		public void Run()
		{
			var model = Model;
			new SelfLoopPreProcessor().Process(model, Graph);
			var layer = model.AddLayer(Graph);
			model.Lists.Add(model.Layers(Graph), layer);
			model.SetLayer(Id, layer);
			model.SetLayer(Other, layer);
			new SelfLoopPortRestorer(Scratch).Process(Graph);
		}

		public int Label(int edge, double width, double height)
		{
			var label = Model.AddLabel();
			Model.LabelWidth[label] = width;
			Model.LabelHeight[label] = height;
			Model.Lists.Add(Model.EdgeLabels(edge), label);
			return label;
		}

		/// <summary>Sizes the node and places its ports, each port at its place in its node with no size and no anchor offset.</summary>
		public void Place(double width, double height, params (int Port, double X, double Y)[] ports)
		{
			Model.NodeWidth[Id] = width;
			Model.NodeHeight[Id] = height;
			foreach (var (port, x, y) in ports)
				(Model.PortX[port], Model.PortY[port]) = (x, y);
		}

		/// <summary>Routes the loops relative to the node, then puts the node at its place and the loops back, as the driver runs the two round P4 and P5.</summary>
		public void Route(double x, double y)
		{
			new SelfLoopRouter(Scratch).Process(Graph);
			Margins = [.. Enumerable.Range(0, 4).Select(i => Model.NodeMargin[Id * 4 + i])];
			(Model.NodeX[Id], Model.NodeY[Id]) = (x, y);
			SelfLoopPostProcessor.Process(Model, Graph);
		}

		/// <summary>The node's margins after <see cref="Route"/>: top, bottom, left and right.</summary>
		public double[] Margins = [];

		public (double X, double Y)[] Bends(int edge) =>
			[.. RrkCrossingsTests.Items(Model, Model.BendPoints(edge)).Select(p => (Model.PointX[p], Model.PointY[p]))];

		public (double X, double Y) LabelAt(int label) => (Model.LabelX[label], Model.LabelY[label]);

		public int[] Ports() => RrkCrossingsTests.Items(Model, Model.Ports(Id));

		public PortSide[] Sides(params int[] ports) => [.. ports.Select(Model.Side)];

		public int Holder => Model.NodeSelfLoopHolder(Id);

		public int[] Loops() => RrkCrossingsTests.Items(Model, Model.SelfLoopHolders.SLHyperLoops(Holder));

		public int[] LoopPorts(int slLoop) =>
			[.. RrkCrossingsTests.Items(Model, Model.SelfHyperLoops.SLPorts(slLoop)).Select(Model.SelfLoopPorts.LPort)];
	}

	[VerifyTest]
	public void TheHolderGathersSelfLoopsThatShareAPortIntoOneHyperLoopAndHidesThePortsWithOnlySelfLoops()
	{
		var node = new Node();
		var (a, b, c, d, e) = (node.Port(), node.Port(), node.Port(), node.Port(), node.Port());
		var other = node.Port(PortSide.West, node.Other);
		node.Edge(a, b);
		node.Edge(d, e);
		node.Edge(b, c);
		var outgoing = node.Edge(c, other);

		new SelfLoopPreProcessor().Process(node.Model, node.Graph);

		var model = node.Model;
		node.Holder.Should().Be(0);
		model.NodeSelfLoopHolder(node.Other).Should().Be(-1);
		model.SelfLoopHolders.ArePortsHidden(node.Holder).Should().BeTrue();
		node.Loops().Should().HaveCount(2);
		node.LoopPorts(node.Loops()[0]).Should().Equal([a, b, c]);
		node.LoopPorts(node.Loops()[1]).Should().Equal([d, e]);
		node.Ports().Should().Equal([c]);
		model.Source(outgoing).Should().Be(c);
		model.Lists.Count(model.Outgoing(a)).Should().Be(0);
	}

	[VerifyTest]
	public void ByDefaultTheLoopsAreStackedOnTheNorthSide()
	{
		var node = new Node();
		var (s1, t1, s2, t2) = (node.Port(), node.Port(), node.Port(), node.Port());
		var east = node.Port(PortSide.East);
		var west = node.Port(PortSide.West);
		node.Edge(s1, t1);
		node.Edge(s2, t2);
		node.Edge(east, node.Port(PortSide.West, node.Other));
		node.Edge(node.Port(PortSide.East, node.Other), west);

		node.Run();

		node.Ports().Should().Equal([s2, s1, t1, t2, east, west]);
		node.Sides(s1, t1, s2, t2).Should().Equal([PortSide.North, PortSide.North, PortSide.North, PortSide.North]);
		node.Model.SelfLoopHolders.ArePortsHidden(node.Holder).Should().BeFalse();
		node.Model.SelfLoopPorts.IsHidden(0).Should().BeFalse();
		node.Model.SelfHyperLoops.SelfLoopTypeOf(node.Loops()[1]).Should().Be(SelfLoopType.OneSide);
	}

	[VerifyTest]
	[Row((int)SelfLoopOrderingStrategy.ReverseStacked, new[] { 0, 2, 3, 1 })]
	[Row((int)SelfLoopOrderingStrategy.Sequenced, new[] { 1, 0, 3, 2 })]
	public void TheOrderingStrategyOrdersTheLoopsOfOneSide(int ordering, int[] expected)
	{
		var node = new Node();
		node.Model.SetNodeSelfLoopOrdering(node.Id, (SelfLoopOrderingStrategy)ordering);
		var ports = new[] { node.Port(), node.Port(), node.Port(), node.Port() };
		node.Edge(ports[0], ports[1]);
		node.Edge(ports[2], ports[3]);

		node.Run();

		node.Ports().Should().Equal([.. expected.Select(i => ports[i])]);
	}

	[VerifyTest]
	public void NorthSouthPutsEachLoopOnTheSideWithFewerPorts()
	{
		var node = new Node();
		node.Model.SetNodeSelfLoopDistribution(node.Id, SelfLoopDistributionStrategy.NorthSouth);
		var ports = Enumerable.Range(0, 6).Select(_ => node.Port()).ToArray();
		for (var i = 0; i < 6; i += 2)
			node.Edge(ports[i], ports[i + 1]);

		node.Run();

		node.Sides(ports).Should().Equal([PortSide.North, PortSide.North, PortSide.South, PortSide.South, PortSide.North, PortSide.North]);
		node.Ports().Should().Equal([ports[4], ports[0], ports[1], ports[5], ports[2], ports[3]]);
	}

	[VerifyTest]
	public void EquallyGivesTheLoopsWithTheMostPortsTheTargetsInTurnAndSplitsACornerLoop()
	{
		var node = new Node();
		node.Model.SetNodeSelfLoopDistribution(node.Id, SelfLoopDistributionStrategy.Equally);
		var s = new int[6];
		var t = new int[6];
		for (var i = 0; i < 6; i++)
			(s[i], t[i]) = (node.Port(), node.Port());
		var (p, q, r) = (node.Port(), node.Port(), node.Port());
		var east = node.Port(PortSide.East);
		var west = node.Port(PortSide.West);
		for (var i = 0; i < 6; i++)
			node.Edge(s[i], t[i]);
		node.Edge(p, q);
		node.Edge(q, r);
		node.Edge(east, node.Port(PortSide.West, node.Other));
		node.Edge(node.Port(PortSide.East, node.Other), west);

		node.Run();

		// The loop of three ports takes the north side; the others follow in order: south, east, west, the north-west
		// corner, the north-east corner and the south-west corner.
		node.Sides(p, q, r).Should().Equal([PortSide.North, PortSide.North, PortSide.North]);
		node.Sides(s).Should().Equal([PortSide.South, PortSide.East, PortSide.West, PortSide.West, PortSide.North, PortSide.South]);
		node.Sides(t).Should().Equal([PortSide.South, PortSide.East, PortSide.West, PortSide.North, PortSide.East, PortSide.West]);
		var loops = node.Loops();
		node.Model.SelfHyperLoops.SelfLoopTypeOf(loops[3]).Should().Be(SelfLoopType.TwoSidesCorner);
		node.Ports().Should().Equal([t[3], p, r, q, s[4], t[4], s[1], t[1], east, s[0], t[0], s[5], t[5], west, s[2], t[2], s[3]]);
	}

	[VerifyTest]
	public void LoopsOnFixedSidesArePlacedByTheirType()
	{
		var node = new Node(PortConstraints.FixedSide);
		var (eastEnd, westEnd) = (node.Port(PortSide.East), node.Port(PortSide.West));
		var (n3, e3, s3) = (node.Port(PortSide.North), node.Port(PortSide.East), node.Port(PortSide.South));
		var (n4, e4, s4, w4) = (node.Port(PortSide.North), node.Port(PortSide.East), node.Port(PortSide.South), node.Port(PortSide.West));
		node.Edge(eastEnd, westEnd);
		node.Edge(n3, e3);
		node.Edge(e3, s3);
		node.Edge(n4, e4);
		node.Edge(e4, s4);
		node.Edge(s4, w4);

		node.Run();

		var types = node.Loops().Select(node.Model.SelfHyperLoops.SelfLoopTypeOf);
		types.Should().Equal([SelfLoopType.TwoSidesOpposing, SelfLoopType.ThreeSides, SelfLoopType.FourSides]);
		node.Ports().Should().Equal([n4, n3, e3, e4, eastEnd, s3, s4, westEnd, w4]);
	}

	[VerifyTest]
	public void ANodeWithAFixedPortOrderKeepsItsPortsAndGetsItsLoopTypes()
	{
		var node = new Node(PortConstraints.FixedOrder);
		var (source, target) = (node.Port(PortSide.East), node.Port(PortSide.North));
		node.Edge(source, target);

		node.Run();

		node.Model.SelfLoopHolders.ArePortsHidden(node.Holder).Should().BeFalse();
		node.Ports().Should().Equal([source, target]);
		node.Model.SelfHyperLoops.SelfLoopTypeOf(node.Loops()[0]).Should().Be(SelfLoopType.TwoSidesCorner);
	}

	[VerifyTest]
	public void StackedLoopsTakeSlotsOutwardsByTheirCrossingsWithRoomForTheirLabels()
	{
		var node = new Node();
		var (s1, t1, s2, t2) = (node.Port(), node.Port(), node.Port(), node.Port());
		var east = node.Port(PortSide.East);
		var west = node.Port(PortSide.West);
		var inner = node.Edge(s1, t1);
		var outer = node.Edge(s2, t2);
		node.Edge(east, node.Port(PortSide.West, node.Other));
		node.Edge(node.Port(PortSide.East, node.Other), west);
		var innerLabel = node.Label(inner, 20, 10);
		var outerLabel = node.Label(outer, 30, 8);
		node.Run();
		node.Ports().Should().Equal([s2, s1, t1, t2, east, west]);
		node.Place(100, 50, (s2, 10, 0), (s1, 30, 0), (t1, 70, 0), (t2, 90, 0), (east, 100, 20), (west, 0, 30));

		node.Route(5, 7);

		// The inner loop crosses both ports of the outer one when above it and the outer none of the inner's, so the
		// inner takes slot 0 at -10, past spacing.nodeSelfLoop, and the outer slot 1, past the inner's label of 10, the
		// edge label spacing and the edge spacing. Each label is centred over the node, above its slot.
		var hyperLoops = node.Model.SelfHyperLoops;
		var loops = node.Loops();
		hyperLoops.RoutingSlot(loops[0], PortSide.North).Should().Be(0);
		hyperLoops.RoutingSlot(loops[1], PortSide.North).Should().Be(1);
		node.Margins.Should().Equal([42.0, 0.0, 0.0, 0.0]);
		node.Bends(inner).Should().Equal([(35.0, -3.0), (75.0, -3.0)]);
		node.Bends(outer).Should().Equal([(15.0, -25.0), (95.0, -25.0)]);
		node.LabelAt(innerLabel).Should().Be((45.0, -15.0));
		node.LabelAt(outerLabel).Should().Be((40.0, -35.0));
		node.Model.Source(inner).Should().Be(s1);
		node.Model.Target(inner).Should().Be(t1);
		RrkCrossingsTests.Items(node.Model, node.Model.Outgoing(s2)).Should().Equal([outer]);
	}

	[VerifyTest]
	public void AnOpposingLoopRunsPastTheSideWithTheLowerPenalty()
	{
		var node = new Node(PortConstraints.FixedSide);
		var north = node.Port(PortSide.North);
		var (eastEnd, westEnd) = (node.Port(PortSide.East), node.Port(PortSide.West));
		var south = node.Port(PortSide.South);
		var loop = node.Edge(eastEnd, westEnd);
		node.Edge(north, node.Port(PortSide.South, node.Other));
		node.Run();
		node.Ports().Should().Equal([north, eastEnd, south, westEnd]);
		node.Place(100, 50, (north, 50, 0), (eastEnd, 100, 20), (south, 50, 50), (westEnd, 0, 30));

		node.Route(0, 0);

		// Past the south side the loop passes one port without an edge, a penalty of 1, and past the north side one with
		// an edge, a penalty of 3. So it runs clockwise from the east side round the south side to the west side.
		var hyperLoops = node.Model.SelfHyperLoops;
		var slLoop = node.Loops()[0];
		hyperLoops.SelfLoopTypeOf(slLoop).Should().Be(SelfLoopType.TwoSidesOpposing);
		hyperLoops.OccupiesPortSide(slLoop, PortSide.North).Should().BeFalse();
		hyperLoops.FirstOccupiedPortSide(slLoop).Should().Be(PortSide.East);
		node.Bends(loop).Should().Equal([(110.0, 20.0), (110.0, 60.0), (-10.0, 60.0), (-10.0, 30.0)]);
		node.Margins.Should().Equal([0.0, 10.0, 10.0, 10.0]);
	}

	[VerifyTest]
	public void InAVerticalLayoutTheLabelsOfALoopStandSideBySideOnTheirBaseline()
	{
		var node = new Node(direction: Direction.Down);
		var (source, target) = (node.Port(), node.Port());
		var loop = node.Edge(source, target);
		var first = node.Label(loop, 20, 10);
		var second = node.Label(loop, 16, 6);
		node.Run();
		node.Place(100, 50, (source, 30, 0), (target, 70, 0));

		node.Route(5, 7);

		// The labels' box is 20 + 1 + 16 wide and 10 tall, centred at 31.5 and above the slot at -10 by the edge label
		// spacing. On the north side each label sits on the box's bottom.
		var labels = node.Model.SelfLoopLabels;
		var slLabels = node.Model.SelfHyperLoops.SLLabels(node.Loops()[0]);
		(labels.SizeX[slLabels], labels.SizeY[slLabels]).Should().Be((37.0, 10.0));
		labels.Alignment(slLabels).Should().Be(SelfHyperLoopLabelsAlignment.Center);
		node.Bends(loop).Should().Equal([(35.0, -3.0), (75.0, -3.0)]);
		node.LabelAt(first).Should().Be((36.5, -15.0));
		node.LabelAt(second).Should().Be((57.5, -11.0));
		node.Margins[0].Should().Be(22.0);
	}

	[VerifyTest]
	public void AHiddenPortWithoutASideIsRefused()
	{
		var node = new Node(PortConstraints.FixedSide);
		node.Edge(node.Port(PortSide.East), node.Port());

		Throws<InvalidOperationException>(node.Run).Message.Should().Be("Port sides must not contain UNDEFINED");
	}

	[VerifyTest]
	public void ANorthPortWithAPortDummyIsRefused()
	{
		var node = new Node();
		node.Edge(node.Port(), node.Port());
		var north = node.Port(PortSide.North);
		node.Model.SetPortDummy(north, node.Other);

		Throws<InvalidOperationException>(node.Run).Message.Should().Be("A north or south port with a port dummy is not ported.");
	}
}
