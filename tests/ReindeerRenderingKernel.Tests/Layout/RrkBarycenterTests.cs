using SplashTheMusical.Common;
using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// The new engine's <see cref="BarycenterHeuristic"/> and <see cref="ForsterConstraintResolver"/>: where the heuristic
/// draws and what it computes from each draw, held against a second <see cref="JavaRandom"/> of the same seed, and how
/// the resolver merges the groups whose order breaks a successor constraint.
/// </summary>
public sealed class RrkBarycenterTests
{
	/// <summary>ELK's <c>RANDOM_AMOUNT</c>, <c>0.07f</c>, as elkjs holds it.</summary>
	private const double Amount = 0.07000000029802322;

	/// <summary>A graph of fixed-side nodes in layers, with a port at each end of each edge.</summary>
	private sealed class Graph
	{
		public readonly RrkScratch Scratch = new();
		public readonly int Id;
		private readonly int[] _layers;

		public Graph(int layerCount)
		{
			Id = Model.AddGraph(-1);
			_layers = new int[layerCount];
			for (var l = 0; l < layerCount; l++)
			{
				_layers[l] = Model.AddLayer(Id);
				Model.Lists.Add(Model.Layers(Id), _layers[l]);
			}
		}

		public RrkModel Model => Scratch.Model;

		public int Node(int layer)
		{
			var node = Model.AddNode(Id);
			Model.SetPortConstraints(node, PortConstraints.FixedSide);
			Model.SetLayer(node, _layers[layer]);
			return node;
		}

		/// <summary>An edge from a new east port of <paramref name="source"/> to a new west port of <paramref name="target"/>, by its two ports.</summary>
		public (int Source, int Target) Edge(int source, int target)
		{
			var sourcePort = Port(source, PortSide.East);
			var targetPort = Port(target, PortSide.West);
			var edge = Model.AddEdge();
			Model.SetSource(edge, sourcePort);
			Model.SetTarget(edge, targetPort);
			return (sourcePort, targetPort);
		}

		private int Port(int node, PortSide side)
		{
			var port = Model.AddPort();
			Model.SetSide(port, side);
			Model.SetNode(port, node);
			return port;
		}

		/// <summary>The node order with a distributor, resolver and heuristic initialised on it, as a <c>GraphInfoHolder</c> makes them.</summary>
		public (int Order, AbstractBarycenterPortDistributor Distributor, ForsterConstraintResolver Resolver, BarycenterHeuristic Heuristic) Build(JavaRandom random)
		{
			var model = Model;
			var lists = model.Lists;
			var order = model.ToNodeArray(Id);
			var distributor = NodeRelativePortDistributor.Create(Scratch, _layers.Length);
			var resolver = new ForsterConstraintResolver(model, _layers.Length);
			var heuristic = new BarycenterHeuristic(Scratch, resolver, random, distributor);
			for (var l = 0; l < lists.Count(order); l++)
			{
				var layer = lists.Get(order, l);
				distributor.InitAtLayerLevel(l, order);
				resolver.InitAtLayerLevel(l, order);
				heuristic.InitAtLayerLevel(l, order);
				for (var n = 0; n < lists.Count(layer); n++)
				{
					distributor.InitAtNodeLevel(l, n, order);
					resolver.InitAtNodeLevel(l, n, order);
					var ports = model.Ports(lists.Get(layer, n));
					for (var p = 0; p < lists.Count(ports); p++)
						distributor.InitAtPortLevel(l, n, p, order);
				}
			}

			distributor.InitAfterTraversal();
			heuristic.InitAfterTraversal();
			return (order, distributor, resolver, heuristic);
		}
	}

	private static (JavaRandom Random, JavaRandomLog Log) Recording(int seed)
	{
		var log = new JavaRandomLog();
		var random = new JavaRandom(seed);
		random.RecordIn(log, 0);
		return (random, log);
	}

	private static List<JavaRandomDraw> Draws(JavaRandomLog log) => [.. Enumerable.Range(0, log.Count).Select(log.Draw)];

