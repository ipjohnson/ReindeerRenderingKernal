// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>AbstractBarycenterPortDistributor</c>: gives each port of a layer a rank, its place in the layer as a
/// number, and sorts the ports of each node whose order is not fixed by the barycenters of the ports they connect to.
/// ELK's two subclasses differ only in the ranks, which <see cref="NodeRelativePortDistributor"/> and
/// <see cref="LayerTotalPortDistributor"/> compute and which make it.
/// </summary>
/// <remarks>
/// It is an <c>IInitializable</c> of ELK, which the caller initialises as <see cref="AllCrossingsCounter"/> says. Its
/// <see cref="InitAtNodeLevel"/> sets each node's <see cref="RrkModel.NodeId"/> to its index in its layer, and
/// <see cref="InitAtPortLevel"/> each port's <see cref="RrkModel.PortId"/>. A node's position is read by the
/// <see cref="RrkModel.LayerId"/> of its layer, which the caller sets to the layer's index, as
/// <c>LayerSweepTypeDecider</c> does in ELK. ELK keeps the ranks and barycenters in <c>float</c>, which elkjs does not
/// round, so they are <c>double</c> here. A north or south port with a port dummy, which mermaid's options never make,
/// is refused, because its barycenter reads the <c>ORIGIN</c> of the dummy's ports, which the model does not hold.
/// </remarks>
internal sealed class AbstractBarycenterPortDistributor
{
	private const int FirstLength = 16;

	private readonly RrkScratch _scratch;
	private readonly RrkModel _model;
	private bool _nodeRelative;
	private int[] _layerStart = RrkScratch.NoInts;
	private readonly IntComparison _comparePorts;
	private double[] _portRanks = RrkScratch.NoDoubles;
	private double _minBarycenter;
	private double _maxBarycenter;
	private int[] _nodePositions = RrkScratch.NoInts;
	private int _nodePositionCount;
	private double[] _portBarycenter = RrkScratch.NoDoubles;
	private int[] _inLayerPorts = RrkScratch.NoInts;
	private int _inLayerPortCount;
	private int _nPorts;

	/// <summary>
	/// The layer and port type of the last <see cref="CalculatePortRanks"/>, or -1. The ranks of a layer depend only on the
	/// order of its nodes and of their ports, which nothing changes between the heuristic's ranks of the fixed layer and
	/// <see cref="DistributePortsWhileSweeping"/>, so that call does not compute them again.
	/// </summary>
	private int _rankedLayer = -1;

	private PortType _rankedType;

	/// <summary>A distributor for a graph of <paramref name="numLayers"/> layers, with the ranks of one of ELK's subclasses.</summary>
	public AbstractBarycenterPortDistributor(RrkScratch scratch, int numLayers, bool nodeRelative)
	{
		_scratch = scratch;
		_model = scratch.Model;
		_comparePorts = ComparePorts;
		Reset(numLayers, nodeRelative);
	}

	/// <summary>Readies the distributor for a graph of <paramref name="numLayers"/> layers as a new one, keeping its arrays.</summary>
	public void Reset(int numLayers, bool nodeRelative)
	{
		_nodeRelative = nodeRelative;
		_layerStart = RrkScratch.GrowInts(_layerStart, numLayers);
		Array.Clear(_layerStart, 0, numLayers);
		_minBarycenter = 0;
		_maxBarycenter = 0;
		_nodePositionCount = 0;
		_inLayerPortCount = 0;
		_nPorts = 0;
		_rankedLayer = -1;
	}

	/// <summary>Each port's rank by its <see cref="RrkModel.PortId"/>, as <c>getPortRanks</c>.</summary>
	public double[] PortRanks => _portRanks;

	/// <summary>Whether the ranks are <see cref="NodeRelativePortDistributor"/>'s rather than <see cref="LayerTotalPortDistributor"/>'s.</summary>
	public bool IsNodeRelative => _nodeRelative;

