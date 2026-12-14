using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// <see cref="ComponentsProcessor"/>, <see cref="SimpleRowGraphPlacer"/>, <see cref="ComponentGroupGraphPlacer"/> and
/// the separate driver of <see cref="ElkLayered"/>, on small graphs whose every number is worked out by hand from ELK's
/// classes.
/// </summary>
public sealed class RrkComponentsTests
{
	private const double Spacing = 20;

	[VerifyTest]
	public void TheRowPlacerSortsBySmallerAreaAndFillsRowsBoundedByTheAspectRatio()
	{
		// a 100 by 10, b 30 by 30, c 50 by 50: sorted b, a, c. The rows are bounded by
		// max(100, sqrt(4400) * 1.600000023841858) = 106.13, so b, then a below b, then c below a.
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var target = model.AddGraph(-1);
		var a = Component(model, 100, 10);
		var b = Component(model, 30, 30);
		var c = Component(model, 50, 50);
		model.GraphOffsetX[b] = 2;
		model.GraphOffsetY[b] = 3;
		var (a1, a2, point, label) = Edge(model, a);
		var components = List(model, a, b, c);

		new SimpleRowGraphPlacer(scratch).Combine(model, components, target);

		VerifyEquivalent(Items(model, components), new[] { b, a, c });
		Position(model, Node(model, b)).Should().Be((1 + 0 + 2, 1 + 0 + 3));
		Position(model, a1).Should().Be((1 + 0, 1 + 50.0));
		Position(model, a2).Should().Be((40 + 0, 1 + 50.0));
		(model.PointX[point], model.PointY[point]).Should().Be((20 + 0, 5 + 50.0));
		(model.LabelX[label], model.LabelY[label]).Should().Be((30 + 0, 6 + 50.0));
		Position(model, Node(model, c)).Should().Be((1 + 0, 1 + 80.0));
		(model.GraphWidth[target], model.GraphHeight[target]).Should().Be((100.0, 130.0));
		(model.GraphOffsetX[b], model.GraphOffsetY[b]).Should().Be((0.0, 0.0));
		VerifyEquivalent(Items(model, model.LayerlessNodes(target)), new[] { Node(model, b), a1, a2, Node(model, c) });
		model.NodeGraph(a1).Should().Be(target);
		model.Processors(target).Should().Be(model.Processors(b));
	}

	[VerifyTest]
	public void TheRowPlacerMovesASoleComponentByItsOffsetWithItsPropertiesPaddingAndSize()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var target = model.AddGraph(-1);
		var source = Component(model, 40, 30);
		model.GraphOffsetX[source] = 5;
		model.GraphOffsetY[source] = 6;
		model.GraphPadding[source * 4 + RrkModel.Left] = 7;
		model.SetGraphDirection(source, Direction.Down);
		var node = Node(model, source);

		new SimpleRowGraphPlacer(scratch).Combine(model, List(model, source), target);

