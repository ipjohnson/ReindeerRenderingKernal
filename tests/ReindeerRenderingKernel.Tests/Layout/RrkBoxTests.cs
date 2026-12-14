namespace ReindeerRenderingKernel.Tests.Layout;

/// <summary>
/// <see cref="BoxLayoutProvider"/> on small graphs whose numbers are worked out by hand from ELK's <c>placeBoxes</c>,
/// and <see cref="RrkLayout"/> on graphs with a box node, whose runs <see cref="RrkGraphBuilder.Layout"/> lays out in
/// <c>RecursiveGraphLayoutEngine</c>'s order. RrkBoxTests in the conformance project holds the provider to the
/// recordings.
/// </summary>
public sealed class RrkBoxTests
{
	/// <summary>A root with four children in model order: a 100 by 20, b and d 30 by 30, and c 50 by 10.</summary>
	private static (RrkScratch Scratch, int A, int B, int C, int D) FourBoxes()
	{
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		graph.Reset();
		var root = graph.AddNode(-1, 0, 0);
		graph.SetBox(root);
		var a = graph.AddNode(root, 100, 20);
		var b = graph.AddNode(root, 30, 30);
		var c = graph.AddNode(root, 50, 10);
		var d = graph.AddNode(root, 30, 30);
		return (scratch, a, b, c, d);
	}

	private static (double X, double Y, double Width, double Height) Box(RrkGraph graph, int node) =>
		(graph.X[node], graph.Y[node], graph.Width[node], graph.Height[node]);

	[VerifyTest]
	public void TheSmallerBoxesComeFirstInModelOrderAndFillRowsOfTheAspectRatiosWidth()
	{
		// The rows are about 133.6 wide: 15 of padding and the root of 1.3 times the area grown by its spread and padding.
		var (scratch, a, b, c, d) = FourBoxes();
		var graph = scratch.Graph;

		scratch.Box.Layout(0);

		Box(graph, c).Should().Be((15.0, 15.0, 50.0, 10.0));
		Box(graph, b).Should().Be((80.0, 15.0, 30.0, 30.0));
		Box(graph, d).Should().Be((15.0, 60.0, 30.0, 30.0));
		Box(graph, a).Should().Be((15.0, 105.0, 100.0, 20.0));
		Box(graph, 0).Should().Be((0.0, 0.0, 130.0, 140.0));
		graph.HasSizeConstraints(0).Should().BeFalse();
	}

	[VerifyTest]
	public void AnAspectRatioOfZeroIsTheDefaultAndAWideOneMakesOneRow()
	{
		var (zero, _, _, _, zeroD) = FourBoxes();
		zero.Graph.SetAspectRatio(0, 0);
		zero.Box.Layout(0);
		Box(zero.Graph, zeroD).Should().Be((15.0, 60.0, 30.0, 30.0));

		var (wide, a, b, c, d) = FourBoxes();
		wide.Graph.SetAspectRatio(0, 100);
		wide.Box.Layout(0);
		Box(wide.Graph, c).Should().Be((15.0, 15.0, 50.0, 10.0));
		Box(wide.Graph, b).Should().Be((80.0, 15.0, 30.0, 30.0));
		Box(wide.Graph, d).Should().Be((125.0, 15.0, 30.0, 30.0));
		Box(wide.Graph, a).Should().Be((170.0, 15.0, 100.0, 20.0));
		Box(wide.Graph, 0).Should().Be((0.0, 0.0, 285.0, 60.0));
	}

	[VerifyTest]
	public void ExpandedBoxesTakeTheirRowsHeightAndTheLastOfARowTheBroadestRowAndMoveTheirContentByItsAlignment()
	{
		var (scratch, a, b, c, d) = FourBoxes();
		var graph = scratch.Graph;
		graph.SetExpandNodes(0, true);
		graph.SetContentAlignmentBits(b, 1 << (int)ContentAlignment.HCenter);
		graph.SetContentAlignmentBits(d, (1 << (int)ContentAlignment.HRight) | (1 << (int)ContentAlignment.VBottom));
		var inB = graph.AddNode(b, 10, 10);
		graph.X[inB] = 3;
		graph.Y[inB] = 4;
		var first = graph.AddNode(d, 10, 10);
		var second = graph.AddNode(d, 10, 10);
		graph.X[first] = 5;
		graph.Y[first] = 6;
		var edge = graph.AddEdge(first, second);
		var label = graph.AddEdgeLabel(8, 4, EdgeLabelPlacement.Center, true, true);
		graph.StartSection(edge);
		graph.AddSectionPoint(edge, 1, 2);
		graph.AddSectionPoint(edge, 3, 4);

		scratch.Box.Layout(0);

		Box(graph, c).Should().Be((15.0, 15.0, 50.0, 30.0));
		Box(graph, b).Should().Be((80.0, 15.0, 35.0, 30.0));
		Box(graph, d).Should().Be((15.0, 60.0, 100.0, 30.0));
		Box(graph, a).Should().Be((15.0, 105.0, 100.0, 20.0));
		(graph.X[inB], graph.Y[inB]).Should().Be((5.5, 4.0));
		(graph.X[first], graph.Y[first]).Should().Be((75.0, 6.0));
		(graph.X[second], graph.Y[second]).Should().Be((70.0, 0.0));
		var start = graph.SectionStart(edge);
		(graph.PointX[start], graph.PointY[start]).Should().Be((71.0, 2.0));
		(graph.PointX[start + 1], graph.PointY[start + 1]).Should().Be((73.0, 4.0));
		(graph.LabelX[label], graph.LabelY[label]).Should().Be((70.0, 0.0));
	}

