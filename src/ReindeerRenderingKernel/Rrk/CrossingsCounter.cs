// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>CrossingsCounter</c>: counts the crossings between two layers and those of the in-layer edges on one side of
/// a layer, as crossings of edges whose ends are numbered along one line. Between two layers the line runs down the
/// left layer's east ports and back up the right layer's west ports. Each port of a counted layer needs a
/// <see cref="RrkModel.PortId"/> under the length of the port positions, and each node a <see cref="RrkModel.NodeId"/>
/// under its layer's length.
/// </summary>
/// <remarks>
/// <c>countNorthSouthPortCrossingsInLayer</c> is not ported, because mermaid's options make no
/// <see cref="NodeType.NorthSouthPort"/> dummy, and <see cref="AllCrossingsCounter"/> refuses a layer with one.
/// A layer is a list of <see cref="RrkModel.Lists"/> that holds its nodes in their order, as ELK's <c>LNode[]</c>.
/// </remarks>
internal sealed class CrossingsCounter
{
	private const int FirstLength = 16;

	private readonly RrkScratch _scratch;
	private readonly RrkModel _model;
	private int[] _portPositions;
	private readonly BinaryIndexedTree _indexTree = new BinaryIndexedTree(0);
	private readonly IntComparison _comparePositions;
	private int[] _ends = RrkScratch.NoInts;
	private int _endCount;
	private int[] _nodeCardinalities = RrkScratch.NoInts;
	private int[] _ports = RrkScratch.NoInts;
	private int _portCount;
	private int _upperLowerCrossings;
	private int _lowerUpperCrossings;

	/// <summary>A counter that numbers ports in <paramref name="portPositions"/>, by their <see cref="RrkModel.PortId"/>.</summary>
	public CrossingsCounter(RrkScratch scratch, int[] portPositions)
	{
		_scratch = scratch;
		_model = scratch.Model;
		_portPositions = portPositions;
		_comparePositions = ComparePositions;
	}

	/// <summary>Counts with <paramref name="portPositions"/> from now on, as a new counter over them would.</summary>
	public void Reset(int[] portPositions) => _portPositions = portPositions;

	/// <summary>The crossings in the order before the switch of the last count in both orders.</summary>
	public int UpperLowerCrossings => _upperLowerCrossings;

	/// <summary>The crossings in the order after the switch of the last count in both orders.</summary>
	public int LowerUpperCrossings => _lowerUpperCrossings;

	/// <summary>The in-layer and between-layer crossings between the two layers.</summary>
	public int CountCrossingsBetweenLayers(int leftLayerNodes, int rightLayerNodes)
	{
		InitPortPositionsCounterClockwise(leftLayerNodes, rightLayerNodes);
		_indexTree.Reset(_portCount);
		return CountCrossingsOnPorts(_ports.AsSpan(0, _portCount));
	}

	/// <summary>The crossings of the in-layer edges on the side of the layer, with each other and with the side's other edges.</summary>
	public int CountInLayerCrossingsOnSide(int nodes, PortSide side)
	{
		InitPortPositionsForInLayerCrossings(nodes, side);
		return CountInLayerCrossingsOnPorts(_ports.AsSpan(0, _portCount));
	}

	/// <summary>
	/// Counts the crossings of the edges of the two ports with the ports in their order and switched, into
	/// <see cref="UpperLowerCrossings"/> and <see cref="LowerUpperCrossings"/>. <see cref="InitForCountingBetween"/>
	/// first numbers the ports, or <see cref="InitPortPositionsForInLayerCrossings"/> at either end of the graph.
	/// </summary>
	public void CountCrossingsBetweenPortsInBothOrders(int upperPort, int lowerPort)
	{
		ConnectedPortsSortedByPosition(upperPort, lowerPort);
		_upperLowerCrossings = CountCrossingsOnPorts(_ports.AsSpan(0, _portCount));
		_indexTree.Clear();
		SwitchPorts(upperPort, lowerPort);
		_scratch.Sort(_ports.AsSpan(0, _portCount), _comparePositions);
		_lowerUpperCrossings = CountCrossingsOnPorts(_ports.AsSpan(0, _portCount));
		_indexTree.Clear();
		SwitchPorts(lowerPort, upperPort);
	}

