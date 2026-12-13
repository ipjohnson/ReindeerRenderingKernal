using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

public sealed class RrkModelTests
{
	private static int[] Items(RrkModel model, int list) =>
		[.. Enumerable.Range(0, model.Lists.Count(list)).Select(index => model.Lists.Get(list, index))];

	[VerifyTest]
	public void ANodeKeepsItsPortsInTheOrderTheyWereSetAndAMovedPortLeavesItsOldNode()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var a = model.AddNode(graph);
		var b = model.AddNode(graph);
		var ports = Enumerable.Range(0, 5).Select(_ => model.AddPort()).ToArray();
		foreach (var port in ports)
			model.SetNode(port, a);

		model.SetNode(ports[1], b);
		model.SetNode(ports[3], b);

		Items(model, model.Ports(a)).Should().Equal([ports[0], ports[2], ports[4]]);
		Items(model, model.Ports(b)).Should().Equal([ports[1], ports[3]]);
		model.PortNode(ports[3]).Should().Be(b);
		model.PortIndex(ports[3]).Should().Be(1);
		model.SetNode(ports[0], -1);
		model.PortIndex(ports[0]).Should().Be(-1);
		Items(model, model.Ports(a)).Should().Equal([ports[2], ports[4]]);
	}

	[VerifyTest]
	public void ANodeMovesBetweenLayersAtTheEndOrAtAnIndex()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var first = model.AddLayer(graph);
		var second = model.AddLayer(graph);
		model.Lists.Add(model.Layers(graph), first);
		model.Lists.Add(model.Layers(graph), second);
		var nodes = Enumerable.Range(0, 4).Select(_ => model.AddNode(graph)).ToArray();
		model.SetLayer(nodes[0], first);
		model.SetLayer(nodes[1], first);
		model.SetLayer(nodes[2], second);

		model.SetLayerAt(nodes[3], 0, first);
		model.SetLayerAt(nodes[1], 1, second);

		Items(model, model.LayerNodes(first)).Should().Equal([nodes[3], nodes[0]]);
		Items(model, model.LayerNodes(second)).Should().Equal([nodes[2], nodes[1]]);
		model.Layer(nodes[1]).Should().Be(second);
		model.NodeIndex(nodes[1]).Should().Be(1);
		model.LayerIndex(second).Should().Be(1);
		model.LayerGraph(second).Should().Be(graph);
		Throws<ArgumentOutOfRangeException>(() => model.SetLayerAt(nodes[0], 3, second));
		model.SetLayer(nodes[0], -1);
		model.NodeIndex(nodes[0]).Should().Be(-1);
		Items(model, model.LayerNodes(first)).Should().Equal([nodes[3]]);
		model.SetGraph(nodes[3], -1);
		model.NodeGraph(nodes[3]).Should().Be(graph);
	}

	[VerifyTest]
	public void AnEdgeIsInItsPortsListsAndMovesBetweenThem()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		var a = model.AddNode(graph);
		var b = model.AddNode(graph);
		var c = model.AddNode(graph);
		var (pa, pb, pc) = (model.AddPort(), model.AddPort(), model.AddPort());
		model.SetNode(pa, a);
		model.SetNode(pb, b);
		model.SetNode(pc, c);
		var first = model.AddEdge();
		var second = model.AddEdge();
		model.SetSource(first, pa);
		model.SetTarget(first, pb);
		model.SetSource(second, pa);
		model.SetTarget(second, pb);

		model.SetTargetAndInsertAtIndex(second, pb, 0);

		Items(model, model.Outgoing(pa)).Should().Equal([first, second]);
		Items(model, model.Incoming(pb)).Should().Equal([second, first]);
		model.Degree(pa).Should().Be(2);
		model.NetFlow(pb).Should().Be(2);
		model.OtherNode(first, b).Should().Be(a);
		Throws<ArgumentException>(() => model.OtherNode(first, c));
		model.IsSelfLoop(first).Should().BeFalse();
		model.SetTarget(first, pa);
		model.IsSelfLoop(first).Should().BeTrue();
		Items(model, model.Incoming(pb)).Should().Equal([second]);
		model.SetSource(second, -1);
		Items(model, model.Outgoing(pa)).Should().Equal([first]);
		model.IsSelfLoop(second).Should().BeFalse();
	}

	[VerifyTest]
	[Row(1, 3.0, 0.0)]
	[Row(2, 6.0, 2.0)]
	[Row(3, 3.0, 4.0)]
	[Row(4, 0.0, 2.0)]
	public void ASideSetsTheAnchorUnlessOneWasGiven(int sideValue, double x, double y)
	{
		var side = (PortSide)sideValue;
		var model = new RrkModel();
		var port = model.AddPort();
		var given = model.AddPort();
		foreach (var each in new[] { port, given })
		{
			model.PortWidth[each] = 6;
			model.PortHeight[each] = 4;
		}

		model.PortAnchorX[given] = 1;
		model.SetExplicitlySuppliedPortAnchor(given, true);
		model.SetSide(port, side);
		model.SetSide(given, side);

		model.Side(port).Should().Be(side);
		(model.PortAnchorX[port], model.PortAnchorY[port]).Should().Be((x, y));
		(model.PortAnchorX[given], model.PortAnchorY[given]).Should().Be((1.0, 0.0));
		model.IsConnectedToExternalNodes(port).Should().BeTrue();
	}

	[VerifyTest]
	public void ANestedGraphAndItsParentNodePointAtEachOther()
	{
		var model = new RrkModel();
		var root = model.AddGraph(-1);
		var container = model.AddNode(root);
		var nested = model.AddGraph(container);
		var child = model.AddNode(nested);

		model.NestedGraph(container).Should().Be(nested);
		model.ParentNode(nested).Should().Be(container);
		model.ParentNode(root).Should().Be(-1);
		model.NestedGraph(child).Should().Be(-1);
		model.NodeGraph(child).Should().Be(nested);
		model.TypeOf(child).Should().Be(NodeType.Normal);
		model.SetType(child, NodeType.ExternalPort);
		model.TypeOf(child).Should().Be(NodeType.ExternalPort);
	}

	/// <summary>Each kind's arrays grow past their first length with the values kept, and a reset run of the same size keeps every array.</summary>
	[VerifyTest]
	public void TheArraysGrowWithTheirValuesAndAResetRunOfTheSameSizeKeepsThem()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		void Fill()
		{
			model.Reset();
			for (var graph = 0; graph < 20; graph++)
				model.SetSpacing(model.AddGraph(-1), SpacingOption.EdgeEdge, graph);
			for (var i = 0; i < 40; i++)
			{
				var node = model.AddNode(i % 20);
				model.NodeWidth[node] = i;
				model.NodeMargin[node * 4 + RrkModel.Right] = i;
				var port = model.AddPort();
				model.SetNode(port, node);
				var edge = model.AddEdge();
				model.SetSource(edge, port);
				var label = model.AddLabel();
				model.LabelHeight[label] = i;
				model.Lists.Add(model.EdgeLabels(edge), label);
				model.Lists.Add(model.BendPoints(edge), model.AddPoint(i, -i));
				model.AddLayer(i % 20);
			}
		}

		Fill();
		var arrays = new object[] { model.NodeWidth, model.NodeMargin, model.PortAnchorY, model.LabelHeight, model.PointY, model.GraphSpacing, model.LayerWidth, model.Lists.Items };
		Fill();

		model.NodeCount.Should().Be(40);
		model.PortCount.Should().Be(40);
		model.EdgeCount.Should().Be(40);
		model.LabelCount.Should().Be(40);
		model.PointCount.Should().Be(40);
		model.LayerCount.Should().Be(40);
		model.GraphCount.Should().Be(20);
		model.NodeWidth[39].Should().Be(39);
		model.NodeMargin[39 * 4 + RrkModel.Right].Should().Be(39);
		model.NodeMargin[39 * 4 + RrkModel.Left].Should().Be(0);
		model.Spacing(19, SpacingOption.EdgeEdge).Should().Be(19);
		model.Spacing(19, SpacingOption.NodeNode).Should().Be(20);
		model.PointY[model.Lists.Get(model.BendPoints(39), 0)].Should().Be(-39);
		Items(model, model.Ports(39)).Should().Equal([39]);
		Items(model, model.Outgoing(39)).Should().Equal([39]);
		var again = new object[] { model.NodeWidth, model.NodeMargin, model.PortAnchorY, model.LabelHeight, model.PointY, model.GraphSpacing, model.LayerWidth, model.Lists.Items };
		again.Zip(arrays).All(pair => ReferenceEquals(pair.First, pair.Second)).Should().BeTrue();
	}

	[VerifyTest]
	public void ABaseValueScalesEveryOptionTheGraphDoesNotSetAsElkMultipliesIt()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		model.SetSpacing(graph, SpacingOption.NodeNode, 50);
		model.SetSpacing(graph, SpacingOption.EdgeEdge, 20);
		model.SetSpacing(graph, SpacingOption.EdgeNodeBetweenLayers, 30);

		LayeredSpacings.ApplyBaseValue(model, graph, 24);

		Enumerable.Range(0, RrkModel.SpacingOptions).Select(option => model.Spacing(graph, (SpacingOption)option)).ToArray().Should().Equal(
			[50, 24, 20, 2.4000000000000004, 12, 0, 6, 1.2000000000000002, 1.2000000000000002, 12, 12, 12, 30, 24]);
	}

	[VerifyTest]
	[Row(20.0, false)]
	[Row(20.00009, false)]
	[Row(19.9999, false)]
	[Row(20.001, true)]
	public void ABaseValueWithinElksEpsilonOfTheDefaultSetsNothing(double baseValue, bool sets)
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);

		LayeredSpacings.ApplyBaseValue(model, graph, baseValue);

		model.HasSpacing(graph, SpacingOption.LabelPortVertical).Should().Be(sets);
		model.Spacing(graph, SpacingOption.EdgeEdge).Should().Be(sets ? 0.5 * baseValue : 10);
	}

	[VerifyTest]
	public void PrepareRaisesEdgeEdgeToTwo()
	{
		var model = new RrkModel();
		var small = model.AddGraph(-1);
		var large = model.AddGraph(-1);
		LayeredSpacings.ApplyBaseValue(model, small, 2);

		model.NodeTypeSpacings.Prepare(small);
		model.NodeTypeSpacings.Prepare(large);

		model.Spacing(small, SpacingOption.EdgeEdge).Should().Be(2);
		model.Spacing(small, SpacingOption.EdgeNode).Should().Be(1);
		model.Spacing(large, SpacingOption.EdgeEdge).Should().Be(10);
	}

	/// <summary>
	/// The options of Spacings between the four node types mermaid's options make, on a graph of base 40, where each
	/// option has a value of its own: vertical within a layer and horizontal between layers.
	/// </summary>
	[VerifyTest]
	public void SpacingsGivesEachPairOfMermaidsNodeTypesItsOption()
	{
		var model = new RrkModel();
		var graph = model.AddGraph(-1);
		for (var option = 0; option < RrkModel.SpacingOptions; option++)
			model.SetSpacing(graph, (SpacingOption)option, 100 + option);
		NodeType[] types = [NodeType.Normal, NodeType.LongEdge, NodeType.ExternalPort, NodeType.Label];
		SpacingOption[,] vertical =
		{
			{ SpacingOption.NodeNode, SpacingOption.EdgeNode, SpacingOption.EdgeNode, SpacingOption.NodeNode },
			{ SpacingOption.EdgeNode, SpacingOption.EdgeEdge, SpacingOption.EdgeEdge, SpacingOption.EdgeNode },
			{ SpacingOption.EdgeNode, SpacingOption.EdgeEdge, SpacingOption.PortPort, SpacingOption.LabelPortVertical },
			{ SpacingOption.NodeNode, SpacingOption.EdgeNode, SpacingOption.LabelPortVertical, SpacingOption.EdgeEdge },
		};
		SpacingOption?[,] horizontal =
		{
			{ SpacingOption.NodeNodeBetweenLayers, SpacingOption.EdgeNodeBetweenLayers, null, SpacingOption.NodeNodeBetweenLayers },
			{ SpacingOption.EdgeNodeBetweenLayers, SpacingOption.EdgeEdgeBetweenLayers, null, SpacingOption.EdgeNodeBetweenLayers },
			{ null, null, null, SpacingOption.LabelPortHorizontal },
			{ SpacingOption.NodeNodeBetweenLayers, SpacingOption.EdgeNodeBetweenLayers, SpacingOption.LabelPortHorizontal, SpacingOption.EdgeEdge },
		};

		for (var i = 0; i < types.Length; i++)
		{
			for (var j = 0; j < types.Length; j++)
			{
				model.NodeTypeSpacings.VerticalSpacingOfTypes(graph, types[i], types[j]).Should().Be(100.0 + (int)vertical[i, j], $"{types[i]} {types[j]}");
				if (horizontal[i, j] is { } option)
				{
					model.NodeTypeSpacings.HorizontalSpacingOfTypes(graph, types[i], types[j]).Should().Be(100.0 + (int)option, $"{types[i]} {types[j]}");
				}
				else
				{
					var (first, second) = (types[i], types[j]);
					Throws<InvalidOperationException>(() => model.NodeTypeSpacings.HorizontalSpacingOfTypes(graph, first, second));
				}
			}
		}
	}

	[VerifyTest]
	public void TheSpacingOfTwoNodesIsTheLargerOfTheirGraphs()
	{
		var model = new RrkModel();
		var narrow = model.AddGraph(-1);
		var wide = model.AddGraph(-1);
		LayeredSpacings.ApplyBaseValue(model, narrow, 24);
		LayeredSpacings.ApplyBaseValue(model, wide, 40);
		var a = model.AddNode(narrow);
		var b = model.AddNode(wide);
		var c = model.AddNode(narrow);
		model.SetType(c, NodeType.LongEdge);

		model.NodeTypeSpacings.VerticalSpacing(a, b).Should().Be(40);
		model.NodeTypeSpacings.VerticalSpacing(c, a).Should().Be(12);
		model.NodeTypeSpacings.HorizontalSpacing(b, a).Should().Be(40);
		model.NodeTypeSpacings.HorizontalSpacing(c, b).Should().Be(20);
	}
}
