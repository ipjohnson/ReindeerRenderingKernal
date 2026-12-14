using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// <see cref="RrkGraph"/>, <see cref="ElkGraphImporter"/> and <see cref="ElkGraphLayoutTransferrer"/> on one graph whose
/// every imported fact and exported number is worked out by hand.
/// </summary>
public sealed class ElkGraphImportTests
{
	// root ⊃ a, S (separate, with s1), A (with b and B, which holds c), d. Down, as mermaid lays out by default.
	private const int Root = 0;
	private const int NodeA = 1;
	private const int S = 2;
	private const int S1 = 3;
	private const int ContainerA = 4;
	private const int B = 5;
	private const int ContainerB = 6;
	private const int C = 7;
	private const int D = 8;

	private static int[] Items(RrkModel model, int list) =>
		[.. Enumerable.Range(0, model.Lists.Count(list)).Select(index => model.Lists.Get(list, index))];

	/// <summary>
	/// The graph, with the edges a→d (a centre label), b→c, c→A, A→b (an empty label), d→d, a→b (a head label on b→c
	/// instead) and c→c, in that order.
	/// </summary>
	private static RrkGraph Graph()
	{
		var graph = new RrkGraph();
		graph.AddNode(-1, 0, 0).Should().Be(Root);
		graph.SetDirection(Root, Direction.Down);
		graph.SetConsiderModelOrder(Root, true);
		graph.SetSpacingBase(Root, 40);
		graph.AddNode(Root, 10, 20).Should().Be(NodeA);
		graph.AddNode(Root, 60, 40).Should().Be(S);
		graph.SetHierarchy(S, HierarchyHandling.SeparateChildren);
		graph.SetDirection(S, Direction.Right);
		Array.Fill(graph.Padding, 24, S * 4, 4);
		graph.SetMinimumSize(S, 100, 0);
		graph.SetNodeLabel(S, 30, 19);
		graph.AddNode(S, 50, 30).Should().Be(S1);
		graph.AddNode(Root, 0, 0).Should().Be(ContainerA);
		graph.SetDirection(ContainerA, Direction.Down);
		Array.Fill(graph.Padding, 24, ContainerA * 4, 4);
		graph.SetMinimumSize(ContainerA, 17, 0);
		graph.SetNodeLabel(ContainerA, 9, 19);
		graph.SetSpacingBase(ContainerA, 24);
		graph.SetSpacing(ContainerA, SpacingOption.NodeNode, 50);
		graph.AddNode(ContainerA, 20, 10).Should().Be(B);
		graph.AddNode(ContainerA, 0, 0).Should().Be(ContainerB);
		graph.SetDirection(ContainerB, Direction.Down);
		graph.AddNode(ContainerB, 30, 10).Should().Be(C);
		graph.AddNode(Root, 10, 10).Should().Be(D);

		graph.AddEdge(NodeA, D);
		graph.AddEdgeLabel(5, 5, EdgeLabelPlacement.Center, true, true);
		graph.AddEdge(B, C);
		graph.AddEdgeLabel(3, 3, EdgeLabelPlacement.Head, false, true);
		graph.AddEdge(C, ContainerA);
		graph.AddEdge(ContainerA, B);
		graph.AddEdgeLabel(0, 0, EdgeLabelPlacement.Center, true, false);
		graph.AddEdge(D, D);
		graph.AddEdge(NodeA, B);
		graph.AddEdge(C, C);
		return graph;
	}

	[VerifyTest]
	public void EachEdgeIsContainedInItsEndsLowestCommonAncestorInTheOrderItWasAdded()
	{
		var graph = Graph();

		Enumerable.Range(0, graph.EdgeCount).Select(graph.Container).ToArray().Should().Equal([Root, ContainerA, ContainerA, ContainerA, Root, Root, ContainerB]);
		Contained(graph, Root).Should().Equal([0, 4, 5]);
		Contained(graph, ContainerA).Should().Equal([1, 2, 3]);
		Contained(graph, ContainerB).Should().Equal([6]);
		graph.IsSelfLoop(4).Should().BeTrue();
		graph.IsDescendant(C, ContainerA).Should().BeTrue();
		graph.IsDescendant(ContainerA, ContainerA).Should().BeFalse();
		Throws<InvalidOperationException>(() => graph.SetNodeLabel(D, 1, 1));
	}

