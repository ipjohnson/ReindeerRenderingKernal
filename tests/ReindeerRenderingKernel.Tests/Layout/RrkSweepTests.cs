using SplashTheMusical.Common;
using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// The new engine's <see cref="LayerSweepCrossingMinimizer"/> with <see cref="GraphInfoHolder"/>,
/// <see cref="LayerSweepTypeDecider"/> and <see cref="SweepCopy"/>, each graph's random source, and the hiding of self
/// loops by <see cref="SelfLoopPreProcessor"/>: where the minimiser draws, how many tries it makes, which graphs it
/// leaves alone, what it writes back, and what it refuses.
/// </summary>
public sealed class RrkSweepTests
{
	/// <summary>A model of graphs in layers, with a port at each end of each edge and every graph's random source recorded.</summary>
	private sealed class Graphs
	{
		public readonly RrkScratch Scratch = new();
		public readonly JavaRandomLog Log = new();

		public Graphs()
		{
			Model.RandomLog = Log;
		}

		public RrkModel Model => Scratch.Model;

		/// <summary>A graph of <paramref name="layerCount"/> layers, nested in <paramref name="parentNode"/> or top-level with -1, seeded with 1.</summary>
		public (int Graph, int[] Layers) Graph(int layerCount, int parentNode = -1)
		{
			var graph = Model.AddGraph(parentNode);
			Model.SetGraphHierarchy(graph, HierarchyHandling.IncludeChildren);
			var layers = new int[layerCount];
			for (var l = 0; l < layerCount; l++)
			{
				layers[l] = Model.AddLayer(graph);
				Model.Lists.Add(Model.Layers(graph), layers[l]);
			}

			Model.NewGraphRandom(graph, 1);
			return (graph, layers);
		}

		public int Node(int graph, int layer)
		{
			var node = Model.AddNode(graph);
			Model.SetPortConstraints(node, PortConstraints.Free);
			Model.SetLayer(node, layer);
			return node;
		}

