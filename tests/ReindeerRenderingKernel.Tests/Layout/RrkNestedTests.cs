using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// The new engine's nested runs: <see cref="CompoundGraphPreprocessor"/>, <see cref="CompoundGraphPostprocessor"/>,
/// the nested half of <see cref="HierarchicalNodeResizingProcessor"/>, a container's minimum size from
/// <see cref="ElkGraphImporter"/>, and the <c>FIXED_POS</c> ports of <see cref="NodeLabelAndSizeCalculator"/>, on small
/// graphs whose numbers are worked out by hand from ELK's classes.
/// </summary>
public sealed class RrkNestedTests
{
	private static int[] Items(RrkModel model, int list) =>
		[.. Enumerable.Range(0, model.Lists.Count(list)).Select(index => model.Lists.Get(list, index))];

	[VerifyTest]
	public void AnEdgeIntoTwoContainersIsCutIntoASegmentInEachGraphJoinedByWestDummies()
	{
		// root ⊃ a, A ⊃ B ⊃ c; the edge a→c has a centre and a head label.
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		var root = graph.AddNode(-1, 0, 0);
		var a = graph.AddNode(root, 10, 10);
		var containerA = graph.AddNode(root, 0, 0);
		var containerB = graph.AddNode(containerA, 0, 0);
		var c = graph.AddNode(containerB, 10, 10);
		var edge = graph.AddEdge(a, c);
		graph.AddEdgeLabel(5, 5, EdgeLabelPlacement.Center, false, true);
		graph.AddEdgeLabel(5, 5, EdgeLabelPlacement.Head, false, true);
		var model = scratch.Model;
		var top = scratch.Importer.ImportGraph(graph, model, root);
		var nodeA = scratch.Importer.LNodeOf(containerA);
		var nodeB = scratch.Importer.LNodeOf(containerB);
		var graphA = model.NestedGraph(nodeA);
		var graphB = model.NestedGraph(nodeB);
		var ledge = 0;
		var sourcePort = model.Source(ledge);
		var targetPort = model.Target(ledge);
		var labels = Items(model, model.EdgeLabels(ledge));
		var preprocessor = new CompoundGraphPreprocessor(scratch);

		preprocessor.Process(model, top);

		model.EdgeOrigin(ledge).Should().Be(edge);
		model.Source(ledge).Should().Be(-1);
		model.Target(ledge).Should().Be(-1);
		model.Lists.Count(model.EdgeLabels(ledge)).Should().Be(0);
		preprocessor.SortedSegments(model, ledge, top).Should().Be(3);
		var segments = Enumerable.Range(0, 3).Select(preprocessor.Sorted).ToArray();
		VerifyEquivalent(segments.Select(model.SegmentGraph).ToArray(), new[] { top, graphA, graphB });
		VerifyEquivalent(segments.Select(model.SegmentType).ToArray(), new[] { PortType.Input, PortType.Input, PortType.Input });
		VerifyEquivalent(segments.Select(model.EdgeOrigin).ToArray(), new[] { edge, edge, edge });

		// Each nested graph gets a west dummy for a new port of its container, and the segments run through them.
		var portA = model.Target(segments[0]);
		var portB = model.Target(segments[1]);
		model.Source(segments[0]).Should().Be(sourcePort);
		model.PortNode(portA).Should().Be(nodeA);
		model.PortNode(portB).Should().Be(nodeB);
		model.Target(segments[2]).Should().Be(targetPort);
		foreach (var (port, nested, segment) in new[] { (portA, graphA, segments[1]), (portB, graphB, segments[2]) })
		{
			var dummy = model.PortDummy(port);
			model.TypeOf(dummy).Should().Be(NodeType.ExternalPort);
			model.PortNode(model.Source(segment)).Should().Be(dummy);
			Items(model, model.LayerlessNodes(nested)).Should().Contain(dummy);
			model.OriginPort(dummy).Should().Be(port);
			model.ExtPortSide(dummy).Should().Be(PortSide.West);
			model.NodeLayerConstraint(dummy).Should().Be(LayerConstraint.FirstSeparate);
			model.NodePortConstraints(dummy).Should().Be(PortConstraints.FixedPos);
			model.NodePortBorderOffset[dummy].Should().Be(5, "half the default edge spacing of 10");
			model.PortBorderOffset[port].Should().Be(5);
			model.Side(port).Should().Be(PortSide.West);
			model.HasInsideConnections(port).Should().BeTrue();
			model.NodePortConstraints(model.PortNode(port)).Should().Be(PortConstraints.FixedSide);
			model.GraphPortConstraints(nested).Should().Be(PortConstraints.Free);
		}

		// The centre label goes to the shallowest segment and the head label to the last.
		VerifyEquivalent(Items(model, model.EdgeLabels(segments[0])), new[] { labels[0] });
		Items(model, model.EdgeLabels(segments[1])).Should().BeEmpty();
		VerifyEquivalent(Items(model, model.EdgeLabels(segments[2])), new[] { labels[1] });
		VerifyEquivalent(labels.Select(model.OriginalLabelEdge).ToArray(), new[] { ledge, ledge });
	}

