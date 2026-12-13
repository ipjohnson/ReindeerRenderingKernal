// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>BetweenLayerEdgeTwoNodeCrossingsCounter</c>: the crossings between the edges of two nodes of the free layer
/// and the layers beside it, with the nodes in their order and switched, found by merging the nodes' adjacency lists.
/// </summary>
/// <remarks>
/// <para>
/// A node's adjacency list on a side holds the positions of the ports its edges reach in the layer on that side, one
/// entry with a cardinality for a run of edges to one position, sorted by position. The lists of the free layer's nodes
/// on a side are made together the first time a count asks for one, and kept for the counter's free layer. A count only
/// moves through them, and <see cref="Reset"/> takes each back to its start.
/// </para>
/// <para>
/// The positions number the east ports of the layer before the free layer and the west ports of the layer after it from
/// the top, in <c>CrossMinUtil.inNorthSouthEastWestOrder</c>. ELK's maps from a port and a node are arrays here, by the
/// port's index and by the node's <see cref="RrkModel.NodeId"/>, which numbers the free layer's nodes from 0. The
/// one-sided counts of <c>ONE_SIDED_GREEDY_SWITCH</c>, which mermaid's options never choose, are not ported.
/// </para>
/// </remarks>
internal sealed class BetweenLayerEdgeTwoNodeCrossingsCounter
{
	private const int FirstLength = 16;
	private const int East = 0;
	private const int West = 1;

	private readonly RrkScratch _scratch;
	private readonly RrkModel _model;
	private readonly IntComparison _comparePositions;
	private int _currentNodeOrder;
	private int _freeLayerIndex;
	private int _freeLayerLength;
	private int _upperLowerCrossings;
	private int _lowerUpperCrossings;
	private int _upperAdjacencies;
	private int _lowerAdjacencies;
	private int[] _portPositions = new int[FirstLength];

	private readonly bool[] _sideMade = new bool[2];
	private int[] _listStart = new int[FirstLength];
	private int[] _listEntries = new int[FirstLength];
	private int[] _listSize = new int[FirstLength];
	private int[] _listCurrentSize = new int[FirstLength];
	private int[] _listCurrentIndex = new int[FirstLength];

	private int _entryCount;
	private int[] _position = new int[FirstLength];
	private int[] _cardinality = new int[FirstLength];
	private int[] _currentCardinality = new int[FirstLength];
	private int[] _sorted = new int[FirstLength];
	private int[] _sortedPosition = new int[FirstLength];
	private int[] _sortedCardinality = new int[FirstLength];

	public BetweenLayerEdgeTwoNodeCrossingsCounter(RrkScratch scratch)
	{
		_scratch = scratch;
		_model = scratch.Model;
		_comparePositions = ComparePositions;
	}

	/// <summary>The crossings with the upper node above the lower one, of the last count.</summary>
	public int UpperLowerCrossings => _upperLowerCrossings;

	/// <summary>The crossings with the lower node above the upper one, of the last count.</summary>
	public int LowerUpperCrossings => _lowerUpperCrossings;

	/// <summary>
	/// Readies the counter for the free layer of the order, a list of layers' lists of nodes, as ELK's constructor does:
	/// numbers the ports of the layers beside it and drops the adjacency lists of the free layer before.
	/// </summary>
	public void Init(int currentNodeOrder, int freeLayerIndex)
	{
		var model = _model;
		var lists = model.Lists;
		_currentNodeOrder = currentNodeOrder;
		_freeLayerIndex = freeLayerIndex;
		_freeLayerLength = lists.Count(lists.Get(currentNodeOrder, freeLayerIndex));
		_portPositions = RrkScratch.GrowInts(_portPositions, model.PortCount);
		_sideMade[East] = false;
		_sideMade[West] = false;
		_entryCount = 0;
		var listCount = 2 * _freeLayerLength;
		_listStart = RrkScratch.GrowInts(_listStart, listCount);
		_listEntries = RrkScratch.GrowInts(_listEntries, listCount);
		_listSize = RrkScratch.GrowInts(_listSize, listCount);
		_listCurrentSize = RrkScratch.GrowInts(_listCurrentSize, listCount);
		_listCurrentIndex = RrkScratch.GrowInts(_listCurrentIndex, listCount);
		if (freeLayerIndex > 0)
			SetPortPositionsForLayer(freeLayerIndex - 1, PortSide.East);
		if (freeLayerIndex < lists.Count(currentNodeOrder) - 1)
			SetPortPositionsForLayer(freeLayerIndex + 1, PortSide.West);
	}

