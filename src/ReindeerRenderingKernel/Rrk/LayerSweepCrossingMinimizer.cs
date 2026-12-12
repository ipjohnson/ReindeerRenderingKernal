// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>LayerSweepCrossingMinimizer</c> of the type <c>BARYCENTER</c>, P3: orders the nodes of each layer and the
/// ports of each node by sweeping the layers back and forth with <see cref="BarycenterHeuristic"/>, over up to
/// <c>layered.thoroughness</c> randomised tries, and keeps the try with the fewest crossings.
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
/// A graph is swept on its own when its <see cref="LayerSweepTypeDecider"/> says so, as a top-level graph always is.
/// Sweeping into a nested graph from its parent's sweep, <c>sweepInHierarchicalNode</c>, and the port order a nested
/// graph with external ports gives its parent, <c>setPortOrderOnParentGraph</c>, are not ported and are refused, so a
/// run whose nested graphs ask for them waits for them. Mermaid sets no <c>crossingCounterNodeInfluence</c> or
/// <c>crossingCounterPortInfluence</c>, so the tries count crossings only. The minimiser of the other types, which ELK
/// runs for the greedy switch, is not ported.
/// </para>
/// </remarks>
internal sealed class LayerSweepCrossingMinimizer
{
	private const int FirstLength = 16;

	private readonly RrkScratch _scratch;
	private readonly RrkModel _model;
	private GraphInfoHolder[] _graphInfoHolders = new GraphInfoHolder[FirstLength];
	private int _holderCount;
	private int[] _holderOfGraph = new int[FirstLength];
	private int[] _graphsToSweepOn = new int[FirstLength];
	private int _sweepCount;
	private bool[] _orderChanged = new bool[FirstLength];
	private JavaRandom? _random;
	private JavaLong? _randomSeed;

	public LayerSweepCrossingMinimizer(RrkScratch scratch)
	{
		_scratch = scratch;
		_model = scratch.Model;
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
		for (var i = 0; i < _sweepCount; i++)
		{
			var gData = _graphInfoHolders[_graphsToSweepOn[i]]!;
			if (lists.Count(gData.CurrentNodeOrder) > 0)
			{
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
		var gData = new GraphInfoHolder(_scratch, graph, parentGraphData);
		if (index == _graphInfoHolders.Length)
		{
			var grown = new GraphInfoHolder[index * 2];
			for (var g = 0; g < index; g++)
				grown[g] = _graphInfoHolders[g]!;
			_graphInfoHolders = grown;
		}

		_graphInfoHolders[index] = gData;
		_orderChanged = RrkScratch.GrowBools(_orderChanged, index + 1);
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
			gData.CrossMinimizer.SetFirstLayerOrder(gData.CurrentNodeOrder, isForwardSweep);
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
	/// layer in the sweep's direction its nodes by the heuristic and the ports of it and the layer before it.
	/// </summary>
	private void SweepReducingCrossings(GraphInfoHolder graph, bool forward, bool firstSweep)
	{
		var lists = _model.Lists;
		var nodes = graph.CurrentNodeOrder;
		var length = lists.Count(nodes);
		var first = forward ? 0 : length - 1;
		graph.PortDistributor.DistributePortsWhileSweeping(nodes, first, forward);
		SweepInHierarchicalNodes(lists.Get(nodes, first));
		for (var i = forward ? 1 : length - 2; forward ? i < length : i >= 0; i += forward ? 1 : -1)
		{
			graph.CrossMinimizer.MinimizeCrossings(nodes, i, forward, firstSweep && !graph.FirstTryWithInitialOrder);
			graph.PortDistributor.DistributePortsWhileSweeping(nodes, i, forward);
			SweepInHierarchicalNodes(lists.Get(nodes, i));
		}

		_orderChanged[_holderOfGraph[graph.Graph]] = true;
	}

	/// <summary>Refuses a layer with a node whose nested graph is swept into, as <c>sweepInHierarchicalNodes</c> would sweep it.</summary>
	private void SweepInHierarchicalNodes(int layer)
	{
		var model = _model;
		var lists = model.Lists;
		for (var n = 0; n < lists.Count(layer); n++)
		{
			var nested = model.NestedGraph(lists.Get(layer, n));
			if (nested >= 0 && !_graphInfoHolders[_holderOfGraph[nested]]!.DontSweepInto)
				throw new InvalidOperationException("Sweeping into a nested graph, sweepInHierarchicalNode, is not ported.");
		}
	}

	/// <summary>Refuses a nested graph with external ports and a best order, whose parent's ports ELK would sort by it.</summary>
	private static void SetPortOrderOnParentGraph(GraphInfoHolder gData)
	{
		if (gData.HasExternalPorts && gData.BestSweep != null)
			throw new InvalidOperationException("The port order of a nested graph's parent, setPortOrderOnParentGraph, is not ported.");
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
