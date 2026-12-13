using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// The new engine's Brandes and Köpf layouts on hand-built layered graphs: <see cref="NeighborhoodInformation"/>,
/// <see cref="BKAligner"/>, <see cref="BKAlignedLayout"/>, <see cref="BKCompactor"/>, <see cref="ThresholdStrategy"/>
/// and the conflicts and layouts of <see cref="BKNodePlacer"/>, with spacings of 20 between two nodes and 10 between a
/// node and a long edge dummy.
/// </summary>
public sealed class BKNodePlacerTests
{
	private sealed class Graph
	{
		public readonly RrkScratch Scratch = new();
		public readonly int Root;
		public readonly List<int> Layers = [];

		public Graph(int layers)
		{
			var model = Scratch.Model;
			model.Reset();
			Root = model.AddGraph(-1);
			model.SetGraphDirection(Root, Direction.Right);
			model.SetSpacing(Root, SpacingOption.NodeNode, 20);
			model.SetSpacing(Root, SpacingOption.EdgeNode, 10);
			model.SetSpacing(Root, SpacingOption.EdgeEdge, 10);
			for (var l = 0; l < layers; l++)
			{
				var layer = model.AddLayer(Root);
				model.Lists.Add(model.Layers(Root), layer);
				Layers.Add(layer);
			}
		}

		public RrkModel Model => Scratch.Model;

		public BKNodePlacer Placer => Scratch.Layered.NodePlacer;

		public int Node(int layer, double height, NodeType type = NodeType.Normal)
		{
			var node = Model.AddNode(Root);
			Model.SetType(node, type);
			Model.NodeWidth[node] = 10;
			Model.NodeHeight[node] = height;
			Model.SetLayer(node, Layers[layer]);
			return node;
		}

		public int Port(int node, PortSide side, double y)
		{
			var port = Model.AddPort();
			Model.SetNode(port, node);
			Model.SetSide(port, side);
			Model.PortY[port] = y;
			return port;
		}

		public int Edge(int source, int target)
		{
			var edge = Model.AddEdge();
			Model.SetSource(edge, source);
			Model.SetTarget(edge, target);
			return edge;
		}

		/// <summary>An edge from a new east port of <paramref name="source"/> at <paramref name="sourceY"/> to a new west port of <paramref name="target"/>.</summary>
		public int Connect(int source, double sourceY, int target, double targetY) =>
			Edge(Port(source, PortSide.East, sourceY), Port(target, PortSide.West, targetY));

		public BKAlignedLayout Place(FixedAlignment alignment)
		{
			Placer.PlaceLayouts(Model, Root, alignment);
			return Placer.Layout(0);
		}

		public double Y(BKAlignedLayout bal, int node) => bal.Y[Model.NodeId[node]];

		public double InnerShift(BKAlignedLayout bal, int node) => bal.InnerShift[Model.NodeId[node]];

		public int RootOf(BKAlignedLayout bal, int node) => bal.Root[Model.NodeId[node]];
	}

	[VerifyTest]
	public void NeighboursAreSortedByTheirIndexWithoutSelfLoopsAndInLayerEdges()
	{
		var g = new Graph(2);
		var a = g.Node(0, 10);
		var b = g.Node(0, 10);
		var c = g.Node(1, 10);
		var fromB = g.Connect(b, 5, c, 2);
		var fromA = g.Connect(a, 5, c, 8);
		g.Edge(g.Port(c, PortSide.North, 0), g.Port(c, PortSide.North, 0));
		g.Edge(g.Port(a, PortSide.South, 10), g.Port(b, PortSide.North, 0));

		var ni = g.Placer.Ni;
		ni.BuildFor(g.Model, g.Root);

		ni.NodeCount.Should().Be(3);
		VerifyEquivalent(new[] { g.Model.NodeId[a], g.Model.NodeId[b], g.Model.NodeId[c] }, new[] { 0, 1, 2 });
		ni.NodeIndex(b).Should().Be(1);
		ni.LayerIndex(g.Layers[1]).Should().Be(1);
		ni.LeftNeighborCount(c).Should().Be(2);
		ni.LeftNeighbor(c, 0).Should().Be(a);
		ni.LeftNeighborEdge(c, 0).Should().Be(fromA);
		ni.LeftNeighbor(c, 1).Should().Be(b);
		ni.LeftNeighborEdge(c, 1).Should().Be(fromB);
		ni.RightNeighborCount(a).Should().Be(1);
		ni.RightNeighborCount(c).Should().Be(0);
		Throws<ArgumentOutOfRangeException>(() => ni.LeftNeighbor(c, 2));
	}

