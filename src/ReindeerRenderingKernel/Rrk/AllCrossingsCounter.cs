// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>AllCrossingsCounter</c>: the crossings of a whole node order, the in-layer ones on the outer sides of the
/// first and last layers and those between and within each pair of neighbouring layers, with a
/// <see cref="CrossingsCounter"/>. A node order is a list of <see cref="RrkModel.Lists"/> whose items are the layers'
/// lists of nodes, as ELK's <c>LNode[][]</c> and <see cref="RrkModel.ToNodeArray"/>.
/// </summary>
/// <remarks>
/// It is an <c>IInitializable</c> of ELK: the caller walks the node order and calls <see cref="InitAtNodeLevel"/>, then
/// <see cref="InitAtPortLevel"/> for each port and <see cref="InitAtEdgeLevel"/> for each of its connected edges, and
/// <see cref="InitAfterTraversal"/> at the end, as <c>IInitializable.init</c> does. <see cref="InitAtPortLevel"/> sets
/// each port's <see cref="RrkModel.PortId"/>. ELK counts the crossings east of a layer with a port of more than one
/// edge with <c>HyperedgeCrossingsCounter</c>, and those of <see cref="NodeType.NorthSouthPort"/> dummies with
/// <c>countNorthSouthPortCrossingsInLayer</c>. Neither is ported, so <see cref="CountAllCrossings"/> refuses such a
/// node order.
/// </remarks>
internal sealed class AllCrossingsCounter
{
	private readonly RrkScratch _scratch;
	private readonly RrkModel _model;
	private bool[] _hasHyperEdgesEastOfIndex = RrkScratch.NoBools;

	/// <summary>Each layer's number of in-layer edges, which ELK gives <c>HyperedgeCrossingsCounter</c>.</summary>
	private int[] _inLayerEdgeCounts = RrkScratch.NoInts;

	private bool[] _hasNorthSouthPorts = RrkScratch.NoBools;
	private int[] _portPositions = RrkScratch.NoInts;
	private CrossingsCounter? _crossingCounter;
	private int _nPorts;

	/// <summary>A counter for node orders of as many layers as <paramref name="currentOrder"/>, to initialise before use.</summary>
	public AllCrossingsCounter(RrkScratch scratch, int currentOrder)
	{
		_scratch = scratch;
		_model = scratch.Model;
		Reset(currentOrder);
	}

	/// <summary>A counter to <see cref="Reset"/> before use.</summary>
	public AllCrossingsCounter(RrkScratch scratch)
	{
		_scratch = scratch;
		_model = scratch.Model;
	}

	/// <summary>Readies the counter for <paramref name="currentOrder"/> as a new one, keeping its arrays.</summary>
	public void Reset(int currentOrder)
	{
		var layers = _model.Lists.Count(currentOrder);
		_inLayerEdgeCounts = RrkScratch.GrowInts(_inLayerEdgeCounts, layers);
		_hasNorthSouthPorts = RrkScratch.GrowBools(_hasNorthSouthPorts, layers);
		_hasHyperEdgesEastOfIndex = RrkScratch.GrowBools(_hasHyperEdgesEastOfIndex, layers);
		Array.Clear(_inLayerEdgeCounts, 0, layers);
		Array.Clear(_hasNorthSouthPorts, 0, layers);
		Array.Clear(_hasHyperEdgesEastOfIndex, 0, layers);
		_nPorts = 0;
	}

	/// <summary>The number of crossings of the node order.</summary>
	public int CountAllCrossings(int currentOrder)
	{
		var lists = _model.Lists;
		var length = lists.Count(currentOrder);
		if (length == 0)
			return 0;
		var counter = _crossingCounter!;
		var crossings = counter.CountInLayerCrossingsOnSide(lists.Get(currentOrder, 0), PortSide.West);
		crossings += counter.CountInLayerCrossingsOnSide(lists.Get(currentOrder, length - 1), PortSide.East);
		for (var layerIndex = 0; layerIndex < length; layerIndex++)
			crossings += CountCrossingsAt(layerIndex, currentOrder);
		return crossings;
	}

	private int CountCrossingsAt(int layerIndex, int currentOrder)
	{
		var lists = _model.Lists;
		var totalCrossings = 0;
		var leftLayer = lists.Get(currentOrder, layerIndex);
		if (layerIndex < lists.Count(currentOrder) - 1)
		{
			var rightLayer = lists.Get(currentOrder, layerIndex + 1);
			if (_hasHyperEdgesEastOfIndex[layerIndex])
				throw new InvalidOperationException("A port with more than one edge needs HyperedgeCrossingsCounter, which is not ported.");
			totalCrossings = _crossingCounter!.CountCrossingsBetweenLayers(leftLayer, rightLayer);
		}

		if (_hasNorthSouthPorts[layerIndex])
			throw new InvalidOperationException("A north or south port dummy needs countNorthSouthPortCrossingsInLayer, which is not ported.");
		return totalCrossings;
	}

	public void InitAtNodeLevel(int l, int n, int nodeOrder)
	{
		var model = _model;
		var node = model.Lists.Get(model.Lists.Get(nodeOrder, l), n);
		if (model.TypeOf(node) == NodeType.NorthSouthPort)
			_hasNorthSouthPorts[l] = true;
	}

	public void InitAtPortLevel(int l, int n, int p, int nodeOrder)
	{
		var model = _model;
		var lists = model.Lists;
		var port = lists.Get(model.Ports(lists.Get(lists.Get(nodeOrder, l), n)), p);
		model.PortId[port] = _nPorts;
		_nPorts++;
		if (model.Degree(port) > 1)
		{
			if (model.Side(port) == PortSide.East)
				_hasHyperEdgesEastOfIndex[l] = true;
			else if (model.Side(port) == PortSide.West && l > 0)
				_hasHyperEdgesEastOfIndex[l - 1] = true;
		}
	}

	public void InitAtEdgeLevel(int l, int n, int p, int e, int edge, int nodeOrder)
	{
		var model = _model;
		var lists = model.Lists;
		var port = lists.Get(model.Ports(lists.Get(lists.Get(nodeOrder, l), n)), p);
		if (model.Source(edge) == port && model.Layer(model.PortNode(model.Source(edge))) == model.Layer(model.PortNode(model.Target(edge))))
			_inLayerEdgeCounts[l]++;
	}

	public void InitAfterTraversal()
	{
		_portPositions = RrkScratch.GrowInts(_portPositions, _nPorts);
		Array.Clear(_portPositions, 0, _nPorts);
		if (_crossingCounter == null)
			_crossingCounter = new CrossingsCounter(_scratch, _portPositions);
		else
			_crossingCounter.Reset(_portPositions);
	}
}