		Position(model, node).Should().Be((6.0, 7.0));
		model.NodeGraph(node).Should().Be(target);
		(model.GraphWidth[target], model.GraphHeight[target]).Should().Be((40.0, 30.0));
		model.GraphPadding[target * 4 + RrkModel.Left].Should().Be(7);
		model.GraphDirection(target).Should().Be(Direction.Down);
		(model.GraphOffsetX[target], model.GraphOffsetY[target]).Should().Be((0.0, 0.0));
	}

	[VerifyTest]
	public void TheRowPlacerGivesNoComponentsNoSizeAndNoNodes()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var target = model.AddGraph(-1);
		var stale = model.AddNode(target);
		model.Lists.Add(model.LayerlessNodes(target), stale);
		model.GraphWidth[target] = 9;

		new SimpleRowGraphPlacer(scratch).Combine(model, model.Lists.Create(), target);

		model.Lists.Count(model.LayerlessNodes(target)).Should().Be(0);
		(model.GraphWidth[target], model.GraphHeight[target]).Should().Be((0.0, 0.0));
	}

	[VerifyTest]
	public void TheGroupPlacerPutsAComponentWithConflictingSidesInANewGroupAndPlacesTheGroupsDiagonally()
	{
		// Group 0: c0 without sides 10 by 10 in rows, c1 west 20 by 20 in its column, c2 north 30 by 5 in its row.
		// c3 on every side conflicts with c0, so it opens group 1, which starts at group 0's size, (90, 65).
		var model = new RrkModel();
		var target = model.AddGraph(-1);
		var c0 = Component(model, 10, 10);
		var c1 = Component(model, 20, 20);
		var c2 = Component(model, 30, 5);
		var c3 = Component(model, 8, 8);
		model.GraphOffsetX[c1] = 1;
		model.GraphOffsetY[c1] = 2;
		var sides = new int[model.GraphCount];
		sides[c1] = Side(PortSide.West);
		sides[c2] = Side(PortSide.North);
		sides[c3] = Side(PortSide.North) | Side(PortSide.East) | Side(PortSide.South) | Side(PortSide.West);
		var placer = new ComponentGroupGraphPlacer();

		placer.Combine(model, List(model, c0, c1, c2, c3), target, sides);

		placer.GroupCount.Should().Be(2);
		VerifyEquivalent(Enumerable.Range(0, 4).Select(placer.GroupOf).ToArray(), new[] { 0, 0, 0, 1 });
		Position(model, Node(model, c0)).Should().Be((1 + 40.0, 1 + 25.0));
		Position(model, Node(model, c1)).Should().Be((1 + 0 + 1.0, 1 + 25 + 2.0));
		Position(model, Node(model, c2)).Should().Be((1 + 40.0, 1 + 0.0));
		Position(model, Node(model, c3)).Should().Be((1 + 90.0, 1 + 65.0));
		(model.GraphWidth[target], model.GraphHeight[target]).Should().Be((118 - Spacing, 93 - Spacing));
		model.Lists.Count(model.LayerlessNodes(target)).Should().Be(4);
		model.NodeGraph(Node(model, c3)).Should().Be(target);
	}

	[VerifyTest]
	public void SplitRecordsTheSidesOfEachComponentsExternalPortsAndGroupsAGraphWithExternalPorts()
	{
		foreach (var external in new[] { true, false })
		{
			var scratch = new RrkScratch();
			var model = scratch.Model;
			var graph = model.AddGraph(-1);
			if (external)
				model.AddGraphProperty(graph, GraphProperties.ExternalPorts);
			var a = AddNode(model, graph, 0, 0, 10, 10);
			var dummy = AddNode(model, graph, 0, 0, 0, 0);
			model.SetType(dummy, NodeType.ExternalPort);
			model.SetExtPortSide(dummy, PortSide.West);
			AddNode(model, graph, 0, 0, 10, 10);
			Connect(model, dummy, a);
			model.GraphMinimumWidth[graph] = 50;
			var processor = new ComponentsProcessor(scratch);

			var components = Items(model, processor.Split(model, graph));

			components.Should().HaveCount(2);
			processor.ExtPortConnections(components[0]).Should().Be(Side(PortSide.West));
			processor.ExtPortConnections(components[1]).Should().Be(0);
			model.GraphMinimumWidth[components[0]].Should().Be(0);
			processor.GroupsComponents.Should().Be(external);
		}
	}

	[VerifyTest]
	public void ASeparateRunPacksItsComponentsInRowsAndTakesItsLabelsMinimumWidth()
	{
		// Two unconnected 10 by 10 nodes are two components of inner size 10 by 10. The rows are bounded by
		// max(10, sqrt(200) * 1.600000023841858) = 22.6, so b goes below a at 10 + 20. Without a label the graph is 20 by 40 inside
		// and 44 by 64 with ELK Layered's padding of 12. A label 200 wide asks for 5 + 200 + 5 = 210, which the container
		// takes, as calculateMinimumGraphSize raises the run's minimum size and the input node's with it.
		foreach (var labelled in new[] { false, true })
		{
			var scratch = new RrkScratch();
			var graph = scratch.Graph;
			var root = graph.AddNode(-1, 0, 0);
			var container = graph.AddNode(root, 0, 0);
			graph.SetHierarchy(container, HierarchyHandling.SeparateChildren);
			graph.SetMinimumSize(container, 17, 0);
			if (labelled)
				graph.SetNodeLabel(container, 200, 0);
			var a = graph.AddNode(container, 10, 10);
			var b = graph.AddNode(container, 10, 10);
			graph.LayoutRuns().Should().Be(2);
			graph.Run(0).Should().Be(container);

			LayeredLayoutProvider.Layout(scratch, container);

			graph.X[a].Should().Be(12);
			graph.X[b].Should().Be(12);
			(graph.Y[b] - graph.Y[a]).Should().Be(30);
			if (!labelled)
			{
				graph.Y[a].Should().Be(12);
				graph.Height[container].Should().Be(64);
			}

			graph.Width[container].Should().Be(labelled ? 210 : 44);
			graph.MinimumWidth[container].Should().Be(labelled ? 210 : 17);
			graph.HasSizeConstraints(container).Should().BeFalse();
		}
	}

	[VerifyTest]
	public void AStoppedSeparateRunLeavesItsComponentsApart()
	{
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		var root = graph.AddNode(-1, 0, 0);
		graph.SetHierarchy(root, HierarchyHandling.SeparateChildren);
		var a = graph.AddNode(root, 10, 10);
		graph.AddNode(root, 10, 10);
		var model = scratch.Model;
		model.Reset();
		var top = scratch.Importer.ImportGraph(graph, model, root);
		var layered = scratch.Layered;
		layered.StopAfter(LayoutProcessor.BKNodePlacer);
		try
		{
			layered.DoLayout(model, top);
		}
		finally
		{
			layered.RunToTheEnd();
		}

		var node = scratch.Importer.LNodeOf(a);
		model.NodeGraph(node).Should().NotBe(top);
		model.Layer(node).Should().BeGreaterThanOrEqualTo(0);
		model.GraphWidth[top].Should().Be(0);
	}

	private static int Side(PortSide side) => 1 << (int)side;

	private static int[] Items(RrkModel model, int list) =>
		[.. Enumerable.Range(0, model.Lists.Count(list)).Select(index => model.Lists.Get(list, index))];

	private static int List(RrkModel model, params int[] items)
	{
		var list = model.Lists.Create();
		foreach (var item in items)
			model.Lists.Add(list, item);
		return list;
	}

	/// <summary>A component of the given inner size with one node at (1, 1).</summary>
	private static int Component(RrkModel model, double width, double height)
	{
		var graph = model.AddGraph(-1);
		model.GraphWidth[graph] = width;
		model.GraphHeight[graph] = height;
		model.SetSpacing(graph, SpacingOption.ComponentComponent, Spacing);
		AddNode(model, graph, 1, 1, 5, 5);
		return graph;
	}

	private static int Node(RrkModel model, int graph) => model.Lists.Get(model.LayerlessNodes(graph), 0);

	private static (double X, double Y) Position(RrkModel model, int node) => (model.NodeX[node], model.NodeY[node]);

	/// <summary>A second node at (40, 1) in the graph and an edge from its first node with a bend point at (20, 5) and a label at (30, 6).</summary>
	private static (int Source, int Target, int Point, int Label) Edge(RrkModel model, int graph)
	{
		var source = Node(model, graph);
		var target = AddNode(model, graph, 40, 1, 5, 5);
		var edge = Connect(model, source, target);
		var point = model.AddPoint(20, 5);
		model.Lists.Add(model.BendPoints(edge), point);
		var label = model.AddLabel();
		model.LabelX[label] = 30;
		model.LabelY[label] = 6;
		model.Lists.Add(model.EdgeLabels(edge), label);
		return (source, target, point, label);
	}

	private static int Connect(RrkModel model, int source, int target)
	{
		var sourcePort = model.AddPort();
		model.SetNode(sourcePort, source);
		var targetPort = model.AddPort();
		model.SetNode(targetPort, target);
		var edge = model.AddEdge();
		model.SetSource(edge, sourcePort);
		model.SetTarget(edge, targetPort);
		return edge;
	}

	private static int AddNode(RrkModel model, int graph, double x, double y, double width, double height)
	{
		var node = model.AddNode(graph);
		model.NodeX[node] = x;
		model.NodeY[node] = y;
		model.NodeWidth[node] = width;
		model.NodeHeight[node] = height;
		model.Lists.Add(model.LayerlessNodes(graph), node);
		return node;
	}
}
