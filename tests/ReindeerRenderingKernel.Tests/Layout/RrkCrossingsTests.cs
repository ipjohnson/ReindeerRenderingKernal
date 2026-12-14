using CsCheck;
using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// The new engine's crossing counters, <see cref="AllCrossingsCounter"/>, <see cref="CrossingsCounter"/> and
/// <see cref="BinaryIndexedTree"/>, against a count by brute force on random layered graphs with ports. The brute force
/// judges each pair of edges from the heights of their ports: two edges between the same layers cross when their ends
/// are in the opposite order, and an in-layer edge, drawn as an arc on its side of the layer, crosses an edge whose port
/// on that side is strictly inside it.
/// </summary>
public sealed class RrkCrossingsTests
{
	/// <summary>A random graph of layers, each node with east ports then west ports, and edges between neighbouring layers and within a side of a layer.</summary>
	internal sealed record OrderGraph(RrkScratch Scratch, int Graph, int[] Layers, int Order)
	{
		public RrkModel Model => Scratch.Model;
	}

	internal static int[] Items(RrkModel model, int list) =>
		[.. Enumerable.Range(0, model.Lists.Count(list)).Select(index => model.Lists.Get(list, index))];

	/// <summary>
	/// A graph of <paramref name="layerCount"/> layers of up to <paramref name="maxNodes"/> nodes, with up to three east
	/// and three west ports on each node and <paramref name="edgeTries"/> tries at an edge. With
	/// <paramref name="degreeOne"/> no port has two edges, and with <paramref name="arcs"/> some edges join two ports of
	/// one side of a layer.
	/// </summary>
	internal static OrderGraph Build(int seed, int layerCount, int maxNodes, int edgeTries, bool degreeOne, bool arcs)
	{
		var random = new Random(seed);
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var graph = model.AddGraph(-1);
		var layers = new int[layerCount];
		for (var l = 0; l < layerCount; l++)
		{
			layers[l] = model.AddLayer(graph);
			model.Lists.Add(model.Layers(graph), layers[l]);
			var nodes = random.Next(1, maxNodes + 1);
			for (var n = 0; n < nodes; n++)
			{
				var node = model.AddNode(graph);
				model.SetPortConstraints(node, PortConstraints.Free);
				model.SetLayer(node, layers[l]);
				var east = random.Next(0, 4);
				var west = random.Next(0, 4);
				for (var p = 0; p < east + west; p++)
				{
					var port = model.AddPort();
					model.SetSide(port, p < east ? PortSide.East : PortSide.West);
					model.SetNode(port, node);
				}
			}
		}

		for (var t = 0; t < edgeTries; t++)
		{
			var kind = arcs ? random.Next(3) : 0;
			if (kind == 0)
			{
				if (layerCount < 2)
					continue;
				var l = random.Next(layerCount - 1);
				var u = Pick(model, random, layers[l], PortSide.East, degreeOne, -1);
				var v = Pick(model, random, layers[l + 1], PortSide.West, degreeOne, -1);
				if (u >= 0 && v >= 0)
					Connect(model, random, u, v);
			}
			else
			{
				var l = random.Next(layerCount);
				var side = kind == 1 ? PortSide.East : PortSide.West;
				var u = Pick(model, random, layers[l], side, degreeOne, -1);
				var v = u < 0 ? -1 : Pick(model, random, layers[l], side, degreeOne, model.PortNode(u));
				if (v >= 0)
					Connect(model, random, u, v);
			}
		}

		return new OrderGraph(scratch, graph, layers, model.ToNodeArray(graph));
	}

	private static int Pick(RrkModel model, Random random, int layer, PortSide side, bool degreeOne, int notNode)
	{
		var candidates = Items(model, model.LayerNodes(layer))
			.Where(node => node != notNode)
			.SelectMany(node => Items(model, model.Ports(node)))
			.Where(port => model.Side(port) == side && (!degreeOne || model.Degree(port) == 0))
			.ToList();
		return candidates.Count == 0 ? -1 : candidates[random.Next(candidates.Count)];
	}

	private static void Connect(RrkModel model, Random random, int u, int v)
	{
		var edge = model.AddEdge();
		var forward = random.Next(2) == 0;
		model.SetSource(edge, forward ? u : v);
		model.SetTarget(edge, forward ? v : u);
	}