	private static double Bary(ForsterConstraintResolver resolver, int node) => resolver.Barycenter[resolver.StateOf(node)];

	private static double Perturbation(double draw) => draw * Amount - Amount / 2;

	[VerifyTest]
	public void TheFirstLayerOfASweepIsOrderedByADoubleDrawnForEachNode()
	{
		var graph = new Graph(2);
		int[] first = [graph.Node(0), graph.Node(0), graph.Node(0), graph.Node(0)];
		var last = graph.Node(1);
		var (random, log) = Recording(5);
		var (order, _, resolver, heuristic) = graph.Build(random);
		var twin = new JavaRandom(5);
		var draws = first.Select(_ => twin.NextDouble()).ToArray();

		heuristic.SetFirstLayerOrder(order, true).Should().BeFalse();

		var model = graph.Model;
		RrkCrossingsTests.Items(model, model.Lists.Get(order, 0)).Should().Equal(first.Zip(draws).OrderBy(p => p.Second).Select(p => p.First));
		for (var i = 0; i < first.Length; i++)
		{
			var state = resolver.StateOf(first[i]);
			resolver.Barycenter[state].Should().Be(draws[i]);
			resolver.SummedWeight[state].Should().Be(draws[i]);
			resolver.Degree[state].Should().Be(1);
		}

		heuristic.SetFirstLayerOrder(order, false).Should().BeFalse();
		Bary(resolver, last).Should().Be(twin.NextDouble());
		Draws(log).Should().Equal(Enumerable.Repeat(JavaRandomDraw.NextDouble, 5));
	}

	[VerifyTest]
	public void ABarycenterIsTheMeanRankWithAFloatAddedAsElkjsComputesIt()
	{
		var graph = new Graph(2);
		var (x, y) = (graph.Node(0), graph.Node(0));
		var (u, v, w) = (graph.Node(1), graph.Node(1), graph.Node(1));
		var xu = graph.Edge(x, u).Source;
		var yu = graph.Edge(y, u).Source;
		var xv = graph.Edge(x, v).Source;
		var (random, log) = Recording(9);
		var (order, distributor, resolver, heuristic) = graph.Build(random);
		var twin = new JavaRandom(9);

		heuristic.MinimizeCrossings(order, 1, true, false).Should().BeFalse();

		var model = graph.Model;
		double Rank(int port) => distributor.PortRanks[model.PortId[port]];
		var summedU = 0.0;
		summedU += Rank(xu);
		summedU += Rank(yu);
		summedU += Perturbation(twin.NextFloat());
		var summedV = 0.0;
		summedV += Rank(xv);
		summedV += Perturbation(twin.NextFloat());
		var barycenterV = summedV / 1;
		Bary(resolver, u).Should().Be(summedU / 2);
		Bary(resolver, v).Should().Be(barycenterV);
		Bary(resolver, w).Should().Be((barycenterV + (barycenterV + 1)) / 2, "a node without edges in a layer ordered before sits half a step past the one before it");
		resolver.Degree[resolver.StateOf(w)].Should().Be(1);
		Rank(xu).Should().NotBe(0.0);
		var expected = new[] { u, v, w }.OrderBy(node => Bary(resolver, node));
		RrkCrossingsTests.Items(model, model.Lists.Get(order, 1)).Should().Equal(expected);
		Draws(log).Should().Equal([JavaRandomDraw.NextFloat, JavaRandomDraw.NextFloat]);
	}

