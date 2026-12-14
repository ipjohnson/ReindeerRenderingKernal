using SplashTheMusical.Common;
using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// <see cref="OrthogonalRoutingGenerator"/> with <see cref="HyperEdgeSegments"/>, <see cref="HyperEdgeCycleDetector"/>,
/// <see cref="HyperEdgeSegmentSplitter"/> and <see cref="WestToEastRoutingStrategy"/>, on small layer gaps whose
/// segments, dependencies, slots and bend points are worked out by hand from ELK's classes.
/// </summary>
public sealed class OrthogonalRoutingTests
{
	private const double StartPos = 10;
	private const double Spacing = 20;

	/// <summary>A graph of two layers, the left one before the right one.</summary>
	private sealed class Gap
	{
		public readonly RrkScratch Scratch = new();
		public readonly OrthogonalRoutingGenerator Generator;
		public readonly int Graph;
		public readonly int Left;
		public readonly int Right;

		public Gap()
		{
			Generator = new OrthogonalRoutingGenerator(Scratch);
			Generator.Configure(RoutingDirection.WestToEast, Spacing);
			var model = Model;
			model.Reset();
			Graph = model.AddGraph(-1);
			Left = model.AddLayer(Graph);
			model.Lists.Add(model.Layers(Graph), Left);
			Right = model.AddLayer(Graph);
			model.Lists.Add(model.Layers(Graph), Right);
		}

		public RrkModel Model => Scratch.Model;

		public int Node(int layer, double y)
		{
			var node = Model.AddNode(Graph);
			Model.NodeY[node] = y;
			Model.SetLayer(node, layer);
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

		/// <summary>An edge from a new east port of <paramref name="source"/> to a new west port of <paramref name="target"/>.</summary>
		public int Link(int source, double sourceY, int target, double targetY) =>
			Edge(Port(source, PortSide.East, sourceY), Port(target, PortSide.West, targetY));

		public int Route(JavaRandom random) => Generator.RouteEdges(Model, Left, Right, random, StartPos);

		public (double X, double Y)[] Bends(int edge)
		{
			var bends = Model.BendPoints(edge);
			return [.. Enumerable.Range(0, Model.Lists.Count(bends)).Select(i => Model.Lists.Get(bends, i)).Select(p => (Model.PointX[p], Model.PointY[p]))];
		}
	}

	[VerifyTest]
	public void AStraightEdgeTakesNoSlotAndGetsNoBends()
	{
		var gap = new Gap();
		var a = gap.Node(gap.Left, 5);
		var b = gap.Node(gap.Right, 0);
		var edge = gap.Link(a, 10, b, 15);

		gap.Route(new JavaRandom(1)).Should().Be(0);
		gap.Bends(edge).Should().BeEmpty();
		gap.Generator.Segments.SegmentCount.Should().Be(1);
	}

	[VerifyTest]
	public void AGapWithoutLayersHasNoSegments()
	{
		var gap = new Gap();
		gap.Generator.RouteEdges(gap.Model, -1, -1, new JavaRandom(1), StartPos).Should().Be(0);
		gap.Generator.Segments.SegmentCount.Should().Be(0);
	}

	/// <summary>
	/// The segment from 10 to 50 crosses the one from 0 to 40 when it lies right of it, which costs 32, so a regular
	/// dependency of weight 32 puts it left, in slot 0.
	/// </summary>
	[VerifyTest]
	public void ASegmentGoesWhereItCrossesNoOther()
	{
		var gap = new Gap();
		var a = gap.Node(gap.Left, 0);
		var b = gap.Node(gap.Right, 0);
		var first = gap.Link(a, 0, b, 40);
		var second = gap.Link(a, 10, b, 50);

		gap.Route(new JavaRandom(1)).Should().Be(2);
		VerifyEquivalent(gap.Bends(first), new[] { (30.0, 0.0), (30.0, 40.0) });
		VerifyEquivalent(gap.Bends(second), new[] { (10.0, 10.0), (10.0, 50.0) });
		var segments = gap.Generator.Segments;
		segments.DependencyCount.Should().Be(1);
		segments.DependencyWeight(0).Should().Be(32);
		segments.IsCritical(0).Should().BeFalse();
		gap.Generator.CycleDetector.Choices.Should().Be(0);
	}