	/// <summary>
	/// Walks the node order as <c>IInitializable.init</c> does for the counter, when given, and then the distributor at each
	/// step, after setting each layer's <see cref="RrkModel.LayerId"/> to its index as <c>LayerSweepTypeDecider</c> does.
	/// </summary>
	internal static void Initialize(RrkModel model, int order, AllCrossingsCounter? counter, AbstractBarycenterPortDistributor distributor)
	{
		var lists = model.Lists;
		for (var l = 0; l < lists.Count(order); l++)
		{
			var layer = lists.Get(order, l);
			model.LayerId[model.Layer(lists.Get(layer, 0))] = l;
			distributor.InitAtLayerLevel(l, order);
			for (var n = 0; n < lists.Count(layer); n++)
			{
				counter?.InitAtNodeLevel(l, n, order);
				distributor.InitAtNodeLevel(l, n, order);
				var ports = model.Ports(lists.Get(layer, n));
				for (var p = 0; p < lists.Count(ports); p++)
				{
					counter?.InitAtPortLevel(l, n, p, order);
					distributor.InitAtPortLevel(l, n, p, order);
					var port = lists.Get(ports, p);
					for (var e = 0; e < model.Degree(port); e++)
						counter?.InitAtEdgeLevel(l, n, p, e, model.ConnectedEdge(port, e), order);
				}
			}
		}

		counter?.InitAfterTraversal();
		distributor.InitAfterTraversal();
	}

	/// <summary>A counter with every port of the graph numbered, and each node's id its index in its layer.</summary>
	private static CrossingsCounter Counter(OrderGraph built)
	{
		Initialize(built.Model, built.Order, null, NodeRelativePortDistributor.Create(built.Scratch, built.Layers.Length));
		return new CrossingsCounter(built.Scratch, new int[built.Model.PortCount]);
	}

	/// <summary>The port's height: its node's index in the layer, then its place from the top among its side's ports.</summary>
	private static double Y(RrkModel model, int port)
	{
		var node = model.PortNode(port);
		var index = model.PortIndex(port);
		var side = model.Side(port);
		var fromTop = side == PortSide.East
			? index - model.PortSideStart(node, side)
			: model.PortSideEnd(node, side) - 1 - index;
		return model.NodeIndex(node) * 100 + fromTop;
	}

	private static int LayerOf(RrkModel model, int port) => model.Layer(model.PortNode(port));

	private static bool IsArc(RrkModel model, int edge) => LayerOf(model, model.Source(edge)) == LayerOf(model, model.Target(edge));

	private static bool Inside(double y, double a, double b) => y > Math.Min(a, b) && y < Math.Max(a, b);

	/// <summary>Whether the two edges cross, judged from the heights of their ports.</summary>
	private static bool Cross(RrkModel model, int first, int second)
	{
		var (s1, t1, s2, t2) = (model.Source(first), model.Target(first), model.Source(second), model.Target(second));
		var arc1 = IsArc(model, first);
		var arc2 = IsArc(model, second);
		if (!arc1 && !arc2)
		{
			var (l1, r1) = LayerOf(model, s1) < LayerOf(model, t1) ? (s1, t1) : (t1, s1);
			var (l2, r2) = LayerOf(model, s2) < LayerOf(model, t2) ? (s2, t2) : (t2, s2);
			if (LayerOf(model, l1) != LayerOf(model, l2) || LayerOf(model, r1) != LayerOf(model, r2))
				return false;
			return (Y(model, l1) - Y(model, l2)) * (Y(model, r1) - Y(model, r2)) < 0;
		}

		if (arc1 && arc2)
		{
			if (LayerOf(model, s1) != LayerOf(model, s2) || model.Side(s1) != model.Side(s2))
				return false;
			var (a, b) = (Y(model, s1), Y(model, t1));
			var (c, d) = (Y(model, s2), Y(model, t2));
			if (c == a || c == b || d == a || d == b)
				return false;
			return Inside(c, a, b) != Inside(d, a, b);
		}

		var (arc, other) = arc1 ? (first, second) : (second, first);
		var (p, q) = (model.Source(arc), model.Target(arc));
		var crossings = 0;
		foreach (var end in new[] { model.Source(other), model.Target(other) })
		{
			if (LayerOf(model, end) == LayerOf(model, p) && model.Side(end) == model.Side(p) && Inside(Y(model, end), Y(model, p), Y(model, q)))
				crossings++;
		}

		return crossings > 0;
	}

	private static int Pairs(RrkModel model, IReadOnlyList<int> edges)
	{
		var count = 0;
		for (var i = 0; i < edges.Count; i++)
		{
			for (var j = i + 1; j < edges.Count; j++)
			{
				if (Cross(model, edges[i], edges[j]))
					count++;
			}
		}

		return count;
	}

