using SplashTheMusical.Common;
using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// The new engine's two-sided greedy switch: <see cref="LayerSweepCrossingMinimizer"/> of the type
/// <see cref="CrossMinType.TwoSidedGreedySwitch"/> with <see cref="GreedySwitchHeuristic"/>, <see cref="SwitchDecider"/>,
/// <see cref="CrossingMatrixFiller"/>, <see cref="BetweenLayerEdgeTwoNodeCrossingsCounter"/> and
/// <see cref="GreedyPortDistributor"/>: which nodes and ports it switches, what keeps them, where it draws, and what it
/// refuses.
/// </summary>
/// <remarks>
/// The switch draws its first direction, and a sweep that changes nothing ends the run, so the tests run each graph at
/// several seeds and work out the direction each seed draws.
/// </remarks>
public sealed class RrkGreedySwitchTests
{
	private const int Seeds = 8;

	/// <summary>A model of graphs laid out on their own, in layers, with a port at each end of each edge and every draw recorded.</summary>
	private sealed class Graphs
	{
		public readonly RrkScratch Scratch = new();
		public readonly JavaRandomLog Log = new();

		public Graphs()
		{
			Model.RandomLog = Log;
		}

		public RrkModel Model => Scratch.Model;

		public (int Graph, int[] Layers) Graph(int layerCount, int seed, int parentNode = -1)
		{
			var graph = Model.AddGraph(parentNode);
			Model.SetGraphHierarchy(graph, HierarchyHandling.SeparateChildren);
			var layers = new int[layerCount];
			for (var l = 0; l < layerCount; l++)
			{
				layers[l] = Model.AddLayer(graph);
				Model.Lists.Add(Model.Layers(graph), layers[l]);
			}

			Model.NewGraphRandom(graph, seed);
			return (graph, layers);
		}

		public int Node(int graph, int layer)
		{
			var node = Model.AddNode(graph);
			Model.SetPortConstraints(node, PortConstraints.Free);
			Model.SetLayer(node, layer);
			return node;
		}

		public int Edge(int source, int target) => PortEdge(Port(source, PortSide.East), Port(target, PortSide.West));

		public int PortEdge(int sourcePort, int targetPort)
		{
			var edge = Model.AddEdge();
			Model.SetSource(edge, sourcePort);
			Model.SetTarget(edge, targetPort);
			return edge;
		}

		public int Port(int node, PortSide side)
		{
			var port = Model.AddPort();
			Model.SetSide(port, side);
			Model.SetNode(port, node);
			return port;
		}

		public List<JavaRandomDraw> Draws() => [.. Enumerable.Range(0, Log.Count).Select(Log.Draw)];

		public int[] Layer(int layer) => RrkCrossingsTests.Items(Model, Model.LayerNodes(layer));
	}

	/// <summary>Whether the switch's first sweep runs forwards at the seed: its draws are the kept seed, then one direction per graph it sweeps on.</summary>
	private static bool Forward(int seed, int graphsBefore = 0)
	{
		var random = new JavaRandom(seed);
		random.NextLong();
		for (var g = 0; g < graphsBefore; g++)
			random.NextBoolean();
		return random.NextBoolean();
	}

	/// <summary><c>a</c> and <c>b</c> before <c>c</c> and <c>d</c>, with the edges <c>a</c> to <c>d</c> and <c>b</c> to <c>c</c> crossing.</summary>
	private static (Graphs Graphs, int Graph, int[] Layers, int A, int B, int C, int D) Crossing(int seed)
	{
		var graphs = new Graphs();
		var (graph, layers) = graphs.Graph(2, seed);
		var (a, b) = (graphs.Node(graph, layers[0]), graphs.Node(graph, layers[0]));
		var (c, d) = (graphs.Node(graph, layers[1]), graphs.Node(graph, layers[1]));
		graphs.Edge(a, d);
		graphs.Edge(b, c);
		return (graphs, graph, layers, a, b, c, d);
	}

	[VerifyTest]
	public void TheSwitchSwapsTwoNodesWhoseEdgesCrossInTheLayerItSweepsFirst()
	{
		var directions = new HashSet<bool>();
		for (var seed = 1; seed <= Seeds; seed++)
		{
			var (graphs, graph, layers, a, b, c, d) = Crossing(seed);
			var model = graphs.Model;
			var minimizer = new LayerSweepCrossingMinimizer(graphs.Scratch, CrossMinType.TwoSidedGreedySwitch);

			minimizer.Process(graph);

			var forward = Forward(seed);
			directions.Add(forward);
			graphs.Draws().Should().Equal([JavaRandomDraw.NextLong, JavaRandomDraw.NextBoolean]);
			graphs.Layer(layers[0]).Should().Equal(forward ? [b, a] : [a, b], $"seed {seed}");
			graphs.Layer(layers[1]).Should().Equal(forward ? [c, d] : [d, c], $"seed {seed}");
			minimizer.HolderCount.Should().Be(1);
			var holder = minimizer.Holder(0);
			holder.CrossMinDeterministic.Should().BeTrue();
			holder.CrossCounter.CountAllCrossings(holder.CurrentNodeOrder).Should().Be(0);
			foreach (var node in new[] { a, b, c, d })
			{
				model.NodePortConstraints(node).Should().Be(PortConstraints.FixedOrder);
				model.NodeId[node].Should().Be(model.NodeIndex(node));
			}
		}

		directions.Count.Should().Be(2, "the seeds draw both directions");
	}