	/// <summary>
	/// Two segments that cross once in either order make two dependencies of weight 0. Both are sinks, the first marked
	/// higher, so its dependency is removed and the second segment takes slot 0, as ELK routes the two edges out of the
	/// start state of <c>state/docs-stateDiagram-022</c>, whose crammed port list holds them in this order.
	/// </summary>
	[VerifyTest]
	public void ATwoCycleOfRegularDependenciesKeepsTheSecondSegmentLeft()
	{
		var gap = new Gap();
		var start = gap.Node(gap.Left, 150);
		var left = gap.Node(gap.Right, 0);
		var right = gap.Node(gap.Right, 200);
		var first = gap.Link(start, 19, left, 80);
		var second = gap.Link(start, 17, right, 56);

		gap.Route(new JavaRandom(1)).Should().Be(2);
		VerifyEquivalent(gap.Bends(first), new[] { (30.0, 169.0), (30.0, 80.0) });
		VerifyEquivalent(gap.Bends(second), new[] { (10.0, 167.0), (10.0, 256.0) });
		var segments = gap.Generator.Segments;
		segments.DependencyCount.Should().Be(2);
		segments.DependencySource(0).Should().Be(-1, "the dependency of weight 0 from the first segment is removed");
		segments.DependencySource(1).Should().Be(1);
		segments.DependencyTarget(1).Should().Be(0);
	}

	/// <summary>
	/// Two segments that end where the other starts depend on each other critically. The cycle detector draws one of
	/// the two, which is marked first, so the other's dependency points back and the other is split: at 50, the centre
	/// of the free area from 20 to 80 between the coordinates 0 and 100, less the critical threshold of 0.2 times 100.
	/// The split segment, its cause and its partner take slots 0, 1 and 2.
	/// </summary>
	[VerifyTest]
	[Row(1)]
	[Row(12345)]
	public void ACriticalCycleSplitsTheSegmentTheDrawLeaves(int seed)
	{
		var gap = new Gap();
		var e = gap.Node(gap.Left, 0);
		var f = gap.Node(gap.Left, 100);
		var g = gap.Node(gap.Right, 0);
		var h = gap.Node(gap.Right, 100);
		var eh = gap.Link(e, 0, h, 0);
		var fg = gap.Link(f, 0, g, 0);

		var drawsFirst = new JavaRandom(seed).NextIntBounded(2);
		gap.Route(new JavaRandom(seed)).Should().Be(3);
		gap.Generator.CycleDetector.Choices.Should().Be(1);
		gap.Generator.CriticalConflictThreshold.Should().Be(20);
		var (split, other, from, to) = drawsFirst == 1 ? (fg, eh, 100.0, 0.0) : (eh, fg, 0.0, 100.0);
		VerifyEquivalent(gap.Bends(split), new[] { (10.0, from), (10.0, 50.0), (50.0, 50.0), (50.0, to) });
		VerifyEquivalent(gap.Bends(other), new[] { (30.0, to), (30.0, from) });
		var segments = gap.Generator.Segments;
		var list = gap.Generator.EdgeSegments;
		segments.Lists.Count(list).Should().Be(3);
		var partner = segments.Lists.Get(list, 2);
		segments.IsDummy(partner).Should().BeTrue();
		segments.RoutingSlot(partner).Should().Be(2);
		segments.ValueAt(segments.IncomingCoordinates(partner), 0).Should().Be(50);
	}

	[VerifyTest]
	public void BothDrawsOfTheCriticalCycleAreTested()
	{
		VerifyEquivalent(new[] { 1, 12345 }.Select(seed => new JavaRandom(seed).NextIntBounded(2)).ToHashSet(), new HashSet<int> { 0, 1 });
	}