	[VerifyTest]
	public void GetEdgeTakesTheFirstEdgeInPortOrderAndTheInnerShiftFollowsIt()
	{
		var g = new Graph(2);
		var s = g.Node(0, 30);
		var t = g.Node(1, 30);
		var u = g.Node(1, 5);
		g.Connect(s, 5, u, 2);
		var first = g.Connect(s, 15, t, 3);
		g.Connect(s, 25, t, 20);

		BKNodePlacer.GetEdge(g.Model, s, t).Should().Be(first);
		BKNodePlacer.GetEdge(g.Model, t, s).Should().Be(first);
		BKNodePlacer.GetEdge(g.Model, u, t).Should().Be(-1);

		// t's two left neighbours are both s; the first median joins t to s's block, and its inner shift lines up the
		// first edge, 15 - 3 = 12, not the second, 25 - 20 = 5.
		var bal = g.Place(FixedAlignment.RightDown);
		g.RootOf(bal, t).Should().Be(s);
		g.InnerShift(bal, s).Should().Be(0);
		g.InnerShift(bal, t).Should().Be(12);
		bal.BlockSize[g.Model.NodeId[s]].Should().Be(42);
	}

	[VerifyTest]
	public void AShortEdgeThatCrossesAnInnerSegmentIsAType1Conflict()
	{
		var g = new Graph(4);
		var a = g.Node(0, 10);
		var d1 = g.Node(1, 1, NodeType.LongEdge);
		var c = g.Node(1, 10);
		var x = g.Node(2, 10);
		var d2 = g.Node(2, 1, NodeType.LongEdge);
		var z = g.Node(3, 10);
		var toD1 = g.Connect(a, 5, d1, 0);
		var inner = g.Connect(d1, 0, d2, 0);
		var toZ = g.Connect(d2, 0, z, 5);
		var crossing = g.Connect(c, 5, x, 5);

		g.Placer.PlaceLayouts(g.Model, g.Root, FixedAlignment.Balanced);

		g.Placer.IsMarked(crossing).Should().BeTrue();
		g.Placer.IsMarked(toD1).Should().BeFalse();
		g.Placer.IsMarked(inner).Should().BeFalse();
		g.Placer.IsMarked(toZ).Should().BeFalse();
		g.Placer.LayoutCount.Should().Be(4);

		// The marked edge cannot join x to c's block in any layout.
		for (var i = 0; i < 4; i++)
			g.RootOf(g.Placer.Layout(i), x).Should().NotBe(g.RootOf(g.Placer.Layout(i), c));
	}

	[VerifyTest]
	public void BlocksOfTwoClassesAreSeparatedByTheNodeSpacing()
	{
		var g = new Graph(2);
		var a = g.Node(0, 10);
		var b = g.Node(0, 10);
		var c = g.Node(1, 50);
		var d = g.Node(1, 10, NodeType.LongEdge);
		g.Connect(b, 5, d, 5);

		var bal = g.Place(FixedAlignment.RightDown);

		// b goes 20 below a, and d with it in b's block. d's block meets c, of another class, so the class of c is
		// shifted by 30 - 50 - 20 = -40, with spacing.nodeNode and not the 10 between a node and a long edge dummy.
		g.Y(bal, a).Should().Be(0);
		g.Y(bal, b).Should().Be(30);
		g.Y(bal, d).Should().Be(30);
		g.Y(bal, c).Should().Be(-40);
		bal.LayoutSize().Should().Be(80);
	}

	[VerifyTest]
	public void TheSimpleThresholdStrategyStraightensTheEdgeOfALoneBlock()
	{
		var straight = TwoIntoOne(EdgeStraighteningStrategy.ImproveStraightness);
		var compact = TwoIntoOne(EdgeStraighteningStrategy.None);

		// b's edge enters c at 55, so b's port at 5 lines up with it at 50; without straightening b goes 20 below a.
		straight.Should().Be(50);
		compact.Should().Be(30);
	}