	private static bool AtSide(RrkModel model, int edge, int layer, PortSide side) =>
		(LayerOf(model, model.Source(edge)) == layer && model.Side(model.Source(edge)) == side)
		|| (LayerOf(model, model.Target(edge)) == layer && model.Side(model.Target(edge)) == side);

	private static List<int> Edges(RrkModel model) => [.. Enumerable.Range(0, model.EdgeCount)];

	private static readonly Gen<(int Seed, int Layers, int Nodes, int Edges)> Graphs =
		Gen.Select(Gen.Int, Gen.Int[1, 5], Gen.Int[1, 5], Gen.Int[0, 40]);

	[VerifyTest]
	public void AllCrossingsEqualTheBruteForceOnRandomGraphsWithoutHyperedges() =>
		Graphs.Sample(g =>
		{
			var built = Build(g.Seed, g.Layers, g.Nodes, g.Edges, degreeOne: true, arcs: true);
			var model = built.Model;
			var counter = new AllCrossingsCounter(built.Scratch, built.Order);
			Initialize(model, built.Order, counter, LayerTotalPortDistributor.Create(built.Scratch, built.Layers.Length));

			counter.CountAllCrossings(built.Order).Should().Be(Pairs(model, Edges(model)));
		});

	[VerifyTest]
	public void CrossingsBetweenLayersAndOnEachSideEqualTheBruteForceWithHyperedges() =>
		Graphs.Sample(g =>
		{
			var built = Build(g.Seed, g.Layers, g.Nodes, g.Edges, degreeOne: false, arcs: true);
			var model = built.Model;
			var lists = model.Lists;
			var counter = Counter(built);
			var edges = Edges(model);
			for (var l = 0; l + 1 < built.Layers.Length; l++)
			{
				var (left, right) = (built.Layers[l], built.Layers[l + 1]);
				var between = edges.Where(e =>
					(!IsArc(model, e) && new[] { LayerOf(model, model.Source(e)), LayerOf(model, model.Target(e)) }.Order().SequenceEqual([left, right]))
					|| (IsArc(model, e) && AtSide(model, e, left, PortSide.East))
					|| (IsArc(model, e) && AtSide(model, e, right, PortSide.West))).ToList();

				counter.CountCrossingsBetweenLayers(lists.Get(built.Order, l), lists.Get(built.Order, l + 1))
					.Should().Be(Pairs(model, between), $"between layers {l} and {l + 1}");
			}

			for (var l = 0; l < built.Layers.Length; l++)
			{
				foreach (var side in new[] { PortSide.East, PortSide.West })
				{
					var atSide = edges.Where(e => AtSide(model, e, built.Layers[l], side)).ToList();
					var expected = Pairs(model, atSide) - Pairs(model, [.. atSide.Where(e => !IsArc(model, e))]);

					counter.CountInLayerCrossingsOnSide(lists.Get(built.Order, l), side).Should().Be(expected, $"layer {l} {side}");
				}
			}
		});

	[VerifyTest]
	public void CrossingsOfTwoPortsInBothOrdersEqualTheBruteForce() =>
		Graphs.Sample(g =>
		{
			var built = Build(g.Seed, Math.Max(2, g.Layers), g.Nodes, g.Edges, degreeOne: false, arcs: false);
			var model = built.Model;
			var lists = model.Lists;
			var counter = Counter(built);
			var left = built.Layers[0];
			var ports = Items(model, model.LayerNodes(left)).SelectMany(n => Items(model, model.Ports(n)))
				.Where(p => model.Side(p) == PortSide.East).OrderBy(p => Y(model, p)).ToList();
			counter.InitForCountingBetween(lists.Get(built.Order, 0), lists.Get(built.Order, 1));
			for (var i = 0; i + 1 < ports.Count; i++)
			{
				var (upper, lower) = (ports[i], ports[ports.Count - 1 - (i % 2)]);
				if (upper == lower)
					continue;
				var targets = (int port) => Items(model, model.Outgoing(port)).Select(model.Target)
					.Concat(Items(model, model.Incoming(port)).Select(model.Source)).Select(t => Y(model, t)).ToList();
				var (upperEnds, lowerEnds) = (targets(upper), targets(lower));

				counter.CountCrossingsBetweenPortsInBothOrders(upper, lower);

				counter.UpperLowerCrossings.Should().Be(upperEnds.Sum(u => lowerEnds.Count(l => u > l)));
				counter.LowerUpperCrossings.Should().Be(upperEnds.Sum(u => lowerEnds.Count(l => u < l)));
			}
		});