	/// <summary>
	/// Sorts the ports of the free layer at <paramref name="currentIndex"/> on the side facing the sweep, by the ranks of
	/// the fixed layer before it, and then the ports of the fixed layer on the other side by the free layer's ranks. On
	/// the first layer of the sweep it sorts the free layer's ports alone. Returns false, as ELK does.
	/// </summary>
	public bool DistributePortsWhileSweeping(int nodeOrder, int currentIndex, bool isForwardSweep)
	{
		var lists = _model.Lists;
		UpdateNodePositions(nodeOrder, currentIndex);
		var freeLayer = lists.Get(nodeOrder, currentIndex);
		var side = isForwardSweep ? PortSide.West : PortSide.East;
		if (IsNotFirstLayer(lists.Count(nodeOrder), currentIndex, isForwardSweep))
		{
			var fixedLayer = lists.Get(nodeOrder, isForwardSweep ? currentIndex - 1 : currentIndex + 1);
			var fixedType = PortTypeFor(isForwardSweep);
			if (_rankedLayer != fixedLayer || _rankedType != fixedType)
				CalculatePortRanks(fixedLayer, fixedType);
			for (var i = 0; i < lists.Count(freeLayer); i++)
				DistributePorts(lists.Get(freeLayer, i), side);
			CalculatePortRanks(freeLayer, PortTypeFor(!isForwardSweep));
			var opposed = isForwardSweep ? PortSide.East : PortSide.West;
			for (var i = 0; i < lists.Count(fixedLayer); i++)
			{
				var node = lists.Get(fixedLayer, i);
				if (_model.NestedGraph(node) < 0)
					DistributePorts(node, opposed);
			}
		}
		else
		{
			for (var i = 0; i < lists.Count(freeLayer); i++)
				DistributePorts(lists.Get(freeLayer, i), side);
		}

		_rankedLayer = -1;
		return false;
	}

	/// <summary>Gives the ports of the type of each node of the layer their ranks in <see cref="PortRanks"/>.</summary>
	public void CalculatePortRanks(int layer, PortType portType)
	{
		var lists = _model.Lists;
		var consumedRank = 0.0;
		for (var nodeIx = 0; nodeIx < lists.Count(layer); nodeIx++)
			consumedRank += CalculateNodePortRanks(lists.Get(layer, nodeIx), consumedRank, portType);
		_rankedLayer = layer;
		_rankedType = portType;
	}

	/// <summary>The subclass's <c>calculatePortRanks</c> of one node, which returns the rank the node consumes.</summary>
	private double CalculateNodePortRanks(int node, double rankSum, PortType type) => _nodeRelative
		? NodeRelativePortDistributor.CalculatePortRanks(_model, _portRanks, node, rankSum, type)
		: LayerTotalPortDistributor.CalculatePortRanks(_model, _portRanks, node, rankSum, type);

	/// <summary>
	/// ELK's <c>distributePorts</c> of a node: the barycenters of the ports of the side, then those of the south and the
	/// north side, then the sort. A south or north port without a port dummy gets no barycenter and a port with one is
	/// refused, so one walk of the ports does all three sides. A node of fewer than two ports keeps its order, as the
	/// sort would.
	/// </summary>
	private void DistributePorts(int node, PortSide side)
	{
		if (PortConstraintsPredicates.IsOrderFixed(_model.NodePortConstraints(node)))
			return;
		_inLayerPortCount = 0;
		IteratePortsAndCollectInLayerPorts(node, side);
		if (_inLayerPortCount > 0)
			CalculateInLayerPortsBarycenterValues(node);
		_minBarycenter = 0.0;
		_maxBarycenter = 0.0;
		if (_model.Lists.Count(_model.Ports(node)) > 1)
			SortPorts(node);
	}

