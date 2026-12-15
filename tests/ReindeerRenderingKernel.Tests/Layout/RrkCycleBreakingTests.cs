namespace ReindeerRenderingKernel.Tests.Layout;

/// <summary>
/// <see cref="RrkModel.Reverse"/>, <see cref="DepthFirstCycleBreaker"/>, <see cref="GreedyCycleBreaker"/>,
/// <see cref="GraphConfigurator"/>'s choice between them, <see cref="EdgeAndLayerConstraintEdgeReverser"/>,
/// <see cref="LayerConstraintPreprocessor"/>, <see cref="LayerConstraintPostprocessor"/>, <see cref="ReversedEdgeRestorer"/>
/// and the driver that runs them, on small graphs whose every list is worked out by hand from ELK's classes.
/// </summary>
public sealed class RrkCycleBreakingTests
{
	private static int[] Items(RrkModel model, int list) =>
		[.. Enumerable.Range(0, model.Lists.Count(list)).Select(index => model.Lists.Get(list, index))];

	private static int AddNode(RrkModel model, int graph)
	{
		var node = model.AddNode(graph);
		model.Lists.Add(model.LayerlessNodes(graph), node);
		return node;
	}

	private static int AddPort(RrkModel model, int node, PortSide side = PortSide.Undefined)
	{
		var port = model.AddPort();
		model.SetNode(port, node);
		model.SetSide(port, side);
		return port;
	}

	/// <summary>An edge from a new port of <paramref name="source"/> to a new port of <paramref name="target"/>.</summary>
	private static int AddEdge(RrkModel model, int source, int target) =>
		Connect(model, AddPort(model, source), AddPort(model, target));

	private static int Connect(RrkModel model, int from, int to)
	{
		var edge = model.AddEdge();
		model.SetSource(edge, from);
		model.SetTarget(edge, to);
		return edge;
	}

	private static int AddLayer(RrkModel model, int graph, params int[] nodes)
	{
		var layer = model.AddLayer(graph);
		model.Lists.Add(model.Layers(graph), layer);
		foreach (var node in nodes)
		{
			model.Lists.Remove(model.LayerlessNodes(graph), node);
			model.SetLayer(node, layer);
		}

		return layer;
	}

	[VerifyTest]
	public void ReverseMovesTheEdgeToTheEndOfItsOldEndsListsSwapsEndLabelsAndRunsItsBendPointsBackwards()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var (a, b) = (AddNode(model, graph), AddNode(model, graph));
		var (p, q) = (AddPort(model, a), AddPort(model, b));
		var other = Connect(model, q, p);
		var edge = Connect(model, p, q);
		var (head, tail, centre) = (model.AddLabel(), model.AddLabel(), model.AddLabel());
		model.SetLabelPlacement(head, EdgeLabelPlacement.Head);
		model.SetLabelPlacement(tail, EdgeLabelPlacement.Tail);
		model.SetLabelPlacement(centre, EdgeLabelPlacement.Center);
		foreach (var label in new[] { head, tail, centre })
			model.Lists.Add(model.EdgeLabels(edge), label);
		var points = new[] { model.AddPoint(1, 2), model.AddPoint(3, 4), model.AddPoint(5, 6) };
		foreach (var point in points)
			model.Lists.Add(model.BendPoints(edge), point);

		model.Reverse(edge);

		model.Source(edge).Should().Be(q);
		model.Target(edge).Should().Be(p);
		VerifyEquivalent(Items(model, model.Outgoing(q)), new[] { other, edge });
		VerifyEquivalent(Items(model, model.Incoming(p)), new[] { other, edge });
		Items(model, model.Outgoing(p)).Should().BeEmpty();
		model.IsReversed(edge).Should().BeTrue();
		model.LabelPlacement(head).Should().Be(EdgeLabelPlacement.Tail);
		model.LabelPlacement(tail).Should().Be(EdgeLabelPlacement.Head);
		model.LabelPlacement(centre).Should().Be(EdgeLabelPlacement.Center);
		VerifyEquivalent(Items(model, model.BendPoints(edge)), points.Reverse().ToArray());

