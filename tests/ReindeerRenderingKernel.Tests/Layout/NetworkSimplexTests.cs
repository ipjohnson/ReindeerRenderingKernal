using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// <see cref="NetworkSimplex"/>, <see cref="NetworkSimplexLayerer"/> and <see cref="LabelDummyInserter"/> on small
/// graphs whose layers are worked out by hand from ELK's classes. <c>RrkLayeringTests</c> of the conformance tests
/// holds them to ELK's log on every flat recorded call.
/// </summary>
public sealed class NetworkSimplexTests
{
	private static int[] Layers(NetworkSimplex simplex, int count) =>
		[.. Enumerable.Range(0, count).Select(simplex.Layer)];

	private static int[] Items(RrkModel model, int list) =>
		[.. Enumerable.Range(0, model.Lists.Count(list)).Select(index => model.Lists.Get(list, index))];

	[VerifyTest]
	public void AShortcutDoesNotPullAChainTogether()
	{
		var simplex = new NetworkSimplex();
		simplex.Reset();
		var a = simplex.AddNode(10);
		var b = simplex.AddNode(11);
		var c = simplex.AddNode(12);
		simplex.AddEdge(1, 1, a, c);
		simplex.AddEdge(1, 1, b, c);
		simplex.AddEdge(1, 1, a, b);
		simplex.Execute();

		VerifyEquivalent(Layers(simplex, 3), new[] { 0, 1, 2 });
		simplex.Origin(b).Should().Be(11);
	}

	[VerifyTest]
	public void TheFeasibleTreeShiftsToMakeTheEdgeOfLeastSlackTight()
	{
		// The topological numbering puts both sources in layer 0 and c in layer 2. The tight tree from a holds a, b and
		// c, and d-c has a slack of 1, so the tree moves up by one to make it tight. Normalized, d is in layer 1.
		var simplex = new NetworkSimplex();
		simplex.Reset();
		var a = simplex.AddNode(0);
		var b = simplex.AddNode(1);
		var c = simplex.AddNode(2);
		var d = simplex.AddNode(3);
		simplex.AddEdge(1, 1, a, b);
		simplex.AddEdge(1, 1, b, c);
		simplex.AddEdge(1, 1, d, c);
		simplex.Execute();

		VerifyEquivalent(Layers(simplex, 4), new[] { 0, 1, 2, 1 });
	}

	[VerifyTest]
	public void TheBalanceMovesANodeWithAsManyInAsOutEdgesToTheLeastFilledLayerItsEdgesAllow()
	{
		// s reaches t in three steps through a and b, and in two through c. The network simplex puts c in layer 1
		// beside a, and the balance moves it to layer 2, which holds b only. Without the balance it stays.
		int[] Run(bool balance)
		{
			var simplex = new NetworkSimplex();
			simplex.Reset();
			var s = simplex.AddNode(0);
			var a = simplex.AddNode(1);
			var b = simplex.AddNode(2);
			var t = simplex.AddNode(3);
			var c = simplex.AddNode(4);
			simplex.AddEdge(1, 1, s, a);
			simplex.AddEdge(1, 1, a, b);
			simplex.AddEdge(1, 1, b, t);
			simplex.AddEdge(1, 1, s, c);
			simplex.AddEdge(1, 1, c, t);
			simplex.WithBalancing(balance);
			simplex.Execute();
			return Layers(simplex, 5);
		}

		VerifyEquivalent(Run(false), new[] { 0, 1, 2, 3, 1 });
		VerifyEquivalent(Run(true), new[] { 0, 1, 2, 3, 2 });
	}

	[VerifyTest]
	public void ThePreviousLayeringCountsInTheBalance()
	{
		// Alone, c would move to layer 2. With two nodes already in layer 2 and none in layer 1, it stays in layer 1.
		var simplex = new NetworkSimplex();
		simplex.Reset();
		var s = simplex.AddNode(0);
		var a = simplex.AddNode(1);
		var b = simplex.AddNode(2);
		var t = simplex.AddNode(3);
		var c = simplex.AddNode(4);
		simplex.AddEdge(1, 1, s, a);
		simplex.AddEdge(1, 1, a, b);
		simplex.AddEdge(1, 1, b, t);
		simplex.AddEdge(1, 1, s, c);
		simplex.AddEdge(1, 1, c, t);
		simplex.WithBalancing(true);
		simplex.WithPreviousLayering([0, 0, 2, 0, 5], 5);
		simplex.Execute();

		simplex.Layer(c).Should().Be(1);
	}

