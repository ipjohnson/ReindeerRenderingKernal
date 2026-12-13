// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.HierarchicalPortOrthogonalEdgeRouter</c>. It puts back the north and south external port
/// dummies <see cref="HierarchicalPortConstraintProcessor"/> took out, joins each to the dummies made in its stead,
/// places them along the container's side, routes their edges above or below the graph with
/// <see cref="OrthogonalRoutingGenerator"/>, and removes the dummies made in their stead with their routes moved to
/// the edges. It then moves each external port dummy of the first and last layers to the container's border and
/// straightens the first or last segment of each east or west dummy's edges.
/// </summary>
/// <remarks>
/// It runs after P5 on a graph with <see cref="GraphProperties.ExternalPorts"/>. Mermaid's nested graphs have
/// <see cref="PortConstraints.Free"/> port constraints, so no dummy was taken out and only the last two steps change
/// mermaid's graphs. The model gives no port labels, so <c>restoreDummy</c> places none and only sets the dummy's
/// margins. <c>northernExtPortEdgeRoutingHeight</c>, which ELK sets and does not read, is left out.
/// </remarks>
internal sealed class HierarchicalPortOrthogonalEdgeRouter
{
	private const int FirstLength = 16;

	private readonly RrkScratch _scratch;
	private readonly RrkModel _model;
	private readonly OrthogonalRoutingGenerator _routingGenerator;
	private readonly InnermostNodeMarginCalculator _marginCalculator = new InnermostNodeMarginCalculator();
	private readonly IntComparison _compareX;
	private readonly IntComparison _compareRatioOrPosition;
	private int[] _dummies = new int[FirstLength];
	private int[] _edges = new int[FirstLength];
	private int[] _nodesToRemove = new int[FirstLength];

	public HierarchicalPortOrthogonalEdgeRouter(RrkScratch scratch)
	{
		_scratch = scratch;
		_model = scratch.Model;
		_routingGenerator = new OrthogonalRoutingGenerator(scratch);
		_compareX = CompareX;
		_compareRatioOrPosition = CompareRatioOrPosition;
	}

	/// <summary>The generator of the last north or south routing, whose segments a test reads.</summary>
	public OrthogonalRoutingGenerator RoutingGenerator => _routingGenerator;

	/// <summary>Routes the graph's external port edges, drawing from <paramref name="random"/> where a cycle of segments is broken.</summary>
	public void Process(int graph, JavaRandom random)
	{
		var northSouthDummies = RestoreNorthSouthDummies(graph);
		SetNorthSouthDummyCoordinates(graph, northSouthDummies);
		RouteEdges(graph, northSouthDummies, random);
		RemoveTemporaryNorthSouthDummies(graph);
		FixCoordinates(graph);
		CorrectSlantedEdgeSegments(graph);
	}

