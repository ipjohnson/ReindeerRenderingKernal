// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>LayerSweepCrossingMinimizer</c>. Of the type <see cref="CrossMinType.Barycenter"/> it is P3: it orders the
/// nodes of each layer and the ports of each node by sweeping the layers back and forth with
/// <see cref="BarycenterHeuristic"/>, over up to <c>layered.thoroughness</c> randomised tries, and keeps the try with the
/// fewest crossings. Of the type <see cref="CrossMinType.TwoSidedGreedySwitch"/> it is the processor of that name, which
/// sweeps back and forth with <see cref="GreedySwitchHeuristic"/> until a sweep switches nothing.
/// </summary>
/// <remarks>
/// <para>
/// It draws from the run's top-level graph's <see cref="RrkModel.GraphRandom"/> where ELK draws: a <c>nextLong</c> that
/// <see cref="Initialize"/> keeps as the seed, a <c>nextBoolean</c> per <see cref="GraphInfoHolder"/> for its port
/// distributor from that graph's own source, then for each graph swept on its own a <c>setSeed</c> with the kept seed,
/// and a <c>nextBoolean</c> per try for its first direction. A graph that considers model order keeps its initial order
/// on its first try when that has no crossing, and otherwise sweeps forwards from it. Every later try orders its first
/// layer at random.
/// </para>
/// <para>
/// A graph is swept on its own when its <see cref="LayerSweepTypeDecider"/> says so, as a top-level graph always is, and
/// the graphs swept on their own run bottom-up. Any other nested graph is swept from its parent's sweep each time the
/// sweep reaches its node, with its own random source, and its crossings count in its parent's. Once a nested graph
/// with external ports has its best try, its parent node's east and west ports take the order of its dummies and the
/// node's port order is fixed. Mermaid sets no <c>crossingCounterNodeInfluence</c> or
/// <c>crossingCounterPortInfluence</c>, so the tries count crossings only.
/// </para>
/// <para>
/// The greedy switch is deterministic and never adds crossings, so it makes one run, as
/// <c>minimizeCrossingsNoCounter</c>: it draws the kept seed, which it does not use, and a <c>nextBoolean</c> for its
/// first direction, with no <c>setSeed</c>, and keeps the order of its last sweep.
/// </para>
/// </remarks>
internal sealed class LayerSweepCrossingMinimizer
{
	private const int FirstLength = 16;

	private readonly RrkScratch _scratch;
	private readonly RrkModel _model;
	private readonly CrossMinType _crossMinType;
	private GraphInfoHolder?[] _graphInfoHolders = new GraphInfoHolder?[FirstLength];
	private int _holderCount;
	private int[] _holderOfGraph = RrkScratch.NoInts;
	private int[] _graphsToSweepOn = RrkScratch.NoInts;
	private int _sweepCount;
	private bool[] _orderChanged = RrkScratch.NoBools;
	private int[] _sortedDummies = RrkScratch.NoInts;
	private JavaRandom? _random;
	private JavaLong? _randomSeed;

	public LayerSweepCrossingMinimizer(RrkScratch scratch, CrossMinType crossMinType)
	{
		_scratch = scratch;
		_model = scratch.Model;
		_crossMinType = crossMinType;
	}

	/// <summary>The number of graphs the last <see cref="Process"/> held, ELK's <c>getGraphData</c>.</summary>
	public int HolderCount => _holderCount;

	/// <summary>The holder of the graph at <paramref name="index"/> of the breadth-first order of the last <see cref="Process"/>.</summary>
	public GraphInfoHolder Holder(int index) => _graphInfoHolders[index]!;

	/// <summary>
	/// Orders the graph and its nested graphs, as <c>process</c>. A graph whose layers hold no node is left as it is, and
	/// so is a graph of one node that does not include its children.
	/// </summary>
	public void Process(int graph)
	{
		var model = _model;
		var lists = model.Lists;
		var layers = model.Layers(graph);
		var emptyGraph = true;
		for (var l = 0; l < lists.Count(layers); l++)
		{
			if (lists.Count(model.LayerNodes(lists.Get(layers, l))) > 0)
				emptyGraph = false;
		}

		var singleNode = lists.Count(layers) == 1 && lists.Count(model.LayerNodes(lists.Get(layers, 0))) == 1;
		var hierarchicalLayout = model.GraphHierarchy(graph) == HierarchyHandling.IncludeChildren;
		if (emptyGraph || (singleNode && !hierarchicalLayout))
			return;

		Initialize(graph);
		var deterministic = _graphInfoHolders[_graphsToSweepOn[0]]!.CrossMinDeterministic;
		for (var i = 0; i < _sweepCount; i++)
		{
			var gData = _graphInfoHolders[_graphsToSweepOn[i]]!;
			if (lists.Count(gData.CurrentNodeOrder) > 0)
			{
				if (deterministic)
					MinimizeCrossingsNoCounter(gData);
				else
					CompareDifferentRandomizedLayouts(gData);
				if (gData.Parent >= 0)
					SetPortOrderOnParentGraph(gData);
			}
		}

		TransferNodeAndPortOrdersToGraph();
	}

