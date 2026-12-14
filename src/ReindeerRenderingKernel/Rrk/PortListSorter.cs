// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>PortListSorter</c> for <c>portSortingStrategy</c>'s default <c>INPUT_ORDER</c>: sorts the ports of each
/// node whose order is fixed by side and position, and of each node whose sides are fixed by side alone, and then
/// turns round part of its west and south runs.
/// </summary>
internal sealed class PortListSorter
{
	private readonly RrkScratch _scratch;
	private readonly RrkModel _model;
	private readonly IntComparison _comparePortSide;
	private readonly IntComparison _compareCombined;

	public PortListSorter(RrkScratch scratch)
	{
		_scratch = scratch;
		_model = scratch.Model;
		_comparePortSide = ComparePortSide;
		_compareCombined = CompareCombined;
	}

	public void Process(int graph)
	{
		var model = _model;
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var node = lists.Get(nodes, n);
				var portConstraints = model.NodePortConstraints(node);
				var ports = model.Ports(node);
				if (PortConstraintsPredicates.IsOrderFixed(portConstraints))
				{
					_scratch.SortList(lists, ports, _compareCombined);
				}
				else if (PortConstraintsPredicates.IsSideFixed(portConstraints))
				{
					_scratch.SortList(lists, ports, _comparePortSide);
					ReverseWestAndSouthSide(lists, ports);
				}
			}
		}
	}

	/// <summary><c>CMP_PORT_SIDE</c>: north, east, south, west, and no order within a side.</summary>
	public int ComparePortSide(int p1, int p2) => (int)_model.Side(p1) - (int)_model.Side(p2);

	/// <summary><c>CMP_COMBINED</c>: <see cref="ComparePortSide"/>, then <see cref="CompareFixedOrderAndFixedPos"/>.</summary>
	public int CompareCombined(int p1, int p2)
	{
		var bySide = ComparePortSide(p1, p2);
		return bySide != 0 ? bySide : CompareFixedOrderAndFixedPos(p1, p2);
	}

	/// <summary>
	/// <c>CMP_FIXED_ORDER_AND_FIXED_POS</c>: ports of one side of a node whose order is fixed by position, clockwise.
	/// Mermaid gives no port an index, so <c>FIXED_ORDER</c> orders by position too.
	/// </summary>
	public int CompareFixedOrderAndFixedPos(int p1, int p2)
	{
		var model = _model;
		var portConstraints = model.NodePortConstraints(model.PortNode(p1));
		if (model.Side(p1) != model.Side(p2) || !PortConstraintsPredicates.IsOrderFixed(portConstraints))
			return 0;

		switch (model.Side(p1))
		{
			case PortSide.North:
				return JavaMath.Compare(model.PortX[p1], model.PortX[p2]);
			case PortSide.East:
				return JavaMath.Compare(model.PortY[p1], model.PortY[p2]);
			case PortSide.South:
				return JavaMath.Compare(model.PortX[p2], model.PortX[p1]);
			case PortSide.West:
				return JavaMath.Compare(model.PortY[p2], model.PortY[p1]);
			default:
				throw new InvalidOperationException("Port side is undefined");
		}
	}

	/// <summary>Turns round the runs <see cref="ReverseSide"/> finds for the south side, then the west side.</summary>
	private void ReverseWestAndSouthSide(RrkLists lists, int ports)
	{
		if (lists.Count(ports) <= 1)
			return;
		ReverseSide(lists, ports, PortSide.South);
		ReverseSide(lists, ports, PortSide.West);
	}

	/// <summary>
	/// Reverses the ports from the first on the side to the one <c>findPortSideRange</c> ends at, which is the last port
	/// but one when the first port it reaches is on the side or before it, because it reads that port again on each step.
	/// A run of two ports or fewer stays.
	/// </summary>
	private void ReverseSide(RrkLists lists, int ports, PortSide side)
	{
		var model = _model;
		var size = lists.Count(ports);
		var currentSide = (int)model.Side(lists.Get(ports, 0));
		var lowIdx = 0;
		var lb = (int)side;
		var hb = (int)side + 1;
		while (lowIdx < size - 1 && currentSide < lb)
		{
			lowIdx++;
			currentSide = (int)model.Side(lists.Get(ports, lowIdx));
		}

		var highIdx = lowIdx;
		while (highIdx < size - 1 && currentSide < hb)
		{
			highIdx++;
			currentSide = (int)model.Side(lists.Get(ports, lowIdx));
		}

		if (highIdx <= lowIdx + 2)
			return;
		var n = (highIdx - lowIdx) / 2;
		for (var i = 0; i < n; i++)
		{
			var tmp = lists.Get(ports, lowIdx + i);
			lists.Set(ports, lowIdx + i, lists.Get(ports, highIdx - i - 1));
			lists.Set(ports, highIdx - i - 1, tmp);
		}
	}
}