	/// <summary>
	/// Counts the in-layer crossings of the two nodes' ports on the side with the nodes in their order and switched, into
	/// <see cref="UpperLowerCrossings"/> and <see cref="LowerUpperCrossings"/>, after
	/// <see cref="InitPortPositionsForInLayerCrossings"/>.
	/// </summary>
	public void CountInLayerCrossingsBetweenNodesInBothOrders(int upperNode, int lowerNode, PortSide side)
	{
		ConnectedInLayerPortsSortedByPosition(upperNode, lowerNode, side);
		_upperLowerCrossings = CountInLayerCrossingsOnPorts(_ports.AsSpan(0, _portCount));
		SwitchNodes(upperNode, lowerNode, side);
		_indexTree.Clear();
		_scratch.Sort(_ports.AsSpan(0, _portCount), _comparePositions);
		_lowerUpperCrossings = CountInLayerCrossingsOnPorts(_ports.AsSpan(0, _portCount));
		SwitchNodes(lowerNode, upperNode, side);
		_indexTree.Clear();
	}

	/// <summary>Numbers the ports between the two layers for <see cref="CountCrossingsBetweenPortsInBothOrders"/>.</summary>
	public void InitForCountingBetween(int leftLayerNodes, int rightLayerNodes)
	{
		InitPortPositionsCounterClockwise(leftLayerNodes, rightLayerNodes);
		_indexTree.Reset(_portCount);
	}

	/// <summary>Numbers the ports on the side of the layer from the top, and keeps each node's number of them.</summary>
	public void InitPortPositionsForInLayerCrossings(int nodes, PortSide side)
	{
		_portCount = 0;
		InitPositions(nodes, side, true, true);
		_indexTree.Reset(_portCount);
	}

	/// <summary>Swaps the numbers of two ports that were switched.</summary>
	public void SwitchPorts(int topPort, int bottomPort)
	{
		var model = _model;
		var topPortPos = _portPositions[model.PortId[topPort]];
		_portPositions[model.PortId[topPort]] = _portPositions[model.PortId[bottomPort]];
		_portPositions[model.PortId[bottomPort]] = topPortPos;
	}

	/// <summary>Renumbers the ports on the side of two neighbouring nodes that were switched.</summary>
	public void SwitchNodes(int wasUpperNode, int wasLowerNode, PortSide side)
	{
		if (side == PortSide.Undefined)
			return;
		var model = _model;
		var lists = model.Lists;
		var ports = model.Ports(wasUpperNode);
		var start = model.PortSideStart(wasUpperNode, side);
		var end = model.PortSideEnd(wasUpperNode, side);
		var lowerCardinality = _nodeCardinalities[model.NodeId[wasLowerNode]];
		for (var i = 0; i < end - start; i++)
		{
			var port = lists.Get(ports, InNorthSouthEastWestOrder(side) ? start + i : end - 1 - i);
			_portPositions[model.PortId[port]] = PositionOf(port) + lowerCardinality;
		}

		ports = model.Ports(wasLowerNode);
		start = model.PortSideStart(wasLowerNode, side);
		end = model.PortSideEnd(wasLowerNode, side);
		var upperCardinality = _nodeCardinalities[model.NodeId[wasUpperNode]];
		for (var i = 0; i < end - start; i++)
		{
			var port = lists.Get(ports, InNorthSouthEastWestOrder(side) ? start + i : end - 1 - i);
			_portPositions[model.PortId[port]] = PositionOf(port) - upperCardinality;
		}
	}

	/// <summary>
	/// Whether <c>CrossMinUtil.inNorthSouthEastWestOrder</c> takes the side's view as it is, for the east and north
	/// sides, rather than reversed. It gives no port for an undefined side, which has an empty view.
	/// </summary>
	private static bool InNorthSouthEastWestOrder(PortSide side) => side == PortSide.East || side == PortSide.North;