	/// <summary>
	/// Draws the seed and makes a holder for the graph and each nested graph in breadth-first order, as
	/// <c>initialize</c>. A graph swept on its own goes to the front of the graphs to sweep on, so they run bottom-up.
	/// </summary>
	private void Initialize(int rootGraph)
	{
		var model = _model;
		var lists = model.Lists;
		var random = model.GraphRandom(rootGraph);
		_random = random;
		_randomSeed = random.NextLong();
		_holderOfGraph = RrkScratch.GrowInts(_holderOfGraph, model.GraphCount);
		_holderCount = 0;
		_sweepCount = 0;
		AddHolder(rootGraph);
		var i = 0;
		while (i < _holderCount)
		{
			var gData = _graphInfoHolders[i]!;
			i++;
			var children = gData.ChildGraphs;
			for (var c = 0; c < lists.Count(children); c++)
				AddHolder(lists.Get(children, c));
		}
	}

	private void AddHolder(int graph)
	{
		var model = _model;
		var index = _holderCount;
		var parent = model.ParentNode(graph);
		var parentGraphData = parent < 0 ? null : _graphInfoHolders[_holderOfGraph[model.NodeGraph(parent)]];
		_holderOfGraph[graph] = index;
		if (index == _graphInfoHolders.Length)
		{
			var grown = new GraphInfoHolder?[index * 2];
			for (var g = 0; g < index; g++)
				grown[g] = _graphInfoHolders[g]!;
			_graphInfoHolders = grown;
		}

		var gData = _graphInfoHolders[index];
		if (gData == null)
		{
			gData = new GraphInfoHolder(_scratch, graph, _crossMinType, parentGraphData);
			_graphInfoHolders[index] = gData;
		}
		else
		{
			gData.Reset(graph, parentGraphData);
		}

		_orderChanged = RrkScratch.GrowBools(_orderChanged, index + 1);
		_orderChanged[index] = false;
		_holderCount = index + 1;
		if (gData.DontSweepInto)
		{
			_graphsToSweepOn = RrkScratch.GrowInts(_graphsToSweepOn, _sweepCount + 1);
			Array.Copy(_graphsToSweepOn, 0, _graphsToSweepOn, 1, _sweepCount);
			_graphsToSweepOn[0] = index;
			_sweepCount++;
		}
	}

	/// <summary>
	/// The run of a heuristic that never adds crossings, as <c>minimizeCrossingsNoCounter</c>: from a drawn direction, the
	/// first layer and a sweep, then the other way, until a sweep and its first layer change nothing.
	/// </summary>
	private void MinimizeCrossingsNoCounter(GraphInfoHolder gData)
	{
		var isForwardSweep = _random!.NextBoolean();
		var improved = true;
		while (improved)
		{
			improved = SetFirstLayerOrder(gData, gData.CurrentNodeOrder, isForwardSweep);
			improved |= SweepReducingCrossings(gData, isForwardSweep, false);
			isForwardSweep = !isForwardSweep;
		}

		SetCurrentlyBestNodeOrders();
	}

	/// <summary>
	/// The tries on one graph, as <c>compareDifferentRandomizedLayouts</c>: the root's source seeded again with the kept
	/// seed, then up to the graph's thoroughness of tries, keeping the orders of each try with fewer crossings than all
	/// before it and stopping at one without a crossing.
	/// </summary>
	private void CompareDifferentRandomizedLayouts(GraphInfoHolder gData)
	{
		var model = _model;
		_random!.SetSeedLong(_randomSeed!);
		Array.Clear(_orderChanged, 0, _holderCount);
		var bestCrossings = int.MaxValue;
		if (model.ConsidersModelOrder(gData.Graph))
			gData.FirstTryWithInitialOrder = true;
		var thoroughness = model.Thoroughness(gData.Graph);
		for (var i = 0; i < thoroughness; i++)
		{
			var crossings = MinimizeCrossingsWithCounter(gData);
			if (crossings < bestCrossings)
			{
				bestCrossings = crossings;
				SaveAllNodeOrdersOfChangedGraphs();
				if (bestCrossings == 0)
					break;
			}
		}
	}

