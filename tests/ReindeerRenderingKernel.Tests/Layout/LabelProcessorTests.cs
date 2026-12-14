using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// The new engine's centre label processors on hand-built layered graphs: <see cref="LabelDummySwitcher"/>,
/// <see cref="LabelSideSelector"/> with <see cref="EndLabelPreprocessor.GatherLabels"/>, and
/// <see cref="LabelDummyRemover"/>, with an edge-label spacing of 2 and a label-label spacing of 3.
/// </summary>
public sealed class LabelProcessorTests
{
	private sealed class Graph
	{
		public readonly RrkModel Model = new();
		public readonly int Root;
		public readonly List<int> Layers = [];

		public Graph(int layers, Direction direction = Direction.Right)
		{
			Model.Reset();
			Root = Model.AddGraph(-1);
			Model.SetGraphDirection(Root, direction);
			Model.SetSpacing(Root, SpacingOption.EdgeLabel, 2);
			Model.SetSpacing(Root, SpacingOption.LabelLabel, 3);
			for (var l = 0; l < layers; l++)
			{
				var layer = Model.AddLayer(Root);
				Model.Lists.Add(Model.Layers(Root), layer);
				Layers.Add(layer);
			}
		}

		public int Node(int layer, NodeType type = NodeType.Normal)
		{
			var node = Model.AddNode(Root);
			Model.SetType(node, type);
			Model.SetLayer(node, Layers[layer]);
			return node;
		}

		public int Port(int node, PortSide side)
		{
			var port = Model.AddPort();
			Model.SetSide(port, side);
			Model.SetNode(port, node);
			return port;
		}

		public int Connect(int source, int target)
		{
			var edge = Model.AddEdge();
			Model.SetSource(edge, Port(source, PortSide.East));
			Model.SetTarget(edge, Port(target, PortSide.West));
			return edge;
		}

		public int Label(double width, double height, bool inline, EdgeLabelPlacement placement = EdgeLabelPlacement.Center)
		{
			var label = Model.AddLabel();
			Model.LabelWidth[label] = width;
			Model.LabelHeight[label] = height;
			Model.SetInline(label, inline);
			Model.SetLabelPlacement(label, placement);
			return label;
		}

		/// <summary>
		/// An edge from <paramref name="source"/> to <paramref name="target"/> split by a label dummy in
		/// <paramref name="labelLayer"/> that holds the labels, and by a long-edge dummy in each layer of
		/// <paramref name="longEdgeLayers"/>, in that order along the edge. Returns the edge and the dummies in order.
		/// </summary>
		public (int Edge, List<int> Dummies) Chain(int source, int target, int labelLayer, int[] before, int[] after, params int[] labels)
		{
			var edge = Connect(source, target);
			var dummies = new List<int>();
			var last = edge;
			foreach (var layer in before)
				last = Split(last, Node(layer, NodeType.LongEdge), edge, dummies);
			var labelDummy = Node(labelLayer, NodeType.Label);
			Model.SetNodeOriginEdge(labelDummy, edge);
			Model.SetRepresentedLabels(labelDummy, Model.Lists.Create());
			foreach (var label in labels)
				Model.Lists.Add(Model.RepresentedLabels(labelDummy), label);
			last = Split(last, labelDummy, edge, dummies);
			foreach (var layer in after)
				last = Split(last, Node(layer, NodeType.LongEdge), edge, dummies);
			return (edge, dummies);
		}

		private int Split(int edge, int dummy, int origin, List<int> dummies)
		{
			Model.SetNodeOriginEdge(dummy, origin);
			Model.SetLongEdgeSource(dummy, Model.Source(origin));
			dummies.Add(dummy);
			return LongEdgeSplitter.SplitEdge(Model, edge, dummy);
		}

		public int LayerOf(int node) => Layers.IndexOf(Model.Layer(node));

		public int IndexOf(int node) => Model.NodeIndex(node);

		public int Next(int node) => Model.PortNode(Model.Target(Model.FirstOutgoingEdge(node)));
	}