	/// <summary>
	/// Gives each port of the side, east or west, the mean of the ranks it connects to, outgoing edges counted forwards
	/// and incoming ones backwards, and collects the ports with an in-layer edge instead.
	/// </summary>
	private void IteratePortsAndCollectInLayerPorts(int node, PortSide side)
	{
		var model = _model;
		var lists = model.Lists;
		var items = lists.Items;
		var portIds = model.PortId;
		var portRanks = _portRanks;
		_minBarycenter = 0.0;
		_maxBarycenter = 0.0;
		var layer = model.Layer(node);
		var ports = model.Ports(node);
		var nodePortsStart = lists.Start(ports);
		var nodePortsCount = lists.Count(ports);
		var nodePorts = items.AsSpan(nodePortsStart, nodePortsCount);
		for (var p = 0; p < nodePorts.Length; p++)
		{
			var port = nodePorts[p];
			var portSide = model.Side(port);
			if (portSide != side)
			{
				if ((portSide == PortSide.North || portSide == PortSide.South) && model.PortDummy(port) >= 0)
					throw new InvalidOperationException("A north or south port with a port dummy is not ported.");
				continue;
			}

			var sum = 0.0;
			var inLayer = false;
			var outgoing = model.Outgoing(port);
			var outgoingEdgesStart = lists.Start(outgoing);
			var outgoingEdgesCount = lists.Count(outgoing);
			var outgoingEdges = items.AsSpan(outgoingEdgesStart, outgoingEdgesCount);
			for (var e = 0; e < outgoingEdges.Length && !inLayer; e++)
			{
				var connectedPort = model.Target(outgoingEdges[e]);
				if (model.Layer(model.PortNode(connectedPort)) == layer)
					inLayer = true;
				else
					sum += portRanks[portIds[connectedPort]];
			}

			var incoming = model.Incoming(port);
			var incomingEdgesStart = lists.Start(incoming);
			var incomingEdgesCount = lists.Count(incoming);
			var incomingEdges = items.AsSpan(incomingEdgesStart, incomingEdgesCount);
			for (var e = 0; e < incomingEdges.Length && !inLayer; e++)
			{
				var connectedPort = model.Source(incomingEdges[e]);
				if (model.Layer(model.PortNode(connectedPort)) == layer)
					inLayer = true;
				else
					sum -= portRanks[portIds[connectedPort]];
			}

			if (inLayer)
			{
				_inLayerPorts = RrkScratch.GrowInts(_inLayerPorts, _inLayerPortCount + 1);
				_inLayerPorts[_inLayerPortCount] = port;
				_inLayerPortCount++;
				continue;
			}

			var degree = outgoingEdges.Length + incomingEdges.Length;
			if (degree > 0)
			{
				var id = model.PortId[port];
				_portBarycenter[id] = sum / degree;
				_minBarycenter = JavaMath.Min(_minBarycenter, _portBarycenter[id]);
				_maxBarycenter = JavaMath.Max(_maxBarycenter, _portBarycenter[id]);
			}
		}
	}

	/// <summary>
	/// Puts each port with an in-layer edge above the node's other ports when its in-layer neighbours are mostly above
	/// the node, and below them otherwise.
	/// </summary>
	private void CalculateInLayerPortsBarycenterValues(int node)
	{
		var model = _model;
		var lists = model.Lists;
		var layer = model.Layer(node);
		var nodeIndexInLayer = PositionOf(node) + 1;
		var layerSize = lists.Count(model.LayerNodes(layer)) + 1;
		for (var i = 0; i < _inLayerPortCount; i++)
		{
			var inLayerPort = _inLayerPorts[i];
			var sum = 0;
			var inLayerConnections = 0;
			var incoming = model.Incoming(inLayerPort);
			var incomingCount = lists.Count(incoming);
			var connections = incomingCount + lists.Count(model.Outgoing(inLayerPort));
			for (var c = 0; c < connections; c++)
			{
				var connectedPort = c < incomingCount
					? model.Source(lists.Get(incoming, c))
					: model.Target(lists.Get(model.Outgoing(inLayerPort), c - incomingCount));
				if (model.Layer(model.PortNode(connectedPort)) == layer)
				{
					sum += PositionOf(model.PortNode(connectedPort)) + 1;
					inLayerConnections++;
				}
			}

			var barycenter = (double)sum / inLayerConnections;
			var id = model.PortId[inLayerPort];
			var portSide = model.Side(inLayerPort);
			if (portSide == PortSide.East)
			{
				if (barycenter < nodeIndexInLayer)
					_portBarycenter[id] = _minBarycenter - barycenter;
				else
					_portBarycenter[id] = _maxBarycenter + (layerSize - barycenter);
			}
			else if (portSide == PortSide.West)
			{
				if (barycenter < nodeIndexInLayer)
					_portBarycenter[id] = _maxBarycenter + barycenter;
				else
					_portBarycenter[id] = _minBarycenter - (layerSize - barycenter);
			}
		}
	}

