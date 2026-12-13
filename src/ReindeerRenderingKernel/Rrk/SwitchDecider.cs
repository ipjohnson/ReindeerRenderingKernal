// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>SwitchDecider</c> of the two-sided greedy switch: whether two neighbouring nodes of the free layer have fewer
/// crossings switched, counting the edges to both layers beside it from <see cref="CrossingMatrixFiller"/> and the
/// in-layer edges on each side from a <see cref="CrossingsCounter"/>, unless a constraint keeps them in their order.
/// </summary>
/// <remarks>
/// <para>
/// Mermaid's options never run <c>NorthSouthPortPreprocessor</c>, the only processor that sets
/// <c>IN_LAYER_LAYOUT_UNIT</c> or makes a <see cref="NodeType.NorthSouthPort"/> dummy. So every node's layout unit is
/// null, and <c>NorthSouthEdgeNeighbouringNodeCrossingsCounter</c>, which counts nothing without such dummies, is not
/// ported: its counts are 0.
/// </para>
/// <para>
/// The greedy switch runs only on a graph laid out on its own, as <see cref="GraphConfigurator.ActivateGreedySwitchFor"/>
/// decides, and such a graph has no nested graph. So the crossings a switch of external port dummies causes in the
/// parent graph, which ELK counts for a nested graph swept from its parent, are not ported, and such a free layer is
/// refused.
/// </para>
/// </remarks>
internal sealed class SwitchDecider
{
	private readonly RrkModel _model;
	private readonly CrossingsCounter _leftInLayerCounter;
	private readonly CrossingsCounter _rightInLayerCounter;
	private CrossingMatrixFiller? _crossingMatrixFiller;
	private int _freeLayer;

	/// <summary>A decider whose in-layer counters number ports in <paramref name="portPositions"/>, which both share.</summary>
	public SwitchDecider(RrkScratch scratch, int[] portPositions)
	{
		_model = scratch.Model;
		_leftInLayerCounter = new CrossingsCounter(scratch, portPositions);
		_rightInLayerCounter = new CrossingsCounter(scratch, portPositions);
	}

	/// <summary>Counts with <paramref name="portPositions"/> from now on, as a new decider over them would.</summary>
	public void Reset(int[] portPositions)
	{
		_leftInLayerCounter.Reset(portPositions);
		_rightInLayerCounter.Reset(portPositions);
	}

	/// <summary>Readies the decider for the free layer of the graph's order, as ELK's constructor does.</summary>
	public void Init(int freeLayerIndex, int graph, CrossingMatrixFiller crossingMatrixFiller, GraphInfoHolder graphData)
	{
		var model = _model;
		var lists = model.Lists;
		if (freeLayerIndex >= lists.Count(graph))
			throw new InvalidOperationException("Greedy SwitchDecider: Free layer not in graph.");
		_crossingMatrixFiller = crossingMatrixFiller;
		_freeLayer = lists.Get(graph, freeLayerIndex);
		_leftInLayerCounter.InitPortPositionsForInLayerCrossings(_freeLayer, PortSide.West);
		_rightInLayerCounter.InitPortPositionsForInLayerCrossings(_freeLayer, PortSide.East);
		if (graphData.Parent >= 0 && !graphData.DontSweepInto && model.TypeOf(lists.Get(_freeLayer, 0)) == NodeType.ExternalPort)
			throw new InvalidOperationException("The crossings a switch of external port dummies causes in the parent graph are not ported.");
	}

	/// <summary>Tells the in-layer counters of a switch, as <c>notifyOfSwitch</c>.</summary>
	public void NotifyOfSwitch(int upperNode, int lowerNode)
	{
		_leftInLayerCounter.SwitchNodes(upperNode, lowerNode, PortSide.West);
		_rightInLayerCounter.SwitchNodes(upperNode, lowerNode, PortSide.East);
	}