		public int Edge(int source, int target)
		{
			var edge = Model.AddEdge();
			Model.SetSource(edge, Port(source, PortSide.East));
			Model.SetTarget(edge, Port(target, PortSide.West));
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

	/// <summary>Two nodes in each of two layers with all four edges between them, which keeps one crossing in every order.</summary>
	private static (Graphs Graphs, int Graph, int[] Nodes) Crossed()
	{
		var graphs = new Graphs();
		var (graph, layers) = graphs.Graph(2);
		int[] nodes = [graphs.Node(graph, layers[0]), graphs.Node(graph, layers[0]), graphs.Node(graph, layers[1]), graphs.Node(graph, layers[1])];
		graphs.Edge(nodes[0], nodes[2]);
		graphs.Edge(nodes[0], nodes[3]);
		graphs.Edge(nodes[1], nodes[2]);
		graphs.Edge(nodes[1], nodes[3]);
		return (graphs, graph, nodes);
	}

	[VerifyTest]
	public void AGraphWithModelOrderAndNoCrossingKeepsItsOrderAfterOneDirection()
	{
		var graphs = new Graphs();
		var (graph, layers) = graphs.Graph(2);
		var model = graphs.Model;
		model.SetConsidersModelOrder(graph, true);
		var (a, b) = (graphs.Node(graph, layers[0]), graphs.Node(graph, layers[0]));
		var (c, d) = (graphs.Node(graph, layers[1]), graphs.Node(graph, layers[1]));
		graphs.Edge(a, c);
		graphs.Edge(b, d);

		new LayerSweepCrossingMinimizer(graphs.Scratch, CrossMinType.Barycenter).Process(graph);

		graphs.Draws().Should().Equal([JavaRandomDraw.NextLong, JavaRandomDraw.NextBoolean, JavaRandomDraw.SetSeed, JavaRandomDraw.NextBoolean]);
		graphs.Layer(layers[0]).Should().Equal([a, b]);
		graphs.Layer(layers[1]).Should().Equal([c, d]);
		model.NodePortConstraints(a).Should().Be(PortConstraints.Free);
	}

	[VerifyTest]
	public void EveryTryDrawsItsDirectionUpToTheGraphsThoroughness()
	{
		foreach (var thoroughness in new[] { 1, 3, 7 })
		{
			var (graphs, graph, nodes) = Crossed();
			graphs.Model.SetThoroughness(graph, thoroughness);
			var minimizer = new LayerSweepCrossingMinimizer(graphs.Scratch, CrossMinType.Barycenter);

			minimizer.Process(graph);

			var draws = graphs.Draws();
			draws.Take(3).Should().Equal([JavaRandomDraw.NextLong, JavaRandomDraw.NextBoolean, JavaRandomDraw.SetSeed]);
			draws.Count(d => d == JavaRandomDraw.NextBoolean).Should().Be(thoroughness + 1);
			draws.Count(d => d == JavaRandomDraw.SetSeed).Should().Be(1);
			minimizer.HolderCount.Should().Be(1);
			NotNull(minimizer.Holder(0).BestSweep);
			foreach (var node in nodes)
			{
				graphs.Model.NodePortConstraints(node).Should().Be(PortConstraints.FixedOrder);
				graphs.Model.NodeId[node].Should().Be(graphs.Model.NodeIndex(node));
			}
		}
	}

	[VerifyTest]
	public void ATryWithoutModelOrderOrdersItsFirstLayerAtRandom()
	{
		var (graphs, graph, _) = Crossed();
		graphs.Model.SetThoroughness(graph, 1);

		new LayerSweepCrossingMinimizer(graphs.Scratch, CrossMinType.Barycenter).Process(graph);

		graphs.Draws().Skip(3).Take(3).Should().Equal([JavaRandomDraw.NextBoolean, JavaRandomDraw.NextDouble, JavaRandomDraw.NextDouble]);
	}

	[VerifyTest]
	public void AnEmptyGraphAndALoneNodeOfASeparateRunAreLeftAlone()
	{
		var graphs = new Graphs();
		var model = graphs.Model;
		var (empty, _) = graphs.Graph(2);
		var (separate, separateLayers) = graphs.Graph(1);
		model.SetGraphHierarchy(separate, HierarchyHandling.SeparateChildren);
		graphs.Node(separate, separateLayers[0]);
		var minimizer = new LayerSweepCrossingMinimizer(graphs.Scratch, CrossMinType.Barycenter);

		minimizer.Process(empty);
		minimizer.Process(separate);
		graphs.Draws().Should().BeEmpty();

		var (included, includedLayers) = graphs.Graph(1);
		graphs.Node(included, includedLayers[0]);
		minimizer.Process(included);
		graphs.Draws().Should().Equal([JavaRandomDraw.NextLong, JavaRandomDraw.NextBoolean, JavaRandomDraw.SetSeed, JavaRandomDraw.NextBoolean, JavaRandomDraw.NextDouble]);
		model.TypeOf(graphs.Layer(includedLayers[0])[0]).Should().Be(NodeType.Normal);
	}

	[VerifyTest]
	public void ASweepCopyPutsBackTheNodeAndPortOrdersItCopied()
	{
		var graphs = new Graphs();
		var model = graphs.Model;
		var lists = model.Lists;
		var (graph, layers) = graphs.Graph(2);
		var (a, b) = (graphs.Node(graph, layers[0]), graphs.Node(graph, layers[0]));
		var c = graphs.Node(graph, layers[1]);
		model.SetPortConstraints(b, PortConstraints.FixedPos);
		graphs.Edge(a, c);
		graphs.Edge(b, c);
		var cPorts = RrkCrossingsTests.Items(model, model.Ports(c));
		var order = model.ToNodeArray(graph);
		var copy = new SweepCopy(model);
		copy.Copy(order);

		var first = lists.Get(order, 0);
		lists.Set(first, 0, b);
		lists.Set(first, 1, a);
		var ports = model.Ports(c);
		lists.Set(ports, 0, cPorts[1]);
		lists.Set(ports, 1, cPorts[0]);
		var moved = new SweepCopy(model);
		moved.Copy(order);
		var kept = new SweepCopy(model);
		kept.CopyFrom(copy);

		moved.LayerCount.Should().Be(2);
		moved.LayerLength(0).Should().Be(2);
		moved.Node(0, 0).Should().Be(b);
		moved.TransferNodeAndPortOrdersToGraph(graph, false);
		graphs.Layer(layers[0]).Should().Equal([b, a]);
		model.NodePortConstraints(a).Should().Be(PortConstraints.Free);

		kept.TransferNodeAndPortOrdersToGraph(graph, true);
		graphs.Layer(layers[0]).Should().Equal([a, b]);
		RrkCrossingsTests.Items(model, model.Ports(c)).Should().Equal(cPorts);
		model.NodeId[b].Should().Be(1);
		model.NodePortConstraints(a).Should().Be(PortConstraints.FixedOrder);
		model.NodePortConstraints(b).Should().Be(PortConstraints.FixedPos);
	}

	/// <summary>
	/// A top-level graph holding a node with a nested graph of three layers: an external port dummy of the west side, a
	/// node, and an external port dummy of the east side, joined by edges. The parent node has two ports on each of its
	/// east and west sides.
	/// </summary>
	private static (Graphs Graphs, int Root, int Parent, int Nested) Nested()
	{
		var graphs = new Graphs();
		var model = graphs.Model;
		var (root, rootLayers) = graphs.Graph(1);
		var parent = graphs.Node(root, rootLayers[0]);
		graphs.Port(parent, PortSide.East);
		graphs.Port(parent, PortSide.East);
		graphs.Port(parent, PortSide.West);
		graphs.Port(parent, PortSide.West);
		var (nested, layers) = graphs.Graph(3, parent);
		var west = graphs.Node(nested, layers[0]);
		model.SetType(west, NodeType.ExternalPort);
		model.SetExtPortSide(west, PortSide.West);
		var inner = graphs.Node(nested, layers[1]);
		var east = graphs.Node(nested, layers[2]);
		model.SetType(east, NodeType.ExternalPort);
		model.SetExtPortSide(east, PortSide.East);
		graphs.Edge(west, inner);
		graphs.Edge(inner, east);
		return (graphs, root, parent, nested);
	}

	private static LayerSweepTypeDecider Decider(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var order = model.ToNodeArray(graph);
		var decider = new LayerSweepTypeDecider(model, graph, order);
		for (var l = 0; l < lists.Count(order); l++)
		{
			decider.InitAtLayerLevel(l, order);
			for (var n = 0; n < lists.Count(lists.Get(order, l)); n++)
				decider.InitAtNodeLevel(l, n, order);
		}

		return decider;
	}

	[VerifyTest]
	public void TheTypeDeciderSweepsIntoANestedGraphWhosePathsLeadToItsExternalPorts()
	{
		var (graphs, root, parent, nested) = Nested();
		var model = graphs.Model;

		Decider(model, root).UseBottomUp(false).Should().BeTrue();
		Decider(model, nested).UseBottomUp(true).Should().BeFalse();
		Decider(model, nested).UseBottomUp(false).Should().BeFalse();

		model.SetPortConstraints(parent, PortConstraints.FixedOrder);
		Decider(model, nested).UseBottomUp(false).Should().BeTrue();
		model.SetPortConstraints(parent, PortConstraints.Free);
		model.SetNode(RrkCrossingsTests.Items(model, model.Ports(parent))[0], -1);
		model.SetNode(RrkCrossingsTests.Items(model, model.Ports(parent))[1], -1);
		Decider(model, nested).UseBottomUp(false).Should().BeTrue();
	}

	[VerifyTest]
	public void TheTypeDeciderSweepsANestedGraphOnItsOwnWhosePathsComeFromNodesWithoutWesternPorts()
	{
		var (graphs, _, _, nested) = Nested();
		var model = graphs.Model;
		var layers = RrkCrossingsTests.Items(model, model.Layers(nested));
		var source = graphs.Node(nested, layers[0]);
		var sink = graphs.Node(nested, layers[1]);
		for (var i = 0; i < 4; i++)
			graphs.Edge(source, sink);

		Decider(model, nested).UseBottomUp(false).Should().BeTrue();
	}

	/// <summary>
	/// A top-level graph of one node whose nested graph has an external port dummy for each of the node's two west and
	/// two east ports, in its first and last layers, and two nodes between them: <c>wa</c> to <c>x</c> to <c>ea</c> and
	/// <c>wb</c> to <c>y</c> to <c>eb</c>. Each port has inside connections and its dummy, which has the port as its origin.
	/// </summary>
	private static (Graphs Graphs, int Root, int Parent, int Nested, int[] Ports) Hierarchical()
	{
		var graphs = new Graphs();
		var model = graphs.Model;
		var (root, rootLayers) = graphs.Graph(1);
		var parent = graphs.Node(root, rootLayers[0]);
		int[] ports = [graphs.Port(parent, PortSide.East), graphs.Port(parent, PortSide.East), graphs.Port(parent, PortSide.West), graphs.Port(parent, PortSide.West)];
		var (nested, layers) = graphs.Graph(3, parent);
		int[] dummies = new int[4];
		for (var i = 0; i < 4; i++)
		{
			var east = i < 2;
			dummies[i] = graphs.Node(nested, layers[east ? 2 : 0]);
			model.SetType(dummies[i], NodeType.ExternalPort);
			model.SetExtPortSide(dummies[i], east ? PortSide.East : PortSide.West);
			model.SetOriginPort(dummies[i], ports[i]);
			model.SetPortDummy(ports[i], dummies[i]);
			model.SetInsideConnections(ports[i], true);
		}

		var (x, y) = (graphs.Node(nested, layers[1]), graphs.Node(nested, layers[1]));
		graphs.Edge(dummies[2], x);
		graphs.Edge(dummies[3], y);
		graphs.Edge(x, dummies[0]);
		graphs.Edge(y, dummies[1]);
		return (graphs, root, parent, nested, ports);
	}

	/// <summary>The ports of the node's side, in its port list's order.</summary>
	private static int[] SidePorts(RrkModel model, int node, PortSide side) =>
		[.. RrkCrossingsTests.Items(model, model.Ports(node)).Where(p => model.Side(p) == side)];

	/// <summary>The origin ports of the nodes of the graph's layer, in its order.</summary>
	private static int[] Origins(Graphs graphs, int graph, int layer) =>
		[.. graphs.Layer(RrkCrossingsTests.Items(graphs.Model, graphs.Model.Layers(graph))[layer]).Select(graphs.Model.OriginPort)];

	[VerifyTest]
	public void ASweepIntoANestedGraphOrdersItsDummiesByItsParentsPortsAndThePortsByItsDummies()
	{
		var (graphs, root, parent, nested, _) = Hierarchical();
		var model = graphs.Model;
		var minimizer = new LayerSweepCrossingMinimizer(graphs.Scratch, CrossMinType.Barycenter);

		minimizer.Process(root);

		minimizer.HolderCount.Should().Be(2);
		minimizer.Holder(1).DontSweepInto.Should().BeFalse();
		var draws = graphs.Draws();
		draws.Take(4).Should().Equal([JavaRandomDraw.NextLong, JavaRandomDraw.NextBoolean, JavaRandomDraw.NextBoolean, JavaRandomDraw.SetSeed]);
		draws.Count(d => d == JavaRandomDraw.SetSeed).Should().Be(1);
		Enumerable.Range(0, draws.Count).Where(i => draws[i] == JavaRandomDraw.NextDouble).Select(graphs.Log.Source)
			.Should().Equal([root], "only the root orders its first layer at random: the nested graph's is external port dummies, which the parent's ports order");
		graphs.Log.Source(draws.Count - 1).Should().Be(nested, "the nested graph's barycenters draw from its own source");
		Origins(graphs, nested, 2).Should().Equal(SidePorts(model, parent, PortSide.East));
		Origins(graphs, nested, 0).Should().Equal(SidePorts(model, parent, PortSide.West).Reverse());
		model.NodePortConstraints(parent).Should().Be(PortConstraints.FixedOrder);
	}

	[VerifyTest]
	public void ANestedGraphSweptOnItsOwnWithExternalPortsGivesItsParentTheOrderOfItsDummies()
	{
		var graphs = new Graphs();
		var model = graphs.Model;
		var (root, rootLayers) = graphs.Graph(1);
		var parent = graphs.Node(root, rootLayers[0]);
		model.SetPortConstraints(parent, PortConstraints.FixedOrder);
		int[] ports = [graphs.Port(parent, PortSide.East), graphs.Port(parent, PortSide.East)];
		var (nested, layers) = graphs.Graph(2, parent);
		model.AddGraphProperty(nested, GraphProperties.ExternalPorts);
		var (a, b) = (graphs.Node(nested, layers[0]), graphs.Node(nested, layers[0]));
		int[] dummies = [graphs.Node(nested, layers[1]), graphs.Node(nested, layers[1])];
		for (var i = 0; i < 2; i++)
		{
			model.SetType(dummies[i], NodeType.ExternalPort);
			model.SetExtPortSide(dummies[i], PortSide.East);
			model.SetOriginPort(dummies[i], ports[i]);
			model.SetPortDummy(ports[i], dummies[i]);
			model.SetInsideConnections(ports[i], true);
		}

		graphs.Edge(a, dummies[1]);
		graphs.Edge(b, dummies[0]);
		var minimizer = new LayerSweepCrossingMinimizer(graphs.Scratch, CrossMinType.Barycenter);

		minimizer.Process(root);

		minimizer.Holder(1).DontSweepInto.Should().BeTrue();
		graphs.Draws().Count(d => d == JavaRandomDraw.SetSeed).Should().Be(2);
		var last = graphs.Layer(layers[1]);
		var first = graphs.Layer(layers[0]);
		(first[0] == a ? last[0] == dummies[1] : last[0] == dummies[0]).Should().BeTrue("the nested graph's best order has no crossing");
		SidePorts(model, parent, PortSide.East).Should().Equal(last.Select(model.OriginPort));
		model.NodePortConstraints(parent).Should().Be(PortConstraints.FixedOrder);
	}

	[VerifyTest]
	public void ASweepIntoANestedGraphWithoutAHierarchicalPortForEachDummyIsRefused()
	{
		var (graphs, root, _, _, ports) = Hierarchical();
		foreach (var port in ports)
			graphs.Model.SetInsideConnections(port, false);

		var refused = Throws<InvalidOperationException>(() => new LayerSweepCrossingMinimizer(graphs.Scratch, CrossMinType.Barycenter).Process(root));
		refused.Message.Should().Contain("Fewer hierarchical ports than external port dummies");
	}

	[VerifyTest]
	public void AGraphsRandomSourceIsMadeOnceAndSharedWithItsComponents()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var component = model.AddGraph(-1);
		Throws<InvalidOperationException>(() => model.GraphRandom(graph));

		model.NewGraphRandom(graph, 3);
		var first = model.GraphRandom(graph);
		var twin = new JavaRandom(3);
		first.NextLong().High.Should().Be(twin.NextLong().High);
		model.CopyGraphProperties(graph, component);
		model.GraphRandom(component).Should().BeSameAs(first);

		model.Reset();
		var again = model.AddGraph(-1);
		model.NewGraphRandom(again, 3);
		model.GraphRandom(again).Should().BeSameAs(first);
		model.GraphRandom(again).NextInt().Should().Be(new JavaRandom(3).NextInt());
	}