	[VerifyTest]
	public void TheRunsAreLaidOutFromTheSeparateContainersUp()
	{
		var graph = Graph();
		graph.LayoutRuns().Should().Be(2);
		Runs(graph).Should().Equal([S, Root]);

		// root ⊃ A ⊃ T (separate) ⊃ I (include) ⊃ x, and root ⊃ O of another algorithm: the root's walk is breadth first,
		// so O's run comes first, then I's, T's and the root's.
		var nested = new RrkGraph();
		nested.AddNode(-1, 0, 0);
		var a = nested.AddNode(0, 0, 0);
		var t = nested.AddNode(a, 0, 0);
		nested.SetHierarchy(t, HierarchyHandling.SeparateChildren);
		var i = nested.AddNode(t, 0, 0);
		nested.AddNode(i, 1, 1);
		var other = nested.AddNode(0, 0, 0);
		nested.SetLayered(other, false);
		nested.AddNode(other, 1, 1);
		nested.LayoutRuns().Should().Be(4);
		Runs(nested).Should().Equal([other, i, t, 0]);
	}

	[VerifyTest]
	public void TheRootRunImportsEachGraphWithItsModelOrdersPortsPaddingAndProperties()
	{
		var graph = Graph();
		var model = new RrkModel();
		var importer = new ElkGraphImporter();

		var top = importer.ImportGraph(graph, model, Root);

		top.Should().Be(0);
		model.GraphCount.Should().Be(3);
		Enumerable.Range(0, model.NodeCount).Select(model.NodeOrigin).ToArray().Should().Equal([NodeA, S, ContainerA, D, B, ContainerB, C]);
		Enumerable.Range(0, model.NodeCount).Select(model.NodeModelOrder).ToArray().Should().Equal([0, 1, 2, 3, -1, -1, -1]);
		model.MaxModelOrderNodes(top).Should().Be(4);
		Items(model, model.LayerlessNodes(0)).Should().Equal([0, 1, 2, 3]);
		Items(model, model.LayerlessNodes(1)).Should().Equal([4, 5]);
		Items(model, model.LayerlessNodes(2)).Should().Equal([6]);
		model.NestedGraph(2).Should().Be(1);
		model.NestedGraph(5).Should().Be(2);
		model.NestedGraph(1).Should().Be(-1);
		model.IsCompound(1).Should().BeTrue();
		model.IsCompound(0).Should().BeFalse();
		Enumerable.Range(0, 3).Select(model.GraphOrigin).ToArray().Should().Equal([Root, ContainerA, ContainerB]);
		Enumerable.Range(0, 3).Select(model.GraphDirection).ToArray().Should().Equal([Direction.Down, Direction.Down, Direction.Down]);
		model.GraphPadding.Take(12).ToArray().Should().Equal([12, 12, 12, 12, 48, 24, 24, 24, 12, 12, 12, 12]);
		model.Spacing(1, SpacingOption.NodeNode).Should().Be(50);
		model.Spacing(1, SpacingOption.EdgeNode).Should().Be(12);
		model.Spacing(0, SpacingOption.EdgeNode).Should().Be(20);

		// The edges in the order of their containers, breadth first: the root's, A's, then B's.
		Enumerable.Range(0, model.EdgeCount).Select(model.EdgeOrigin).ToArray().Should().Equal([0, 4, 5, 1, 2, 3, 6]);
		Enumerable.Range(0, model.EdgeCount).Select(model.EdgeModelOrder).ToArray().Should().Equal([0, 1, 2, 3, 4, 5, 6]);
		Enumerable.Range(0, model.EdgeCount).Select(model.CoordinateSystemOrigin).ToArray().Should().Equal([-1, -1, 0, 1, 1, -1, -1]);
		Items(model, model.Ports(0)).Should().Equal([0, 4]);
		Items(model, model.Ports(3)).Should().Equal([1, 2, 3]);
		Items(model, model.Ports(4)).Should().Equal([5, 6, 11]);
		Items(model, model.Ports(6)).Should().Equal([7, 8, 12, 13]);
		Enumerable.Range(0, model.PortCount).Select(p => model.Lists.Count(model.Incoming(p)) + model.Lists.Count(model.Outgoing(p))).Distinct().ToArray().ToArray().Should().Equal([1]);
		Enumerable.Range(0, model.PortCount).Select(p => model.Side(p)).ToArray().Should().Equal(
			Enumerable.Range(0, model.PortCount).Select(p => p % 2 == 0 ? PortSide.South : PortSide.North).ToArray());

		Items(model, model.EdgeLabels(0)).Select(l => model.LabelOrigin(l)).ToArray().Should().Equal([2]);
		Items(model, model.EdgeLabels(5)).Should().BeEmpty();
		Items(model, model.NodeLabels(2)).Select(l => model.LabelOrigin(l)).ToArray().Should().Equal([1]);
		model.GraphPropertyBits(0).Should().Be((1 << (int)GraphProperties.CenterLabels) | (1 << (int)GraphProperties.SelfLoops));
		model.GraphPropertyBits(1).Should().Be(1 << (int)GraphProperties.EndLabels);
		model.GraphPropertyBits(2).Should().Be(1 << (int)GraphProperties.SelfLoops);
	}