	[VerifyTest]
	public void ALabelDummyMovesToTheLowerMedianLayerOfItsEdge()
	{
		var g = new Graph(6);
		var a = g.Node(0);
		var b = g.Node(5);
		var other = g.Node(2);
		var (_, dummies) = g.Chain(a, b, 1, [], [2, 3, 4]);
		var (labelDummy, first, second, third) = (dummies[0], dummies[1], dummies[2], dummies[3]);
		var (labelIndex, firstIndex) = (g.IndexOf(labelDummy), g.IndexOf(first));

		new LabelDummySwitcher().Process(g.Model, g.Root);

		// The dummies span layers 1 to 4, so the lower median is the second of four: layer 2.
		g.LayerOf(labelDummy).Should().Be(2);
		g.IndexOf(labelDummy).Should().Be(firstIndex);
		g.LayerOf(first).Should().Be(1);
		g.IndexOf(first).Should().Be(labelIndex);
		g.LayerOf(second).Should().Be(3);
		g.IndexOf(other).Should().Be(0);
		g.Next(a).Should().Be(first);
		g.Next(first).Should().Be(labelDummy);
		g.Next(labelDummy).Should().Be(second);
		g.Model.LongEdgeBeforeLabelDummy(first).Should().BeTrue();
		g.Model.LongEdgeBeforeLabelDummy(second).Should().BeFalse();
		g.Model.LongEdgeBeforeLabelDummy(third).Should().BeFalse();
		for (var l = 0; l < g.Layers.Count; l++)
			g.Model.LayerId[g.Layers[l]].Should().Be(l);
	}

	[VerifyTest]
	public void ALabelDummyAlreadyInItsMedianLayerStays()
	{
		var g = new Graph(5);
		var a = g.Node(0);
		var b = g.Node(4);
		var (_, dummies) = g.Chain(a, b, 2, [1], [3]);
		var (before, labelDummy, after) = (dummies[0], dummies[1], dummies[2]);

		new LabelDummySwitcher().Process(g.Model, g.Root);

		g.LayerOf(labelDummy).Should().Be(2);
		g.LayerOf(before).Should().Be(1);
		g.LayerOf(after).Should().Be(3);
		g.Model.LongEdgeBeforeLabelDummy(before).Should().BeTrue();
		g.Model.LongEdgeBeforeLabelDummy(after).Should().BeFalse();
	}

	[VerifyTest]
	public void ALabelDummyWithoutAnIncomingEdgeFails()
	{
		var g = new Graph(2);
		g.Node(0, NodeType.Label);

		Throws<InvalidOperationException>(() => new LabelDummySwitcher().Process(g.Model, g.Root));
	}

	[VerifyTest]
	public void ALoneLabelDummyAtTheTopOfARunAtTheTopOfItsLayerGoesAbove()
	{
		var g = new Graph(3);
		var a = g.Node(0);
		var b = g.Node(2);
		var label = g.Label(30, 10, false);
		var (edge, dummies) = g.Chain(a, b, 1, [], [], label);
		g.Model.EdgeThickness[edge] = 3;
		g.Model.NodeHeight[dummies[0]] = 15;
		g.Node(1);

		new LabelSideSelector().Process(g.Model, g.Root);

		g.Model.NodeLabelSide(dummies[0]).Should().Be(LabelSide.Above);
		foreach (var port in Ports(g.Model, dummies[0]))
			g.Model.PortY[port].Should().Be(13);
	}

	[VerifyTest]
	public void ALoneLabelDummyAtTheBottomOfARunAtTheBottomOfItsLayerGoesBelow()
	{
		var g = new Graph(3);
		var a = g.Node(0);
		var b = g.Node(2);
		g.Node(1);
		var (_, dummies) = g.Chain(a, b, 1, [], [], g.Label(30, 10, false));
		g.Model.NodeHeight[dummies[0]] = 15;
		g.Model.EdgeThickness[g.Model.NodeOriginEdge(dummies[0])] = 1;
		foreach (var port in Ports(g.Model, dummies[0]))
			g.Model.PortY[port] = 0;

		g.Model.SetGraphEdgeLabelSideSelection(g.Root, EdgeLabelSideSelection.SmartUp);
		new LabelSideSelector().Process(g.Model, g.Root);

		g.Model.NodeLabelSide(dummies[0]).Should().Be(LabelSide.Below);
		foreach (var port in Ports(g.Model, dummies[0]))
			g.Model.PortY[port].Should().Be(0);
	}