		var copy = model.AddEdge();
		model.CopyEdgeProperties(edge, copy);
		model.IsReversed(copy).Should().BeTrue();

		model.Reverse(edge);
		model.IsReversed(edge).Should().BeFalse();
		model.LabelPlacement(head).Should().Be(EdgeLabelPlacement.Head);
		VerifyEquivalent(Items(model, model.BendPoints(edge)), points);
	}

	/// <summary>
	/// Nodes a, b, c, d in that order with edges a→b, b→c, c→a, d→d and b→d. Every node has an incoming edge, so the
	/// search starts from a, the first node it has not reached. It goes a, b, c, finds c→a into the active a, then goes
	/// on to d from b and skips d's self loop.
	/// </summary>
	[VerifyTest]
	public void TheCycleBreakerReversesTheBackEdgesOfASearchFromTheSourcesThenFromTheFirstNodeLeft()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var (a, b, c, d) = (AddNode(model, graph), AddNode(model, graph), AddNode(model, graph), AddNode(model, graph));
		var ab = AddEdge(model, a, b);
		var bc = AddEdge(model, b, c);
		var ca = AddEdge(model, c, a);
		var loop = AddEdge(model, d, d);
		var bd = AddEdge(model, b, d);

		new DepthFirstCycleBreaker().Process(model, graph);

		model.IsReversed(ca).Should().BeTrue();
		foreach (var edge in new[] { ab, bc, loop, bd })
			model.IsReversed(edge).Should().BeFalse();
		model.PortNode(model.Source(ca)).Should().Be(a);
		model.PortNode(model.Target(ca)).Should().Be(c);
	}

	/// <summary>
	/// Nodes x, y, s with edges x→y, y→x and s→y, and a node t with only a self loop. s and t are sources and s goes first,
	/// so the search reaches y from s and x from y, and x→y is the back edge, though x comes first in the node order.
	/// </summary>
	[VerifyTest]
	public void TheCycleBreakerStartsFromTheSourcesFirstAndCountsASelfLoopAsNoIncomingEdge()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var (x, y, s, t) = (AddNode(model, graph), AddNode(model, graph), AddNode(model, graph), AddNode(model, graph));
		var xy = AddEdge(model, x, y);
		var yx = AddEdge(model, y, x);
		AddEdge(model, s, y);
		var loop = AddEdge(model, t, t);

		var breaker = new DepthFirstCycleBreaker();
		breaker.Process(model, graph);

		model.IsReversed(xy).Should().BeTrue();
		model.IsReversed(yx).Should().BeFalse();
		model.IsReversed(loop).Should().BeFalse();

		breaker.Process(model, graph);
		Enumerable.Range(0, model.EdgeCount).Count(model.IsReversed).Should().Be(1, "the graph has no cycle left");
	}

	/// <summary>
	/// Nodes s, m, t, d with s→m, m→t, s→t and d→d. t and d are sinks, and m becomes one once t is marked, so they take
	/// the marks 4, 3 and 2 from the right and the source s takes 1. No node is left to draw for and no edge turns.
	/// </summary>
	[VerifyTest]
	public void TheGreedyBreakerMarksSinksAndSourcesWithoutADrawAndKeepsAnAcyclicGraphAndASelfLoop()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		model.NewGraphRandom(graph, 1);
		var (s, m, t, d) = (AddNode(model, graph), AddNode(model, graph), AddNode(model, graph), AddNode(model, graph));
		AddEdge(model, s, m);
		AddEdge(model, m, t);
		AddEdge(model, s, t);
		AddEdge(model, d, d);

		new GreedyCycleBreaker().Process(model, graph);

		Enumerable.Range(0, model.EdgeCount).Count(model.IsReversed).Should().Be(0);
		model.GraphRandom(graph).NextInt().Should().Be(new JavaRandom(1).NextInt(), "the breaker drew nothing");
	}

	/// <summary>
	/// Nodes a, b, c with a→b, b→c, c→a and a→c. a's outflow of 1 is the largest, so it takes the mark 1 after a draw
	/// of <c>nextInt(1)</c>, which ELK makes for one node too. c is then a sink and b a source, so c→a, from the
	/// highest mark to the lowest, is the one edge that turns.
	/// </summary>
	[VerifyTest]
	public void TheGreedyBreakerPutsTheNodeOfLargestOutflowLeftAndDrawsForItAlone()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		model.NewGraphRandom(graph, 1);
		var (a, b, c) = (AddNode(model, graph), AddNode(model, graph), AddNode(model, graph));
		var ab = AddEdge(model, a, b);
		var bc = AddEdge(model, b, c);
		var ca = AddEdge(model, c, a);
		var ac = AddEdge(model, a, c);

		new GreedyCycleBreaker().Process(model, graph);

		model.IsReversed(ca).Should().BeTrue();
		foreach (var edge in new[] { ab, bc, ac })
			model.IsReversed(edge).Should().BeFalse();
		model.PortNode(model.Source(ca)).Should().Be(a);
		var expected = new JavaRandom(1);
		expected.NextIntBounded(1);
		model.GraphRandom(graph).NextInt().Should().Be(expected.NextInt());
	}

	/// <summary>
	/// The cycle a→b→c→a, whose nodes all have the outflow 0. The node at <c>nextInt(3)</c> of the graph's random
	/// source takes the mark 1, its predecessor becomes a sink and its successor a source, so the edge into it turns.
	/// The seeds tried draw each of the three.
	/// </summary>
	[VerifyTest]
	public void TheGreedyBreakerDrawsAmongTheNodesOfEqualOutflowFromTheGraphsRandomSource()
	{
		var drawn = new HashSet<int>();
		for (var seed = 0; seed < 12; seed++)
		{
			var model = new RrkModel();
			var graph = model.AddGraph(-1);
			model.NewGraphRandom(graph, seed);
			var nodes = new[] { AddNode(model, graph), AddNode(model, graph), AddNode(model, graph) };
			var edges = new[] { AddEdge(model, nodes[0], nodes[1]), AddEdge(model, nodes[1], nodes[2]), AddEdge(model, nodes[2], nodes[0]) };

			new GreedyCycleBreaker().Process(model, graph);

			var expected = new JavaRandom(seed);
			var pick = expected.NextIntBounded(3);
			drawn.Add(pick);
			var into = edges[(pick + 2) % 3];
			for (var i = 0; i < 3; i++)
				model.IsReversed(edges[i]).Should().Be(edges[i] == into, $"seed {seed}, edge {i}");
			model.GraphRandom(graph).NextInt().Should().Be(expected.NextInt(), $"seed {seed}");
		}

		drawn.Count.Should().Be(3);
	}

	/// <summary>
	/// A root that breaks cycles depth first holds a container that leaves them at ELK's default. Each graph gets its own
	/// breaker in P1 and the same processors round it.
	/// </summary>
	[VerifyTest]
	public void TheConfiguratorPicksEachGraphsOwnCycleBreaker()
	{
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		var root = graph.AddNode(-1, 0, 0);
		graph.SetHierarchy(root, HierarchyHandling.IncludeChildren);
		graph.SetCycleBreaking(root, CycleBreakingStrategy.DepthFirst);
		var a = graph.AddNode(root, 10, 10);
		var container = graph.AddNode(root, 0, 0);
		graph.SetCycleBreaking(container, CycleBreakingStrategy.Greedy);
		var b = graph.AddNode(container, 10, 10);
		var c = graph.AddNode(container, 10, 10);
		graph.AddEdge(b, c);
		graph.AddEdge(c, b);
		graph.AddEdge(a, b);
		var model = scratch.Model;
		scratch.Importer.ImportGraph(graph, model, root);

		var configurator = new GraphConfigurator();
		var breakers = new Dictionary<int, LayoutProcessor>();
		for (var g = 0; g < model.GraphCount; g++)
		{
			configurator.PrepareGraphForLayout(model, g);
			var processors = Items(model, model.Processors(g)).Select(p => (LayoutProcessor)p).ToArray();
			breakers[model.GraphOrigin(g)] = processors.Single(p => p is LayoutProcessor.DepthFirstCycleBreaker or LayoutProcessor.GreedyCycleBreaker);
			processors.Should().Contain(LayoutProcessor.ReversedEdgeRestorer);
		}

		breakers[root].Should().Be(LayoutProcessor.DepthFirstCycleBreaker);
		breakers[container].Should().Be(LayoutProcessor.GreedyCycleBreaker);
	}

	/// <summary>
	/// A flat run of a and b with a→b and b→a that leaves cycle breaking at <c>GREEDY</c>. Both have the outflow 0, and
	/// <c>new Random(1).nextInt(2)</c> is 1, so b takes the first mark and the driver turns a→b, where the depth-first
	/// breaker turns b→a.
	/// </summary>
	[VerifyTest]
	public void TheDriverRunsTheGreedyBreakerWithTheGraphsRandomSource()
	{
		foreach (var (strategy, reversedFirst) in new[] { (CycleBreakingStrategy.Greedy, true), (CycleBreakingStrategy.DepthFirst, false) })
		{
			var scratch = new RrkScratch();
			var graph = scratch.Graph;
			var root = graph.AddNode(-1, 0, 0);
			graph.SetCycleBreaking(root, strategy);
			var a = graph.AddNode(root, 10, 10);
			var b = graph.AddNode(root, 10, 10);
			var ab = graph.AddEdge(a, b);
			var ba = graph.AddEdge(b, a);
			var model = scratch.Model;

			scratch.Layered.StopAfter(LayoutProcessor.NetworkSimplexLayerer);
			LayeredLayoutProvider.Layout(scratch, root);
			scratch.Layered.RunToTheEnd();

			var reversed = Enumerable.Range(0, model.EdgeCount).Where(model.IsReversed).Select(model.EdgeOrigin).ToArray();
			VerifyEquivalent(reversed, new[] { reversedFirst ? ab : ba });
		}
	}

	[VerifyTest]
	public void TheReverserTurnsEdgesIntoAFirstNodeAndOutOfALastNodeButNotThoseOfALabelOrASeparateNode()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var first = AddNode(model, graph);
		var last = AddNode(model, graph);
		var (n, label, separate) = (AddNode(model, graph), AddNode(model, graph), AddNode(model, graph));
		model.SetLayerConstraint(first, LayerConstraint.First);
		model.SetLayerConstraint(last, LayerConstraint.Last);
		model.SetType(label, NodeType.Label);
		model.SetLayerConstraint(separate, LayerConstraint.LastSeparate);
		var intoFirst = AddEdge(model, n, first);
		var fromLabel = AddEdge(model, label, first);
		var outOfFirst = AddEdge(model, first, n);
		var outOfLast = AddEdge(model, last, n);
		var toLabel = AddEdge(model, last, label);
		var toSeparate = AddEdge(model, last, separate);

		new EdgeAndLayerConstraintEdgeReverser().Process(model, graph);

		model.IsReversed(intoFirst).Should().BeTrue();
		model.IsReversed(fromLabel).Should().BeFalse();
		model.IsReversed(outOfFirst).Should().BeFalse();
		model.IsReversed(outOfLast).Should().BeTrue();
		model.IsReversed(toLabel).Should().BeFalse();
		model.IsReversed(toSeparate).Should().BeFalse();
	}

	/// <summary>
	/// A node with fixed port sides whose east port has two incoming edges and one outgoing one, and whose west port has
	/// one outgoing edge, is a feedback node: all four edges turn. Its outgoing edges turn before its incoming ones at each
	/// port, and an edge turned once is not turned back.
	/// </summary>
	[VerifyTest]
	public void TheReverserTurnsEveryEdgeOfAFeedbackNodeWithFixedSidesAndNoneWhenAPortFollowsTheFlow()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var feedback = AddNode(model, graph);
		var (u, v) = (AddNode(model, graph), AddNode(model, graph));
		model.SetPortConstraints(feedback, PortConstraints.FixedSide);
		var east = AddPort(model, feedback, PortSide.East);
		var west = AddPort(model, feedback, PortSide.West);
		var in1 = Connect(model, AddPort(model, u), east);
		var in2 = Connect(model, AddPort(model, v), east);
		var out1 = Connect(model, east, AddPort(model, u));
		var out2 = Connect(model, west, AddPort(model, v));

		new EdgeAndLayerConstraintEdgeReverser().Process(model, graph);

		foreach (var edge in new[] { in1, in2, out1, out2 })
			model.IsReversed(edge).Should().BeTrue();
		VerifyEquivalent(Items(model, model.Outgoing(east)), new[] { in1, in2 });
		VerifyEquivalent(Items(model, model.Incoming(east)), new[] { out1 });

		var free = new RrkModel();
		var g = free.AddGraph(-1);
		var node = AddNode(free, g);
		free.SetPortConstraints(node, PortConstraints.FixedOrder);
		var e = AddPort(free, node, PortSide.East);
		var w = AddPort(free, node, PortSide.West);
		var other = AddNode(free, g);
		Connect(free, AddPort(free, other), e);
		Connect(free, AddPort(free, other), w);
		new EdgeAndLayerConstraintEdgeReverser().Process(free, g);
		Enumerable.Range(0, free.EdgeCount).Count(free.IsReversed).Should().Be(0, "the west port takes an incoming edge, as the flow does");
	}

	/// <summary>
	/// A FIRST_SEPARATE dummy f feeds a and b, and a LAST_SEPARATE dummy l takes b's edge. a is left with no edge and only
	/// f lost, so it gets FIRST. b lost both kinds and gets nothing. c, whose constraint was set to none, is left as it is.
	/// </summary>
	[VerifyTest]
	public void ThePreprocessorHidesTheSeparateNodesAndGivesANodeLeftAloneTheConstraintOfItsHiddenNeighbours()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var f = AddNode(model, graph);
		var (a, b, c) = (AddNode(model, graph), AddNode(model, graph), AddNode(model, graph));
		var l = AddNode(model, graph);
		model.SetLayerConstraint(f, LayerConstraint.FirstSeparate);
		model.SetLayerConstraint(l, LayerConstraint.LastSeparate);
		model.SetLayerConstraint(c, LayerConstraint.None);
		var fa = AddEdge(model, f, a);
		var aPort = model.Target(fa);
		AddEdge(model, f, b);
		var fc = AddEdge(model, f, c);
		var bl = AddEdge(model, b, l);
		var bPort = model.Source(bl);

		new LayerConstraintPreprocessor().Process(model, graph);

		VerifyEquivalent(Items(model, model.LayerlessNodes(graph)), new[] { a, b, c });
		VerifyEquivalent(Items(model, model.HiddenNodes(graph)), new[] { f, l });
		model.Target(fa).Should().Be(-1);
		model.OriginalOppositePort(fa).Should().Be(aPort);
		model.Source(bl).Should().Be(-1);
		model.OriginalOppositePort(bl).Should().Be(bPort);
		model.Degree(aPort).Should().Be(0);
		model.NodeLayerConstraint(a).Should().Be(LayerConstraint.First);
		model.NodeLayerConstraint(b).Should().Be(LayerConstraint.None);
		model.NodeLayerConstraint(c).Should().Be(LayerConstraint.None);
		model.Target(fc).Should().Be(-1);

		var flat = new RrkModel();
		var g = flat.AddGraph(-1);
		AddEdge(flat, AddNode(flat, g), AddNode(flat, g));
		new LayerConstraintPreprocessor().Process(flat, g);
		flat.HiddenNodes(g).Should().Be(-1);
		flat.Lists.Count(flat.LayerlessNodes(g)).Should().Be(2);
	}

	[VerifyTest]
	public void ThePreprocessorRefusesASeparateNodeWithAnEdgeAgainstItsSideUnlessBothEndsAreExternalPorts()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var first = AddNode(model, graph);
		model.SetLayerConstraint(first, LayerConstraint.FirstSeparate);
		AddEdge(model, AddNode(model, graph), first);
		Throws<InvalidOperationException>(() => new LayerConstraintPreprocessor().Process(model, graph));

		var lastModel = new RrkModel();
		var g = lastModel.AddGraph(-1);
		var last = AddNode(lastModel, g);
		lastModel.SetLayerConstraint(last, LayerConstraint.LastSeparate);
		AddEdge(lastModel, last, AddNode(lastModel, g));
		Throws<InvalidOperationException>(() => new LayerConstraintPreprocessor().Process(lastModel, g));

		var ports = new RrkModel();
		var h = ports.AddGraph(-1);
		var dummy = AddNode(ports, h);
		var other = AddNode(ports, h);
		ports.SetType(dummy, NodeType.ExternalPort);
		ports.SetType(other, NodeType.ExternalPort);
		ports.SetLayerConstraint(dummy, LayerConstraint.FirstSeparate);
		AddEdge(ports, other, dummy);
		new LayerConstraintPreprocessor().Process(ports, h);
		VerifyEquivalent(Items(ports, ports.HiddenNodes(h)), new[] { dummy });
	}

	/// <summary>
	/// Layers [x] [first, y] [last] [label], where first and x feed y and last feeds the label dummy. first moves to the
	/// end of layer 0 and last to the last layer, the label dummy of last's outgoing edge to a new label layer after it,
	/// and the emptied third layer goes.
	/// </summary>
	[VerifyTest]
	public void ThePostprocessorMovesFirstAndLastNodesWithTheirLabelDummiesAndDropsEmptyLayers()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var (x, first, y, label, last) = (AddNode(model, graph), AddNode(model, graph), AddNode(model, graph), AddNode(model, graph), AddNode(model, graph));
		model.SetLayerConstraint(first, LayerConstraint.First);
		model.SetLayerConstraint(last, LayerConstraint.Last);
		model.SetType(label, NodeType.Label);
		AddEdge(model, first, y);
		AddEdge(model, x, y);
		AddEdge(model, last, label);
		var l0 = AddLayer(model, graph, x);
		var l1 = AddLayer(model, graph, first, y);
		var l2 = AddLayer(model, graph, last);
		var l3 = AddLayer(model, graph, label);

		new LayerConstraintPostprocessor().Process(model, graph);

		var layers = Items(model, model.Layers(graph));
		layers.Should().HaveCount(4);
		VerifyEquivalent(layers.Take(3).ToArray(), new[] { l0, l1, l3 });
		VerifyEquivalent(Items(model, model.LayerNodes(l0)), new[] { x, first });
		VerifyEquivalent(Items(model, model.LayerNodes(l1)), new[] { y });
		VerifyEquivalent(Items(model, model.LayerNodes(l3)), new[] { last });
		VerifyEquivalent(Items(model, model.LayerNodes(layers[3])), new[] { label });
		layers.Should().NotContain(l2);
	}

	[VerifyTest]
	public void ThePostprocessorPutsTheHiddenNodesBackInSeparateLayersWithTheirEdges()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var f = AddNode(model, graph);
		var (a, b) = (AddNode(model, graph), AddNode(model, graph));
		var l = AddNode(model, graph);
		model.SetLayerConstraint(f, LayerConstraint.FirstSeparate);
		model.SetLayerConstraint(l, LayerConstraint.LastSeparate);
		var fa = AddEdge(model, f, a);
		var aPort = model.Target(fa);
		AddEdge(model, a, b);
		var bl = AddEdge(model, b, l);
		var bPort = model.Source(bl);
		new LayerConstraintPreprocessor().Process(model, graph);
		var la = AddLayer(model, graph, a);
		var lb = AddLayer(model, graph, b);

		new LayerConstraintPostprocessor().Process(model, graph);

		var layers = Items(model, model.Layers(graph));
		layers.Should().HaveCount(4);
		VerifyEquivalent(layers.Skip(1).Take(2).ToArray(), new[] { la, lb });
		VerifyEquivalent(Items(model, model.LayerNodes(layers[0])), new[] { f });
		VerifyEquivalent(Items(model, model.LayerNodes(layers[3])), new[] { l });
		model.Target(fa).Should().Be(aPort);
		model.Source(bl).Should().Be(bPort);
		VerifyEquivalent(Items(model, model.Incoming(aPort)), new[] { fa });
		VerifyEquivalent(Items(model, model.Outgoing(bPort)), new[] { bl });
	}

	[VerifyTest]
	public void ThePostprocessorRefusesAFirstNodeWithAnIncomingEdgeOrALastNodeWithAnOutgoingOneFromANodeThatIsNoLabel()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var (n, first) = (AddNode(model, graph), AddNode(model, graph));
		model.SetLayerConstraint(first, LayerConstraint.First);
		AddEdge(model, n, first);
		AddLayer(model, graph, n);
		AddLayer(model, graph, first);
		Throws<InvalidOperationException>(() => new LayerConstraintPostprocessor().Process(model, graph));

		var lastModel = new RrkModel();
		var g = lastModel.AddGraph(-1);
		var (last, m) = (AddNode(lastModel, g), AddNode(lastModel, g));
		lastModel.SetLayerConstraint(last, LayerConstraint.Last);
		AddEdge(lastModel, last, m);
		AddLayer(lastModel, g, last);
		AddLayer(lastModel, g, m);
		Throws<InvalidOperationException>(() => new LayerConstraintPostprocessor().Process(lastModel, g));
	}

	[VerifyTest]
	public void TheRestorerTurnsBackEveryReversedEdgeOfTheLayersAndLeavesTheOthers()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var (a, b) = (AddNode(model, graph), AddNode(model, graph));
		var ab = AddEdge(model, a, b);
		var ba = AddEdge(model, b, a);
		var aa = AddEdge(model, a, a);
		model.Reverse(ba);
		model.Reverse(aa);
		AddLayer(model, graph, a);
		AddLayer(model, graph, b);

		new ReversedEdgeRestorer().Process(model, graph);

		foreach (var edge in new[] { ab, ba, aa })
			model.IsReversed(edge).Should().BeFalse();
		model.PortNode(model.Source(ba)).Should().Be(b);
		model.PortNode(model.Source(ab)).Should().Be(a);
	}

	/// <summary>
	/// A flat run of a, b, c with a→b, b→c, c→a and a label on b→c: the driver reverses c→a, puts a label dummy on b→c
	/// and layers a, b, the dummy and c in four layers. Run to the end, the restorer turns c→a back. A nested run leaves
	/// P1 and P2 as gaps, and its nodes stay without layers.
	/// </summary>
	[VerifyTest]
	public void TheDriverRunsP1AndP2OnAFlatRunStopsWhereATestAsksAndLeavesANestedRunAlone()
	{
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		var root = graph.AddNode(-1, 0, 0);
		graph.SetDirection(root, Direction.Right);
		var a = graph.AddNode(root, 10, 10);
		var b = graph.AddNode(root, 10, 10);
		var c = graph.AddNode(root, 10, 10);
		graph.AddEdge(a, b);
		var bc = graph.AddEdge(b, c);
		graph.AddEdgeLabel(6, 4, EdgeLabelPlacement.Center, true, true);
		var ca = graph.AddEdge(c, a);
		var layered = scratch.Layered;
		var model = scratch.Model;

		layered.StopAfter(LayoutProcessor.LayerConstraintPostprocessor);
		var top = LayeredLayoutProvider.Layout(scratch, root);
		layered.RunToTheEnd();

		var reversed = Enumerable.Range(0, model.EdgeCount).Where(model.IsReversed).Select(model.EdgeOrigin).ToArray();
		VerifyEquivalent(reversed, new[] { ca });
		var layers = Items(model, model.Layers(top));
		layers.Should().HaveCount(4);
		string Kind(int node) => model.TypeOf(node) == NodeType.Label ? "label" : model.NodeOrigin(node).ToString(System.Globalization.CultureInfo.InvariantCulture);
		VerifyEquivalent(layers.Select(l => string.Join(' ', Items(model, model.LayerNodes(l)).Select(Kind))).ToArray(),
			new[] { $"{a}", $"{b}", "label", $"{c}" });
		Enumerable.Range(0, model.EdgeCount).Count(e => model.EdgeOrigin(e) == bc).Should().Be(2);

		LayeredLayoutProvider.Layout(scratch, root);
		Enumerable.Range(0, model.EdgeCount).Count(e => model.Source(e) >= 0 && model.IsReversed(e)).Should().Be(0, "the edges LongEdgeJoiner dropped are out of the graph");

		graph.Reset();
		var nestedRoot = graph.AddNode(-1, 0, 0);
		var container = graph.AddNode(nestedRoot, 0, 0);
		var x = graph.AddNode(container, 10, 10);
		var y = graph.AddNode(container, 10, 10);
		graph.AddEdge(x, y);
		graph.AddEdge(y, x);
		var nestedTop = LayeredLayoutProvider.Layout(scratch, nestedRoot);
		Enumerable.Range(0, model.EdgeCount).Count(model.IsReversed).Should().Be(0);
		model.Lists.Count(model.Layers(nestedTop)).Should().Be(0);
	}

	/// <summary>A separate run lays out each component, and afterwards every node is back without a layer, as ELK's <c>layout</c> leaves it.</summary>
	[VerifyTest]
	public void TheSeparateDriverLayersEachComponentAndPutsItsNodesBackWithoutLayers()
	{
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		var root = graph.AddNode(-1, 0, 0);
		graph.SetHierarchy(root, HierarchyHandling.SeparateChildren);
		var a = graph.AddNode(root, 10, 10);
		var b = graph.AddNode(root, 10, 10);
		graph.AddNode(root, 10, 10);
		graph.AddEdge(a, b);
		graph.AddEdge(b, a);
		var model = scratch.Model;
		var layered = scratch.Layered;

		layered.StopAfter(LayoutProcessor.NetworkSimplexLayerer);
		LayeredLayoutProvider.Layout(scratch, root);
		layered.RunToTheEnd();
		var layeredGraphs = Enumerable.Range(0, model.GraphCount).Count(g => model.Lists.Count(model.Layers(g)) > 0);
		layeredGraphs.Should().Be(2);
		Enumerable.Range(0, model.EdgeCount).Count(model.IsReversed).Should().Be(1);

		LayeredLayoutProvider.Layout(scratch, root);
		for (var g = 0; g < model.GraphCount; g++)
			model.Lists.Count(model.Layers(g)).Should().Be(0);
		for (var node = 0; node < model.NodeCount; node++)
			model.Layer(node).Should().Be(-1);
		Enumerable.Range(0, model.EdgeCount).Count(model.IsReversed).Should().Be(0);
	}
}