	[VerifyTest]
	public void AnInLayerNeighbourDrawsFirstAndASelfLoopCountsNothing()
	{
		var graph = new Graph(2);
		var x = graph.Node(0);
		var (p, q) = (graph.Node(1), graph.Node(1));
		var xq = graph.Edge(x, q).Source;
		graph.Edge(q, p);
		graph.Edge(p, p);
		var (random, log) = Recording(21);
		var (order, distributor, resolver, heuristic) = graph.Build(random);
		var twin = new JavaRandom(21);

		heuristic.MinimizeCrossings(order, 1, true, false);

		var summedQ = 0.0;
		summedQ += distributor.PortRanks[graph.Model.PortId[xq]];
		summedQ += Perturbation(twin.NextFloat());
		var summedP = 0.0;
		summedP += summedQ;
		summedP += Perturbation(twin.NextFloat());
		Bary(resolver, q).Should().Be(summedQ / 1);
		Bary(resolver, p).Should().Be(summedP / 1);
		resolver.Degree[resolver.StateOf(p)].Should().Be(1);
		Draws(log).Should().Equal([JavaRandomDraw.NextFloat, JavaRandomDraw.NextFloat]);
	}

	[VerifyTest]
	public void ABackwardSweepReadsTheRanksOfTheInputPortsAfter()
	{
		var graph = new Graph(2);
		var (a, b) = (graph.Node(0), graph.Node(0));
		var c = graph.Node(1);
		var ac = graph.Edge(a, c).Target;
		var bc = graph.Edge(b, c).Target;
		var (random, log) = Recording(2);
		var (order, distributor, resolver, heuristic) = graph.Build(random);
		var twin = new JavaRandom(2);

		heuristic.MinimizeCrossings(order, 0, false, false);

		var model = graph.Model;
		Bary(resolver, a).Should().Be(distributor.PortRanks[model.PortId[ac]] + Perturbation(twin.NextFloat()));
		Bary(resolver, b).Should().Be(distributor.PortRanks[model.PortId[bc]] + Perturbation(twin.NextFloat()));
		distributor.PortRanks[model.PortId[ac]].Should().NotBe(distributor.PortRanks[model.PortId[bc]]);
		Draws(log).Should().HaveCount(2);
	}

	[VerifyTest]
	public void ALayerNotOrderedBeforeDrawsAFloatForEachNodeWithoutABarycenter()
	{
		var graph = new Graph(2);
		var x = graph.Node(0);
		var (u, w) = (graph.Node(1), graph.Node(1));
		graph.Edge(x, u);
		var (random, log) = Recording(13);
		var (order, _, resolver, heuristic) = graph.Build(random);
		var twin = new JavaRandom(13);

		heuristic.MinimizeCrossings(order, 1, true, true);

		var barycenterU = Bary(resolver, u);
		twin.NextFloat();
		var maxBary = Math.Max(0.0, barycenterU) + 2;
		Bary(resolver, w).Should().Be(twin.NextFloat() * maxBary - 1);
		resolver.Degree[resolver.StateOf(w)].Should().Be(1);
		Draws(log).Should().Equal([JavaRandomDraw.NextFloat, JavaRandomDraw.NextFloat]);
	}

	[VerifyTest]
	public void ALayerThatStartsWithAnExternalPortDummyCountsAsOrderedBefore()
	{
		var graph = new Graph(2);
		var x = graph.Node(0);
		var (u, w) = (graph.Node(1), graph.Node(1));
		graph.Edge(x, u);
		graph.Model.SetType(u, NodeType.ExternalPort);
		var (random, log) = Recording(13);
		var (order, _, resolver, heuristic) = graph.Build(random);

		heuristic.MinimizeCrossings(order, 1, true, true);

		var barycenterU = Bary(resolver, u);
		Bary(resolver, w).Should().Be((barycenterU + (barycenterU + 1)) / 2);
		Draws(log).Should().Equal([JavaRandomDraw.NextFloat]);
	}

