using SplashTheMusical.Common;
using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// <see cref="OrthogonalEdgeRouter"/>'s places of the layers and widths of the gaps, and the routing directions of
/// <see cref="BaseRoutingDirectionStrategy"/>, on small graphs worked out by hand from ELK's classes.
/// </summary>
public sealed class OrthogonalEdgeRouterTests
{
	private const double NodeNode = 20;
	private const double EdgeEdge = 10;
	private const double EdgeNode = 10;

	private sealed class Graph
	{
		public readonly RrkScratch Scratch = new();
		public readonly int Id;

		public Graph(int layers)
		{
			var model = Model;
			model.Reset();
			Id = model.AddGraph(-1);
			model.GraphSpacing[Id * RrkModel.SpacingOptions + (int)SpacingOption.NodeNodeBetweenLayers] = NodeNode;
			model.GraphSpacing[Id * RrkModel.SpacingOptions + (int)SpacingOption.EdgeEdgeBetweenLayers] = EdgeEdge;
			model.GraphSpacing[Id * RrkModel.SpacingOptions + (int)SpacingOption.EdgeNodeBetweenLayers] = EdgeNode;
			for (var l = 0; l < layers; l++)
				model.Lists.Add(model.Layers(Id), model.AddLayer(Id));
		}

		public RrkModel Model => Scratch.Model;

		public int Layer(int index) => Model.Lists.Get(Model.Layers(Id), index);

		/// <summary>A node of the layer, as wide as the layer, at <paramref name="y"/>.</summary>
		public int Node(int layer, double width, double y)
		{
			var node = Model.AddNode(Id);
			Model.NodeWidth[node] = width;
			Model.NodeY[node] = y;
			Model.SetLayer(node, Layer(layer));
			Model.LayerWidth[Layer(layer)] = Math.Max(Model.LayerWidth[Layer(layer)], width);
			return node;
		}

		public int Port(int node, PortSide side, double x, double y)
		{
			var port = Model.AddPort();
			Model.SetNode(port, node);
			Model.SetSide(port, side);
			Model.PortX[port] = x;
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
			Edge(Port(source, PortSide.East, Model.NodeWidth[source], sourceY), Port(target, PortSide.West, 0, targetY));

		public void Route() => new OrthogonalEdgeRouter(Scratch).Process(Model, Id, new JavaRandom(1));

		public (double X, double Y)[] Bends(int edge)
		{
			var bends = Model.BendPoints(edge);
			return [.. Enumerable.Range(0, Model.Lists.Count(bends)).Select(i => Model.Lists.Get(bends, i)).Select(p => (Model.PointX[p], Model.PointY[p]))];
		}
	}

	/// <summary>
	/// The straight edge from a to b needs no slot, so the gap is the node spacing, 20. The edges from b to c and d take
	/// two slots, so their gap is 10 + 10 + 10, with the first slot 10 past b. The edge to d goes first, where it crosses
	/// nothing.
	/// </summary>
	[VerifyTest]
	public void EachGapIsAsWideAsItsSlotsAskOrTheNodeSpacing()
	{
		var graph = new Graph(3);
		var a = graph.Node(0, 30, 0);
		var b = graph.Node(1, 40, 0);
		var c = graph.Node(2, 50, 0);
		var d = graph.Node(2, 50, 100);
		graph.Link(a, 10, b, 10);
		var first = graph.Link(b, 10, c, 50);
		var second = graph.Link(b, 20, d, 10);
		graph.Route();

		var model = graph.Model;
		model.NodeX[a].Should().Be(0);
		model.NodeX[b].Should().Be(50);
		model.NodeX[c].Should().Be(120);
		model.NodeX[d].Should().Be(120);
		model.GraphWidth[graph.Id].Should().Be(170);
		VerifyEquivalent(graph.Bends(first), new[] { (110.0, 10.0), (110.0, 50.0) });
		VerifyEquivalent(graph.Bends(second), new[] { (100.0, 20.0), (100.0, 110.0) });
	}

	/// <summary>One slot between two layers is 10 + 10 wide, under the node spacing of 25, which it is raised to.</summary>
	[VerifyTest]
	public void AGapOfOneSlotBetweenTwoLayersIsAtLeastTheNodeSpacing()
	{
		var graph = new Graph(2);
		graph.Model.GraphSpacing[graph.Id * RrkModel.SpacingOptions + (int)SpacingOption.NodeNodeBetweenLayers] = 25;
		var a = graph.Node(0, 30, 0);
		var b = graph.Node(1, 30, 0);
		var edge = graph.Link(a, 10, b, 40);
		graph.Route();

		graph.Model.NodeX[b].Should().Be(55);
		VerifyEquivalent(graph.Bends(edge), new[] { (40.0, 10.0), (40.0, 40.0) });
	}

