using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// <see cref="EndLabelPreprocessor"/> with <see cref="RectangleStripOverlapRemover"/>, <see cref="EndLabelSorter"/>
/// and <see cref="EndLabelPostprocessor"/> on small graphs worked out by hand from ELK's classes, with an edge label
/// spacing of 2, a label spacing of 1 and edges 1 thick.
/// </summary>
public sealed class EndLabelTests
{
	private const double EdgeLabel = 2;
	private const double LabelLabel = 1;

	private sealed class Graph
	{
		public readonly RrkScratch Scratch = new();
		public readonly int Id;

		public Graph(int layers, Direction direction)
		{
			var model = Model;
			model.Reset();
			Id = model.AddGraph(-1);
			model.SetGraphDirection(Id, direction);
			model.GraphSpacing[Id * RrkModel.SpacingOptions + (int)SpacingOption.EdgeLabel] = EdgeLabel;
			model.GraphSpacing[Id * RrkModel.SpacingOptions + (int)SpacingOption.LabelLabel] = LabelLabel;
			for (var l = 0; l < layers; l++)
				model.Lists.Add(model.Layers(Id), model.AddLayer(Id));
		}

		public RrkModel Model => Scratch.Model;

		public int Node(int layer, double width, double height)
		{
			var node = Model.AddNode(Id);
			Model.NodeWidth[node] = width;
			Model.NodeHeight[node] = height;
			Model.SetLayer(node, Model.Lists.Get(Model.Layers(Id), layer));
			return node;
		}

		public int Port(int node, PortSide side, double x, double y)
		{
			var port = Model.AddPort();
			Model.SetNode(port, node);
			Model.SetSide(port, side);
			Model.PortX[port] = x;
			Model.PortY[port] = y;
			Model.PortAnchorX[port] = 0;
			Model.PortAnchorY[port] = 0;
			return port;
		}

		public int Edge(int source, int target)
		{
			var edge = Model.AddEdge();
			Model.SetSource(edge, source);
			Model.SetTarget(edge, target);
			return edge;
		}

		public int Label(int edge, EdgeLabelPlacement placement, double width, double height)
		{
			var label = Model.AddLabel();
			Model.SetLabelPlacement(label, placement);
			Model.LabelWidth[label] = width;
			Model.LabelHeight[label] = height;
			Model.Lists.Add(Model.EdgeLabels(edge), label);
			return label;
		}

		public void Preprocess() => new EndLabelPreprocessor().Process(Scratch, Id);

		public void Postprocess()
		{
			new EndLabelSorter(Scratch).Process(Id);
			new EndLabelPostprocessor(Scratch).Process(Id);
		}

		public double Margin(int node, int side) => Model.NodeMargin[node * 4 + side];

		public (double X, double Y, double Width, double Height) Cell(int port)
		{
			var cells = Model.EndLabelCells;
			var cell = Model.PortEndLabelCell(port);
			return (cells.RectX(cell), cells.RectY(cell), cells.RectWidth(cell), cells.RectHeight(cell));
		}

		public (double X, double Y) Place(int label) => (Model.LabelX[label], Model.LabelY[label]);
	}