	[VerifyTest]
	public void AnEdgeToItsOwnContainerGetsADummyForTheContainersPortThatIsNotExported()
	{
		// root ⊃ d, A ⊃ b; b→d leaves A, and b→A ends on A's port, which the import put on its west side.
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		var root = graph.AddNode(-1, 0, 0);
		var d = graph.AddNode(root, 10, 10);
		var containerA = graph.AddNode(root, 0, 0);
		var b = graph.AddNode(containerA, 10, 10);
		graph.AddEdge(b, d);
		graph.AddEdge(b, containerA);
		var model = scratch.Model;
		var top = scratch.Importer.ImportGraph(graph, model, root);
		var nodeA = scratch.Importer.LNodeOf(containerA);
		var graphA = model.NestedGraph(nodeA);
		var ownPort = model.Target(1);
		model.Side(ownPort).Should().Be(PortSide.West);
		var preprocessor = new CompoundGraphPreprocessor(scratch);

		preprocessor.Process(model, top);

		// b→A has one segment, to the dummy of A's own port, which its net flow of +1 puts on the east side.
		preprocessor.SortedSegments(model, 1, top).Should().Be(1);
		var toContainer = preprocessor.Sorted(0);
		model.SegmentGraph(toContainer).Should().Be(graphA);
		model.SegmentType(toContainer).Should().Be(PortType.Output);
		var ownDummy = model.PortNode(model.Target(toContainer));
		model.PortDummy(ownPort).Should().Be(ownDummy);
		model.OriginPort(ownDummy).Should().Be(ownPort);
		model.ExtPortSide(ownDummy).Should().Be(PortSide.East);
		model.NodeLayerConstraint(ownDummy).Should().Be(LayerConstraint.LastSeparate);
		model.NodePortBorderOffset[ownDummy].Should().Be(0);
		model.Side(ownPort).Should().Be(PortSide.East);

		// b→d leaves through a new east port of A, and continues from it in the root.
		preprocessor.SortedSegments(model, 0, top).Should().Be(2);
		var (inside, outside) = (preprocessor.Sorted(0), preprocessor.Sorted(1));
		VerifyEquivalent(new[] { model.SegmentGraph(inside), model.SegmentGraph(outside) }, new[] { graphA, top });
		var newPort = model.Source(outside);
		model.PortNode(newPort).Should().Be(nodeA);
		model.OriginPort(model.PortNode(model.Target(inside))).Should().Be(newPort);
		VerifyEquivalent(Items(model, model.Ports(nodeA)), new[] { ownPort, newPort });
		model.Lists.Count(model.LayerlessNodes(graphA)).Should().Be(3);
	}

