namespace ReindeerRenderingKernel.Tests.Layout;

/// <summary>
/// <see cref="RrkLayout"/> and <see cref="RrkGraphBuilder"/>, RRK's public API: what each writes into elkjs's graph, the
/// options it reads as <c>docs/api.md</c> lists them, and each refusal, an option's with its key named.
/// </summary>
public sealed class RrkLayoutTests
{
	/// <summary>A flowchart of a container <c>G</c> holding <c>b</c> and <c>c</c>, with <c>a</c> before it and a label on <c>a-b</c>.</summary>
	private static ElkNode Flowchart()
	{
		var group = ElkTestGraphs.Node("G", 0, 0, ElkTestGraphs.LayeredContainer(), ElkTestGraphs.Leaf("b", 80, 40), ElkTestGraphs.Leaf("c", 80, 40));
		group.LayoutOptions["elk.padding"] = "[top=24,left=24,bottom=24,right=24]";
		group.LayoutOptions["nodeLabels.placement"] = "[H_CENTER V_TOP, INSIDE]";
		group.Labels = [new ElkLabel { Text = "G", Width = 10, Height = 19 }];
		var root = ElkTestGraphs.Node("root", 0, 0, ElkTestGraphs.MermaidRoot(), ElkTestGraphs.Leaf("a", 80, 40), group);
		root.Edges = [ElkTestGraphs.Edge("a-b", "a", "b", 30, 19), ElkTestGraphs.Edge("b-c", "b", "c")];
		return root;
	}

	[VerifyTest]
	public void TheLayoutWritesElkjssShapeIntoTheGraph()
	{
		var graph = Flowchart();
		var (a, group) = (graph.Children[0], graph.Children[1]);
		var (b, c) = (group.Children[0], group.Children[1]);

		RrkLayout.Layout(graph).Should().BeSameAs(graph);

		(graph.Width > 0 && graph.Height > 0).Should().BeTrue();
		(group.Width >= 80 + 48 && group.Height > 80).Should().BeTrue();
		b.Y.Should().BeLessThan(c.Y);
		(a.Y + a.Height).Should().BeLessThan(group.Y + b.Y);
		var header = group.Labels[0];
		(header.Width, header.Height).Should().Be((10.0, 19.0));
		(header.Y >= 0 && header.Y + header.Height <= b.Y && header.X > 0).Should().BeTrue();
		var ab = graph.Edges[0];
		ab.Container.Should().Be("root");
		var section = ab.Sections.Single();
		section.Id.Should().Be("a-b_s0");
		(section.IncomingShape, section.OutgoingShape).Should().Be(("a", "b"));
		section.StartPoint.Y.Should().Be(a.Y + a.Height);
		section.EndPoint.Y.Should().Be(group.Y + b.Y);
		(ab.Labels[0].Y > section.StartPoint.Y && ab.Labels[0].Y < section.EndPoint.Y).Should().BeTrue();
		var bc = graph.Edges[1];
		bc.Container.Should().Be("G");
		bc.Sections.Single().StartPoint.Y.Should().Be(b.Y + b.Height);
	}

	[VerifyTest]
	public void ALayoutOfTheSameGraphGivesTheSameNumbers()
	{
		ElkTestGraphs.Dump(RrkLayout.Layout(Flowchart())).Should().Be(ElkTestGraphs.Dump(RrkLayout.Layout(Flowchart())));
	}

	[VerifyTest]
	public void TheExampleOfTheApiDocumentLaysOut()
	{
		var graph = new ElkNode
		{
			Id = "root",
			LayoutOptions = { ["elk.direction"] = "DOWN", ["elk.layered.cycleBreaking.strategy"] = "DEPTH_FIRST" },
			Children = { new ElkNode { Id = "a", Width = 80, Height = 40 }, new ElkNode { Id = "b", Width = 80, Height = 40 } },
			Edges = { new ElkEdge { Id = "e", Sources = { "a" }, Targets = { "b" } } },
		};

		RrkLayout.Layout(graph);

		graph.Children[1].Y.Should().BeGreaterThan(graph.Children[0].Y + 40);
		graph.Edges[0].Sections.Single().BendPoints.Should().BeEmpty();
	}

	[VerifyTest]
	public void AKeyMatchesByItsFullIdAndByAnyPartAfterADot()
	{
		var expected = ElkTestGraphs.Dump(RrkLayout.Layout(Flowchart()));
		foreach (var key in new[] { "org.eclipse.elk.direction", "direction" })
		{
			var graph = Flowchart();
			graph.LayoutOptions.Remove("elk.direction");
			graph.LayoutOptions[key] = "DOWN";
			ElkTestGraphs.Dump(RrkLayout.Layout(graph)).Should().Be(expected, key);
		}

		var right = Flowchart();
		right.LayoutOptions["elk.direction"] = "RIGHT";
		ElkTestGraphs.Dump(RrkLayout.Layout(right)).Should().NotBe(expected);
	}