	[VerifyTest]
	public void TheParentsMinimumSizeGrowsTheLastRowAndAChildWithConstraintsTakesItsMinimumSize()
	{
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		graph.Reset();
		var root = graph.AddNode(-1, 0, 0);
		graph.SetBox(root);
		graph.SetExpandNodes(root, true);
		graph.SetMinimumSize(root, 200, 100);
		var child = graph.AddNode(root, 50, 10);
		graph.SetMinimumSize(child, 30, 0);

		scratch.Box.Layout(root);

		// The child shrinks to 30 by 20, the 20 that DEFAULT_MINIMUM_SIZE puts in, and then grows to the room left.
		Box(graph, child).Should().Be((15.0, 15.0, 170.0, 70.0));
		Box(graph, root).Should().Be((0.0, 0.0, 200.0, 100.0));
		graph.HasSizeConstraints(child).Should().BeFalse();
	}

	[VerifyTest]
	public void ASetPaddingAndSpacingStackMermaidsContainer()
	{
		// The numbers of grp in flowchart/e2e-flowchart-nightly-check-elk-container-algorithms-elk-subgraph-with-box-algorithm.
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		graph.Reset();
		var root = graph.AddNode(-1, 0, 0);
		var grp = graph.AddNode(root, 0, 0);
		graph.SetBox(grp);
		graph.SetPadding(grp, 34, 15, 15, 15);
		graph.SetSpacing(grp, SpacingOption.NodeNode, 50);
		graph.SetAspectRatio(grp, 2);
		graph.SetExpandNodes(grp, true);
		graph.SetMinimumSize(grp, 70.484375, 49);
		var children = new[] { graph.AddNode(grp, 152, 45), graph.AddNode(grp, 152, 45), graph.AddNode(grp, 152, 45) };

		scratch.Box.Layout(grp);

		Box(graph, children[0]).Should().Be((15.0, 34.0, 152.0, 45.0));
		Box(graph, children[1]).Should().Be((15.0, 129.0, 152.0, 45.0));
		Box(graph, children[2]).Should().Be((15.0, 224.0, 152.0, 45.0));
		(graph.Width[grp], graph.Height[grp]).Should().Be((182.0, 284.0));
	}

	/// <summary>The options the root of these graphs had: <c>DOWN</c>, its children in its run, a spacing base of 40.</summary>
	private static Dictionary<string, string> Layered() => new(StringComparer.Ordinal)
	{
		["elk.direction"] = "DOWN",
		["elk.hierarchyHandling"] = "INCLUDE_CHILDREN",
		["elk.layered.cycleBreaking.strategy"] = "DEPTH_FIRST",
		["elk.layered.nodePlacement.bk.fixedAlignment"] = "BALANCED",
		["spacing.baseValue"] = "40",
	};

	/// <summary>The options of a layered root, which mermaid.js sets on the root alone.</summary>
	private static Dictionary<string, string> LayeredRoot() => new(Layered(), StringComparer.Ordinal)
	{
		["elk.layered.considerModelOrder.strategy"] = "NODES_AND_EDGES",
		["elk.layered.unnecessaryBendpoints"] = "true",
	};

	private static Dictionary<string, string> BoxRoot() => new(LayeredRoot(), StringComparer.Ordinal) { ["elk.algorithm"] = "elk.box" };

	private static ElkNode Leaf(string id) => ElkTestGraphs.Leaf(id);

	private static ElkEdge Edge(string source, string target, double labelWidth = 0) =>
		ElkTestGraphs.Edge($"{source}-{target}", source, target, labelWidth, labelWidth > 0 ? 21 : 0);

	private static ElkNode Graph(ElkNode root, params ElkEdge[] edges)
	{
		root.Edges = [.. edges];
		return root;
	}

	private static (double X, double Y, double Width, double Height) Box(ElkNode node) => (node.X, node.Y, node.Width, node.Height);

	private static List<ElkPoint> Points(ElkEdge edge) =>
		edge.Sections.Count == 0 ? [] : [edge.Sections[0].StartPoint, .. edge.Sections[0].BendPoints, edge.Sections[0].EndPoint];