	/// <summary>
	/// One try, as <c>minimizeCrossingsWithCounter</c>: a first sweep in the drawn direction, or forwards from the initial
	/// order on a first try with it, then sweeps in turn the other way while they lower the crossings. Returns the
	/// crossings of the last order kept.
	/// </summary>
	private int MinimizeCrossingsWithCounter(GraphInfoHolder gData)
	{
		var model = _model;
		var isForwardSweep = _random!.NextBoolean();
		var initialCrossings = CountCurrentNumberOfCrossings(gData);
		if (initialCrossings == 0 && gData.FirstTryWithInitialOrder)
			return 0;
		if (!gData.FirstTryWithInitialOrder || !model.ConsidersModelOrder(gData.Graph))
			SetFirstLayerOrder(gData, gData.CurrentNodeOrder, isForwardSweep);
		else
			isForwardSweep = true;
		SweepReducingCrossings(gData, isForwardSweep, true);
		gData.FirstTryWithInitialOrder = false;

		var crossingsInGraph = CountCurrentNumberOfCrossings(gData);
		int oldNumberOfCrossings;
		do
		{
			SetCurrentlyBestNodeOrders();
			if (crossingsInGraph == 0)
				return 0;
			isForwardSweep = !isForwardSweep;
			oldNumberOfCrossings = crossingsInGraph;
			SweepReducingCrossings(gData, isForwardSweep, false);
			crossingsInGraph = CountCurrentNumberOfCrossings(gData);
		}
		while (oldNumberOfCrossings > crossingsInGraph);

		return oldNumberOfCrossings;
	}

	/// <summary>The crossings of the graph's order and of the nested graphs swept into from it, as <c>countCurrentNumberOfCrossings</c>.</summary>
	private int CountCurrentNumberOfCrossings(GraphInfoHolder currentGraph)
	{
		var lists = _model.Lists;
		var totalCrossings = currentGraph.CrossCounter.CountAllCrossings(currentGraph.CurrentNodeOrder);
		var children = currentGraph.ChildGraphs;
		for (var c = 0; c < lists.Count(children); c++)
		{
			var child = _graphInfoHolders[_holderOfGraph[lists.Get(children, c)]]!;
			if (!child.DontSweepInto)
				totalCrossings += CountCurrentNumberOfCrossings(child);
		}

		return totalCrossings;
	}

	/// <summary>
	/// One sweep over the layers, as <c>sweepReducingCrossings</c>: the ports of the first layer, then for each later
	/// layer in the sweep's direction its nodes by the heuristic and the ports of it and the layer before it. Returns
	/// whether any of them changed an order.
	/// </summary>
	private bool SweepReducingCrossings(GraphInfoHolder graph, bool forward, bool firstSweep)
	{
		var lists = _model.Lists;
		var nodes = graph.CurrentNodeOrder;
		var length = lists.Count(nodes);
		var first = forward ? 0 : length - 1;

		// ChildGraphs holds the nested graph of each node of the order, so without one no node has a graph to sweep into.
		var hasNestedGraphs = lists.Count(graph.ChildGraphs) > 0;
		var improved = DistributePortsWhileSweeping(graph, nodes, first, forward);
		if (hasNestedGraphs)
			improved |= SweepInHierarchicalNodes(lists.Get(nodes, first), forward, firstSweep);
		for (var i = forward ? 1 : length - 2; forward ? i < length : i >= 0; i += forward ? 1 : -1)
		{
			_scratch.Tick();
			improved |= MinimizeCrossings(graph, nodes, i, forward, firstSweep && !graph.FirstTryWithInitialOrder);
			improved |= DistributePortsWhileSweeping(graph, nodes, i, forward);
			if (hasNestedGraphs)
				improved |= SweepInHierarchicalNodes(lists.Get(nodes, i), forward, firstSweep);
		}

		_orderChanged[_holderOfGraph[graph.Graph]] = true;
		return improved;
	}