	[VerifyTest]
	public void AnOptionRrkDoesNotSupportThrowsWithItsKeyNamed()
	{
		(string Key, string? Value, Action<ElkNode> Change)[] cases =
		[
			("elk.layered.crossingMinimization.strategy", "INTERACTIVE", g => g.LayoutOptions["elk.layered.crossingMinimization.strategy"] = "INTERACTIVE"),
			("elk.notAnOption", "1", g => g.Children[1].LayoutOptions["elk.notAnOption"] = "1"),
			("elk.algorithm", "elk.rectpacking", g => g.LayoutOptions["elk.algorithm"] = "elk.rectpacking"),
			("elk.direction", "SIDEWAYS", g => g.LayoutOptions["elk.direction"] = "SIDEWAYS"),
			("spacing.baseValue", "wide", g => g.LayoutOptions["spacing.baseValue"] = "wide"),
			("spacing.baseValue", "Infinity", g => g.LayoutOptions["spacing.baseValue"] = "Infinity"),
			("elk.padding", "[top=1,left=2]", g => g.Children[1].LayoutOptions["elk.padding"] = "[top=1,left=2]"),
			("elk.spacing.portsSurrounding", "[top=1,left=2,bottom=1,right=1]", g => g.LayoutOptions["elk.spacing.portsSurrounding"] = "[top=1,left=2,bottom=1,right=1]"),
			("nodeSize.minimum", "(1)", g => g.Children[1].LayoutOptions["nodeSize.minimum"] = "(1)"),
			("nodeSize.constraints", "[MINIMUM_SIZE]", g => g.Children[1].LayoutOptions["nodeSize.constraints"] = "[MINIMUM_SIZE]"),
			("nodeLabels.placement", "[H_LEFT V_TOP, INSIDE]", g => g.Children[1].LayoutOptions["nodeLabels.placement"] = "[H_LEFT V_TOP, INSIDE]"),
			("elk.layered.cycleBreaking.strategy", "INTERACTIVE", g => g.LayoutOptions["elk.layered.cycleBreaking.strategy"] = "INTERACTIVE"),
			("elk.layered.mergeEdges", "true", g => g.LayoutOptions["elk.layered.mergeEdges"] = "true"),
			("elk.layered.unnecessaryBendpoints", "yes", g => g.LayoutOptions["elk.layered.unnecessaryBendpoints"] = "yes"),
			("elk.layered.edgeRouting.selfLoopDistribution", "EQUALLY", g => g.Children[0].LayoutOptions["elk.layered.edgeRouting.selfLoopDistribution"] = "EQUALLY"),
			("elk.aspectRatio", "2", g => g.LayoutOptions["elk.aspectRatio"] = "2"),
			("elk.contentAlignment", "H_CENTER", g => g.LayoutOptions["elk.contentAlignment"] = "H_CENTER"),
			("strategy", "DEPTH_FIRST", g => g.LayoutOptions["strategy"] = "DEPTH_FIRST"),
			("elk.edgeLabels.placement", "MIDDLE", g => g.Edges[0].Labels[0].LayoutOptions["elk.edgeLabels.placement"] = "MIDDLE"),
			("elk.spacing.edgeLabel", "3", g => g.Edges[0].Labels[0].LayoutOptions["elk.spacing.edgeLabel"] = "3"),
			("elk.edgeLabels.inline", "true", g => g.Edges[0].LayoutOptions["elk.edgeLabels.inline"] = "true"),
			("elk.nodeLabels.padding", "4", g => g.Children[1].Labels[0].LayoutOptions["elk.nodeLabels.padding"] = "4"),
			("elk.nodeLabels.placement", null, g => g.Children[1].LayoutOptions.Remove("nodeLabels.placement")),
		];
		foreach (var (key, value, change) in cases)
		{
			var graph = Flowchart();
			change(graph);

			var failure = Throws<RrkOptionException>(() => RrkLayout.Layout(graph));

			(failure.Key, failure.Value).Should().Be((key, value), failure.Message);
			failure.Message.Should().Contain($"'{key}'");
		}
	}