	[VerifyTest]
	public void ABoxRootPlacesItsChildrenAndRoutesNoEdge()
	{
		// The numbers of flowchart/e2e-flowchart-nightly-check-elk-container-algorithms-elk-box-layout-with-edges.
		ElkNode[] leaves = [Leaf("A"), Leaf("B"), Leaf("C")];
		var graph = Graph(ElkTestGraphs.Node("root", 0, 0, BoxRoot(), leaves), Edge("A", "B", 48.265625), Edge("B", "C"), Edge("A", "C"));

		RrkLayout.Layout(graph);

		Box(graph).Should().Be((0.0, 0.0, 182.0, 195.0));
		Box(leaves[0]).Should().Be((15.0, 15.0, 152.0, 45.0));
		Box(leaves[1]).Should().Be((15.0, 75.0, 152.0, 45.0));
		Box(leaves[2]).Should().Be((15.0, 135.0, 152.0, 45.0));
		var edge = graph.Edges[0];
		edge.Container.Should().Be("root");
		edge.Sections.Should().BeEmpty();
		var label = edge.Labels.Single();
		(label.X, label.Y, label.Width, label.Height).Should().Be((0.0, 0.0, 48.265625, 21.0));
		graph.Edges[2].Sections.Should().BeEmpty();
	}

	[VerifyTest]
	public void ABoxContainerIsALeafOfItsSizeToTheLayeredRunRoundIt()
	{
		var options = new Dictionary<string, string>(Layered(), StringComparer.Ordinal)
		{
			["elk.algorithm"] = "elk.box",
			["elk.hierarchyHandling"] = "SEPARATE_CHILDREN",
			["spacing.baseValue"] = "24",
			["spacing.nodeNode"] = "50",
			["elk.padding"] = "[top=34,left=15,bottom=15,right=15]",
			["nodeSize.constraints"] = "[MINIMUM_SIZE, NODE_LABELS]",
			["nodeSize.minimum"] = "(70.484375, 49)",
			["nodeLabels.placement"] = "[H_CENTER V_TOP, INSIDE]",
			["elk.aspectRatio"] = "2",
			["elk.expandNodes"] = "true",
			["elk.contentAlignment"] = "H_CENTER V_TOP",
		};
		ElkNode[] boxes = [Leaf("a"), Leaf("b"), Leaf("c")];
		var grp = ElkTestGraphs.Node("grp", 0, 0, options, boxes);
		grp.Labels = [new ElkLabel { Text = "grp", Width = 54.484375, Height = 19 }];
		var (start, done) = (Leaf("start"), Leaf("done"));
		var graph = Graph(ElkTestGraphs.Node("root", 0, 0, LayeredRoot(), grp, start, done), Edge("start", "grp"), Edge("grp", "done"), Edge("a", "b"));

		RrkLayout.Layout(graph);

		(grp.Width, grp.Height).Should().Be((182.0, 284.0));
		Box(boxes[0]).Should().Be((15.0, 34.0, 152.0, 45.0));
		Box(boxes[2]).Should().Be((15.0, 224.0, 152.0, 45.0));
		start.Y.Should().BeLessThan(grp.Y);
		done.Y.Should().BeGreaterThan(grp.Y + grp.Height);
		Points(graph.Edges[0]).Count.Should().BeGreaterThan(1);
		Points(graph.Edges[1]).Count.Should().BeGreaterThan(1);
		graph.Edges[2].Sections.Should().BeEmpty();
		graph.Edges[2].Container.Should().Be("grp");
	}

	[VerifyTest]
	public void ALayeredContainerInABoxRootIsLaidOutAloneAndPlacedAsOneBox()
	{
		Dictionary<string, string> Inner(Dictionary<string, string> options) => new(options, StringComparer.Ordinal) { ["elk.padding"] = "[top=24,left=24,bottom=24,right=24]" };
		ElkNode[] inner = [Leaf("x"), Leaf("y")];
		var group = ElkTestGraphs.Node("G", 0, 0, Inner(Layered()), inner);
		var a = Leaf("A");
		var graph = Graph(ElkTestGraphs.Node("root", 0, 0, BoxRoot(), group, a), Edge("x", "y"));
		ElkNode[] aloneInner = [Leaf("x"), Leaf("y")];
		var alone = Graph(ElkTestGraphs.Node("G", 0, 0, Inner(LayeredRoot()), aloneInner), Edge("x", "y"));
		RrkLayout.Layout(alone);

		RrkLayout.Layout(graph);

		(group.Width, group.Height).Should().Be((alone.Width, alone.Height));
		Box(a).Should().Be((15.0, 15.0, 152.0, 45.0));
		group.Y.Should().Be(75);
		Box(inner[0]).Should().Be(Box(aloneInner[0]));
		VerifyEquivalent(Points(graph.Edges[0]).ToArray(), Points(alone.Edges[0]).ToArray());
	}
}