	[VerifyTest]
	public void AGraphOfFortyNodesOrMoreLosesItsSubtreesAndGetsThemBackInReverse()
	{
		var simplex = new NetworkSimplex();
		simplex.Reset();
		const int count = 45;
		for (var i = 0; i < count; i++)
			simplex.AddNode(i);
		for (var i = 0; i + 1 < count; i++)
			simplex.AddEdge(1, 1, i, i + 1);
		simplex.Execute();

		VerifyEquivalent(Layers(simplex, count), Enumerable.Range(0, count).ToArray());
		simplex.NodeCount.Should().Be(count);
		// The leaves go from both ends inwards, n0, n44, n1, n43 and so on, until n22 is left alone. They come back last
		// removed first.
		VerifyEquivalent(Enumerable.Range(0, 4).Select(simplex.NodeAt).ToArray(), new[] { 22, 23, 21, 24 });
		simplex.NodeAt(count - 1).Should().Be(0);
	}

	[VerifyTest]
	public void TheExchangesShortenTheEdgesThatTheFeasibleTreeLeftLong()
	{
		// The topological numbering, 0 1 1 2 3 4, is a tight spanning tree from node 0, so an iteration limit of 0 keeps
		// it. Node 1 then has edges of lengths 1, 2 and 3, and the exchanges move it to layer 2, where they are 2, 1 and
		// 2, which shortens the edges from 12 layers in all to 11.
		int[] Run(int limit)
		{
			var simplex = new NetworkSimplex();
			simplex.Reset();
			for (var i = 0; i < 6; i++)
				simplex.AddNode(i);
			foreach (var (source, target) in new[] { (0, 1), (0, 2), (1, 4), (1, 5), (2, 3), (3, 4), (3, 5), (4, 5) })
				simplex.AddEdge(1, 1, source, target);
			if (limit >= 0)
				simplex.WithIterationLimit(limit);
			simplex.Execute();
			return Layers(simplex, 6);
		}

		VerifyEquivalent(Run(0), new[] { 0, 1, 1, 2, 3, 4 });
		VerifyEquivalent(Run(-1), new[] { 0, 2, 1, 2, 3, 4 });
	}

	[VerifyTest]
	public void ResetEmptiesTheGraph()
	{
		var simplex = new NetworkSimplex();
		simplex.Reset();
		simplex.AddNode(0);
		simplex.WithIterationLimit(0);
		simplex.Reset();
		simplex.Execute();
		simplex.NodeCount.Should().Be(0);
	}

	[VerifyTest]
	public void AnEdgeWithoutBothEndsOrOfOneNodeIsRefused()
	{
		var simplex = new NetworkSimplex();
		simplex.Reset();
		var a = simplex.AddNode(0);
		Throws<InvalidOperationException>(() => simplex.AddEdge(1, 1, a, a));
		Throws<InvalidOperationException>(() => simplex.AddEdge(1, 1, a, -1));
	}

	[VerifyTest]
	public void TheLayererPutsTheLargestComponentFirstAndBalancesTheNextAgainstIt()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var lone = Node(model, graph);
		var a = Node(model, graph);
		var b = Node(model, graph);
		var c = Node(model, graph);
		var self = Edge(model, lone, lone);
		Edge(model, a, b);
		Edge(model, b, c);
		new NetworkSimplexLayerer().Process(model, graph);