	/// <summary><c>crossMinimizer().setFirstLayerOrder</c> of the graph's heuristic.</summary>
	private static bool SetFirstLayerOrder(GraphInfoHolder graph, int order, bool isForwardSweep) =>
		graph.GreedySwitch != null
			? graph.GreedySwitch.SetFirstLayerOrder(order, isForwardSweep)
			: graph.CrossMinimizer!.SetFirstLayerOrder(order, isForwardSweep);

	/// <summary><c>crossMinimizer().minimizeCrossings</c> of the graph's heuristic.</summary>
	private static bool MinimizeCrossings(GraphInfoHolder graph, int order, int freeLayerIndex, bool forwardSweep, bool isFirstSweep) =>
		graph.GreedySwitch != null
			? graph.GreedySwitch.MinimizeCrossings(order, freeLayerIndex)
			: graph.CrossMinimizer!.MinimizeCrossings(order, freeLayerIndex, forwardSweep, isFirstSweep);

	/// <summary><c>portDistributor().distributePortsWhileSweeping</c> of the graph's distributor.</summary>
	private static bool DistributePortsWhileSweeping(GraphInfoHolder graph, int order, int freeLayerIndex, bool isForwardSweep) =>
		graph.GreedyDistributor != null
			? graph.GreedyDistributor.DistributePortsWhileSweeping(order, freeLayerIndex, isForwardSweep)
			: graph.PortDistributor!.DistributePortsWhileSweeping(order, freeLayerIndex, isForwardSweep);

	/// <summary>Sweeps into the nested graph of each node of the layer that is not swept on its own, as <c>sweepInHierarchicalNodes</c>.</summary>
	private bool SweepInHierarchicalNodes(int layer, bool isForwardSweep, bool isFirstSweep)
	{
		var model = _model;
		var lists = model.Lists;
		var improved = false;
		for (var n = 0; n < lists.Count(layer); n++)
		{
			_scratch.Tick();
			var node = lists.Get(layer, n);
			var nested = model.NestedGraph(node);
			if (nested >= 0 && !_graphInfoHolders[_holderOfGraph[nested]]!.DontSweepInto)
				improved |= SweepInHierarchicalNode(isForwardSweep, node, isFirstSweep);
		}

		return improved;
	}

	/// <summary>
	/// One sweep of the node's nested graph from its parent's sweep, as <c>sweepInHierarchicalNode</c>: the external port
	/// dummies of its first layer in the order of the node's ports on the side the sweep enters from, or else its first
	/// layer at random from its own source, then the sweep, then the node's ports on the side it leaves by in the order
	/// of the dummies of the last layer.
	/// </summary>
	private bool SweepInHierarchicalNode(bool isForwardSweep, int node, bool isFirstSweep)
	{
		var model = _model;
		var lists = model.Lists;
		var nestedGraph = _graphInfoHolders[_holderOfGraph[model.NestedGraph(node)]]!;
		var nestedGraphNodeOrder = nestedGraph.CurrentNodeOrder;
		var startIndex = isForwardSweep ? 0 : lists.Count(nestedGraphNodeOrder) - 1;
		var startLayer = lists.Get(nestedGraphNodeOrder, startIndex);
		var firstNode = lists.Get(startLayer, 0);
		if (model.TypeOf(firstNode) == NodeType.ExternalPort)
			SortPortDummiesByPortPositions(node, startLayer, isForwardSweep ? PortSide.West : PortSide.East);
		else
			SetFirstLayerOrder(nestedGraph, nestedGraphNodeOrder, isForwardSweep);

		var improved = SweepReducingCrossings(nestedGraph, isForwardSweep, isFirstSweep);
		SortPortsByDummyPositionsInLastLayer(nestedGraphNodeOrder, null, nestedGraph.Parent, isForwardSweep);
		return improved;
	}