	/// <summary>
	/// Step 1: puts each dummy of <see cref="RrkModel.ExtPortReplacedDummies"/> back, joins each dummy made in its stead
	/// to it with an edge, and adds the restored dummies to the last layer. Returns the list of restored dummies.
	/// </summary>
	private int RestoreNorthSouthDummies(int graph)
	{
		var model = _model;
		var lists = model.Lists;
		var restoredDummies = lists.Create();
		var replaced = model.ExtPortReplacedDummies(graph);
		if (replaced < 0)
			return restoredDummies;

		for (var i = 0; i < lists.Count(replaced); i++)
		{
			var dummy = lists.Get(replaced, i);
			RestoreDummy(graph, dummy);
			lists.Add(restoredDummies, dummy);
		}

		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var node = lists.Get(nodes, n);
				if (model.TypeOf(node) != NodeType.ExternalPort)
					continue;
				var replacedDummy = model.ExtPortReplacedDummy(node);
				if (replacedDummy >= 0)
					ConnectNodeToDummy(node, replacedDummy);
			}
		}

		var lastLayer = lists.Get(layers, lists.Count(layers) - 1);
		for (var i = 0; i < lists.Count(restoredDummies); i++)
			model.SetLayer(lists.Get(restoredDummies, i), lastLayer);
		return restoredDummies;
	}

	/// <summary>
	/// <c>restoreDummy</c>: turns a north dummy's port to the south and a south dummy's to the north, and sets its margins
	/// where the graph's size constraints hold <see cref="SizeConstraint.PortLabels"/>.
	/// </summary>
	private void RestoreDummy(int graph, int dummy)
	{
		var model = _model;
		var portSide = model.ExtPortSide(dummy);
		var dummyPort = model.Lists.Get(model.Ports(dummy), 0);
		if (portSide == PortSide.North)
			model.SetSide(dummyPort, PortSide.South);
		else if (portSide == PortSide.South)
			model.SetSide(dummyPort, PortSide.North);

		if ((model.GraphSizeConstraintBits(graph) & (1 << (int)SizeConstraint.PortLabels)) != 0)
			_marginCalculator.ProcessNode(model, dummy);
	}

	/// <summary><c>connectNodeToDummy</c>: a port on the node's external port side, and an edge from it to the dummy's port.</summary>
	private void ConnectNodeToDummy(int node, int dummy)
	{
		var model = _model;
		var outPort = model.AddPort();
		model.SetNode(outPort, node);
		model.SetSide(outPort, model.ExtPortSide(node));
		var inPort = model.Lists.Get(model.Ports(dummy), 0);
		var edge = model.AddEdge();
		model.SetSource(edge, outPort);
		model.SetTarget(edge, inPort);
	}

	/// <summary>
	/// Step 2: the x of each restored dummy by the graph's port constraints, its y on the graph's top or bottom border,
	/// and the dummies of each side moved apart.
	/// </summary>
	private void SetNorthSouthDummyCoordinates(int graph, int northSouthDummies)
	{
		var model = _model;
		var lists = model.Lists;
		var constraints = model.GraphPortConstraints(graph);
		var padding = graph * 4;
		var graphWidth = model.GraphWidth[graph] + model.GraphPadding[padding + RrkModel.Left] + model.GraphPadding[padding + RrkModel.Right];
		var northY = 0 - model.GraphPadding[padding + RrkModel.Top] - model.GraphOffsetY[graph];
		var southY = model.GraphHeight[graph] + model.GraphPadding[padding + RrkModel.Top] + model.GraphPadding[padding + RrkModel.Bottom]
			- model.GraphOffsetY[graph];

		var northernDummies = lists.Create();
		var southernDummies = lists.Create();
		for (var i = 0; i < lists.Count(northSouthDummies); i++)
		{
			var dummy = lists.Get(northSouthDummies, i);
			switch (constraints)
			{
				case PortConstraints.Free or PortConstraints.FixedSide or PortConstraints.FixedOrder:
					CalculateNorthSouthDummyPositions(dummy);
					break;
				case PortConstraints.FixedRatio:
					model.NodeX[dummy] = graphWidth * model.NodePortRatioOrPosition[dummy] - model.NodePortAnchorX[dummy];
					BorderToContentAreaX(dummy);
					break;
				case PortConstraints.FixedPos:
					model.NodeX[dummy] = model.NodePortRatioOrPosition[dummy] - model.NodePortAnchorX[dummy];
					BorderToContentAreaX(dummy);
					model.GraphWidth[graph] = JavaMath.Max(model.GraphWidth[graph], model.NodeX[dummy] + model.NodeWidth[dummy] / 2.0);
					break;
			}

			switch (model.ExtPortSide(dummy))
			{
				case PortSide.North:
					model.NodeY[dummy] = northY;
					lists.Add(northernDummies, dummy);
					break;
				case PortSide.South:
					model.NodeY[dummy] = southY;
					lists.Add(southernDummies, dummy);
					break;
			}
		}

		switch (constraints)
		{
			case PortConstraints.Free or PortConstraints.FixedSide:
				AssignAscendingCoordinates(northernDummies, graph, _compareX);
				AssignAscendingCoordinates(southernDummies, graph, _compareX);
				break;
			case PortConstraints.FixedOrder:
				AssignAscendingCoordinates(northernDummies, graph, _compareRatioOrPosition);
				AssignAscendingCoordinates(southernDummies, graph, _compareRatioOrPosition);
				break;
		}
	}

	/// <summary>
	/// <c>calculateNorthSouthDummyPositions</c>: the mean of the x of the ports the dummy's port is connected to, less the
	/// dummy's anchor, or 0 where it has no edge.
	/// </summary>
	private void CalculateNorthSouthDummyPositions(int dummy)
	{
		var model = _model;
		var dummyInPort = model.Lists.Get(model.Ports(dummy), 0);
		var degree = model.Degree(dummyInPort);
		if (degree == 0)
		{
			model.NodeX[dummy] = 0;
			return;
		}

		var incomingCount = model.Lists.Count(model.Incoming(dummyInPort));
		var posSum = 0.0;
		for (var i = 0; i < degree; i++)
		{
			var edge = model.ConnectedEdge(dummyInPort, i);
			var connectedPort = i < incomingCount ? model.Source(edge) : model.Target(edge);
			posSum += model.NodeX[model.PortNode(connectedPort)] + model.PortX[connectedPort] + model.PortAnchorX[connectedPort];
		}

		model.NodeX[dummy] = posSum / degree - model.NodePortAnchorX[dummy];
	}

	/// <summary><c>borderToContentAreaCoordinates(true, false)</c>: moves the node left by its graph's left padding and offset.</summary>
	private void BorderToContentAreaX(int node)
	{
		var model = _model;
		var graph = model.NodeGraph(node);
		model.NodeX[node] = model.NodeX[node] - model.GraphPadding[graph * 4 + RrkModel.Left] - model.GraphOffsetX[graph];
	}

	/// <summary>
	/// <c>ensureUniquePositions</c> or <c>restoreProperOrder</c>: sorts a copy of the dummies with
	/// <paramref name="comparison"/>, then <c>assignAscendingCoordinates</c> moves each one right of the one before it by
	/// the port spacing, and widens the graph to the last.
	/// </summary>
	private void AssignAscendingCoordinates(int dummies, int graph, IntComparison comparison)
	{
		var model = _model;
		var lists = model.Lists;
		var count = lists.Count(dummies);
		if (count == 0)
			return;
		_dummies = RrkScratch.GrowInts(_dummies, count);
		for (var i = 0; i < count; i++)
			_dummies[i] = lists.Get(dummies, i);
		_scratch.Sort(_dummies.AsSpan(0, count), comparison);

		var spacing = model.Spacing(graph, SpacingOption.PortPort);
		var first = _dummies[0];
		var nextValidCoordinate = model.NodeX[first] + model.NodeWidth[first] + model.NodeMargin[first * 4 + RrkModel.Right] + spacing;
		for (var index = 1; index < count; index++)
		{
			var dummy = _dummies[index];
			var delta = model.NodeX[dummy] - model.NodeMargin[dummy * 4 + RrkModel.Left] - nextValidCoordinate;
			if (delta < 0)
				model.NodeX[dummy] -= delta;
			model.GraphWidth[graph] = JavaMath.Max(model.GraphWidth[graph], model.NodeX[dummy] + model.NodeWidth[dummy]);
			nextValidCoordinate = model.NodeX[dummy] + model.NodeWidth[dummy] + model.NodeMargin[dummy * 4 + RrkModel.Right] + spacing;
		}
	}

	private int CompareX(int left, int right) => JavaMath.Compare(_model.NodeX[left], _model.NodeX[right]);

	private int CompareRatioOrPosition(int left, int right) =>
		JavaMath.Compare(_model.NodePortRatioOrPosition[left], _model.NodePortRatioOrPosition[right]);

	/// <summary>
	/// Step 3: routes the edges into the north dummies from south to north above the graph, and those into the south
	/// dummies from north to south below it, and makes room for their routing slots.
	/// </summary>
	private void RouteEdges(int graph, int northSouthDummies, JavaRandom random)
	{
		var model = _model;
		var lists = model.Lists;
		var northernSourceLayer = lists.Create();
		var northernTargetLayer = lists.Create();
		var southernSourceLayer = lists.Create();
		var southernTargetLayer = lists.Create();
		var nodeSpacing = model.Spacing(graph, SpacingOption.NodeNode);
		var edgeSpacing = model.Spacing(graph, SpacingOption.EdgeEdge);

		for (var i = 0; i < lists.Count(northSouthDummies); i++)
		{
			var hierarchicalPortDummy = lists.Get(northSouthDummies, i);
			var portSide = model.ExtPortSide(hierarchicalPortDummy);
			if (portSide == PortSide.North)
			{
				AddOnce(northernTargetLayer, hierarchicalPortDummy);
				AddSourceNodes(northernSourceLayer, hierarchicalPortDummy);
			}
			else if (portSide == PortSide.South)
			{
				AddOnce(southernTargetLayer, hierarchicalPortDummy);
				AddSourceNodes(southernSourceLayer, hierarchicalPortDummy);
			}
		}

		if (lists.Count(northernSourceLayer) > 0)
		{
			_routingGenerator.Configure(RoutingDirection.SouthToNorth, edgeSpacing);
			var slots = _routingGenerator.RouteNodeEdges(model, northernSourceLayer, northernTargetLayer, random,
				-nodeSpacing - model.GraphOffsetY[graph]);
			if (slots > 0)
			{
				var northernExtPortEdgeRoutingHeight = nodeSpacing + (slots - 1) * edgeSpacing;
				model.GraphOffsetY[graph] += northernExtPortEdgeRoutingHeight;
				model.GraphHeight[graph] += northernExtPortEdgeRoutingHeight;
			}
		}

		if (lists.Count(southernSourceLayer) > 0)
		{
			_routingGenerator.Configure(RoutingDirection.NorthToSouth, edgeSpacing);
			var slots = _routingGenerator.RouteNodeEdges(model, southernSourceLayer, southernTargetLayer, random,
				model.GraphHeight[graph] + nodeSpacing - model.GraphOffsetY[graph]);
			if (slots > 0)
				model.GraphHeight[graph] += nodeSpacing + (slots - 1) * edgeSpacing;
		}
	}

	/// <summary>Adds the source node of each incoming edge of the dummy's ports to the list, once, as a linked hash set.</summary>
	private void AddSourceNodes(int set, int dummy)
	{
		var model = _model;
		var lists = model.Lists;
		var ports = model.Ports(dummy);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var incoming = model.Incoming(lists.Get(ports, p));
			for (var e = 0; e < lists.Count(incoming); e++)
				AddOnce(set, model.PortNode(model.Source(lists.Get(incoming, e))));
		}
	}

	private void AddOnce(int set, int node)
	{
		var lists = _model.Lists;
		if (lists.IndexOf(set, node) < 0)
			lists.Add(set, node);
	}

	/// <summary>
	/// Step 4: each dummy made in place of a north or south dummy hands its edges to the dummy it replaced, each with the
	/// route of the edge between the two after its own, or before it, and leaves its layer.
	/// </summary>
	private void RemoveTemporaryNorthSouthDummies(int graph)
	{
		var model = _model;
		var lists = model.Lists;
		var removeCount = 0;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var node = lists.Get(nodes, n);
				if (model.TypeOf(node) != NodeType.ExternalPort || model.ExtPortReplacedDummy(node) < 0)
					continue;
				RemoveTemporaryDummy(node);
				_nodesToRemove = RrkScratch.GrowInts(_nodesToRemove, removeCount + 1);
				_nodesToRemove[removeCount] = node;
				removeCount++;
			}
		}

		for (var i = 0; i < removeCount; i++)
			model.SetLayer(_nodesToRemove[i], -1);
	}

	private void RemoveTemporaryDummy(int node)
	{
		var model = _model;
		var lists = model.Lists;
		var nodeInPort = -1;
		var nodeOutPort = -1;
		var nodeOriginPort = -1;
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var port = lists.Get(ports, p);
			switch (model.Side(port))
			{
				case PortSide.West:
					nodeInPort = port;
					break;
				case PortSide.East:
					nodeOutPort = port;
					break;
				default:
					nodeOriginPort = port;
					break;
			}
		}

		var nodeToOriginEdge = lists.Get(model.Outgoing(nodeOriginPort), 0);
		var originBends = model.BendPoints(nodeToOriginEdge);
		var originBendCount = lists.Count(originBends);
		var originX = model.PortX[nodeOriginPort] + model.NodeX[node];
		var originY = model.PortY[nodeOriginPort] + model.NodeY[node];
		var replacedDummyPort = lists.Get(model.Ports(model.ExtPortReplacedDummy(node)), 0);

		var incoming = model.Incoming(nodeInPort);
		var edgeCount = CopyEdges(incoming);
		for (var i = 0; i < edgeCount; i++)
		{
			var edge = _edges[i];
			model.SetTarget(edge, replacedDummyPort);
			var bends = model.BendPoints(edge);
			lists.Add(bends, model.AddPoint(originX, originY));
			for (var b = 0; b < originBendCount; b++)
			{
				var point = lists.Get(originBends, b);
				lists.Add(bends, model.AddPoint(model.PointX[point], model.PointY[point]));
			}
		}

		edgeCount = CopyEdges(model.Outgoing(nodeOutPort));
		for (var i = 0; i < edgeCount; i++)
		{
			var edge = _edges[i];
			model.SetSource(edge, replacedDummyPort);
			var bends = model.BendPoints(edge);
			for (var b = 0; b < originBendCount; b++)
			{
				var point = lists.Get(originBends, originBendCount - 1 - b);
				lists.Insert(bends, b, model.AddPoint(model.PointX[point], model.PointY[point]));
			}

			lists.Insert(bends, originBendCount, model.AddPoint(originX, originY));
		}

		model.SetSource(nodeToOriginEdge, -1);
		model.SetTarget(nodeToOriginEdge, -1);
	}

	/// <summary>Copies the list of edges to <c>_edges</c>, as ELK copies them to an array before it moves them, and returns their number.</summary>
	private int CopyEdges(int edges)
	{
		var lists = _model.Lists;
		var count = lists.Count(edges);
		_edges = RrkScratch.GrowInts(_edges, count);
		for (var i = 0; i < count; i++)
			_edges[i] = lists.Get(edges, i);
		return count;
	}

	/// <summary>Step 5: the external port dummies of the first and last layers moved to the graph's border.</summary>
	private void FixCoordinates(int graph)
	{
		var model = _model;
		var lists = model.Lists;
		var layers = model.Layers(graph);
		var constraints = model.GraphPortConstraints(graph);
		FixCoordinatesOfLayer(lists.Get(layers, 0), constraints, graph);
		FixCoordinatesOfLayer(lists.Get(layers, lists.Count(layers) - 1), constraints, graph);
	}

	/// <summary>
	/// Moves each east or west dummy of the layer to the right or left border, and where the port ratios or positions are
	/// fixed to its place along the side, the graph grown to hold it. Then moves each north or south dummy of the layer to
	/// the top or bottom border.
	/// </summary>
	private void FixCoordinatesOfLayer(int layer, PortConstraints constraints, int graph)
	{
		var model = _model;
		var lists = model.Lists;
		var padding = graph * 4;
		var paddingTop = model.GraphPadding[padding + RrkModel.Top];
		var paddingBottom = model.GraphPadding[padding + RrkModel.Bottom];
		var paddingLeft = model.GraphPadding[padding + RrkModel.Left];
		var paddingRight = model.GraphPadding[padding + RrkModel.Right];
		var graphActualHeight = model.ActualHeight(graph);
		var newActualGraphHeight = graphActualHeight;
		var nodes = model.LayerNodes(layer);
		for (var n = 0; n < lists.Count(nodes); n++)
		{
			var node = lists.Get(nodes, n);
			if (model.TypeOf(node) != NodeType.ExternalPort)
				continue;
			var extPortSide = model.ExtPortSide(node);
			if (extPortSide == PortSide.East)
				model.NodeX[node] = model.GraphWidth[graph] + paddingRight - model.GraphOffsetX[graph];
			else if (extPortSide == PortSide.West)
				model.NodeX[node] = -model.GraphOffsetX[graph] - paddingLeft;

			var requiredActualGraphHeight = 0.0;
			if (extPortSide == PortSide.East || extPortSide == PortSide.West)
			{
				if (constraints == PortConstraints.FixedRatio)
				{
					model.NodeY[node] = graphActualHeight * model.NodePortRatioOrPosition[node] - model.NodePortAnchorY[node];
					requiredActualGraphHeight = model.NodeY[node] + model.NodeExtPortHeight[node];
					BorderToContentAreaY(node);
				}
				else if (constraints == PortConstraints.FixedPos)
				{
					model.NodeY[node] = model.NodePortRatioOrPosition[node] - model.NodePortAnchorY[node];
					requiredActualGraphHeight = model.NodeY[node] + model.NodeExtPortHeight[node];
					BorderToContentAreaY(node);
				}
			}

			newActualGraphHeight = JavaMath.Max(newActualGraphHeight, requiredActualGraphHeight);
		}

		model.GraphHeight[graph] += newActualGraphHeight - graphActualHeight;

		for (var n = 0; n < lists.Count(nodes); n++)
		{
			var node = lists.Get(nodes, n);
			if (model.TypeOf(node) != NodeType.ExternalPort)
				continue;
			var extPortSide = model.ExtPortSide(node);
			if (extPortSide == PortSide.North)
				model.NodeY[node] = -model.GraphOffsetY[graph] - paddingTop;
			else if (extPortSide == PortSide.South)
				model.NodeY[node] = model.GraphHeight[graph] + paddingBottom - model.GraphOffsetY[graph];
		}
	}

	/// <summary><c>borderToContentAreaCoordinates(false, true)</c>: moves the node up by its graph's top padding and offset.</summary>
	private void BorderToContentAreaY(int node)
	{
		var model = _model;
		var graph = model.NodeGraph(node);
		model.NodeY[node] = model.NodeY[node] - model.GraphPadding[graph * 4 + RrkModel.Top] - model.GraphOffsetY[graph];
	}

	/// <summary>
	/// Step 6: the first bend point of each edge that leaves an east or west dummy of the first and last layers, and the
	/// last of each edge that enters one, moved to the dummy's port's y. An edge without bend points stays as it is.
	/// </summary>
	private void CorrectSlantedEdgeSegments(int graph)
	{
		var model = _model;
		var lists = model.Lists;
		var layers = model.Layers(graph);
		CorrectSlantedEdgeSegmentsOfLayer(lists.Get(layers, 0));
		CorrectSlantedEdgeSegmentsOfLayer(lists.Get(layers, lists.Count(layers) - 1));
	}

	private void CorrectSlantedEdgeSegmentsOfLayer(int layer)
	{
		var model = _model;
		var lists = model.Lists;
		var nodes = model.LayerNodes(layer);
		for (var n = 0; n < lists.Count(nodes); n++)
		{
			var node = lists.Get(nodes, n);
			if (model.TypeOf(node) != NodeType.ExternalPort)
				continue;
			var extPortSide = model.ExtPortSide(node);
			if (extPortSide != PortSide.East && extPortSide != PortSide.West)
				continue;
			var ports = model.Ports(node);
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var port = lists.Get(ports, p);
				for (var e = 0; e < model.Degree(port); e++)
				{
					var edge = model.ConnectedEdge(port, e);
					var bendPoints = model.BendPoints(edge);
					if (lists.Count(bendPoints) == 0)
						continue;
					var sourcePort = model.Source(edge);
					if (model.PortNode(sourcePort) == node)
						model.PointY[lists.Get(bendPoints, 0)] = model.AbsoluteAnchorY(sourcePort);
					var targetPort = model.Target(edge);
					if (model.PortNode(targetPort) == node)
						model.PointY[lists.Last(bendPoints)] = model.AbsoluteAnchorY(targetPort);
				}
			}
		}
	}
}