	/// <summary>
	/// The tail label of a goes past a's east side, at 40 + 2, and below the port, at 10 + 1 + 2, as every label's side
	/// is still unknown. a's right margin takes it in, out to 54. The head label of b goes left of b by its width and the
	/// spacing, to -8. The postprocessor moves each cell by its node's place and puts the label at the cell's top, at its
	/// left for an east port and at its right for a west one.
	/// </summary>
	[VerifyTest]
	public void EachCellGoesBesideItsPortAndWidensTheMargins()
	{
		var graph = new Graph(2, Direction.Right);
		var a = graph.Node(0, 40, 30);
		var b = graph.Node(1, 50, 20);
		var source = graph.Port(a, PortSide.East, 40, 10);
		var target = graph.Port(b, PortSide.West, 0, 5);
		var edge = graph.Edge(source, target);
		var tail = graph.Label(edge, EdgeLabelPlacement.Tail, 12, 8);
		var head = graph.Label(edge, EdgeLabelPlacement.Head, 6, 4);
		graph.Label(edge, EdgeLabelPlacement.Center, 30, 10);

		graph.Preprocess();

		graph.Cell(source).Should().Be((42.0, 13.0, 12.0, 8.0));
		graph.Cell(target).Should().Be((-8.0, 8.0, 6.0, 4.0));
		graph.Margin(a, RrkModel.Right).Should().Be(14);
		graph.Margin(a, RrkModel.Bottom).Should().Be(0);
		graph.Margin(b, RrkModel.Left).Should().Be(8);
		graph.Model.PortMaxEdgeThickness[source].Should().Be(1);
		graph.Model.EndLabelEdge(tail).Should().Be(edge);
		graph.Model.HasEndLabels(a).Should().BeTrue();

		graph.Model.NodeX[a] = 0;
		graph.Model.NodeY[a] = 100;
		graph.Model.NodeX[b] = 100;
		graph.Model.NodeY[b] = 50;
		graph.Postprocess();

		graph.Place(tail).Should().Be((42.0, 113.0));
		graph.Place(head).Should().Be((92.0, 58.0));
		graph.Model.HasEndLabels(a).Should().BeFalse();
		graph.Model.PortEndLabelCell(source).Should().Be(-1);
	}

	/// <summary>
	/// In a horizontal layout the labels of one port stack in one cell, as wide as the widest and as high as both with
	/// the label spacing between them. The second label goes below the first by its height and that spacing.
	/// </summary>
	[VerifyTest]
	public void TheLabelsOfOnePortStackInAHorizontalLayout()
	{
		var graph = new Graph(2, Direction.Right);
		var a = graph.Node(0, 40, 30);
		var b = graph.Node(1, 40, 30);
		var source = graph.Port(a, PortSide.East, 40, 10);
		var edge = graph.Edge(source, graph.Port(b, PortSide.West, 0, 10));
		var first = graph.Label(edge, EdgeLabelPlacement.Tail, 10, 8);
		var second = graph.Label(edge, EdgeLabelPlacement.Tail, 14, 6);

		graph.Preprocess();
		graph.Cell(source).Should().Be((42.0, 13.0, 14.0, 15.0));
		graph.Margin(a, RrkModel.Right).Should().Be(16);

		graph.Postprocess();
		graph.Place(first).Should().Be((42.0, 13.0));
		graph.Place(second).Should().Be((42.0, 22.0));
	}

	/// <summary>
	/// In a vertical layout the cells of the east side are moved apart along x from 40 + 2, with a gap of twice the label
	/// spacing. The first cell, at y 3 to 8, stays at 42, and the second, at y 5 to 9, overlaps it and moves past it by
	/// its width and the gap, to 54. The right margin reaches 64.
	/// </summary>
	[VerifyTest]
	public void TheCellsOfASideAcrossTheLayoutMoveApart()
	{
		var graph = new Graph(2, Direction.Down);
		var a = graph.Node(0, 40, 30);
		var b = graph.Node(1, 40, 30);
		var upper = graph.Port(a, PortSide.East, 40, 0);
		var lower = graph.Port(a, PortSide.East, 40, 2);
		graph.Label(graph.Edge(upper, graph.Port(b, PortSide.West, 0, 0)), EdgeLabelPlacement.Tail, 10, 5);
		graph.Label(graph.Edge(lower, graph.Port(b, PortSide.West, 0, 2)), EdgeLabelPlacement.Tail, 10, 4);

		graph.Preprocess();

		graph.Cell(upper).Should().Be((42.0, 3.0, 10.0, 5.0));
		graph.Cell(lower).Should().Be((54.0, 5.0, 10.0, 4.0));
		graph.Margin(a, RrkModel.Right).Should().Be(24);
	}