	[VerifyTest]
	public void TheDriverJoinsTheSegmentsBackIntoAnOrthogonalRouteBetweenTheEdgesOwnEnds()
	{
		// root ⊃ d, A ⊃ b, laid out right; b→d with a tail label leaves A through its east border.
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		var root = graph.AddNode(-1, 0, 0);
		graph.SetDirection(root, Direction.Right);
		var d = graph.AddNode(root, 10, 10);
		var containerA = graph.AddNode(root, 0, 0);
		graph.SetNodeLabel(containerA, 20, 10);
		graph.SetMinimumSize(containerA, 100, 0);
		var b = graph.AddNode(containerA, 10, 10);
		var edge = graph.AddEdge(b, d);
		graph.AddEdgeLabel(4, 3, EdgeLabelPlacement.Tail, false, true);
		graph.LayoutRuns().Should().Be(1);
		var model = scratch.Model;

		LayeredLayoutProvider.Layout(scratch, root);

		var ledge = 0;
		model.PortNode(model.Source(ledge)).Should().Be(scratch.Importer.LNodeOf(b));
		model.PortNode(model.Target(ledge)).Should().Be(scratch.Importer.LNodeOf(d));
		model.HasTargetOffset(ledge).Should().BeTrue();
		model.Lists.Count(model.EdgeLabels(ledge)).Should().Be(1);
		for (var e = 1; e < model.EdgeCount; e++)
		{
			if (model.SegmentGraph(e) >= 0)
				model.Source(e).Should().Be(-1);
		}

		// The container is as wide as its minimum, and the route runs in right angles from b's east side to d's west side.
		graph.Width[containerA].Should().Be(100);
		graph.Container(edge).Should().Be(root);
		var points = Enumerable.Range(graph.SectionStart(edge), graph.SectionPointCount(edge))
			.Select(p => (X: graph.PointX[p], Y: graph.PointY[p])).ToArray();
		points[0].X.Should().Be(graph.X[containerA] + graph.X[b] + graph.Width[b]);
		points[^1].X.Should().Be(graph.X[d]);
		for (var i = 1; i < points.Length; i++)
			(Math.Abs(points[i].X - points[i - 1].X) < 1e-9 || Math.Abs(points[i].Y - points[i - 1].Y) < 1e-9).Should().BeTrue($"{points[i - 1]} to {points[i]}");
	}

	[VerifyTest]
	public void TheResizerGivesANestedGraphItsMinimumSizeAndItsParentNodeTheSizeAndBorderPorts()
	{
		var model = new RrkModel();
		var root = model.AddGraph(-1);
		var container = model.AddNode(root);
		model.Lists.Add(model.LayerlessNodes(root), container);
		var nested = model.AddGraph(container);
		for (var side = 0; side < 4; side++)
			model.GraphPadding[nested * 4 + side] = 10;
		model.GraphWidth[nested] = 30;
		model.GraphHeight[nested] = 20;
		model.SetGraphSizeConstraintBits(nested, 1 << (int)SizeConstraint.MinimumSize);
		model.GraphMinimumWidth[nested] = 80;
		model.AddGraphProperty(nested, GraphProperties.ExternalPorts);
		var port = model.AddPort();
		model.SetNode(port, container);
		var dummy = LGraphUtil.CreateExternalPortDummy(model, 5, PortConstraints.Free, PortSide.Undefined, 1, 0, 0, 0, 10, Direction.Right, nested);
		model.SetOriginPort(dummy, port);
		model.Lists.Add(model.LayerlessNodes(nested), dummy);
		model.NodeX[dummy] = 30;
		model.NodeY[dummy] = 5;
		model.ExtPortSide(dummy).Should().Be(PortSide.East);
		model.NodeHeight[dummy].Should().Be(10);

		HierarchicalNodeResizingProcessor.Process(model, nested);

		// 50 x 40 with the padding grows to 80 x 40, with a minimum height of 0 taken as 20, and the east dummy moves 30.
		model.GraphWidth[nested].Should().Be(60);
		model.GraphHeight[nested].Should().Be(20);
		model.GraphMinimumHeight[nested].Should().Be(20);

		// The port stands 5 outside the east border, 60 + 10 + 10 + 5, at the dummy's middle, 5 + 5 + 10.
		model.PortX[port].Should().Be(85);
		model.PortY[port].Should().Be(20);
		model.NodeX[dummy].Should().Be(75);
		model.Side(port).Should().Be(PortSide.East);
		model.NodeWidth[container].Should().Be(80);
		model.NodeHeight[container].Should().Be(40);
		model.SizeConstraintBits(container).Should().Be(0);
		model.NodePortConstraints(container).Should().Be(PortConstraints.FixedPos);
		model.HasGraphProperty(root, GraphProperties.NonFreePorts).Should().BeTrue();
	}