	[VerifyTest]
	public void ALabelDummyAloneInItsLayerTakesTheDefaultSide()
	{
		var g = new Graph(3);
		var (_, dummies) = g.Chain(g.Node(0), g.Node(2), 1, [], [], g.Label(30, 10, false));

		new LabelSideSelector().Process(g.Model, g.Root);
		g.Model.NodeLabelSide(dummies[0]).Should().Be(LabelSide.Below);

		g.Model.SetGraphEdgeLabelSideSelection(g.Root, EdgeLabelSideSelection.SmartUp);
		new LabelSideSelector().Process(g.Model, g.Root);
		g.Model.NodeLabelSide(dummies[0]).Should().Be(LabelSide.Above);
	}

	[VerifyTest]
	public void OfARunOfTwoDummiesTheFirstGoesAboveAndTheSecondBelow()
	{
		var g = new Graph(3);
		g.Node(1);
		var (_, upper) = g.Chain(g.Node(0), g.Node(2), 1, [], [], g.Label(30, 10, false));
		var (_, lower) = g.Chain(g.Node(0), g.Node(2), 1, [], [], g.Label(30, 10, false));
		g.Node(1);

		new LabelSideSelector().Process(g.Model, g.Root);

		g.Model.NodeLabelSide(upper[0]).Should().Be(LabelSide.Above);
		g.Model.NodeLabelSide(lower[0]).Should().Be(LabelSide.Below);
	}

	[VerifyTest]
	public void TwoLabelDummiesOfOneLoopInALongerRunGoAboveAndBelow()
	{
		var g = new Graph(3);
		var a = g.Node(0);
		var b = g.Node(2);
		var c = g.Node(0);
		g.Node(1);
		var (_, first) = g.Chain(a, b, 1, [], [], g.Label(30, 10, false));
		var (_, second) = g.Chain(a, b, 1, [], [], g.Label(30, 10, false));
		var (_, third) = g.Chain(c, b, 1, [], [], g.Label(30, 10, false));
		g.Node(1);
		var aPort = g.Model.Lists.Get(g.Model.Ports(a), 0);
		var bPort = g.Model.Lists.Get(g.Model.Ports(b), 0);
		foreach (var dummy in new[] { first[0], second[0] })
		{
			g.Model.SetLongEdgeSource(dummy, aPort);
			g.Model.SetLongEdgeTarget(dummy, bPort);
		}

		g.Model.SetLongEdgeSource(third[0], g.Model.Lists.Get(g.Model.Ports(c), 0));
		g.Model.SetLongEdgeTarget(third[0], bPort);

		new LabelSideSelector().Process(g.Model, g.Root);

		g.Model.NodeLabelSide(first[0]).Should().Be(LabelSide.Above);
		g.Model.NodeLabelSide(second[0]).Should().Be(LabelSide.Below);
		g.Model.NodeLabelSide(third[0]).Should().Be(LabelSide.Below);
	}

	[VerifyTest]
	public void AnInlineLabelDummyTakesInlineAndShrinksByTheSpacingAndTheEdge()
	{
		var g = new Graph(3);
		var (edge, dummies) = g.Chain(g.Node(0), g.Node(2), 1, [], [], g.Label(30, 10, true));
		g.Model.EdgeThickness[edge] = 1;
		g.Model.NodeHeight[dummies[0]] = 13.5;
		g.Node(1);

		new LabelSideSelector().Process(g.Model, g.Root);

		g.Model.NodeLabelSide(dummies[0]).Should().Be(LabelSide.Inline);
		g.Model.NodeHeight[dummies[0]].Should().Be(10.5);
		// ceil(13.5 - 2 - 1) / 2
		foreach (var port in Ports(g.Model, dummies[0]))
			g.Model.PortY[port].Should().Be(5.5);
	}