	/// <summary>
	/// a and b with a→b and b→a laid out down. ELK's greedy breaker draws b with <c>new Random(1).nextInt(2)</c> and
	/// turns a→b, so b is above a. The depth-first breaker turns b→a and puts a above b.
	/// </summary>
	[VerifyTest]
	public void AGraphThatLeavesCycleBreakingOutBreaksItsCyclesWithElksDefaultGreedy()
	{
		static ElkNode Cycle(string? strategy)
		{
			var root = new ElkNode
			{
				Id = "root",
				LayoutOptions = { ["elk.direction"] = "DOWN" },
				Children = { ElkTestGraphs.Leaf("a", 80, 40), ElkTestGraphs.Leaf("b", 80, 40) },
				Edges = { ElkTestGraphs.Edge("a-b", "a", "b"), ElkTestGraphs.Edge("b-a", "b", "a") },
			};
			if (strategy is not null)
				root.LayoutOptions["elk.layered.cycleBreaking.strategy"] = strategy;
			return root;
		}

		var unset = RrkLayout.Layout(Cycle(null));
		var greedy = RrkLayout.Layout(Cycle("GREEDY"));
		var depthFirst = RrkLayout.Layout(Cycle("DEPTH_FIRST"));

		ElkTestGraphs.Dump(unset).Should().Be(ElkTestGraphs.Dump(greedy));
		greedy.Children[1].Y.Should().BeLessThan(greedy.Children[0].Y);
		depthFirst.Children[0].Y.Should().BeLessThan(depthFirst.Children[1].Y);
	}

	[VerifyTest]
	public void AContainerThatLeavesCycleBreakingOutLaysOut()
	{
		var graph = Flowchart();
		graph.LayoutOptions.Remove("elk.layered.cycleBreaking.strategy");
		graph.Children[1].LayoutOptions.Remove("elk.layered.cycleBreaking.strategy");

		RrkLayout.Layout(graph);

		var (b, c) = (graph.Children[1].Children[0], graph.Children[1].Children[1]);
		b.Y.Should().BeLessThan(c.Y);
		graph.Edges[1].Sections.Should().ContainSingle();
	}

	[VerifyTest]
	public void ABoxNodeTakesTheBoxOptions()
	{
		var graph = Flowchart();
		var group = graph.Children[1];
		group.LayoutOptions["elk.algorithm"] = "box";
		group.LayoutOptions["elk.aspectRatio"] = "2";
		group.LayoutOptions["elk.expandNodes"] = "TRUE";
		group.LayoutOptions["elk.contentAlignment"] = "H_CENTER V_TOP";
		group.LayoutOptions["elk.hierarchyHandling"] = "SEPARATE_CHILDREN";
		group.LayoutOptions.Remove("elk.layered.cycleBreaking.strategy");
		graph.Edges[0].Targets[0] = "G";

		RrkLayout.Layout(graph);

		graph.Edges[0].Sections.Should().ContainSingle();
		graph.Edges[1].Sections.Should().BeEmpty();
		graph.Edges[1].Container.Should().Be("G");
		var (b, c) = (group.Children[0], group.Children[1]);
		(b.X, c.X).Should().Be((c.X, b.X));
		(b.X > 0 && b.Y > 0).Should().BeTrue();
	}

	[VerifyTest]
	public void AGraphRrkDoesNotLayOutThrowsWithWhatItRefuses()
	{
		(string Message, Action<ElkNode> Change)[] cases =
		[
			("Two nodes have the id 'b'", g => g.Children[1].Children[1].Id = "b"),
			("The node 'a' appears twice", g => g.Children[1].Children.Add(g.Children[0])),
			("Two edges have the id 'a-b'", g => g.Edges[1].Id = "a-b"),
			("has 2 sources", g => g.Edges[0].Sources.Add("c")),
			("ends on 'x', which is not a node", g => g.Edges[0].Targets[0] = "x"),
			("ends on the root", g => g.Edges[0].Sources[0] = "root"),
			("The node 'G' holds edges", g => g.Children[1].Edges.Add(ElkTestGraphs.Edge("b-b", "b", "b"))),
			("The node 'G' has 2 labels", g => g.Children[1].Labels.Add(new ElkLabel())),
			("The node 'a' has the size -1", g => g.Children[0].Width = -1),
			("The node 'a' has the size 80 x NaN", g => g.Children[0].Height = double.NaN),
			("A label of the edge 'a-b' has the size", g => g.Edges[0].Labels[0].Width = double.PositiveInfinity),
		];
		foreach (var (message, change) in cases)
		{
			var graph = Flowchart();
			change(graph);

			var failure = Throws<RrkException>(() => RrkLayout.Layout(graph));

			(failure is RrkOptionException).Should().BeFalse(failure.Message);
			failure.Message.Should().Contain(message);
		}
	}