	/// <summary>Counts the crossings of the two nodes' edges on both sides, as <c>countBothSideCrossings</c>.</summary>
	public void CountBothSideCrossings(int upperNode, int lowerNode)
	{
		_upperLowerCrossings = 0;
		_lowerUpperCrossings = 0;
		if (upperNode == lowerNode)
			return;
		AddCrossings(upperNode, lowerNode, West);
		AddCrossings(upperNode, lowerNode, East);
	}

	private void SetPortPositionsForLayer(int layerIndex, PortSide side)
	{
		var model = _model;
		var lists = model.Lists;
		var layer = lists.Get(_currentNodeOrder, layerIndex);
		var portId = 0;
		for (var n = 0; n < lists.Count(layer); n++)
		{
			var node = lists.Get(layer, n);
			var ports = model.Ports(node);
			var start = model.PortSideStart(node, side);
			var end = model.PortSideEnd(node, side);
			for (var i = 0; i < end - start; i++)
			{
				var port = lists.Get(ports, side == PortSide.East ? start + i : end - 1 - i);
				_portPositions[port] = portId;
				portId++;
			}
		}
	}

	/// <summary><c>addWesternCrossings</c> and <c>addEasternCrossings</c>.</summary>
	private void AddCrossings(int upperNode, int lowerNode, int side)
	{
		_upperAdjacencies = AdjacencyFor(upperNode, side);
		_lowerAdjacencies = AdjacencyFor(lowerNode, side);
		if (_listCurrentSize[_upperAdjacencies] == 0 || _listCurrentSize[_lowerAdjacencies] == 0)
			return;
		CountCrossingsByMergingAdjacencyLists();
	}

	/// <summary>The node's adjacency list on the side, reset, as <c>getAdjacencyFor</c>, made with its layer's on first use.</summary>
	private int AdjacencyFor(int node, int side)
	{
		var model = _model;
		var lists = model.Lists;
		if (!_sideMade[side])
		{
			_sideMade[side] = true;
			var freeLayer = lists.Get(_currentNodeOrder, _freeLayerIndex);
			for (var n = 0; n < lists.Count(freeLayer); n++)
			{
				var each = lists.Get(freeLayer, n);
				MakeAdjacencyList(each, side, side * _freeLayerLength + model.NodeId[each]);
			}
		}

		var list = side * _freeLayerLength + model.NodeId[node];
		Reset(list);
		return list;
	}

	/// <summary>
	/// The heart of the count, as <c>countCrossingsByMergingAdjacencyLists</c>: takes the first entry of the two lists in
	/// turn. One below the other is crossed by every edge left in the other list. Two at one position add the edges below
	/// that port in each list.
	/// </summary>
	private void CountCrossingsByMergingAdjacencyLists()
	{
		var upper = _upperAdjacencies;
		var lower = _lowerAdjacencies;
		while (_listCurrentSize[upper] != 0 && _listCurrentSize[lower] != 0)
		{
			var upperFirst = First(upper);
			var lowerFirst = First(lower);
			if (upperFirst > lowerFirst)
			{
				_upperLowerCrossings += _listCurrentSize[upper];
				RemoveFirst(lower);
			}
			else if (lowerFirst > upperFirst)
			{
				_lowerUpperCrossings += _listCurrentSize[lower];
				RemoveFirst(upper);
			}
			else
			{
				_upperLowerCrossings += CountAdjacenciesBelowNodeOfFirstPort(upper);
				_lowerUpperCrossings += CountAdjacenciesBelowNodeOfFirstPort(lower);
				RemoveFirst(upper);
				RemoveFirst(lower);
			}
		}
	}