	[VerifyTest]
	public void TheEndLabelsOfTwoPortsOfOneSideGoOnOppositeSides()
	{
		var g = new Graph(2);
		var a = g.Node(0);
		var b = g.Node(1);
		var c = g.Node(1);
		var upper = g.Connect(a, b);
		var lower = g.Connect(a, c);
		var into = g.Connect(b, a);
		var upperTail = g.Label(5, 5, false, EdgeLabelPlacement.Tail);
		var lowerTail = g.Label(5, 5, false, EdgeLabelPlacement.Tail);
		var lowerHead = g.Label(5, 5, false, EdgeLabelPlacement.Head);
		var intoHead = g.Label(5, 5, false, EdgeLabelPlacement.Head);
		g.Model.Lists.Add(g.Model.EdgeLabels(upper), upperTail);
		g.Model.Lists.Add(g.Model.EdgeLabels(lower), lowerTail);
		g.Model.Lists.Add(g.Model.EdgeLabels(lower), lowerHead);
		g.Model.Lists.Add(g.Model.EdgeLabels(into), intoHead);

		new LabelSideSelector().Process(g.Model, g.Root);

		// a has two east ports and one west port; c has one west port.
		g.Model.LabelSideOf(upperTail).Should().Be(LabelSide.Above);
		g.Model.LabelSideOf(lowerTail).Should().Be(LabelSide.Below);
		g.Model.LabelSideOf(intoHead).Should().Be(LabelSide.Below);
		g.Model.LabelSideOf(lowerHead).Should().Be(LabelSide.Below);
	}

	[VerifyTest]
	public void TheEndLabelsOfTwoWestPortsGoBelowThenAbove()
	{
		var g = new Graph(2);
		var a = g.Node(0);
		var b = g.Node(0);
		var c = g.Node(1);
		var upper = g.Connect(a, c);
		var lower = g.Connect(b, c);
		var upperHead = g.Label(5, 5, false, EdgeLabelPlacement.Head);
		var lowerHead = g.Label(5, 5, false, EdgeLabelPlacement.Head);
		g.Model.Lists.Add(g.Model.EdgeLabels(upper), upperHead);
		g.Model.Lists.Add(g.Model.EdgeLabels(lower), lowerHead);

		g.Model.SetGraphEdgeLabelSideSelection(g.Root, EdgeLabelSideSelection.SmartUp);
		new LabelSideSelector().Process(g.Model, g.Root);

		g.Model.LabelSideOf(upperHead).Should().Be(LabelSide.Below);
		g.Model.LabelSideOf(lowerHead).Should().Be(LabelSide.Above);
	}

	[VerifyTest]
	public void TheSimpleSelectionsGiveEveryLabelTheirSide()
	{
		var g = new Graph(3);
		var a = g.Node(0);
		var b = g.Node(2);
		var plain = g.Connect(a, b);
		var tail = g.Label(5, 5, false, EdgeLabelPlacement.Tail);
		g.Model.Lists.Add(g.Model.EdgeLabels(plain), tail);
		var (_, dummies) = g.Chain(a, b, 1, [], [], g.Label(30, 10, false));
		var reversed = g.Connect(b, a);
		g.Model.Reverse(reversed);
		var reversedTail = g.Label(5, 5, false, EdgeLabelPlacement.Tail);
		g.Model.Lists.Add(g.Model.EdgeLabels(reversed), reversedTail);

		g.Model.SetGraphEdgeLabelSideSelection(g.Root, EdgeLabelSideSelection.AlwaysUp);
		new LabelSideSelector().Process(g.Model, g.Root);
		g.Model.NodeLabelSide(dummies[0]).Should().Be(LabelSide.Above);
		g.Model.LabelSideOf(tail).Should().Be(LabelSide.Above);
		g.Model.LabelSideOf(reversedTail).Should().Be(LabelSide.Above);

		g.Model.SetGraphEdgeLabelSideSelection(g.Root, EdgeLabelSideSelection.AlwaysDown);
		new LabelSideSelector().Process(g.Model, g.Root);
		g.Model.NodeLabelSide(dummies[0]).Should().Be(LabelSide.Below);
		g.Model.LabelSideOf(tail).Should().Be(LabelSide.Below);

		g.Model.SetGraphEdgeLabelSideSelection(g.Root, EdgeLabelSideSelection.DirectionUp);
		new LabelSideSelector().Process(g.Model, g.Root);
		g.Model.NodeLabelSide(dummies[0]).Should().Be(LabelSide.Above);
		g.Model.LabelSideOf(tail).Should().Be(LabelSide.Above);
		g.Model.LabelSideOf(reversedTail).Should().Be(LabelSide.Below);

		g.Model.SetGraphEdgeLabelSideSelection(g.Root, EdgeLabelSideSelection.DirectionDown);
		new LabelSideSelector().Process(g.Model, g.Root);
		g.Model.LabelSideOf(reversedTail).Should().Be(LabelSide.Above);
	}