	/// <summary>
	/// The ports of the two nodes on the side that have an edge other than a self loop, with the in-layer edges' other
	/// ends, sorted by position with one port per position, as ELK's <c>TreeSet</c> keeps the first it is given.
	/// </summary>
	private void ConnectedInLayerPortsSortedByPosition(int upperNode, int lowerNode, PortSide side)
	{
		var model = _model;
		var lists = model.Lists;
		_portCount = 0;
		for (var k = 0; k < 2; k++)
		{
			var node = k == 0 ? upperNode : lowerNode;
			var ports = model.Ports(node);
			var start = model.PortSideStart(node, side);
			var end = model.PortSideEnd(node, side);
			var forward = InNorthSouthEastWestOrder(side);
			if (side == PortSide.Undefined)
				end = start;
			for (var i = 0; i < end - start; i++)
			{
				var port = lists.Get(ports, forward ? start + i : end - 1 - i);
				var degree = model.Degree(port);
				for (var e = 0; e < degree; e++)
				{
					var edge = model.ConnectedEdge(port, e);
					if (model.IsSelfLoop(edge))
						continue;
					AddPort(port);
					if (IsInLayer(edge))
						AddPort(OtherEndOf(edge, port));
				}
			}
		}

		SortAndDropRepeatedPositions();
	}

	/// <summary>The two ports and the other ends of their edges that are not port self loops, sorted as a <c>TreeSet</c> by position.</summary>
	private void ConnectedPortsSortedByPosition(int upperPort, int lowerPort)
	{
		var model = _model;
		_portCount = 0;
		for (var k = 0; k < 2; k++)
		{
			var port = k == 0 ? upperPort : lowerPort;
			AddPort(port);
			var degree = model.Degree(port);
			for (var e = 0; e < degree; e++)
			{
				var edge = model.ConnectedEdge(port, e);
				if (!IsPortSelfLoop(edge))
					AddPort(OtherEndOf(edge, port));
			}
		}

		SortAndDropRepeatedPositions();
	}

	/// <summary>Sorts the ports by position and keeps the first given of each position, which is what a <c>TreeSet</c> holds.</summary>
	private void SortAndDropRepeatedPositions()
	{
		_scratch.Sort(_ports.AsSpan(0, _portCount), _comparePositions);
		var kept = 0;
		for (var i = 0; i < _portCount; i++)
		{
			if (kept > 0 && PositionOf(_ports[kept - 1]) == PositionOf(_ports[i]))
				continue;
			_ports[kept] = _ports[i];
			kept++;
		}

		_portCount = kept;
	}

	private int CountCrossingsOnPorts(Span<int> ports)
	{
		var model = _model;
		var lists = model.Lists;
		var items = lists.Items;
		var portIds = model.PortId;
		var portPositions = _portPositions;
		var indexTree = _indexTree;
		var crossings = 0;
		for (var i = 0; i < ports.Length; i++)
		{
			var port = ports[i];
			var position = portPositions[portIds[port]];
			indexTree.RemoveAll(position);
			var incoming = model.Incoming(port);
			var incomingEdgesStart = lists.Start(incoming);
			var incomingEdgesCount = lists.Count(incoming);
			var incomingEdges = items.AsSpan(incomingEdgesStart, incomingEdgesCount);
			for (var e = 0; e < incomingEdges.Length; e++)
			{
				var edge = incomingEdges[e];
				var endPosition = portPositions[portIds[port == model.Source(edge) ? model.Target(edge) : model.Source(edge)]];
				if (endPosition > position)
				{
					crossings += indexTree.Rank(endPosition);
					PushEnd(endPosition);
				}
			}

			var outgoing = model.Outgoing(port);
			var outgoingEdgesStart = lists.Start(outgoing);
			var outgoingEdgesCount = lists.Count(outgoing);
			var outgoingEdges = items.AsSpan(outgoingEdgesStart, outgoingEdgesCount);
			for (var e = 0; e < outgoingEdges.Length; e++)
			{
				var edge = outgoingEdges[e];
				var endPosition = portPositions[portIds[port == model.Source(edge) ? model.Target(edge) : model.Source(edge)]];
				if (endPosition > position)
				{
					crossings += indexTree.Rank(endPosition);
					PushEnd(endPosition);
				}
			}

			while (_endCount > 0)
			{
				_endCount--;
				indexTree.Add(_ends[_endCount]);
			}
		}

		return crossings;
	}