	/// <summary>
	/// A segment of west ports alone, an edge between two nodes of the right layer, has no incoming coordinate. A
	/// conflict and two crossings put the left layer's segment before it, and as a rightward target it takes the last
	/// slot.
	/// </summary>
	[VerifyTest]
	public void ASegmentOfWestPortsAloneGoesRight()
	{
		var gap = new Gap();
		var a = gap.Node(gap.Left, 0);
		var r1 = gap.Node(gap.Right, 0);
		var r2 = gap.Node(gap.Right, 50);
		var r3 = gap.Node(gap.Right, 100);
		var across = gap.Link(a, 25, r2, 10);
		var back = gap.Edge(gap.Port(r1, PortSide.West, 20), gap.Port(r3, PortSide.West, -60));

		gap.Route(new JavaRandom(1)).Should().Be(2);
		VerifyEquivalent(gap.Bends(across), new[] { (10.0, 25.0), (10.0, 60.0) });
		VerifyEquivalent(gap.Bends(back), new[] { (30.0, 20.0), (30.0, 40.0) });
		var segments = gap.Generator.Segments;
		segments.DependencyCount.Should().Be(1);
		segments.DependencyWeight(0).Should().Be(33);
		segments.Lists.Count(segments.IncomingCoordinates(1)).Should().Be(0);
	}

	/// <summary>A port with two edges makes one segment of three ports, whose two edges share its slot.</summary>
	[VerifyTest]
	public void APortWithTwoEdgesIsOneSegment()
	{
		var gap = new Gap();
		var a = gap.Node(gap.Left, 0);
		var b = gap.Node(gap.Right, 0);
		var c = gap.Node(gap.Right, 100);
		var port = gap.Port(a, PortSide.East, 0);
		var up = gap.Edge(port, gap.Port(b, PortSide.West, 40));
		var down = gap.Edge(port, gap.Port(c, PortSide.West, -40));

		gap.Route(new JavaRandom(1)).Should().Be(1);
		var segments = gap.Generator.Segments;
		segments.SegmentCount.Should().Be(1);
		segments.RepresentsHyperedge(0).Should().BeTrue("the source at 0 and the targets at 40 and 60 are three coordinates");
		segments.Lists.Count(segments.Ports(0)).Should().Be(3);
		VerifyEquivalent(gap.Bends(up), new[] { (10.0, 0.0), (10.0, 40.0) });
		VerifyEquivalent(gap.Bends(down), new[] { (10.0, 0.0), (10.0, 60.0) });
	}

	[VerifyTest]
	public void ACoordinateEqualToOneInTheListIsNotAddedTwice()
	{
		var gap = new Gap();
		var a = gap.Node(gap.Left, 0);
		var b = gap.Node(gap.Right, 0);
		var c = gap.Node(gap.Right, 100);
		var port = gap.Port(a, PortSide.East, 0);
		gap.Edge(port, gap.Port(b, PortSide.West, 40));
		gap.Edge(port, gap.Port(c, PortSide.West, -60));

		gap.Route(new JavaRandom(1)).Should().Be(1);
		var segments = gap.Generator.Segments;
		segments.Lists.Count(segments.OutgoingCoordinates(0)).Should().Be(1);
		segments.RepresentsHyperedge(0).Should().BeFalse();
	}

	[VerifyTest]
	public void ASecondRouteOnTheSameGeneratorGivesTheSameBends()
	{
		var gap = new Gap();
		var e = gap.Node(gap.Left, 0);
		var f = gap.Node(gap.Left, 100);
		var g = gap.Node(gap.Right, 0);
		var h = gap.Node(gap.Right, 100);
		var eh = gap.Link(e, 0, h, 0);
		var fg = gap.Link(f, 0, g, 0);
		gap.Route(new JavaRandom(1));
		var first = (gap.Bends(eh), gap.Bends(fg));
		gap.Model.Lists.Clear(gap.Model.BendPoints(eh));
		gap.Model.Lists.Clear(gap.Model.BendPoints(fg));

		gap.Route(new JavaRandom(1));
		VerifyEquivalent(gap.Bends(eh), first.Item1);
		VerifyEquivalent(gap.Bends(fg), first.Item2);
	}
}
