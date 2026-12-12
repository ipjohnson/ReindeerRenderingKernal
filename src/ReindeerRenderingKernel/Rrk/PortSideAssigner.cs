// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.loops.ordering.PortSideAssigner</c>: gives the hidden ports of a node's self loops a side by
/// the node's <see cref="SelfLoopDistributionStrategy"/>. It does not put them back on the node.
/// </summary>
internal sealed class PortSideAssigner
{
	private const int FirstLength = 16;

	/// <summary>The two sides of each value of ELK's <c>Target</c>, in its order, the loops' sides by turns under <c>EQUALLY</c>.</summary>
	private static readonly int[] FirstSides =
	[
		(int)PortSide.North, (int)PortSide.South, (int)PortSide.East, (int)PortSide.West,
		(int)PortSide.West, (int)PortSide.North, (int)PortSide.South, (int)PortSide.East,
	];

	private static readonly int[] SecondSides =
	[
		(int)PortSide.North, (int)PortSide.South, (int)PortSide.East, (int)PortSide.West,
		(int)PortSide.North, (int)PortSide.East, (int)PortSide.West, (int)PortSide.South,
	];

	private readonly RrkScratch _scratch;
	private readonly RrkModel _model;
	private readonly IntComparison _byPortCountDescending;
	private readonly IntComparison _byNetFlow;
	private int[] _loops = new int[FirstLength];

	public PortSideAssigner(RrkScratch scratch)
	{
		_scratch = scratch;
		_model = scratch.Model;
		_byPortCountDescending = CompareByPortCountDescending;
		_byNetFlow = CompareByNetFlow;
	}

	/// <summary>Gives every hidden port of the holder a side, as <c>assignPortSides</c>.</summary>
	public void AssignPortSides(int holder)
	{
		switch (_model.NodeSelfLoopDistribution(_model.SelfLoopHolders.LNode(holder)))
		{
			case SelfLoopDistributionStrategy.North:
				AssignToNorthSide(holder);
				break;
			case SelfLoopDistributionStrategy.NorthSouth:
				AssignToNorthOrSouthSide(holder);
				break;
			case SelfLoopDistributionStrategy.Equally:
				AssignToAllSides(holder);
				break;
		}
	}

	/// <summary>Puts every hidden port on the north side, as <c>assignToNorthSide</c>.</summary>
	private void AssignToNorthSide(int holder)
	{
		var model = _model;
		var lists = model.Lists;
		var loops = model.SelfLoopHolders.SLHyperLoops(holder);
		for (var l = 0; l < lists.Count(loops); l++)
			AssignHidden(lists.Get(loops, l), PortSide.North);
	}

	/// <summary>
	/// Puts the hidden ports of each loop in turn on the north side while it has no more ports than the south side, and
	/// on the south side otherwise, as <c>assignToNorthOrSouthSide</c>.
	/// </summary>
	private void AssignToNorthOrSouthSide(int holder)
	{
		var model = _model;
		var lists = model.Lists;
		var northPorts = 0;
		var southPorts = 0;
		var loops = model.SelfLoopHolders.SLHyperLoops(holder);
		for (var l = 0; l < lists.Count(loops); l++)
		{
			var slLoop = lists.Get(loops, l);
			var hidden = HiddenCount(slLoop);
			var side = PortSide.Undefined;
			if (northPorts <= southPorts)
			{
				side = PortSide.North;
				northPorts += hidden;
			}
			else if (southPorts < northPorts)
			{
				side = PortSide.South;
				southPorts += hidden;
			}

			AssignHidden(slLoop, side);
		}
	}

	/// <summary>
	/// Gives the loops, the ones with the most ports first, each the next of ELK's eight targets in turn, as
	/// <c>assignToAllSides</c>.
	/// </summary>
	private void AssignToAllSides(int holder)
	{
		var model = _model;
		var lists = model.Lists;
		var loops = model.SelfLoopHolders.SLHyperLoops(holder);
		var count = lists.Count(loops);
		_loops = RrkScratch.GrowInts(_loops, count);
		for (var l = 0; l < count; l++)
			_loops[l] = lists.Get(loops, l);
		_scratch.Sort(_loops.AsSpan(0, count), _byPortCountDescending);

		for (var l = 0; l < count; l++)
		{
			var target = l % FirstSides.Length;
			AssignToTarget(_loops[l], (PortSide)FirstSides[target], (PortSide)SecondSides[target]);
		}
	}

	/// <summary>
	/// Puts the first half of the loop's hidden ports on the target's first side and the rest on its second, as
	/// <c>assignToTarget</c>. Across a corner it first sorts the loop's own list of ports by their net flow.
	/// </summary>
	private void AssignToTarget(int slLoop, PortSide firstSide, PortSide secondSide)
	{
		var model = _model;
		var lists = model.Lists;
		var selfLoopPorts = model.SelfLoopPorts;
		var slPorts = model.SelfHyperLoops.SLPorts(slLoop);
		if (firstSide != secondSide)
			_scratch.SortList(lists, slPorts, _byNetFlow);

		var count = lists.Count(slPorts);
		var secondHalfStartIndex = count / 2;
		for (var i = 0; i < count; i++)
		{
			var slPort = lists.Get(slPorts, i);
			if (selfLoopPorts.IsHidden(slPort))
				model.SetSide(selfLoopPorts.LPort(slPort), i < secondHalfStartIndex ? firstSide : secondSide);
		}
	}

	private void AssignHidden(int slLoop, PortSide side)
	{
		var model = _model;
		var lists = model.Lists;
		var selfLoopPorts = model.SelfLoopPorts;
		var slPorts = model.SelfHyperLoops.SLPorts(slLoop);
		for (var i = 0; i < lists.Count(slPorts); i++)
		{
			var slPort = lists.Get(slPorts, i);
			if (selfLoopPorts.IsHidden(slPort))
				model.SetSide(selfLoopPorts.LPort(slPort), side);
		}
	}

	private int HiddenCount(int slLoop)
	{
		var model = _model;
		var lists = model.Lists;
		var slPorts = model.SelfHyperLoops.SLPorts(slLoop);
		var hidden = 0;
		for (var i = 0; i < lists.Count(slPorts); i++)
		{
			if (model.SelfLoopPorts.IsHidden(lists.Get(slPorts, i)))
				hidden++;
		}

		return hidden;
	}

	private int CompareByPortCountDescending(int slLoop1, int slLoop2)
	{
		var model = _model;
		var hyperLoops = model.SelfHyperLoops;
		return JavaMath.CompareInt(model.Lists.Count(hyperLoops.SLPorts(slLoop2)), model.Lists.Count(hyperLoops.SLPorts(slLoop1)));
	}

	/// <summary>By the net flow of each port itself, whose self loops are off it by now, as ELK compares <c>LPort.getNetFlow</c>.</summary>
	private int CompareByNetFlow(int slPort1, int slPort2)
	{
		var model = _model;
		var selfLoopPorts = model.SelfLoopPorts;
		return JavaMath.CompareInt(model.NetFlow(selfLoopPorts.LPort(slPort1)), model.NetFlow(selfLoopPorts.LPort(slPort2)));
	}
}