	/// <summary>Two nodes into a tall one, the first in its block; returns the place of the second.</summary>
	private static double TwoIntoOne(EdgeStraighteningStrategy strategy)
	{
		var g = new Graph(2);
		g.Model.SetEdgeStraightening(g.Root, strategy);
		var a = g.Node(0, 10);
		var b = g.Node(0, 10);
		var c = g.Node(1, 60);
		g.Connect(a, 5, c, 5);
		g.Connect(b, 5, c, 55);
		var bal = g.Place(FixedAlignment.RightDown);
		g.RootOf(bal, c).Should().Be(a);
		bal.LayoutSize().Should().Be(60);
		return g.Y(bal, b);
	}

	[VerifyTest]
	[Row("RightDown")]
	[Row("RightUp")]
	[Row("LeftDown")]
	[Row("LeftUp")]
	public void EachAlignmentLinesAChainUpOnItsPorts(string name)
	{
		var alignment = Enum.Parse<FixedAlignment>(name);
		var g = new Graph(3);
		var a = g.Node(0, 20);
		var b = g.Node(1, 40);
		var c = g.Node(2, 20);
		g.Connect(a, 10, b, 30);
		g.Connect(b, 30, c, 10);

		var bal = g.Place(alignment);

		g.RootOf(bal, b).Should().Be(g.RootOf(bal, a));
		g.RootOf(bal, c).Should().Be(g.RootOf(bal, a));
		(g.Y(bal, a) + g.InnerShift(bal, a) + 10).Should().Be(g.Y(bal, b) + g.InnerShift(bal, b) + 30);
		(g.Y(bal, c) + g.InnerShift(bal, c) + 10).Should().Be(g.Y(bal, b) + g.InnerShift(bal, b) + 30);
		bal.LayoutSize().Should().Be(40);
		bal.VDir.Should().Be(alignment is FixedAlignment.RightUp or FixedAlignment.LeftUp ? BKVDirection.Up : BKVDirection.Down);
		bal.HDir.Should().Be(alignment is FixedAlignment.LeftDown or FixedAlignment.LeftUp ? BKHDirection.Left : BKHDirection.Right);
	}

	[VerifyTest]
	public void TheFourLayoutsComeInElksOrderAndAgreeWithEachAlignmentAlone()
	{
		var g = new Graph(3);
		var a = g.Node(0, 20);
		var b = g.Node(0, 35);
		var c = g.Node(1, 15);
		var d = g.Node(1, 25);
		var e = g.Node(2, 30);
		g.Connect(a, 10, c, 5);
		g.Connect(a, 15, d, 5);
		g.Connect(b, 20, d, 20);
		g.Connect(c, 7, e, 4);
		g.Connect(d, 12, e, 26);

		var alone = new List<double>();
		foreach (var alignment in new[] { FixedAlignment.RightDown, FixedAlignment.RightUp, FixedAlignment.LeftDown, FixedAlignment.LeftUp })
			alone.Add(g.Place(alignment).LayoutSize());

		g.Placer.PlaceLayouts(g.Model, g.Root, FixedAlignment.None);
		g.Placer.LayoutCount.Should().Be(4);
		var together = Enumerable.Range(0, 4).Select(i => g.Placer.Layout(i).LayoutSize()).ToList();
		VerifyEquivalent(together, alone);
		g.Placer.Layout(1).VDir.Should().Be(BKVDirection.Up);
		g.Placer.Layout(2).HDir.Should().Be(BKHDirection.Left);
		Throws<ArgumentOutOfRangeException>(() => g.Placer.Layout(4));
	}

	[VerifyTest]
	public void AnInlineLabelDummyHasItsPortsInTheMiddleOfItsLabel()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		model.SetSpacing(graph, SpacingOption.EdgeLabel, 2);
		var source = model.AddNode(graph);
		var target = model.AddNode(graph);
		var edge = model.AddEdge();
		var sourcePort = model.AddPort();
		model.SetNode(sourcePort, source);
		var targetPort = model.AddPort();
		model.SetNode(targetPort, target);
		model.SetSource(edge, sourcePort);
		model.SetTarget(edge, targetPort);
		model.EdgeThickness[edge] = 1;
		var label = model.AddLabel();
		model.LabelHeight[label] = 18.5;
		model.SetInline(label, true);
		model.Lists.Add(model.EdgeLabels(edge), label);
		model.Lists.Add(model.LayerlessNodes(graph), source);
		model.Lists.Add(model.LayerlessNodes(graph), target);