		model.Lists.Count(model.LayerlessNodes(graph)).Should().Be(0);
		var layers = Items(model, model.Layers(graph));
		layers.Length.Should().Be(3);
		VerifyEquivalent(Items(model, model.LayerNodes(layers[0])), new[] { a, lone });
		VerifyEquivalent(Items(model, model.LayerNodes(layers[1])), new[] { b });
		VerifyEquivalent(Items(model, model.LayerNodes(layers[2])), new[] { c });
		model.IsSelfLoop(self).Should().BeTrue();
	}

	[VerifyTest]
	public void AnEdgeToANodeOutsideTheGraphIsRefused()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var other = model.AddGraph(-1);
		var a = Node(model, graph);
		var b = model.AddNode(other);
		model.Lists.Add(model.LayerlessNodes(other), b);
		Edge(model, a, b);
		Throws<InvalidOperationException>(() => new NetworkSimplexLayerer().Process(model, graph));
	}

	[VerifyTest]
	public void ACentreLabelGetsADummyOfItsSizeBetweenTheEdgesEnds()
	{
		foreach (var direction in new[] { Direction.Right, Direction.Down })
		{
			var model = new RrkModel();
			var graph = model.AddGraph(-1);
			model.SetGraphDirection(graph, direction);
			var a = Node(model, graph);
			var b = Node(model, graph);
			var edge = Edge(model, a, b);
			var centre = Label(model, edge, EdgeLabelPlacement.Center, 30, 10);
			var head = Label(model, edge, EdgeLabelPlacement.Head, 5, 5);
			var tail = Label(model, edge, EdgeLabelPlacement.Tail, 5, 5);
			var bTarget = model.Target(edge);
			new LabelDummyInserter().Process(model, graph);

			var nodes = Items(model, model.LayerlessNodes(graph));
			nodes.Length.Should().Be(3);
			var dummy = nodes[2];
			model.TypeOf(dummy).Should().Be(NodeType.Label);
			model.NodeOriginEdge(dummy).Should().Be(edge);
			model.NodePortConstraints(dummy).Should().Be(PortConstraints.FixedPos);
			VerifyEquivalent(Items(model, model.RepresentedLabels(dummy)), new[] { centre });
			// Right: 30 wide, and 1 + 10 + 0 high, then the edge label spacing of 2 and the thickness of 1 again. Down:
			// the label's 30 across, and 10 along with the same 2 and 1.
			model.NodeWidth[dummy].Should().Be(30);
			model.NodeHeight[dummy].Should().Be(direction == Direction.Right ? 14 : 13);

			var ports = Items(model, model.Ports(dummy));
			ports.Length.Should().Be(2);
			model.Side(ports[0]).Should().Be(PortSide.West);
			model.Side(ports[1]).Should().Be(PortSide.East);
			model.Target(edge).Should().Be(ports[0]);
			var split = model.Lists.Get(model.Outgoing(ports[1]), 0);
			model.Target(split).Should().Be(bTarget);
			model.EdgeOrigin(split).Should().Be(model.EdgeOrigin(edge));
			VerifyEquivalent(Items(model, model.EdgeLabels(edge)), new[] { tail });
			VerifyEquivalent(Items(model, model.EdgeLabels(split)), new[] { head });
			model.EndLabelEdge(head).Should().Be(edge);
			model.LongEdgeSource(dummy).Should().Be(model.Source(edge));
			model.LongEdgeTarget(dummy).Should().Be(bTarget);

			new NetworkSimplexLayerer().Process(model, graph);
			VerifyEquivalent(new[] { a, dummy, b }.Select(model.Layer).Select(model.LayerIndex).ToArray(), new[] { 0, 1, 2 });
		}
	}

	[VerifyTest]
	public void ASelfLoopAndAnEdgeWithoutACentreLabelKeepTheirEnds()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var a = Node(model, graph);
		var b = Node(model, graph);
		var loop = Edge(model, a, a);
		Label(model, loop, EdgeLabelPlacement.Center, 10, 10);
		var plain = Edge(model, a, b);
		Label(model, plain, EdgeLabelPlacement.Head, 10, 10);
		new LabelDummyInserter().Process(model, graph);

		model.NodeCount.Should().Be(2);
		model.Lists.Count(model.EdgeLabels(loop)).Should().Be(1);
		model.PortNode(model.Target(plain)).Should().Be(b);
	}

	private static int Node(RrkModel model, int graph)
	{
		var node = model.AddNode(graph);
		model.Lists.Add(model.LayerlessNodes(graph), node);
		return node;
	}

	private static int Edge(RrkModel model, int source, int target)
	{
		var edge = model.AddEdge();
		var from = model.AddPort();
		model.SetNode(from, source);
		var to = model.AddPort();
		model.SetNode(to, target);
		model.SetSource(edge, from);
		model.SetTarget(edge, to);
		return edge;
	}

	private static int Label(RrkModel model, int edge, EdgeLabelPlacement placement, double width, double height)
	{
		var label = model.AddLabel();
		model.SetLabelPlacement(label, placement);
		model.LabelWidth[label] = width;
		model.LabelHeight[label] = height;
		model.Lists.Add(model.EdgeLabels(edge), label);
		return label;
	}
}