	[VerifyTest]
	public void TheSelfLoopsOfANodeAndThePortsWithOnlySelfLoopsLeaveTheGraph()
	{
		var graphs = new Graphs();
		var model = graphs.Model;
		var graph = model.AddGraph(-1);
		var node = model.AddNode(graph);
		var other = model.AddNode(graph);
		model.Lists.Add(model.LayerlessNodes(graph), node);
		model.Lists.Add(model.LayerlessNodes(graph), other);
		var loop = model.AddEdge();
		var (loopSource, loopTarget) = (graphs.Port(node, PortSide.East), graphs.Port(node, PortSide.West));
		model.SetSource(loop, loopSource);
		model.SetTarget(loop, loopTarget);
		var shared = graphs.Port(node, PortSide.East);
		var sharedLoop = model.AddEdge();
		model.SetSource(sharedLoop, shared);
		model.SetTarget(sharedLoop, shared);
		var outgoing = model.AddEdge();
		model.SetSource(outgoing, shared);
		model.SetTarget(outgoing, graphs.Port(other, PortSide.West));

		new SelfLoopPreProcessor().Process(model, graph);

		(model.Source(loop), model.Target(loop), model.Source(sharedLoop)).Should().Be((-1, -1, -1));
		model.PortNode(loopSource).Should().Be(-1);
		model.PortNode(loopTarget).Should().Be(-1);
		RrkCrossingsTests.Items(model, model.Ports(node)).Should().Equal([shared]);
		model.Source(outgoing).Should().Be(shared);
	}

	[VerifyTest]
	public void ANodeWithAFixedPortOrderKeepsThePortsOfItsSelfLoops()
	{
		var graphs = new Graphs();
		var model = graphs.Model;
		var graph = model.AddGraph(-1);
		var node = model.AddNode(graph);
		model.Lists.Add(model.LayerlessNodes(graph), node);
		model.SetPortConstraints(node, PortConstraints.FixedOrder);
		var loop = model.AddEdge();
		var (source, target) = (graphs.Port(node, PortSide.East), graphs.Port(node, PortSide.West));
		model.SetSource(loop, source);
		model.SetTarget(loop, target);

		new SelfLoopPreProcessor().Process(model, graph);

		model.Source(loop).Should().Be(-1);
		RrkCrossingsTests.Items(model, model.Ports(node)).Should().Equal([source, target]);
	}
}