	[VerifyTest]
	public void GatheringFindsTheTailLabelsOfOutgoingAndTheHeadLabelsOfIncomingEdges()
	{
		var g = new Graph(2);
		var a = g.Node(0);
		var b = g.Node(1);
		var port = g.Port(a, PortSide.East);
		var lonely = g.Port(a, PortSide.East);
		var outgoing = g.Model.AddEdge();
		g.Model.SetSource(outgoing, port);
		g.Model.SetTarget(outgoing, g.Port(b, PortSide.West));
		g.Model.EdgeThickness[outgoing] = 2.5;
		var incoming = g.Model.AddEdge();
		g.Model.SetSource(incoming, g.Port(b, PortSide.East));
		g.Model.SetTarget(incoming, port);
		var tail = g.Label(5, 5, false, EdgeLabelPlacement.Tail);
		var head = g.Label(5, 5, false, EdgeLabelPlacement.Head);
		var centre = g.Label(5, 5, false);
		var incomingHead = g.Label(5, 5, false, EdgeLabelPlacement.Head);
		g.Model.Lists.Add(g.Model.EdgeLabels(outgoing), tail);
		g.Model.Lists.Add(g.Model.EdgeLabels(outgoing), head);
		g.Model.Lists.Add(g.Model.EdgeLabels(outgoing), centre);
		g.Model.Lists.Add(g.Model.EdgeLabels(incoming), incomingHead);
		g.Model.SetEndLabelEdge(incomingHead, outgoing);

		var gather = new EndLabelPreprocessor();
		gather.GatherLabels(g.Model, port).Should().BeTrue();

		// The incoming edge comes first among the port's connected edges.
		VerifyEquivalent(gather.Labels.Take(gather.LabelCount).ToList(), new List<int> { incomingHead, tail });
		g.Model.EndLabelEdge(tail).Should().Be(outgoing);
		g.Model.EndLabelEdge(incomingHead).Should().Be(outgoing);
		g.Model.PortMaxEdgeThickness[port].Should().Be(2.5);
		gather.GatherLabels(g.Model, lonely).Should().BeFalse();
		gather.LabelCount.Should().Be(0);
	}

	[VerifyTest]
	public void GatheringAtAPortWithEdgesAndNoEndLabelsLeavesItsThickness()
	{
		var g = new Graph(2);
		var edge = g.Connect(g.Node(0), g.Node(1));
		g.Model.EdgeThickness[edge] = 4;
		var port = g.Model.Source(edge);

		var gather = new EndLabelPreprocessor();
		gather.GatherLabels(g.Model, port).Should().BeTrue();

		gather.LabelCount.Should().Be(0);
		g.Model.PortMaxEdgeThickness[port].Should().Be(0);
	}