	/// <summary>
	/// ELK finds overlaps with a <c>TreeSet</c> ordered by right borders, so the second cell, whose span across ends where
	/// the first's does, at 8, never joins the set. The third overlaps both, but only the first is in the set, so it moves
	/// past the first alone, to the second's place at 54, where a set that kept both would put it at 66.
	/// </summary>
	[VerifyTest]
	public void ACellEndingWhereAnotherEndsIsNotSeenByTheNextCell()
	{
		var graph = new Graph(2, Direction.Down);
		var a = graph.Node(0, 40, 30);
		var b = graph.Node(1, 40, 30);
		var ports = new int[3];
		var heights = new[] { 5.0, 4.0, 1.0 };
		for (var i = 0; i < 3; i++)
		{
			ports[i] = graph.Port(a, PortSide.East, 40, i);
			graph.Label(graph.Edge(ports[i], graph.Port(b, PortSide.West, 0, i)), EdgeLabelPlacement.Tail, 10, heights[i]);
		}

		graph.Preprocess();

		graph.Cell(ports[0]).X.Should().Be(42);
		graph.Cell(ports[1]).X.Should().Be(54);
		graph.Cell(ports[2]).X.Should().Be(54);
	}

	/// <summary>
	/// The head labels of two edges meet at one port of t. The labels come in the order of the port's incoming edges,
	/// from s2 first. The sorter numbers s1 0, its port 1, s2 2 and its port 3, and orders the edges by their source
	/// ports, so s1's label goes first and the postprocessor places it at the top of the cell.
	/// </summary>
	[VerifyTest]
	public void TheLabelsOfTwoEdgesAtOnePortAreSortedBySourcePort()
	{
		var graph = new Graph(2, Direction.Right);
		var s1 = graph.Node(0, 20, 20);
		var s2 = graph.Node(0, 20, 20);
		var t = graph.Node(1, 20, 20);
		var target = graph.Port(t, PortSide.West, 0, 10);
		var fromS2 = graph.Label(graph.Edge(graph.Port(s2, PortSide.East, 20, 10), target), EdgeLabelPlacement.Head, 8, 6);
		var fromS1 = graph.Label(graph.Edge(graph.Port(s1, PortSide.East, 20, 10), target), EdgeLabelPlacement.Head, 8, 4);

		graph.Preprocess();
		var labels = graph.Model.PortEndLabels(target);
		graph.Model.Lists.Get(labels, 0).Should().Be(fromS2);

		graph.Postprocess();
		graph.Model.NodeId[s2].Should().Be(2);
		graph.Model.PortId[target].Should().Be(5);
		graph.Place(fromS1).Should().Be((-10.0, 13.0));
		graph.Place(fromS2).Should().Be((-10.0, 18.0));
	}

	/// <summary>A port without an edge gathers nothing, and one with an edge but no end label gathers an empty list and gets no cell.</summary>
	[VerifyTest]
	public void APortWithoutEndLabelsGetsNoCell()
	{
		var graph = new Graph(2, Direction.Right);
		var a = graph.Node(0, 40, 30);
		var b = graph.Node(1, 40, 30);
		var lone = graph.Port(a, PortSide.East, 40, 0);
		var source = graph.Port(a, PortSide.East, 40, 10);
		var edge = graph.Edge(source, graph.Port(b, PortSide.West, 0, 10));
		graph.Label(edge, EdgeLabelPlacement.Center, 10, 10);

		var gather = new EndLabelPreprocessor();
		gather.GatherLabels(graph.Model, lone).Should().BeFalse();
		gather.GatherLabels(graph.Model, source).Should().BeTrue();
		gather.LabelCount.Should().Be(0);
		graph.Preprocess();

		graph.Model.PortEndLabelCell(source).Should().Be(-1);
		graph.Model.HasEndLabels(a).Should().BeFalse();
		graph.Margin(a, RrkModel.Right).Should().Be(0);
	}
}