	/// <summary>Two edges into one port meet there in either order, so the two nodes they leave have no crossing to switch away.</summary>
	[VerifyTest]
	public void TwoNodesWithAsManyCrossingsEitherWayKeepTheirOrder()
	{
		for (var seed = 1; seed <= Seeds; seed++)
		{
			var graphs = new Graphs();
			var (graph, layers) = graphs.Graph(2, seed);
			var (a, b) = (graphs.Node(graph, layers[0]), graphs.Node(graph, layers[0]));
			var target = graphs.Port(graphs.Node(graph, layers[1]), PortSide.West);
			graphs.PortEdge(graphs.Port(a, PortSide.East), target);
			graphs.PortEdge(graphs.Port(b, PortSide.East), target);

			new LayerSweepCrossingMinimizer(graphs.Scratch, CrossMinType.TwoSidedGreedySwitch).Process(graph);

			graphs.Layer(layers[0]).Should().Equal([a, b], $"seed {seed}");
		}
	}

	[VerifyTest]
	public void ASuccessorConstraintKeepsTwoNodesInTheirOrder()
	{
		for (var seed = 1; seed <= Seeds; seed++)
		{
			var (graphs, graph, layers, a, b, c, d) = Crossing(seed);
			graphs.Model.AddInLayerSuccessor(a, b);
			graphs.Model.AddInLayerSuccessor(c, d);

			new LayerSweepCrossingMinimizer(graphs.Scratch, CrossMinType.TwoSidedGreedySwitch).Process(graph);

			graphs.Layer(layers[0]).Should().Equal([a, b], $"seed {seed}");
			graphs.Layer(layers[1]).Should().Equal([c, d], $"seed {seed}");
		}
	}

	[VerifyTest]
	public void AnUpperNodesNorthEdgeOrALowerNodesSouthEdgeKeepsTwoNodesInTheirOrder()
	{
		for (var seed = 1; seed <= Seeds; seed++)
		{
			var graphs = new Graphs();
			var model = graphs.Model;
			var (graph, layers) = graphs.Graph(2, seed);
			var (a, b) = (graphs.Node(graph, layers[0]), graphs.Node(graph, layers[0]));
			var (c, d) = (graphs.Node(graph, layers[1]), graphs.Node(graph, layers[1]));
			model.SetPortDummy(graphs.Port(a, PortSide.North), d);
			graphs.Edge(a, d);
			graphs.Edge(b, c);
			model.SetPortDummy(graphs.Port(d, PortSide.South), a);

			new LayerSweepCrossingMinimizer(graphs.Scratch, CrossMinType.TwoSidedGreedySwitch).Process(graph);

			graphs.Layer(layers[0]).Should().Equal([a, b], $"seed {seed}");
			graphs.Layer(layers[1]).Should().Equal([c, d], $"seed {seed}");
		}
	}

	[VerifyTest]
	public void ALongEdgeDummyIsNotKeptByANorthEdge()
	{
		for (var seed = 1; seed <= Seeds; seed++)
		{
			var graphs = new Graphs();
			var model = graphs.Model;
			var (graph, layers) = graphs.Graph(2, seed);
			var (a, b) = (graphs.Node(graph, layers[0]), graphs.Node(graph, layers[0]));
			var (c, d) = (graphs.Node(graph, layers[1]), graphs.Node(graph, layers[1]));
			model.SetType(a, NodeType.LongEdge);
			model.SetType(c, NodeType.LongEdge);
			model.SetPortDummy(graphs.Port(a, PortSide.North), d);
			graphs.Edge(a, d);
			graphs.Edge(b, c);
			model.SetPortDummy(graphs.Port(d, PortSide.South), a);

			new LayerSweepCrossingMinimizer(graphs.Scratch, CrossMinType.TwoSidedGreedySwitch).Process(graph);

			var forward = Forward(seed);
			graphs.Layer(layers[0]).Should().Equal(forward ? [b, a] : [a, b], $"seed {seed}");
			graphs.Layer(layers[1]).Should().Equal(forward ? [c, d] : [d, c], $"seed {seed}");
		}
	}