	[VerifyTest]
	public void ASeparateRunImportsItsChildrenFlatWithoutModelOrdersAndRefusesAnEdgeToANodeOutsideIt()
	{
		var graph = Graph();
		var model = new RrkModel();
		var importer = new ElkGraphImporter();

		var top = importer.ImportGraph(graph, model, S);

		model.GraphOrigin(top).Should().Be(S);
		model.GraphDirection(top).Should().Be(Direction.Right);
		model.GraphPadding.Take(4).ToArray().Should().Equal([48, 24, 24, 24]);
		Items(model, model.LayerlessNodes(top)).Select(model.NodeOrigin).ToArray().Should().Equal([S1]);
		model.NodeModelOrder(0).Should().Be(-1);
		model.MaxModelOrderNodes(top).Should().Be(0);
		model.EdgeCount.Should().Be(0);

		var outside = Graph();
		outside.AddEdge(NodeA, S1);
		Throws<InvalidOperationException>(() => importer.ImportGraph(outside, new RrkModel(), Root));
	}

	[VerifyTest]
	public void TheExportWritesEachBoxSectionAndLabelInTheCoordinatesOfItsParentOrContainer()
	{
		var graph = Graph();
		var model = new RrkModel();
		var importer = new ElkGraphImporter();
		var transferrer = new ElkGraphLayoutTransferrer();

		// S's run first: its graph of 50 by 30 with its padding is 98 by 102, and its minimum width of 100 wins.
		var separate = importer.ImportGraph(graph, model, S);
		model.GraphWidth[separate] = 50;
		model.GraphHeight[separate] = 30;
		model.NodeX[0] = 3;
		model.NodeY[0] = 4;
		transferrer.ApplyLayout(model, graph, separate);
		(graph.Width[S], graph.Height[S]).Should().Be((100.0, 102.0));
		(graph.X[S1], graph.Y[S1]).Should().Be((27.0, 52.0));
		graph.HasSizeConstraints(S).Should().BeFalse();

		model.Reset();
		var top = importer.ImportGraph(graph, model, Root);
		(model.NodeWidth[1], model.NodeHeight[1]).Should().Be((100.0, 102.0));
		model.GraphWidth[top] = 100;
		model.GraphHeight[top] = 200;
		Place(model, 0, 0, 0);
		Place(model, 1, 30, 0);
		Place(model, 2, 0, 40);
		(model.NodeWidth[2], model.NodeHeight[2]) = (80, 100);
		Place(model, 3, 50, 160);
		Place(model, 4, 0, 0);
		Place(model, 5, 30, 10);
		(model.NodeWidth[5], model.NodeHeight[5]) = (40, 30);
		Place(model, 6, 0, 0);
		(model.GraphOffsetX[1], model.GraphOffsetY[1]) = (1, 2);
		model.Lists.Add(model.BendPoints(0), model.AddPoint(5, 100));
		var label = model.Lists.Get(model.EdgeLabels(0), 0);
		(model.LabelX[label], model.LabelY[label]) = (3, 4);
		label = model.Lists.Get(model.EdgeLabels(3), 0);
		(model.LabelX[label], model.LabelY[label]) = (1, 1);
		label = model.Lists.Get(model.NodeLabels(2), 0);
		(model.LabelX[label], model.LabelY[label]) = (30, 5);
		model.SetTargetOffset(4, 7, 8);
		model.PortX[model.Source(5)] = 40;

		transferrer.ApplyLayout(model, graph, top);

		Box(graph, Root).Should().Be((0.0, 0.0, 124.0, 224.0));
		Box(graph, NodeA).Should().Be((12.0, 12.0, 10.0, 20.0));
		Box(graph, S).Should().Be((42.0, 12.0, 100.0, 102.0));
		Box(graph, ContainerA).Should().Be((12.0, 52.0, 80.0, 100.0));
		Box(graph, D).Should().Be((62.0, 172.0, 10.0, 10.0));
		Box(graph, B).Should().Be((25.0, 50.0, 20.0, 10.0));
		Box(graph, ContainerB).Should().Be((55.0, 60.0, 40.0, 30.0));
		Box(graph, C).Should().Be((12.0, 12.0, 30.0, 10.0));
		Section(graph, 0).Should().Equal([(12.0, 12.0), (17.0, 112.0), (62.0, 172.0)]);
		Section(graph, 1).Should().Equal([(25.0, 50.0), (25.0, 50.0)]);

		// c→A runs from B's graph to A's: B's position, then A's graph's offset and padding, on B's own offset.
		Section(graph, 2).Should().Equal([(67.0, 72.0), (74.0, 120.0)]);

		// A→b starts at its port relative to A, which the offset of A's graph is taken from and given back to.
		Section(graph, 3).Should().Equal([(40.0, 0.0), (25.0, 50.0)]);
		Section(graph, 4).Should().Equal([(62.0, 172.0), (62.0, 172.0)]);
		Section(graph, 5).Should().Equal([(12.0, 12.0), (12.0, 12.0)]);
		Section(graph, 6).Should().Equal([(12.0, 12.0), (12.0, 12.0)]);
		LabelBox(graph, graph.EdgeFirstLabel(0)).Should().Be((15.0, 16.0, 5.0, 5.0));
		LabelBox(graph, graph.EdgeFirstLabel(1)).Should().Be((26.0, 51.0, 3.0, 3.0));
		LabelBox(graph, graph.EdgeFirstLabel(3)).Should().Be((0.0, 0.0, 0.0, 0.0));
		LabelBox(graph, graph.NodeLabel(ContainerA)).Should().Be((30.0, 5.0, 9.0, 19.0));
		graph.HasSizeConstraints(ContainerA).Should().BeFalse();
	}