	[VerifyTest]
	public void RemovingALabelDummyStacksItsLabelsInItsBoxAndJoinsItsEdges()
	{
		var g = new Graph(3);
		var a = g.Node(0);
		var b = g.Node(2);
		var wide = g.Label(40, 10, true);
		var narrow = g.Label(20, 6, true);
		var (edge, dummies) = g.Chain(a, b, 1, [], [], wide, narrow);
		var labelDummy = dummies[0];
		g.Model.SetNodeLabelSide(labelDummy, LabelSide.Inline);
		g.Model.NodeX[labelDummy] = 100;
		g.Model.NodeY[labelDummy] = 50;
		g.Model.NodeWidth[labelDummy] = 40;
		g.Model.NodeHeight[labelDummy] = 19;

		LabelDummyRemover.Process(g.Model, g.Root);

		g.Model.LabelX[wide].Should().Be(100);
		g.Model.LabelY[wide].Should().Be(50);
		g.Model.LabelX[narrow].Should().Be(110);
		g.Model.LabelY[narrow].Should().Be(63);
		VerifyEquivalent(Items(g.Model, g.Model.EdgeLabels(edge)), new List<int> { wide, narrow });
		g.Model.PortNode(g.Model.Target(edge)).Should().Be(b);
		g.Model.Lists.Count(g.Model.BendPoints(edge)).Should().Be(0);
		g.Model.Lists.Count(g.Model.LayerNodes(g.Layers[1])).Should().Be(0);
	}

	[VerifyTest]
	public void RemovingALabelDummyBelowItsEdgeStartsItsLabelsUnderTheEdge()
	{
		var g = new Graph(3);
		var label = g.Label(30, 10, false);
		var (edge, dummies) = g.Chain(g.Node(0), g.Node(2), 1, [], [], label);
		g.Model.EdgeThickness[edge] = 2;
		g.Model.SetNodeLabelSide(dummies[0], LabelSide.Below);
		g.Model.NodeY[dummies[0]] = 50;
		g.Model.NodeWidth[dummies[0]] = 30;

		LabelDummyRemover.Process(g.Model, g.Root);

		g.Model.LabelX[label].Should().Be(0);
		g.Model.LabelY[label].Should().Be(54);
	}

	[VerifyTest]
	public void RemovingALabelDummyOfAVerticalLayoutPutsItsLabelsSideBySide()
	{
		var g = new Graph(3, Direction.Down);
		var first = g.Label(10, 8, true);
		var second = g.Label(14, 4, true);
		var (_, dummies) = g.Chain(g.Node(0), g.Node(2), 1, [], [], first, second);
		g.Model.SetNodeLabelSide(dummies[0], LabelSide.Inline);
		g.Model.NodeX[dummies[0]] = 5;
		g.Model.NodeY[dummies[0]] = 20;
		g.Model.NodeHeight[dummies[0]] = 8;

		LabelDummyRemover.Process(g.Model, g.Root);

		(g.Model.LabelX[first], g.Model.LabelY[first]).Should().Be((5.0, 20.0));
		(g.Model.LabelX[second], g.Model.LabelY[second]).Should().Be((18.0, 22.0));
	}

	[VerifyTest]
	public void RemovingALabelDummyOfAnUpwardLayoutPlacesItsLabelsBackwards()
	{
		var g = new Graph(3, Direction.Up);
		var first = g.Label(10, 8, false);
		var second = g.Label(14, 4, false);
		var (edge, dummies) = g.Chain(g.Node(0), g.Node(2), 1, [], [], first, second);
		g.Model.EdgeThickness[edge] = 1;
		g.Model.SetNodeLabelSide(dummies[0], LabelSide.Above);
		g.Model.NodeX[dummies[0]] = 5;
		g.Model.NodeY[dummies[0]] = 20;
		g.Model.NodeHeight[dummies[0]] = 11;

		LabelDummyRemover.Process(g.Model, g.Root);

		// Not inline and above the edge, so each label sits at the bottom of the space of 11 - 1 - 2.
		(g.Model.LabelX[second], g.Model.LabelY[second]).Should().Be((5.0, 24.0));
		(g.Model.LabelX[first], g.Model.LabelY[first]).Should().Be((22.0, 20.0));
	}

	private static IEnumerable<int> Ports(RrkModel model, int node) => Items(model, model.Ports(node));

	private static List<int> Items(RrkModel model, int list)
	{
		var items = new List<int>();
		for (var i = 0; i < model.Lists.Count(list); i++)
			items.Add(model.Lists.Get(list, i));
		return items;
	}
}