	[VerifyTest]
	public void InLayerCrossingsOfTwoNeighboursInBothOrdersEqualTheBruteForce() =>
		Graphs.Sample(g =>
		{
			var built = Build(g.Seed, g.Layers, g.Nodes, g.Edges, degreeOne: true, arcs: true);
			var model = built.Model;
			var lists = model.Lists;
			var counter = Counter(built);
			for (var l = 0; l < built.Layers.Length; l++)
			{
				var layer = lists.Get(built.Order, l);
				foreach (var side in new[] { PortSide.East, PortSide.West })
				{
					counter.InitPortPositionsForInLayerCrossings(layer, side);
					for (var n = 0; n + 1 < lists.Count(layer); n++)
					{
						var (upper, lower) = (lists.Get(layer, n), lists.Get(layer, n + 1));
						var involved = Edges(model).Where(e => AtSide(model, e, built.Layers[l], side)
							&& new[] { model.Source(e), model.Target(e) }.Any(p => model.Side(p) == side && (model.PortNode(p) == upper || model.PortNode(p) == lower))).ToList();
						var before = Pairs(model, involved) - Pairs(model, [.. involved.Where(e => !IsArc(model, e))]);
						model.SetLayerAt(lower, n, built.Layers[l]);
						var after = Pairs(model, involved) - Pairs(model, [.. involved.Where(e => !IsArc(model, e))]);
						model.SetLayerAt(upper, n, built.Layers[l]);

						counter.CountInLayerCrossingsBetweenNodesInBothOrders(upper, lower, side);

						counter.UpperLowerCrossings.Should().Be(before, $"layer {l} {side} nodes {n} and {n + 1}");
						counter.LowerUpperCrossings.Should().Be(after, $"layer {l} {side} nodes {n} and {n + 1} switched");
					}
				}
			}
		});

	[VerifyTest]
	public void TheTreeCountsEntriesBeforeAnIndexAndForgetsThemOnRemoveAndReset()
	{
		var tree = new BinaryIndexedTree(8);
		tree.IsEmpty.Should().BeTrue();
		foreach (var index in new[] { 3, 3, 5, 0, 7 })
			tree.Add(index);

		tree.Size.Should().Be(5);
		tree.Rank(0).Should().Be(0);
		tree.Rank(4).Should().Be(3);
		tree.Rank(8).Should().Be(5);
		tree.RemoveAll(3);
		tree.RemoveAll(4);
		tree.Size.Should().Be(3);
		tree.Rank(6).Should().Be(2);
		tree.Clear();
		tree.IsEmpty.Should().BeTrue();
		tree.Rank(8).Should().Be(0);
		tree.Add(7);
		tree.Reset(2);
		tree.Add(1);
		tree.Rank(2).Should().Be(1);
		tree.Size.Should().Be(1);
	}

	[VerifyTest]
	public void ASideViewIsTheLastRunOfItsSideAndEmptyWithoutOne()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var graph = model.AddGraph(-1);
		var node = model.AddNode(graph);
		model.PortSideStart(node, PortSide.North).Should().Be(0);
		model.PortSideEnd(node, PortSide.North).Should().Be(0);
		foreach (var side in new[] { PortSide.East, PortSide.East, PortSide.West, PortSide.East, PortSide.South })
		{
			var port = model.AddPort();
			model.SetSide(port, side);
			model.SetNode(port, node);
		}