	[VerifyTest]
	public void AContainersMinimumSizeFitsItsLabelWithTheLabelsPadding()
	{
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		var root = graph.AddNode(-1, 0, 0);
		var narrow = graph.AddNode(root, 0, 0);
		graph.SetMinimumSize(narrow, 30, 0);
		graph.SetNodeLabel(narrow, 50, 19);
		graph.AddNode(narrow, 10, 10);
		var wide = graph.AddNode(root, 0, 0);
		graph.SetMinimumSize(wide, 100, 0);
		graph.SetNodeLabel(wide, 50, 19);
		graph.AddNode(wide, 10, 10);
		var model = scratch.Model;

		var top = scratch.Importer.ImportGraph(graph, model, root);

		// The label's cell with 5 on each side is 60 wide, which the minimum width of 100 outgrows. The symmetrical grid
		// gives the empty bottom row the top row's 19, so the height is 5 + 19 + 19 + 5.
		var narrowGraph = model.NestedGraph(scratch.Importer.LNodeOf(narrow));
		var wideGraph = model.NestedGraph(scratch.Importer.LNodeOf(wide));
		model.GraphMinimumWidth[narrowGraph].Should().Be(60);
		model.GraphMinimumHeight[narrowGraph].Should().Be(48);
		model.GraphMinimumWidth[wideGraph].Should().Be(100);
		model.GraphMinimumHeight[wideGraph].Should().Be(48);
		model.NodeMinimumWidth[scratch.Importer.LNodeOf(narrow)].Should().Be(60);
		var bits = 1 << (int)SizeConstraint.MinimumSize | 1 << (int)SizeConstraint.NodeLabels;
		model.GraphSizeConstraintBits(narrowGraph).Should().Be(bits);
		model.GraphSizeConstraintBits(top).Should().Be(0);
	}

	[VerifyTest]
	public void FixedPositionPortsKeepTheirPlaceAlongTheirSideAndStandTheirBorderOffsetOutside()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var node = model.AddNode(graph);
		model.NodeWidth[node] = 100;
		model.NodeHeight[node] = 50;
		model.SetPortConstraints(node, PortConstraints.FixedPos);
		var east = AddPort(model, node, PortSide.East, 0, 20, 5);
		var west = AddPort(model, node, PortSide.West, 0, 30, 0);
		var north = AddPort(model, node, PortSide.North, 40, 0, 5);
		var south = AddPort(model, node, PortSide.South, 60, 0, 2);

		new NodeLabelAndSizeCalculator().Process(model, graph, node);

		model.NodeWidth[node].Should().Be(100);
		model.NodeHeight[node].Should().Be(50);
		(model.PortX[east], model.PortY[east]).Should().Be((105.0, 20.0));
		(model.PortX[west], model.PortY[west]).Should().Be((0.0, 30.0));
		(model.PortX[north], model.PortY[north]).Should().Be((40.0, -5.0));
		(model.PortX[south], model.PortY[south]).Should().Be((60.0, 52.0));
	}

	private static int AddPort(RrkModel model, int node, PortSide side, double x, double y, double borderOffset)
	{
		var port = model.AddPort();
		model.SetNode(port, node);
		model.SetSide(port, side);
		model.PortX[port] = x;
		model.PortY[port] = y;
		model.PortBorderOffset[port] = borderOffset;
		return port;
	}
}