	/// <summary>
	/// Before the first layer and after the last there is no neighbour to keep the node spacing from: a gap with a slot
	/// there is its slots and one edge node spacing, and one without a slot is nothing.
	/// </summary>
	[VerifyTest]
	public void TheGapsBeforeTheFirstAndAfterTheLastLayerKeepNoNodeSpacing()
	{
		var graph = new Graph(1);
		var a = graph.Node(0, 30, 0);
		graph.Route();

		graph.Model.NodeX[a].Should().Be(0);
		graph.Model.GraphWidth[graph.Id].Should().Be(30);
	}

	/// <summary>A layer of external port dummies on the west side keeps no node spacing from its neighbour where the edges run straight.</summary>
	[VerifyTest]
	public void AnExternalPortLayerKeepsNoNodeSpacing()
	{
		var graph = new Graph(2);
		var port = graph.Node(0, 0, 0);
		graph.Model.SetType(port, NodeType.ExternalPort);
		graph.Model.SetExtPortSide(port, PortSide.West);
		var b = graph.Node(1, 30, 0);
		graph.Link(port, 10, b, 10);
		graph.Route();

		graph.Model.NodeX[b].Should().Be(0);
		graph.Model.GraphWidth[graph.Id].Should().Be(30);
	}

	/// <summary>
	/// Routed north to south, the gap of two crossing edges is the transposition of the west to east one: the segments
	/// run along x between the ports' x, and the slots give the y of the horizontal parts, counted down from the start.
	/// South to north counts them up from the start.
	/// </summary>
	[VerifyTest]
	[Row(true)]
	[Row(false)]
	public void AVerticalDirectionRoutesTheTransposedGap(bool northToSouth)
	{
		var direction = northToSouth ? RoutingDirection.NorthToSouth : RoutingDirection.SouthToNorth;
		var scratch = new RrkScratch();
		var model = scratch.Model;
		model.Reset();
		var graph = model.AddGraph(-1);
		var upper = model.AddLayer(graph);
		var lower = model.AddLayer(graph);
		var (sourceSide, targetSide) = direction == RoutingDirection.NorthToSouth ? (PortSide.South, PortSide.North) : (PortSide.North, PortSide.South);
		var a = model.AddNode(graph);
		model.SetLayer(a, upper);
		var b = model.AddNode(graph);
		model.SetLayer(b, lower);
		int Edge(double sourceX, double targetX)
		{
			var source = model.AddPort();
			model.SetNode(source, a);
			model.SetSide(source, sourceSide);
			model.PortX[source] = sourceX;
			var target = model.AddPort();
			model.SetNode(target, b);
			model.SetSide(target, targetSide);
			model.PortX[target] = targetX;
			var edge = model.AddEdge();
			model.SetSource(edge, source);
			model.SetTarget(edge, target);
			return edge;
		}

		var first = Edge(0, 40);
		var second = Edge(10, 50);
		var generator = new OrthogonalRoutingGenerator(scratch);
		generator.Configure(direction, 20);
		generator.RouteEdges(model, upper, lower, new JavaRandom(1), 10).Should().Be(2);

		var sign = direction == RoutingDirection.NorthToSouth ? 1 : -1;
		VerifyEquivalent(Bends(model, first), new[] { (0.0, 10 + sign * 20.0), (40.0, 10 + sign * 20.0) });
		VerifyEquivalent(Bends(model, second), new[] { (10.0, 10.0), (50.0, 10.0) });
	}

	[VerifyTest]
	public void EachDirectionHasItsPortSides()
	{
		BaseRoutingDirectionStrategy.SourcePortSide(RoutingDirection.WestToEast).Should().Be(PortSide.East);
		BaseRoutingDirectionStrategy.TargetPortSide(RoutingDirection.WestToEast).Should().Be(PortSide.West);
		BaseRoutingDirectionStrategy.SourcePortSide(RoutingDirection.NorthToSouth).Should().Be(PortSide.South);
		BaseRoutingDirectionStrategy.TargetPortSide(RoutingDirection.NorthToSouth).Should().Be(PortSide.North);
		BaseRoutingDirectionStrategy.SourcePortSide(RoutingDirection.SouthToNorth).Should().Be(PortSide.North);
		BaseRoutingDirectionStrategy.TargetPortSide(RoutingDirection.SouthToNorth).Should().Be(PortSide.South);
	}

	private static (double X, double Y)[] Bends(RrkModel model, int edge)
	{
		var bends = model.BendPoints(edge);
		return [.. Enumerable.Range(0, model.Lists.Count(bends)).Select(i => model.Lists.Get(bends, i)).Select(p => (model.PointX[p], model.PointY[p]))];
	}
}