	[VerifyTest]
	public void TheBuilderGivesTheNumbersOfTheObjectGraph()
	{
		var graph = RrkLayout.Layout(Flowchart());
		var builder = new RrkGraphBuilder();
		var root = builder.AddNode(-1, 0, 0);
		builder.SetDirection(root, Direction.Down);
		builder.SetHierarchy(root, HierarchyHandling.IncludeChildren);
		builder.SetSpacingBase(root, 40);
		builder.SetPortsSurrounding(root, 12);
		builder.SetConsiderModelOrder(root, true);
		builder.SetUnnecessaryBendpoints(root, true);
		builder.SetFixedAlignment(root, FixedAlignment.Balanced);
		var a = builder.AddNode(root, 80, 40);
		var group = builder.AddNode(root, 0, 0);
		builder.SetDirection(group, Direction.Down);
		builder.SetHierarchy(group, HierarchyHandling.IncludeChildren);
		builder.SetSpacingBase(group, 40);
		builder.SetFixedAlignment(group, FixedAlignment.Balanced);
		builder.SetPadding(group, 24, 24, 24, 24);
		var header = builder.SetNodeLabel(group, 10, 19);
		var b = builder.AddNode(group, 80, 40);
		var c = builder.AddNode(group, 80, 40);
		var ab = builder.AddEdge(a, b);
		var abLabel = builder.AddEdgeLabel(30, 19, EdgeLabelPlacement.Center, true, true);
		var bc = builder.AddEdge(b, c);
		builder.AddEdgeLabel(0, 0, EdgeLabelPlacement.Center, true, false);

		builder.Layout(null);

		(builder.NodeCount, builder.EdgeCount).Should().Be((5, 2));
		var nodes = ElkTestGraphs.Preorder(graph).ToList();
		foreach (var (node, index) in nodes.Select((n, i) => (n, i)))
			(builder.X(index), builder.Y(index), builder.Width(index), builder.Height(index)).Should().Be((node.X, node.Y, node.Width, node.Height), node.Id);
		(builder.LabelX(header), builder.LabelY(header)).Should().Be((graph.Children[1].Labels[0].X, graph.Children[1].Labels[0].Y));
		(builder.EdgeFirstLabel(ab), builder.EdgeLabelCount(ab)).Should().Be((abLabel, 1));
		(builder.LabelX(abLabel), builder.LabelY(abLabel), builder.LabelWidth(abLabel), builder.LabelHeight(abLabel))
			.Should().Be((graph.Edges[0].Labels[0].X, graph.Edges[0].Labels[0].Y, 30.0, 19.0));
		builder.Container(bc).Should().Be(group);
		var section = graph.Edges[1].Sections[0];
		builder.SectionPointCount(bc).Should().Be(section.BendPoints.Count + 2);
		(builder.SectionX(bc, 0), builder.SectionY(bc, 0)).Should().Be((section.StartPoint.X, section.StartPoint.Y));
		builder.NodeLabel(a).Should().Be(-1);
	}

	[VerifyTest]
	public void TheBuilderRefusesAnIndexOrASizeItCannotTake()
	{
		var builder = new RrkGraphBuilder();
		Throws<ArgumentException>(() => builder.AddNode(0, 1, 1));
		var root = builder.AddNode(-1, 0, 0);
		Throws<ArgumentException>(() => builder.AddNode(-1, 0, 0));
		Throws<ArgumentException>(() => builder.AddNode(root, -1, 1));
		Throws<ArgumentException>(() => builder.AddNode(root, 1, double.PositiveInfinity));
		Throws<ArgumentException>(() => builder.AddNode(root, double.NaN, 1));
		var a = builder.AddNode(root, 1, 1);
		Throws<ArgumentException>(() => builder.AddEdgeLabel(1, 1, EdgeLabelPlacement.Center, false, true));
		Throws<ArgumentException>(() => builder.AddEdge(root, a));
		Throws<ArgumentException>(() => builder.AddEdge(a, 7));
		builder.SetNodeLabel(a, 1, 1);
		Throws<ArgumentException>(() => builder.SetNodeLabel(a, 1, 1));
		builder.AddEdge(a, a);
		Throws<ArgumentException>(() => builder.SetNodeLabel(root, 1, 1));

		builder.Clear();
		builder.NodeCount.Should().Be(0);
		builder.AddNode(-1, 0, 0).Should().Be(0);
	}

	[VerifyTest]
	public void ARootThatSetsNoHierarchyHandlingLaysOutEachContainerOnItsOwn()
	{
		var graph = Flowchart();
		graph.LayoutOptions.Remove("elk.hierarchyHandling");
		graph.Children[1].LayoutOptions.Remove("elk.hierarchyHandling");
		var separate = Flowchart();
		separate.LayoutOptions["elk.hierarchyHandling"] = "SEPARATE_CHILDREN";
		separate.Children[1].LayoutOptions["elk.hierarchyHandling"] = "INHERIT";

		ElkTestGraphs.Dump(RrkLayout.Layout(graph)).Should().Be(ElkTestGraphs.Dump(RrkLayout.Layout(separate)));
		ElkTestGraphs.Dump(graph).Should().NotBe(ElkTestGraphs.Dump(RrkLayout.Layout(Flowchart())));
	}
}
