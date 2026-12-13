// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>GreedyPortDistributor</c>, the port distributor of the two-sided greedy switch: on each node of the layer
/// whose port order is free, switches each pair of neighbouring ports on the side the sweep comes from that has fewer
/// crossings switched, and walks the side again until a walk switches nothing.
/// </summary>
/// <remarks>
/// <see cref="LayerSweepCrossingMinimizer"/> fixes the port order of every node it orders, and ELK runs the greedy switch
/// after it, so on mermaid's graphs the distributor finds no free node. A node with a nested graph would count the
/// crossings inside it too, but the greedy switch runs only on a graph laid out on its own, which has none, so that count
/// is not ported and such a node is refused.
/// </remarks>
internal sealed class GreedyPortDistributor
{
	private readonly RrkScratch _scratch;
	private readonly RrkModel _model;
	private CrossingsCounter? _crossingsCounter;
	private int[] _portPositions = RrkScratch.NoInts;
	private int _nPorts;

	public GreedyPortDistributor(RrkScratch scratch)
	{
		_scratch = scratch;
		_model = scratch.Model;
	}

	/// <summary>Readies the distributor for a new walk as a new one, keeping its arrays.</summary>
	public void Reset() => _nPorts = 0;

	/// <summary>Distributes the ports of the layer's nodes on the side the sweep comes from, as <c>distributePortsWhileSweeping</c>.</summary>
	public bool DistributePortsWhileSweeping(int nodeOrder, int currentIndex, bool isForwardSweep)
	{
		Initialize(nodeOrder, currentIndex, isForwardSweep);
		return DistributePortsInLayer(nodeOrder, currentIndex, isForwardSweep);
	}

	public void InitAtNodeLevel(int l, int n, int nodeOrder)
	{
		var model = _model;
		var lists = model.Lists;
		_nPorts += lists.Count(model.Ports(lists.Get(lists.Get(nodeOrder, l), n)));
	}

	public void InitAfterTraversal()
	{
		_portPositions = RrkScratch.GrowInts(_portPositions, _nPorts);
		Array.Clear(_portPositions, 0, _nPorts);
		if (_crossingsCounter == null)
			_crossingsCounter = new CrossingsCounter(_scratch, _portPositions);
		else
			_crossingsCounter.Reset(_portPositions);
	}

	private bool DistributePortsInLayer(int nodeOrder, int currentIndex, bool isForwardSweep)
	{
		var model = _model;
		var lists = model.Lists;
		var side = isForwardSweep ? PortSide.West : PortSide.East;
		var improved = false;
		var layer = lists.Get(nodeOrder, currentIndex);
		for (var n = 0; n < lists.Count(layer); n++)
		{
			var node = lists.Get(layer, n);
			if (PortConstraintsPredicates.IsOrderFixed(model.NodePortConstraints(node)))
				continue;
			if (model.PortSideEnd(node, side) > model.PortSideStart(node, side) && model.NestedGraph(node) >= 0)
				throw new InvalidOperationException("The crossings inside a nested graph that a port switch causes are not ported.");
			improved |= DistributePortsOnNode(node, side);
		}

		return improved;
	}

	/// <summary>
	/// <c>distributePortsOnNode</c>: walks the side's ports from the top, which is the side's view reversed on the west
	/// side, and switches each pair that has fewer crossings switched, until a walk switches nothing.
	/// </summary>
	private bool DistributePortsOnNode(int node, PortSide side)
	{
		var model = _model;
		var lists = model.Lists;
		var ports = model.Ports(node);
		var start = model.PortSideStart(node, side);
		var end = model.PortSideEnd(node, side);
		var reversed = side == PortSide.South || side == PortSide.West;
		var improved = false;
		bool continueSwitching;
		do
		{
			continueSwitching = false;
			for (var i = 0; i < end - start - 1; i++)
			{
				var upper = reversed ? end - 1 - i : start + i;
				var lower = reversed ? end - 2 - i : start + i + 1;
				var upperPort = lists.Get(ports, upper);
				var lowerPort = lists.Get(ports, lower);
				var counter = _crossingsCounter!;
				counter.CountCrossingsBetweenPortsInBothOrders(upperPort, lowerPort);
				if (counter.UpperLowerCrossings > counter.LowerUpperCrossings)
				{
					improved = true;
					counter.SwitchPorts(upperPort, lowerPort);
					lists.Set(ports, lower, upperPort);
					lists.Set(ports, upper, lowerPort);
					continueSwitching = true;
				}
			}
		}
		while (continueSwitching);
		return improved;
	}

	/// <summary>
	/// Numbers the ports between the layer and the one the sweep comes from, or the layer's ports on that side at the
	/// sweep's first layer, as <c>initialize</c>.
	/// </summary>
	private void Initialize(int nodeOrder, int currentIndex, bool isForwardSweep)
	{
		var lists = _model.Lists;
		var counter = _crossingsCounter!;
		if (isForwardSweep && currentIndex > 0)
			counter.InitForCountingBetween(lists.Get(nodeOrder, currentIndex - 1), lists.Get(nodeOrder, currentIndex));
		else if (!isForwardSweep && currentIndex < lists.Count(nodeOrder) - 1)
			counter.InitForCountingBetween(lists.Get(nodeOrder, currentIndex), lists.Get(nodeOrder, currentIndex + 1));
		else
			counter.InitPortPositionsForInLayerCrossings(lists.Get(nodeOrder, currentIndex), isForwardSweep ? PortSide.West : PortSide.East);
	}
}