	/// <summary>The in-layer edge from <c>a</c> to <c>c</c> runs round <c>b</c> and crosses its edge, so either sweep switches <c>a</c> and <c>b</c>.</summary>
	[VerifyTest]
	public void AnInLayerEdgeCountsTowardsASwitch()
	{
		for (var seed = 1; seed <= Seeds; seed++)
		{
			var graphs = new Graphs();
			var (graph, layers) = graphs.Graph(2, seed);
			var (a, b, c) = (graphs.Node(graph, layers[0]), graphs.Node(graph, layers[0]), graphs.Node(graph, layers[0]));
			var d = graphs.Node(graph, layers[1]);
			graphs.PortEdge(graphs.Port(a, PortSide.East), graphs.Port(c, PortSide.East));
			graphs.Edge(b, d);

			new LayerSweepCrossingMinimizer(graphs.Scratch, CrossMinType.TwoSidedGreedySwitch).Process(graph);

			graphs.Layer(layers[0]).Should().Equal([b, a, c], $"seed {seed}");
		}
	}

	[VerifyTest]
	public void TheDistributorSwitchesTheFreePortsOfANodeWhoseEdgesCross()
	{
		var directions = new HashSet<bool>();
		for (var seed = 1; seed <= Seeds; seed++)
		{
			var graphs = new Graphs();
			var model = graphs.Model;
			var (graph, layers) = graphs.Graph(2, seed);
			var (a, b) = (graphs.Node(graph, layers[0]), graphs.Node(graph, layers[0]));
			var c = graphs.Node(graph, layers[1]);
			model.AddInLayerSuccessor(a, b);
			var (lower, upper) = (graphs.Port(c, PortSide.West), graphs.Port(c, PortSide.West));
			graphs.PortEdge(graphs.Port(a, PortSide.East), lower);
			graphs.PortEdge(graphs.Port(b, PortSide.East), upper);

			new LayerSweepCrossingMinimizer(graphs.Scratch, CrossMinType.TwoSidedGreedySwitch).Process(graph);

			var forward = Forward(seed);
			directions.Add(forward);
			RrkCrossingsTests.Items(model, model.Ports(c)).Should().Equal(forward ? [upper, lower] : [lower, upper], $"seed {seed}");
			graphs.Layer(layers[0]).Should().Equal([a, b]);
		}

		directions.Count.Should().Be(2, "the seeds draw both directions");
	}

	[VerifyTest]
	public void TheDistributorLeavesAFixedPortOrder()
	{
		for (var seed = 1; seed <= Seeds; seed++)
		{
			var graphs = new Graphs();
			var model = graphs.Model;
			var (graph, layers) = graphs.Graph(2, seed);
			var (a, b) = (graphs.Node(graph, layers[0]), graphs.Node(graph, layers[0]));
			var c = graphs.Node(graph, layers[1]);
			model.AddInLayerSuccessor(a, b);
			model.SetPortConstraints(c, PortConstraints.FixedOrder);
			var (lower, upper) = (graphs.Port(c, PortSide.West), graphs.Port(c, PortSide.West));
			graphs.PortEdge(graphs.Port(a, PortSide.East), lower);
			graphs.PortEdge(graphs.Port(b, PortSide.East), upper);

			new LayerSweepCrossingMinimizer(graphs.Scratch, CrossMinType.TwoSidedGreedySwitch).Process(graph);

			RrkCrossingsTests.Items(model, model.Ports(c)).Should().Equal([lower, upper], $"seed {seed}");
		}
	}

	[VerifyTest]
	public void ALoneNodeIsLeftAloneWithoutADraw()
	{
		var graphs = new Graphs();
		var (graph, layers) = graphs.Graph(1, 1);
		graphs.Node(graph, layers[0]);

		new LayerSweepCrossingMinimizer(graphs.Scratch, CrossMinType.TwoSidedGreedySwitch).Process(graph);

		graphs.Draws().Should().BeEmpty();
	}

	[VerifyTest]
	public void AFreeNodeWithANestedGraphIsRefusedOnTheSideItsPortsAreOn()
	{
		var refused = 0;
		for (var seed = 1; seed <= Seeds; seed++)
		{
			var graphs = new Graphs();
			var (graph, layers) = graphs.Graph(2, seed);
			var a = graphs.Node(graph, layers[0]);
			var parent = graphs.Node(graph, layers[1]);
			graphs.Edge(a, parent);
			var (nested, nestedLayers) = graphs.Graph(1, seed, parent);
			graphs.Node(nested, nestedLayers[0]);
			var minimizer = new LayerSweepCrossingMinimizer(graphs.Scratch, CrossMinType.TwoSidedGreedySwitch);

			if (Forward(seed, 1))
			{
				var thrown = Throws<InvalidOperationException>(() => minimizer.Process(graph));
				thrown.Message.Should().Be("The crossings inside a nested graph that a port switch causes are not ported.");
				refused++;
			}
			else
			{
				minimizer.Process(graph);
			}
		}

		refused.Should().BeGreaterThan(0);
	}
}