		new LabelDummyInserter().Process(model, graph);
		var dummy = model.Lists.Last(model.LayerlessNodes(graph));
		model.TypeOf(dummy).Should().Be(NodeType.Label);
		// splitEdge gives the dummy the edge's thickness of 1, and the inserter adds the label and the spacing and edge.
		model.NodeHeight[dummy].Should().Be(22.5);

		LabelSideSelector.ApplyLabelSide(model, dummy, LabelSide.Below).Should().Be(LabelSide.Inline);

		// ceil(22.5 - 2 - 1) / 2 = 10, and the height back without the spacing and the edge.
		model.NodeHeight[dummy].Should().Be(19.5);
		foreach (var port in new[] { model.Lists.Get(model.Ports(dummy), 0), model.Lists.Get(model.Ports(dummy), 1) })
			model.PortY[port].Should().Be(10);
		LabelSideSelector.ApplyLabelSide(model, source, LabelSide.Above).Should().Be(LabelSide.Unknown);
	}

	[VerifyTest]
	public void ALabelDummyThatIsNotInlineMovesItsPortsBelowItsLabelWhenItGoesAbove()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var source = model.AddNode(graph);
		var dummy = model.AddNode(graph);
		model.SetType(dummy, NodeType.Label);
		var edge = model.AddEdge();
		model.EdgeThickness[edge] = 3;
		model.SetNodeOriginEdge(dummy, edge);
		model.SetRepresentedLabels(dummy, model.Lists.Create());
		var label = model.AddLabel();
		model.Lists.Add(model.RepresentedLabels(dummy), label);
		model.NodeHeight[dummy] = 30;
		var port = model.AddPort();
		model.SetNode(port, dummy);

		LabelSideSelector.ApplyLabelSide(model, dummy, LabelSide.Below).Should().Be(LabelSide.Below);
		model.PortY[port].Should().Be(0);
		LabelSideSelector.ApplyLabelSide(model, dummy, LabelSide.Above).Should().Be(LabelSide.Above);
		model.PortY[port].Should().Be(28);
		model.NodeHeight[dummy].Should().Be(30);
		LabelSideSelector.IsInlineEdgeLabel(model, source).Should().BeFalse();
	}

	/// <summary>Five nodes in three layers whose four layouts differ.</summary>
	private static (Graph Graph, int[] Nodes) FiveNodes()
	{
		var g = new Graph(3);
		var a = g.Node(0, 20);
		var b = g.Node(0, 35);
		var c = g.Node(1, 15);
		var d = g.Node(1, 25);
		var e = g.Node(2, 30);
		g.Connect(a, 10, c, 5);
		g.Connect(a, 15, d, 5);
		g.Connect(b, 20, d, 20);
		g.Connect(c, 7, e, 4);
		g.Connect(d, 12, e, 26);
		return (g, [a, b, c, d, e]);
	}

	[VerifyTest]
	public void TheBalancedLayoutPlacesEachNodeAtTheMeanOfItsMiddleTwoPlaces()
	{
		var (g, nodes) = FiveNodes();
		g.Model.SetGraphFixedAlignment(g.Root, FixedAlignment.Balanced);

		g.Placer.Process(g.Model, g.Root);

		var placer = g.Placer;
		ReferenceEquals(placer.Chosen, placer.Balanced).Should().BeTrue();
		var layouts = Enumerable.Range(0, 4).Select(placer.Layout).ToList();
		var sizes = layouts.Select(l => l.LayoutSize()).ToList();
		var smallest = sizes.IndexOf(sizes.Min());

		// Each layout is shifted onto the smallest by its least top, or by its greatest bottom where it was made upwards.
		double Top(BKAlignedLayout l) => nodes.Min(n => g.Y(l, n) + g.InnerShift(l, n));
		double Bottom(BKAlignedLayout l) => nodes.Max(n => g.Y(l, n) + g.InnerShift(l, n) + g.Model.NodeHeight[n]);
		var shifts = layouts.Select(l => l.VDir == BKVDirection.Down
			? Top(layouts[smallest]) - Top(l)
			: Bottom(layouts[smallest]) - Bottom(l)).ToList();
		var spread = 0;
		foreach (var n in nodes)
		{
			var places = layouts.Select((l, i) => g.Y(l, n) + g.InnerShift(l, n) + shifts[i]).Order().ToList();
			g.Model.NodeY[n].Should().Be((places[1] + places[2]) / 2.0);
			g.InnerShift(placer.Balanced, n).Should().Be(0);
			spread += places[0] != places[3] ? 1 : 0;
		}

		spread.Should().BeGreaterThan(0);

		placer.Balanced.VDir.Should().Be(BKVDirection.None);
		placer.Balanced.HDir.Should().Be(BKHDirection.None);
	}

	[VerifyTest]
	public void WithoutTheBalancedLayoutTheSmallestLayoutThatKeepsTheOrderIsChosen()
	{
		var (g, nodes) = FiveNodes();
		g.Model.SetGraphFixedAlignment(g.Root, FixedAlignment.None);
		g.Model.SetFavorStraightEdges(g.Root, true);

		g.Placer.Process(g.Model, g.Root);

		var layouts = Enumerable.Range(0, 4).Select(g.Placer.Layout).ToList();
		var sizes = layouts.Select(l => l.LayoutSize()).ToList();
		var chosen = layouts[sizes.IndexOf(sizes.Min())];
		ReferenceEquals(g.Placer.Chosen, chosen).Should().BeTrue();
		foreach (var n in nodes)
			g.Model.NodeY[n].Should().Be(g.Y(chosen, n) + g.InnerShift(chosen, n));

		// Without favorStraightEdges, NONE asks for the balanced layout.
		g.Model.SetFavorStraightEdges(g.Root, false);
		g.Placer.Process(g.Model, g.Root);
		ReferenceEquals(g.Placer.Chosen, g.Placer.Balanced).Should().BeTrue();
	}

	[VerifyTest]
	public void AFixedAlignmentPlacesTheNodesByItsOneLayout()
	{
		var (g, nodes) = FiveNodes();
		g.Model.SetGraphFixedAlignment(g.Root, FixedAlignment.LeftUp);

		g.Placer.Process(g.Model, g.Root);

		g.Placer.LayoutCount.Should().Be(1);
		var layout = g.Placer.Layout(0);
		layout.VDir.Should().Be(BKVDirection.Up);
		layout.HDir.Should().Be(BKHDirection.Left);
		ReferenceEquals(g.Placer.Chosen, layout).Should().BeTrue();
		foreach (var n in nodes)
			g.Model.NodeY[n].Should().Be(g.Y(layout, n) + g.InnerShift(layout, n));
	}

	[VerifyTest]
	public void WhenNoLayoutKeepsTheOrderTheFirstIsChosen()
	{
		// With no spacing, the second node's top is the first one's bottom, which the order check does not take.
		var g = new Graph(1);
		g.Model.SetSpacing(g.Root, SpacingOption.NodeNode, 0);
		g.Model.SetGraphFixedAlignment(g.Root, FixedAlignment.Balanced);
		var a = g.Node(0, 10);
		var b = g.Node(0, 10);

		g.Placer.Process(g.Model, g.Root);

		var first = g.Placer.Layout(0);
		ReferenceEquals(g.Placer.Chosen, first).Should().BeTrue();
		(g.Model.NodeY[b] - g.Model.NodeY[a]).Should().Be(10);
		g.Model.NodeY[a].Should().Be(g.Y(first, a) + g.InnerShift(first, a));
	}

	[VerifyTest]
	public void PlacingTwiceOnOneScratchGivesTheSameLayouts()
	{
		var g = new Graph(3);
		var a = g.Node(0, 20);
		var b = g.Node(1, 40);
		var c = g.Node(1, 15);
		var d = g.Node(2, 20);
		g.Connect(a, 10, b, 30);
		g.Connect(a, 12, c, 3);
		g.Connect(b, 30, d, 10);
		g.Connect(c, 7, d, 15);

		g.Placer.PlaceLayouts(g.Model, g.Root, FixedAlignment.Balanced);
		var first = Enumerable.Range(0, 4).Select(i => (g.Placer.Layout(i).LayoutSize(), g.Y(g.Placer.Layout(i), d))).ToList();
		g.Placer.PlaceLayouts(g.Model, g.Root, FixedAlignment.Balanced);
		var second = Enumerable.Range(0, 4).Select(i => (g.Placer.Layout(i).LayoutSize(), g.Y(g.Placer.Layout(i), d))).ToList();

		VerifyEquivalent(second, first);
	}
}
