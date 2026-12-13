// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>GreedySwitchHeuristic</c> of the type <c>TWO_SIDED_GREEDY_SWITCH</c>: walks down the free layer and switches
/// each pair of neighbouring nodes that <see cref="SwitchDecider"/> finds to have fewer crossings switched, counting the
/// layers on both sides, and walks again until a walk switches nothing.
/// </summary>
/// <remarks>
/// It is deterministic and never adds crossings, so <see cref="LayerSweepCrossingMinimizer"/> sweeps with it without
/// counting, and it draws nothing. ELK makes a new <see cref="SwitchDecider"/> and <see cref="CrossingMatrixFiller"/>
/// for each free layer, and the heuristic readies one of each again instead. The one-sided type, which mermaid's options
/// never choose, is not ported.
/// </remarks>
internal sealed class GreedySwitchHeuristic
{
	private readonly RrkScratch _scratch;
	private readonly RrkModel _model;
	private readonly GraphInfoHolder _graphData;
	private readonly CrossingMatrixFiller _crossingMatrixFiller;
	private SwitchDecider? _switchDecider;
	private int[] _portPositions = RrkScratch.NoInts;
	private int _currentNodeOrder;
	private int _nPorts;

	public GreedySwitchHeuristic(RrkScratch scratch, GraphInfoHolder graphData)
	{
		_scratch = scratch;
		_model = scratch.Model;
		_graphData = graphData;
		_crossingMatrixFiller = new CrossingMatrixFiller(scratch);
	}

	/// <summary>Readies the heuristic for a new walk as a new one, keeping its arrays.</summary>
	public void Reset() => _nPorts = 0;

	/// <summary>
	/// Switches in the free layer until a walk switches nothing, as <c>minimizeCrossings</c>, which the two-sided type does
	/// not give the sweep's direction. Returns whether it switched.
	/// </summary>
	public bool MinimizeCrossings(int order, int freeLayerIndex)
	{
		SetUp(order, freeLayerIndex);
		var improved = false;
		bool continueSwitching;
		do
		{
			continueSwitching = SweepDownwardInLayer(freeLayerIndex);
			improved |= continueSwitching;
		}
		while (continueSwitching);
		return improved;
	}

	/// <summary>One walk down the sweep's first layer, as <c>setFirstLayerOrder</c>. Returns whether it switched.</summary>
	public bool SetFirstLayerOrder(int currentOrder, bool isForwardSweep)
	{
		var startIndex = isForwardSweep ? 0 : _model.Lists.Count(currentOrder) - 1;
		SetUp(currentOrder, startIndex);
		return SweepDownwardInLayer(startIndex);
	}

	public void InitAtLayerLevel(int l, int nodeOrder)
	{
		var model = _model;
		var lists = model.Lists;
		model.LayerId[model.Layer(lists.Get(lists.Get(nodeOrder, l), 0))] = l;
	}

	public void InitAtPortLevel() => _nPorts++;

	/// <summary>Makes the port positions the deciders' in-layer counters share, one per port the walk counted.</summary>
	public void InitAfterTraversal()
	{
		_portPositions = RrkScratch.GrowInts(_portPositions, _nPorts);
		Array.Clear(_portPositions, 0, _nPorts);
		if (_switchDecider == null)
			_switchDecider = new SwitchDecider(_scratch, _portPositions);
		else
			_switchDecider.Reset(_portPositions);
	}

	private void SetUp(int order, int freeLayerIndex)
	{
		_currentNodeOrder = order;
		_crossingMatrixFiller.Init(order, freeLayerIndex);
		_switchDecider!.Init(freeLayerIndex, order, _crossingMatrixFiller, _graphData);
	}

	private bool SweepDownwardInLayer(int layerIndex)
	{
		var lists = _model.Lists;
		var continueSwitching = false;
		var lengthOfFreeLayer = lists.Count(lists.Get(_currentNodeOrder, layerIndex));
		for (var upperNodeIndex = 0; upperNodeIndex < lengthOfFreeLayer - 1; upperNodeIndex++)
			continueSwitching |= SwitchIfImproves(layerIndex, upperNodeIndex, upperNodeIndex + 1);
		return continueSwitching;
	}

	private bool SwitchIfImproves(int layerIndex, int upperNodeIndex, int lowerNodeIndex)
	{
		if (!_switchDecider!.DoesSwitchReduceCrossings(upperNodeIndex, lowerNodeIndex))
			return false;
		ExchangeNodes(upperNodeIndex, lowerNodeIndex, layerIndex);
		return true;
	}

	private void ExchangeNodes(int indexOne, int indexTwo, int layerIndex)
	{
		var lists = _model.Lists;
		var layer = lists.Get(_currentNodeOrder, layerIndex);
		_switchDecider!.NotifyOfSwitch(lists.Get(layer, indexOne), lists.Get(layer, indexTwo));
		var temp = lists.Get(layer, indexTwo);
		lists.Set(layer, indexTwo, lists.Get(layer, indexOne));
		lists.Set(layer, indexOne, temp);
	}
}