	private int CountInLayerCrossingsOnPorts(Span<int> ports)
	{
		var model = _model;
		var crossings = 0;
		for (var i = 0; i < ports.Length; i++)
		{
			var port = ports[i];
			var position = PositionOf(port);
			_indexTree.RemoveAll(position);
			var numBetweenLayerEdges = 0;
			var degree = model.Degree(port);
			for (var e = 0; e < degree; e++)
			{
				var edge = model.ConnectedEdge(port, e);
				if (IsInLayer(edge))
				{
					var endPosition = PositionOf(OtherEndOf(edge, port));
					if (endPosition > position)
					{
						crossings += _indexTree.Rank(endPosition);
						PushEnd(endPosition);
					}
				}
				else
				{
					numBetweenLayerEdges++;
				}
			}

			crossings += _indexTree.Size * numBetweenLayerEdges;
			while (_endCount > 0)
			{
				_endCount--;
				_indexTree.Add(_ends[_endCount]);
			}
		}

		return crossings;
	}

	/// <summary>
	/// Numbers the ports of the side of each node, from the top or from the bottom, on from the ports already listed, and
	/// adds them to the list. With <paramref name="getCardinalities"/> it keeps each node's number of them by its
	/// <see cref="RrkModel.NodeId"/>.
	/// </summary>
	private void InitPositions(int nodes, PortSide side, bool topDown, bool getCardinalities)
	{
		var model = _model;
		var lists = model.Lists;
		var numPorts = _portCount;
		var count = lists.Count(nodes);
		if (getCardinalities)
		{
			_nodeCardinalities = RrkScratch.GrowInts(_nodeCardinalities, count);
			Array.Clear(_nodeCardinalities, 0, count);
		}

		var layerNodesStart = lists.Start(nodes);
		var layerNodes = lists.Items.AsSpan(layerNodesStart, count);
		var portIds = model.PortId;
		var portPositions = _portPositions;
		var forward = side == PortSide.East ? topDown : !topDown;
		for (var k = 0; k < count; k++)
		{
			var node = layerNodes[topDown ? k : count - 1 - k];
			var start = model.PortSideStart(node, side);
			var end = model.PortSideEnd(node, side);
			if (getCardinalities)
				_nodeCardinalities[model.NodeId[node]] = end - start;
			_ports = RrkScratch.GrowInts(_ports, _portCount + end - start);
			var outPorts = _ports;
			var ports = model.Ports(node);
			var sidePortsStart = lists.Start(ports) + start;
			var sidePorts = lists.Items.AsSpan(sidePortsStart, end - start);
			for (var i = 0; i < sidePorts.Length; i++)
			{
				var port = sidePorts[forward ? i : sidePorts.Length - 1 - i];
				portPositions[portIds[port]] = numPorts;
				numPorts++;
				outPorts[_portCount] = port;
				_portCount++;
			}
		}
	}

	/// <summary>Lists the left layer's east ports from the top and then the right layer's west ports from the bottom.</summary>
	private void InitPortPositionsCounterClockwise(int leftLayerNodes, int rightLayerNodes)
	{
		_portCount = 0;
		InitPositions(leftLayerNodes, PortSide.East, true, false);
		InitPositions(rightLayerNodes, PortSide.West, false, false);
	}

	private void AddPort(int port)
	{
		_ports = RrkScratch.GrowInts(_ports, _portCount + 1);
		_ports[_portCount] = port;
		_portCount++;
	}

	private void PushEnd(int endPosition)
	{
		if (_endCount == _ends.Length)
			_ends = RrkScratch.GrowInts(_ends, _endCount + 1);
		_ends[_endCount] = endPosition;
		_endCount++;
	}

	private int ComparePositions(int a, int b) => JavaMath.CompareInt(PositionOf(a), PositionOf(b));

	private bool IsInLayer(int edge)
	{
		var model = _model;
		return model.Layer(model.PortNode(model.Source(edge))) == model.Layer(model.PortNode(model.Target(edge)));
	}

	private int PositionOf(int port) => _portPositions[_model.PortId[port]];

	private int OtherEndOf(int edge, int fromPort)
	{
		var model = _model;
		return fromPort == model.Source(edge) ? model.Target(edge) : model.Source(edge);
	}

	private bool IsPortSelfLoop(int edge) => _model.Source(edge) == _model.Target(edge);
}