	private int PositionOf(int node)
	{
		var model = _model;
		return _nodePositions[_layerStart[model.LayerId[model.Layer(node)]] + model.NodeId[node]];
	}

	private void UpdateNodePositions(int nodeOrder, int currentIndex)
	{
		var model = _model;
		var lists = model.Lists;
		var layer = lists.Get(nodeOrder, currentIndex);
		var nodesStart = lists.Start(layer);
		var nodesCount = lists.Count(layer);
		var nodes = lists.Items.AsSpan(nodesStart, nodesCount);
		var layerIds = model.LayerId;
		var nodeIds = model.NodeId;
		for (var i = 0; i < nodes.Length; i++)
		{
			var node = nodes[i];
			_nodePositions[_layerStart[layerIds[model.Layer(node)]] + nodeIds[node]] = i;
		}
	}

	private static bool IsNotFirstLayer(int length, int currentIndex, bool isForwardSweep) =>
		isForwardSweep ? currentIndex != 0 : currentIndex != length - 1;

	private static PortType PortTypeFor(bool isForwardSweep) => isForwardSweep ? PortType.Output : PortType.Input;

	/// <summary>Sorts the node's ports by side, and within a side by barycenter, with a barycenter of 0 first.</summary>
	private void SortPorts(int node) => _scratch.SortList(_model.Lists, _model.Ports(node), _comparePorts);

	private int ComparePorts(int port1, int port2)
	{
		var model = _model;
		var side1 = model.Side(port1);
		var side2 = model.Side(port2);
		if (side1 != side2)
			return (int)side1 - (int)side2;
		var port1Bary = _portBarycenter[model.PortId[port1]];
		var port2Bary = _portBarycenter[model.PortId[port2]];
		if (port1Bary == 0 && port2Bary == 0)
			return 0;
		if (port1Bary == 0)
			return -1;
		if (port2Bary == 0)
			return 1;
		return JavaMath.Compare(port1Bary, port2Bary);
	}

	public void InitAtLayerLevel(int l, int nodeOrder)
	{
		var lists = _model.Lists;
		if (l == 0)
			_nodePositionCount = 0;
		var length = lists.Count(lists.Get(nodeOrder, l));
		_layerStart[l] = _nodePositionCount;
		_nodePositions = RrkScratch.GrowInts(_nodePositions, _nodePositionCount + length);
		_nodePositionCount += length;
	}

	public void InitAtNodeLevel(int l, int n, int nodeOrder)
	{
		var model = _model;
		var node = model.Lists.Get(model.Lists.Get(nodeOrder, l), n);
		model.NodeId[node] = n;
		_nodePositions[_layerStart[l] + n] = n;
	}

	public void InitAtPortLevel(int l, int n, int p, int nodeOrder)
	{
		var model = _model;
		var lists = model.Lists;
		var port = lists.Get(model.Ports(lists.Get(lists.Get(nodeOrder, l), n)), p);
		model.PortId[port] = _nPorts;
		_nPorts++;
	}

	public void InitAfterTraversal()
	{
		_portRanks = RrkScratch.GrowDoubles(_portRanks, _nPorts);
		_portBarycenter = RrkScratch.GrowDoubles(_portBarycenter, _nPorts);
		Array.Clear(_portRanks, 0, _nPorts);
		Array.Clear(_portBarycenter, 0, _nPorts);
		_rankedLayer = -1;
	}
}
