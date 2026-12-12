using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// The new engine's self loop ports: <see cref="SelfLoopPreProcessor"/> with <see cref="SelfLoopHolder"/>, which gathers
/// a node's self loops into hyper loops and hides their ports, and <see cref="SelfLoopPortRestorer"/> with
/// <see cref="PortSideAssigner"/> and <see cref="PortRestorer"/>, which give the hidden ports sides and put them back
/// among the node's other ports. Each expectation follows ELK's rules for the strategy it names.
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

		public Node(PortConstraints constraints = PortConstraints.Free)
		{
			var model = Model;
			Graph = model.AddGraph(-1);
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

		public int[] Ports() => RrkCrossingsTests.Items(Model, Model.Ports(Id));

		public PortSide[] Sides(params int[] ports) => [.. ports.Select(Model.Side)];

		public int Holder => Model.NodeSelfLoopHolder(Id);

		public int[] Loops() => RrkCrossingsTests.Items(Model, Model.SelfLoopHolders.SLHyperLoops(Holder));

		public int[] LoopPorts(int slLoop) =>
			[.. RrkCrossingsTests.Items(Model, Model.SelfHyperLoops.SLPorts(slLoop)).Select(Model.SelfLoopPorts.LPort)];
	}

	[Test]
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

	[Test]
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

	[Test]
	[Arguments((int)SelfLoopOrderingStrategy.ReverseStacked, new[] { 0, 2, 3, 1 })]
	[Arguments((int)SelfLoopOrderingStrategy.Sequenced, new[] { 1, 0, 3, 2 })]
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

	[Test]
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

	[Test]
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

	[Test]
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

	[Test]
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

	[Test]
	public void AHiddenPortWithoutASideIsRefused()
	{
		var node = new Node(PortConstraints.FixedSide);
		node.Edge(node.Port(PortSide.East), node.Port());

		Throws<InvalidOperationException>(node.Run).Message.Should().Be("Port sides must not contain UNDEFINED");
	}

	[Test]
	public void ANorthPortWithAPortDummyIsRefused()
	{
		var node = new Node();
		node.Edge(node.Port(), node.Port());
		var north = node.Port(PortSide.North);
		node.Model.SetPortDummy(north, node.Other);

		Throws<InvalidOperationException>(node.Run).Message.Should().Be("A north or south port with a port dummy is not ported.");
	}
}