	/// <summary>
	/// The constructor of ELK's <c>AdjacencyList</c>: an entry for each edge of the node's ports on the side, in
	/// <c>CrossMinUtil.inNorthSouthEastWestOrder</c>, that is neither a self loop nor in its layer, joined to the entry
	/// before it when that has the same position, then sorted by position with <c>Collections.sort</c>.
	/// </summary>
	private void MakeAdjacencyList(int node, int side, int list)
	{
		var model = _model;
		var lists = model.Lists;
		var start = _entryCount;
		var size = 0;
		var portSide = side == West ? PortSide.West : PortSide.East;
		var ports = model.Ports(node);
		var portStart = model.PortSideStart(node, portSide);
		var portEnd = model.PortSideEnd(node, portSide);
		for (var i = 0; i < portEnd - portStart; i++)
		{
			var port = lists.Get(ports, side == East ? portStart + i : portEnd - 1 - i);
			var edges = side == West ? model.Incoming(port) : model.Outgoing(port);
			for (var e = 0; e < lists.Count(edges); e++)
			{
				var edge = lists.Get(edges, e);
				if (model.IsSelfLoop(edge) || model.Layer(model.PortNode(model.Source(edge))) == model.Layer(model.PortNode(model.Target(edge))))
					continue;
				var adjacentPosition = _portPositions[side == West ? model.Source(edge) : model.Target(edge)];
				if (_entryCount > start && _position[_entryCount - 1] == adjacentPosition)
				{
					_cardinality[_entryCount - 1]++;
					_currentCardinality[_entryCount - 1]++;
				}
				else
				{
					AddEntry(adjacentPosition);
				}

				size++;
			}
		}

		var entries = _entryCount - start;
		SortEntries(start, entries);
		_listStart[list] = start;
		_listEntries[list] = entries;
		_listSize[list] = size;
		_listCurrentSize[list] = size;
		_listCurrentIndex[list] = 0;
	}

	private void AddEntry(int position)
	{
		var index = _entryCount;
		_position = RrkScratch.GrowInts(_position, index + 1);
		_cardinality = RrkScratch.GrowInts(_cardinality, index + 1);
		_currentCardinality = RrkScratch.GrowInts(_currentCardinality, index + 1);
		_position[index] = position;
		_cardinality[index] = 1;
		_currentCardinality[index] = 1;
		_entryCount = index + 1;
	}

	/// <summary>Sorts the entries from <paramref name="start"/> by position with the engine's stable sort, as <c>Adjacency.compareTo</c> orders them.</summary>
	private void SortEntries(int start, int entries)
	{
		if (entries < 2)
			return;
		_sorted = RrkScratch.GrowInts(_sorted, entries);
		_sortedPosition = RrkScratch.GrowInts(_sortedPosition, entries);
		_sortedCardinality = RrkScratch.GrowInts(_sortedCardinality, entries);
		for (var i = 0; i < entries; i++)
			_sorted[i] = start + i;
		_scratch.Sort(_sorted.AsSpan(0, entries), _comparePositions);
		for (var i = 0; i < entries; i++)
		{
			_sortedPosition[i] = _position[_sorted[i]];
			_sortedCardinality[i] = _cardinality[_sorted[i]];
		}

		for (var i = 0; i < entries; i++)
		{
			_position[start + i] = _sortedPosition[i];
			_cardinality[start + i] = _sortedCardinality[i];
			_currentCardinality[start + i] = _sortedCardinality[i];
		}
	}

	private int ComparePositions(int a, int b)
	{
		var first = _position[a];
		var second = _position[b];
		return first < second ? -1 : first == second ? 0 : 1;
	}

	/// <summary><c>AdjacencyList.reset</c>: back to the first entry with every edge, and that entry with its full cardinality.</summary>
	private void Reset(int list)
	{
		_listCurrentIndex[list] = 0;
		_listCurrentSize[list] = _listSize[list];
		if (_listCurrentSize[list] != 0)
			_currentCardinality[_listStart[list]] = _cardinality[_listStart[list]];
	}

	private int First(int list) => _position[_listStart[list] + _listCurrentIndex[list]];

	private int CountAdjacenciesBelowNodeOfFirstPort(int list) =>
		_listCurrentSize[list] - _currentCardinality[_listStart[list] + _listCurrentIndex[list]];

	/// <summary><c>AdjacencyList.removeFirst</c>: one edge of the first entry, and the entry once it has none left.</summary>
	private void RemoveFirst(int list)
	{
		if (_listCurrentSize[list] == 0)
			return;
		var entry = _listStart[list] + _listCurrentIndex[list];
		if (_currentCardinality[entry] == 1)
		{
			_listCurrentIndex[list]++;
			if (_listCurrentIndex[list] < _listEntries[list])
			{
				var next = _listStart[list] + _listCurrentIndex[list];
				_currentCardinality[next] = _cardinality[next];
			}
		}
		else
		{
			_currentCardinality[entry]--;
		}

		_listCurrentSize[list]--;
	}
}
