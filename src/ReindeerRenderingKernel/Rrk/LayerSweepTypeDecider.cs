// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>LayerSweepTypeDecider</c>: decides whether <see cref="LayerSweepCrossingMinimizer"/> sweeps a graph on its
/// own, bottom-up, or sweeps into it from its parent's sweep. A top-level graph is swept on its own. A nested graph is
/// swept into when the paths from its external port dummies outweigh those from its nodes without western ports, by
/// the graph's <c>crossingMinimization.hierarchicalSweepiness</c>.
/// </summary>
/// <remarks>
/// It is an <c>IInitializable</c> of ELK: its <see cref="InitAtLayerLevel"/> sets each layer's
/// <see cref="RrkModel.LayerId"/> to its index and its <see cref="InitAtNodeLevel"/> each node's
/// <see cref="RrkModel.NodeId"/>, which the counters, distributors and heuristic read. A node's counts are three numbers
/// at its place, where ELK holds a <c>NodeInfo</c>. Mermaid sets no sweepiness, so it is ELK's default. ELK reads the
/// side of an external port dummy's <c>ORIGIN</c> port, which <c>CompoundGraphPreprocessor</c> gives the side the
/// dummy's <see cref="RrkModel.ExtPortSide"/> holds and <see cref="GraphTransformer"/> turns with it, so this reads
/// that.
/// </remarks>
internal sealed class LayerSweepTypeDecider
{
	private const int FirstLength = 16;

	/// <summary><c>crossingMinimization.hierarchicalSweepiness</c>'s default.</summary>
	private const double HierarchicalSweepiness = 0.1;

	private readonly RrkModel _model;
	private int _graph;
	private int _nodeOrder;
	private int[] _layerStart = RrkScratch.NoInts;
	private int[] _connectedEdges = RrkScratch.NoInts;
	private int[] _hierarchicalInfluence = RrkScratch.NoInts;
	private int[] _randomInfluence = RrkScratch.NoInts;
	private int _nodeCount;
	private int _pathsToRandom;
	private int _pathsToHierarchical;

	public LayerSweepTypeDecider(RrkModel model, int graph, int nodeOrder)
	{
		_model = model;
		Reset(graph, nodeOrder);
	}

	/// <summary>A decider to <see cref="Reset"/> before use.</summary>
	public LayerSweepTypeDecider(RrkModel model)
	{
		_model = model;
	}

	/// <summary>Readies the decider for <paramref name="graph"/> and its order as a new one, keeping its arrays.</summary>
	public void Reset(int graph, int nodeOrder)
	{
		_graph = graph;
		_nodeOrder = nodeOrder;
		var layers = _model.Lists.Count(nodeOrder);
		_layerStart = RrkScratch.GrowInts(_layerStart, layers);
		Array.Clear(_layerStart, 0, layers);
		_nodeCount = 0;
		_pathsToRandom = 0;
		_pathsToHierarchical = 0;
	}

	/// <summary>
	/// Whether the graph is swept on its own, as <c>useBottomUp</c>: when the sweepiness forces it, for a top-level
	/// graph, a parent with a fixed port order or fewer than two ports on each of its east and west sides, and otherwise
	/// by the paths.
	/// </summary>
	public bool UseBottomUp(bool crossMinDeterministic)
	{
		var model = _model;
		var lists = model.Lists;
		var boundary = HierarchicalSweepiness;
		var parent = model.ParentNode(_graph);
		if (boundary < -1 || parent < 0 || PortConstraintsPredicates.IsOrderFixed(model.NodePortConstraints(parent))
			|| FewerThanTwoInOutEdges(parent))
		{
			return true;
		}

		if (crossMinDeterministic)
			return false;

		_pathsToRandom = 0;
		_pathsToHierarchical = 0;
		var nsPortDummies = lists.Create();
		for (var l = 0; l < lists.Count(_nodeOrder); l++)
		{
			var layer = lists.Get(_nodeOrder, l);
			for (var n = 0; n < lists.Count(layer); n++)
			{
				var node = lists.Get(layer, n);
				if (model.TypeOf(node) == NodeType.NorthSouthPort)
				{
					lists.Add(nsPortDummies, node);
					continue;
				}

				var current = InfoOf(node);
				if (model.TypeOf(node) == NodeType.ExternalPort)
				{
					_hierarchicalInfluence[current] = 1;
					if (model.ExtPortSide(node) == PortSide.East)
						_pathsToHierarchical += _connectedEdges[current];
				}
				else if (HasNoConnectedPorts(node, PortSide.West))
				{
					_randomInfluence[current] = 1;
				}
				else if (HasNoConnectedPorts(node, PortSide.East))
				{
					_pathsToRandom += _connectedEdges[current];
				}

				var ports = model.Ports(node);
				for (var p = 0; p < lists.Count(ports); p++)
				{
					var outgoing = model.Outgoing(lists.Get(ports, p));
					for (var e = 0; e < lists.Count(outgoing); e++)
					{
						CountPathsAndTransfer(current, model.PortNode(model.Target(lists.Get(outgoing, e))));
					}
				}

				TransferToPortDummies(node, PortSide.North, current);
				TransferToPortDummies(node, PortSide.South, current);
			}

			for (var d = 0; d < lists.Count(nsPortDummies); d++)
			{
				var node = lists.Get(nsPortDummies, d);
				var current = InfoOf(node);
				var ports = model.Ports(node);
				for (var p = 0; p < lists.Count(ports); p++)
				{
					var outgoing = model.Outgoing(lists.Get(ports, p));
					for (var e = 0; e < lists.Count(outgoing); e++)
					{
						CountPathsAndTransfer(current, model.PortNode(model.Target(lists.Get(outgoing, e))));
					}
				}
			}

			lists.Clear(nsPortDummies);
		}

		double allPaths = _pathsToRandom + _pathsToHierarchical;
		var normalized = allPaths == 0 ? double.PositiveInfinity : (_pathsToRandom - _pathsToHierarchical) / allPaths;
		return normalized >= boundary;
	}