	/// <summary>
	/// Puts the external port dummies of the layer in the order of the parent node's ports on the side that have inside
	/// connections, taken in <c>CrossMinUtil.inNorthSouthEastWestOrder</c>, as <c>sortPortDummiesByPortPositions</c>.
	/// </summary>
	private void SortPortDummiesByPortPositions(int parentNode, int layerCloseToNodeEdge, PortSide side)
	{
		var model = _model;
		var lists = model.Lists;
		var length = lists.Count(layerCloseToNodeEdge);
		_sortedDummies = RrkScratch.GrowInts(_sortedDummies, length);
		var ports = model.Ports(parentNode);
		var start = model.PortSideStart(parentNode, side);
		var end = side == PortSide.Undefined ? start : model.PortSideEnd(parentNode, side);
		var inOrder = side == PortSide.East || side == PortSide.North;
		var i = 0;
		for (var k = 0; k < end - start; k++)
		{
			var port = lists.Get(ports, inOrder ? start + k : end - 1 - k);
			if (!model.HasInsideConnections(port))
				continue;
			if (i == length)
				throw new InvalidOperationException("More hierarchical ports than external port dummies.");
			_sortedDummies[i] = model.PortDummy(port);
			i++;
		}

		if (i < length)
			throw new InvalidOperationException("Fewer hierarchical ports than external port dummies.");
		for (var n = 0; n < length; n++)
			lists.Set(layerCloseToNodeEdge, n, _sortedDummies[n]);
	}

	/// <summary>
	/// Gives the parent's east ports, or west ports, with inside connections the order of the external port dummies of the
	/// order's last layer, or first, as <c>sortPortsByDummyPositionsInLastLayer</c>. The order is the list
	/// <paramref name="nodeOrder"/>, or <paramref name="copy"/> when it is not null.
	/// </summary>
	private void SortPortsByDummyPositionsInLastLayer(int nodeOrder, SweepCopy? copy, int parent, bool onRightMostLayer)
	{
		var model = _model;
		var lists = model.Lists;
		var layerCount = copy != null ? copy.LayerCount : lists.Count(nodeOrder);
		var endIndex = onRightMostLayer ? layerCount - 1 : 0;
		var lastLayer = copy != null ? -1 : lists.Get(nodeOrder, endIndex);
		var length = copy != null ? copy.LayerLength(endIndex) : lists.Count(lastLayer);
		var j = onRightMostLayer ? 0 : length - 1;
		if (model.TypeOf(copy != null ? copy.Node(endIndex, j) : lists.Get(lastLayer, j)) != NodeType.ExternalPort)
			return;

		var side = onRightMostLayer ? PortSide.East : PortSide.West;
		var ports = model.Ports(parent);
		for (var i = 0; i < lists.Count(ports); i++)
		{
			var port = lists.Get(ports, i);
			if (model.Side(port) == side && model.HasInsideConnections(port))
			{
				var dummy = copy != null ? copy.Node(endIndex, j) : lists.Get(lastLayer, j);
				lists.Set(ports, i, model.OriginPort(dummy));
				j += onRightMostLayer ? 1 : -1;
			}
		}
	}

	/// <summary>
	/// Gives the parent node of a graph with external ports the port order of the graph's best try on its east and west
	/// sides and fixes its port order, as <c>setPortOrderOnParentGraph</c>.
	/// </summary>
	private void SetPortOrderOnParentGraph(GraphInfoHolder gData)
	{
		var bestSweep = gData.BestSweep;
		if (!gData.HasExternalPorts || bestSweep == null)
			return;
		SortPortsByDummyPositionsInLastLayer(-1, bestSweep, gData.Parent, true);
		SortPortsByDummyPositionsInLastLayer(-1, bestSweep, gData.Parent, false);
		_model.SetPortConstraints(gData.Parent, PortConstraints.FixedOrder);
	}

	private void SaveAllNodeOrdersOfChangedGraphs()
	{
		for (var g = 0; g < _holderCount; g++)
		{
			if (!_orderChanged[g])
				continue;
			var graph = _graphInfoHolders[g]!;
			graph.Best.CopyFrom(graph.CurrentlyBest);
			graph.HasBest = true;
		}
	}

	private void SetCurrentlyBestNodeOrders()
	{
		for (var g = 0; g < _holderCount; g++)
		{
			if (!_orderChanged[g])
				continue;
			var graph = _graphInfoHolders[g]!;
			graph.CurrentlyBest.Copy(graph.CurrentNodeOrder);
			graph.HasCurrentlyBest = true;
		}
	}

	private void TransferNodeAndPortOrdersToGraph()
	{
		for (var g = 0; g < _holderCount; g++)
		{
			var gData = _graphInfoHolders[g]!;
			var bestSweep = gData.BestSweep;
			if (bestSweep != null)
				bestSweep.TransferNodeAndPortOrdersToGraph(gData.Graph, true);
		}
	}
}