		(model.PortSideStart(node, PortSide.East), model.PortSideEnd(node, PortSide.East)).Should().Be((3, 4));
		(model.PortSideStart(node, PortSide.West), model.PortSideEnd(node, PortSide.West)).Should().Be((2, 3));
		(model.PortSideStart(node, PortSide.South), model.PortSideEnd(node, PortSide.South)).Should().Be((4, 5));
		(model.PortSideStart(node, PortSide.North), model.PortSideEnd(node, PortSide.North)).Should().Be((0, 0));
	}

	[VerifyTest]
	public void ConnectedEdgesAreTheIncomingThenTheOutgoingAndANodeArrayIsACopy()
	{
		var built = Build(1, 2, 1, 0, degreeOne: false, arcs: false);
		var model = built.Model;
		var a = Items(model, model.LayerNodes(built.Layers[0]))[0];
		var b = Items(model, model.LayerNodes(built.Layers[1]))[0];
		var port = model.AddPort();
		model.SetNode(port, a);
		var other = model.AddPort();
		model.SetNode(other, b);
		var edges = new int[3];
		for (var i = 0; i < 3; i++)
		{
			edges[i] = model.AddEdge();
			model.SetSource(edges[i], i == 1 ? other : port);
			model.SetTarget(edges[i], i == 1 ? port : other);
		}

		Enumerable.Range(0, model.Degree(port)).Select(e => model.ConnectedEdge(port, e)).Should().Equal([edges[1], edges[0], edges[2]]);
		var order = model.ToNodeArray(built.Graph);
		model.Lists.Count(order).Should().Be(2);
		Items(model, model.Lists.Get(order, 1)).Should().Equal([b]);
		model.Lists.Clear(model.Lists.Get(order, 1));
		Items(model, model.LayerNodes(built.Layers[1])).Should().Equal([b]);
	}

	[VerifyTest]
	public void AnEmptyOrderHasNoCrossings()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var order = model.ToNodeArray(model.AddGraph(-1));
		var counter = new AllCrossingsCounter(scratch, order);
		counter.InitAfterTraversal();

		counter.CountAllCrossings(order).Should().Be(0);
	}

	[VerifyTest]
	public void APortWithTwoEdgesOrANorthSouthDummyIsRefused()
	{
		var hyper = Build(3, 2, 1, 0, degreeOne: false, arcs: false);
		var model = hyper.Model;
		var a = Items(model, model.LayerNodes(hyper.Layers[0]))[0];
		var b = Items(model, model.LayerNodes(hyper.Layers[1]))[0];
		var east = model.AddPort();
		model.SetSide(east, PortSide.East);
		model.SetNode(east, a);
		for (var i = 0; i < 2; i++)
		{
			var west = model.AddPort();
			model.SetSide(west, PortSide.West);
			model.SetNode(west, b);
			var edge = model.AddEdge();
			model.SetSource(edge, east);
			model.SetTarget(edge, west);
		}

		var order = model.ToNodeArray(hyper.Graph);
		var counter = new AllCrossingsCounter(hyper.Scratch, order);
		Initialize(model, order, counter, NodeRelativePortDistributor.Create(hyper.Scratch, 2));
		Throws<InvalidOperationException>(() => counter.CountAllCrossings(order));

		var northSouth = Build(4, 1, 2, 0, degreeOne: false, arcs: false);
		var dummyModel = northSouth.Model;
		dummyModel.SetType(Items(dummyModel, dummyModel.LayerNodes(northSouth.Layers[0]))[0], NodeType.NorthSouthPort);
		var dummyCounter = new AllCrossingsCounter(northSouth.Scratch, northSouth.Order);
		Initialize(dummyModel, northSouth.Order, dummyCounter, NodeRelativePortDistributor.Create(northSouth.Scratch, 1));
		Throws<InvalidOperationException>(() => dummyCounter.CountAllCrossings(northSouth.Order));
	}

	[VerifyTest]
	public void TwoEdgesThatSwapTheirEndsCrossOnceAndTheirSwitchedPortsNotAtAll()
	{
		var built = Build(5, 2, 1, 0, degreeOne: false, arcs: false);
		var model = built.Model;
		var a = Items(model, model.LayerNodes(built.Layers[0]))[0];
		var b = Items(model, model.LayerNodes(built.Layers[1]))[0];
		var ends = new int[4];
		for (var i = 0; i < 4; i++)
		{
			ends[i] = model.AddPort();
			model.SetSide(ends[i], i < 2 ? PortSide.East : PortSide.West);
			model.SetNode(ends[i], i < 2 ? a : b);
		}

		for (var i = 0; i < 2; i++)
		{
			var edge = model.AddEdge();
			model.SetSource(edge, ends[i]);
			model.SetTarget(edge, ends[2 + i]);
		}

		var order = model.ToNodeArray(built.Graph);
		var counter = new AllCrossingsCounter(built.Scratch, order);
		Initialize(model, order, counter, NodeRelativePortDistributor.Create(built.Scratch, 2));

		counter.CountAllCrossings(order).Should().Be(1);
		var pair = Counter(built with { Order = order });
		pair.InitForCountingBetween(model.Lists.Get(order, 0), model.Lists.Get(order, 1));
		pair.CountCrossingsBetweenPortsInBothOrders(ends[0], ends[1]);
		(pair.UpperLowerCrossings, pair.LowerUpperCrossings).Should().Be((1, 0));
		pair.CountCrossingsBetweenLayers(model.Lists.Get(order, 0), model.Lists.Get(order, 1)).Should().Be(1);
	}
}