	[VerifyTest]
	public void AnEdgeWithoutASectionAndTheOffsetsTheTestsSolveWithMatchTheExport()
	{
		var graph = Graph();
		var model = new RrkModel();
		var transferrer = new ElkGraphLayoutTransferrer();
		var top = new ElkGraphImporter().ImportGraph(graph, model, Root);
		(model.GraphOffsetX[1], model.GraphOffsetY[1]) = (1, 2);
		Place(model, 5, 30, 10);

		ElkGraphLayoutTransferrer.CollectingGraph(model, 5).Should().Be(1);
		ElkGraphLayoutTransferrer.CollectingGraph(model, 4).Should().Be(2);
		(transferrer.EdgeOffsetX(model, 4), transferrer.EdgeOffsetY(model, 4)).Should().Be((67.0, 72.0));
		(ElkGraphLayoutTransferrer.SourcePointX(model, 5, 25), ElkGraphLayoutTransferrer.SourcePointY(model, 5, 50)).Should().Be((-25.0, -50.0));
		graph.HasSection(0).Should().BeFalse();
		graph.SectionPointCount(0).Should().Be(-1);
		transferrer.ApplyLayout(model, graph, top);
		graph.HasSection(0).Should().BeTrue();
	}

	private static void Place(RrkModel model, int node, double x, double y) => (model.NodeX[node], model.NodeY[node]) = (x, y);

	private static (double, double, double, double) Box(RrkGraph graph, int node) =>
		(graph.X[node], graph.Y[node], graph.Width[node], graph.Height[node]);

	private static (double, double, double, double) LabelBox(RrkGraph graph, int label) =>
		(graph.LabelX[label], graph.LabelY[label], graph.LabelWidth[label], graph.LabelHeight[label]);

	private static List<(double, double)> Section(RrkGraph graph, int edge) =>
		[.. Enumerable.Range(graph.SectionStart(edge), graph.SectionPointCount(edge)).Select(p => (graph.PointX[p], graph.PointY[p]))];

	private static List<int> Contained(RrkGraph graph, int node)
	{
		var edges = new List<int>();
		for (var edge = graph.FirstContainedEdge(node); edge >= 0; edge = graph.NextContainedEdge(edge))
			edges.Add(edge);
		return edges;
	}

	private static List<int> Runs(RrkGraph graph) => [.. Enumerable.Range(0, graph.RunCount).Select(graph.Run)];
}