	/// <summary>One layer of nodes with the given barycenters, in that order, and a resolver initialised on it.</summary>
	private static (Graph Graph, int Layer, int[] Nodes, ForsterConstraintResolver Resolver) Constrained(params double[] barycenters)
	{
		var graph = new Graph(1);
		var model = graph.Model;
		var nodes = barycenters.Select(_ => graph.Node(0)).ToArray();
		var order = model.ToNodeArray(graph.Id);
		var resolver = new ForsterConstraintResolver(model, 1);
		model.LayerId[model.Layer(nodes[0])] = 0;
		resolver.InitAtLayerLevel(0, order);
		for (var n = 0; n < nodes.Length; n++)
		{
			model.NodeId[nodes[n]] = n;
			resolver.InitAtNodeLevel(0, n, order);
			var state = resolver.StateOf(nodes[n]);
			resolver.Barycenter[state] = barycenters[n];
			resolver.HasBarycenter[state] = true;
		}

		return (graph, model.Lists.Get(order, 0), nodes, resolver);
	}

	/// <summary>The layer after the resolver, each node by its letter, from a, with its barycenter.</summary>
	private static string Resolved((Graph Graph, int Layer, int[] Nodes, ForsterConstraintResolver Resolver) built)
	{
		var (graph, layer, nodes, resolver) = built;
		resolver.ProcessConstraints(graph.Model.Lists, layer);
		return string.Join(' ', RrkCrossingsTests.Items(graph.Model, layer).Select(node => FormattableString.Invariant($"{(char)('a' + Array.IndexOf(nodes, node))}={Bary(resolver, node)}")));
	}

	[VerifyTest]
	public void AConstraintTheBarycentersBreakMergesTheTwoAtTheirMean()
	{
		var built = Constrained(0.1, 0.5, 0.9);
		built.Graph.Model.AddInLayerSuccessor(built.Nodes[2], built.Nodes[0]);

		Resolved(built).Should().Be("b=0.5 c=0.5 a=0.5");
	}

	[VerifyTest]
	public void AnEqualBarycenterBreaksAConstraintWhenThePredecessorComesLater()
	{
		var built = Constrained(0.3, 0.3);
		built.Graph.Model.AddInLayerSuccessor(built.Nodes[1], built.Nodes[0]);

		Resolved(built).Should().Be("b=0.3 a=0.3");
	}

	[VerifyTest]
	public void AKeptConstraintChangesNothing()
	{
		var built = Constrained(0.1, 0.2);
		built.Graph.Model.AddInLayerSuccessor(built.Nodes[0], built.Nodes[1]);

		Resolved(built).Should().Be("a=0.1 b=0.2");
	}

	[VerifyTest]
	public void AMergedGroupKeepsTheOtherSuccessorsAndIsMergedAgain()
	{
		var built = Constrained(0.1, 0.2, 0.3);
		var model = built.Graph.Model;
		model.AddInLayerSuccessor(built.Nodes[2], built.Nodes[0]);
		model.AddInLayerSuccessor(built.Nodes[2], built.Nodes[1]);

		Resolved(built).Should().Be("c=0.2 a=0.2 b=0.2");
	}

	[VerifyTest]
	public void AMergedGroupGoesBeforeTheFirstGreaterBarycenterAndTakesTheConstraintsIntoTheTwo()
	{
		var built = Constrained(0.1, 0.2, 0.35, 0.4);
		var model = built.Graph.Model;
		model.AddInLayerSuccessor(built.Nodes[0], built.Nodes[3]);
		model.AddInLayerSuccessor(built.Nodes[3], built.Nodes[1]);

		Resolved(built).Should().Be(FormattableString.Invariant($"a=0.1 d={(0.4 + 0.2) / 2} b={(0.4 + 0.2) / 2} c=0.35"));
	}

	[VerifyTest]
	public void ASuccessorOfBothMergedGroupsCountsTheMergeOnce()
	{
		var built = Constrained(0.1, 0.5, 0.9);
		var model = built.Graph.Model;
		model.AddInLayerSuccessor(built.Nodes[2], built.Nodes[0]);
		model.AddInLayerSuccessor(built.Nodes[2], built.Nodes[1]);
		model.AddInLayerSuccessor(built.Nodes[0], built.Nodes[1]);

		Resolved(built).Should().Be("c=0.5 a=0.5 b=0.5");
	}
}