	/// <summary>Whether switching the nodes at the two indices of the free layer lowers the crossings, as <c>doesSwitchReduceCrossings</c>.</summary>
	public bool DoesSwitchReduceCrossings(int upperNodeIndex, int lowerNodeIndex)
	{
		var lists = _model.Lists;
		var upperNode = lists.Get(_freeLayer, upperNodeIndex);
		var lowerNode = lists.Get(_freeLayer, lowerNodeIndex);
		if (ConstraintsPreventSwitch(upperNode, lowerNode))
			return false;

		var left = _leftInLayerCounter;
		var right = _rightInLayerCounter;
		left.CountInLayerCrossingsBetweenNodesInBothOrders(upperNode, lowerNode, PortSide.West);
		right.CountInLayerCrossingsBetweenNodesInBothOrders(upperNode, lowerNode, PortSide.East);
		var filler = _crossingMatrixFiller!;
		var upperLowerCrossings = filler.GetCrossingMatrixEntry(upperNode, lowerNode)
			+ left.UpperLowerCrossings + right.UpperLowerCrossings;
		var lowerUpperCrossings = filler.GetCrossingMatrixEntry(lowerNode, upperNode)
			+ left.LowerUpperCrossings + right.LowerUpperCrossings;
		return upperLowerCrossings > lowerUpperCrossings;
	}

	/// <summary>
	/// Whether a successor constraint, a layout unit or a pair of a normal node and a north or south port dummy keeps the
	/// two nodes in their order, as <c>constraintsPreventSwitch</c>.
	/// </summary>
	private bool ConstraintsPreventSwitch(int upperNode, int lowerNode) =>
		HaveSuccessorConstraints(upperNode, lowerNode)
		|| HaveLayoutUnitConstraints(upperNode, lowerNode)
		|| AreNormalAndNorthSouthPortDummy(upperNode, lowerNode);

	private bool HaveSuccessorConstraints(int upperNode, int lowerNode)
	{
		var model = _model;
		var lists = model.Lists;
		var constraints = model.InLayerSuccessors(upperNode);
		if (constraints < 0)
			return false;
		for (var i = 0; i < lists.Count(constraints); i++)
		{
			if (lists.Get(constraints, i) == lowerNode)
				return true;
		}

		return false;
	}

	/// <summary>
	/// <c>haveLayoutUnitConstraints</c> with every layout unit null: two nodes that are not long-edge dummies stay when the
	/// upper one has edges on its north side or the lower one on its south side.
	/// </summary>
	private bool HaveLayoutUnitConstraints(int upperNode, int lowerNode)
	{
		var model = _model;
		var neitherNodeIsLongEdgeDummy = model.TypeOf(upperNode) != NodeType.LongEdge && model.TypeOf(lowerNode) != NodeType.LongEdge;
		var upperNodeHasNorthernEdges = HasEdgesOnSide(upperNode, PortSide.North);
		var lowerNodeHasSouthernEdges = HasEdgesOnSide(lowerNode, PortSide.South);
		return neitherNodeIsLongEdgeDummy && (upperNodeHasNorthernEdges || lowerNodeHasSouthernEdges);
	}

	/// <summary>Whether a port of the node on the side has a port dummy or an edge, as <c>hasEdgesOnSide</c>.</summary>
	private bool HasEdgesOnSide(int node, PortSide side)
	{
		var model = _model;
		var lists = model.Lists;
		var ports = model.Ports(node);
		var end = model.PortSideEnd(node, side);
		for (var i = model.PortSideStart(node, side); i < end; i++)
		{
			var port = lists.Get(ports, i);
			if (model.PortDummy(port) >= 0 || model.Degree(port) > 0)
				return true;
		}

		return false;
	}

	private bool AreNormalAndNorthSouthPortDummy(int upperNode, int lowerNode)
	{
		var upper = _model.TypeOf(upperNode);
		var lower = _model.TypeOf(lowerNode);
		return (upper == NodeType.NorthSouthPort && lower == NodeType.Normal)
			|| (lower == NodeType.NorthSouthPort && upper == NodeType.Normal);
	}
}