	public void InitAtLayerLevel(int l, int nodeOrder)
	{
		var model = _model;
		var lists = model.Lists;
		var layer = lists.Get(nodeOrder, l);
		model.LayerId[model.Layer(lists.Get(layer, 0))] = l;
		if (l == 0)
			_nodeCount = 0;
		_layerStart[l] = _nodeCount;
		_nodeCount += lists.Count(layer);
		_connectedEdges = RrkScratch.GrowInts(_connectedEdges, _nodeCount);
		_hierarchicalInfluence = RrkScratch.GrowInts(_hierarchicalInfluence, _nodeCount);
		_randomInfluence = RrkScratch.GrowInts(_randomInfluence, _nodeCount);
	}

	public void InitAtNodeLevel(int l, int n, int nodeOrder)
	{
		var model = _model;
		var lists = model.Lists;
		var node = lists.Get(lists.Get(nodeOrder, l), n);
		model.NodeId[node] = n;
		var index = _layerStart[l] + n;
		_connectedEdges[index] = 0;
		_hierarchicalInfluence[index] = 0;
		_randomInfluence[index] = 0;
	}

	/// <summary>Counts a path to the port dummy of each of the node's ports on <paramref name="side"/> and passes the counts on to it.</summary>
	private void TransferToPortDummies(int node, PortSide side, int current)
	{
		var model = _model;
		var ports = model.Ports(node);
		var end = model.PortSideEnd(node, side);
		for (var p = model.PortSideStart(node, side); p < end; p++)
		{
			var dummy = model.PortDummy(model.Lists.Get(ports, p));
			if (dummy >= 0)
				CountPathsAndTransfer(current, dummy);
		}
	}

	/// <summary>Adds the node's influences to the paths and passes its counts on to <paramref name="target"/>.</summary>
	private void CountPathsAndTransfer(int current, int target)
	{
		_pathsToRandom += _randomInfluence[current];
		_pathsToHierarchical += _hierarchicalInfluence[current];
		TransferInfoTo(current, target);
	}

	private void TransferInfoTo(int current, int target)
	{
		var info = InfoOf(target);
		_hierarchicalInfluence[info] += _hierarchicalInfluence[current];
		_randomInfluence[info] += _randomInfluence[current];
		_connectedEdges[info] += _connectedEdges[current];
		_connectedEdges[info]++;
	}

	/// <summary>Whether the node has no port on <paramref name="side"/> with a connected edge, as <c>hasNoWesternPorts</c> and <c>hasNoEasternPorts</c>.</summary>
	private bool HasNoConnectedPorts(int node, PortSide side)
	{
		var model = _model;
		var ports = model.Ports(node);
		var end = model.PortSideEnd(node, side);
		for (var p = model.PortSideStart(node, side); p < end; p++)
		{
			if (model.Degree(model.Lists.Get(ports, p)) > 0)
				return false;
		}

		return true;
	}

	private bool FewerThanTwoInOutEdges(int parent)
	{
		var model = _model;
		return model.PortSideEnd(parent, PortSide.East) - model.PortSideStart(parent, PortSide.East) < 2
			&& model.PortSideEnd(parent, PortSide.West) - model.PortSideStart(parent, PortSide.West) < 2;
	}

	/// <summary>The place of the node's counts, by its layer's <see cref="RrkModel.LayerId"/> and its <see cref="RrkModel.NodeId"/>, as <c>nodeInfoFor</c>.</summary>
	private int InfoOf(int node)
	{
		var model = _model;
		return _layerStart[model.LayerId[model.Layer(node)]] + model.NodeId[node];
	}
}
