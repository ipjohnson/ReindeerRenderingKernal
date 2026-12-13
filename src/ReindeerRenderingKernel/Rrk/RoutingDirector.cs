// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.loops.routing.RoutingDirector</c>: picks the leftmost and rightmost port of each hyper loop of
/// a holder, which decides the way the loop runs round its node clockwise, and the sides it runs along.
/// </summary>
/// <remarks>
/// A loop whose ports are on two opposite sides takes the way past fewer ports, and one on all four sides breaks its
/// ring of ports where the most ports lie between two of its own. Each port of the node costs
/// <see cref="ConnectedPortPenalty"/> when it has an edge and <see cref="UnconnectedPortPenalty"/> when it has none, and
/// the sums along the node's port list are made once per holder, when the first loop asks for them.
/// </remarks>
internal sealed class RoutingDirector
{
	private const int FirstLength = 16;
	private const int UnconnectedPortPenalty = 1;
	private const int ConnectedPortPenalty = 3;

	private readonly RrkScratch _scratch;
	private readonly RrkModel _model;
	private readonly IntComparison _compareById;
	private readonly int[] _sides = new int[3];
	private int[] _portPenalties = new int[FirstLength];
	private bool _penaltiesComputed;

	public RoutingDirector(RrkScratch scratch)
	{
		_scratch = scratch;
		_model = scratch.Model;
		_compareById = CompareById;
	}

	/// <summary>Sets the leftmost and rightmost ports and the occupied sides of each hyper loop of the holder, as <c>determineLoopRoutes</c>.</summary>
	public void DetermineLoopRoutes(int holder)
	{
		var model = _model;
		var lists = model.Lists;
		var hyperLoops = model.SelfHyperLoops;
		AssignPortIds(model.Ports(model.SelfLoopHolders.LNode(holder)));
		SortHyperLoopPortLists(holder);

		var loops = model.SelfLoopHolders.SLHyperLoops(holder);
		for (var l = 0; l < lists.Count(loops); l++)
		{
			var slLoop = lists.Get(loops, l);
			switch (hyperLoops.SelfLoopTypeOf(slLoop))
			{
				case SelfLoopType.OneSide:
					DetermineOneSideLoopRoutes(slLoop);
					break;
				case SelfLoopType.TwoSidesCorner:
					DetermineTwoSideCornerLoopRoutes(slLoop);
					break;
				case SelfLoopType.TwoSidesOpposing:
					DetermineTwoSideOpposingLoopRoutes(slLoop);
					break;
				case SelfLoopType.ThreeSides:
					DetermineThreeSideLoopRoutes(slLoop);
					break;
				case SelfLoopType.FourSides:
					DetermineFourSideLoopRoutes(slLoop);
					break;
			}

			ComputeOccupiedPortSides(slLoop);
		}

		_penaltiesComputed = false;
	}

	private void AssignPortIds(int lPorts)
	{
		var lists = _model.Lists;
		for (var i = 0; i < lists.Count(lPorts); i++)
			_model.PortId[lists.Get(lPorts, i)] = i;
	}

	private void SortHyperLoopPortLists(int holder)
	{
		var model = _model;
		var lists = model.Lists;
		var loops = model.SelfLoopHolders.SLHyperLoops(holder);
		for (var l = 0; l < lists.Count(loops); l++)
			_scratch.SortList(lists, model.SelfHyperLoops.SLPorts(lists.Get(loops, l)), _compareById);
	}

	private int CompareById(int slPort1, int slPort2)
	{
		var model = _model;
		var slPorts = model.SelfLoopPorts;
		return JavaMath.CompareInt(model.PortId[slPorts.LPort(slPort1)], model.PortId[slPorts.LPort(slPort2)]);
	}

	/// <summary>Adds each side from the leftmost port's clockwise to the rightmost port's, as <c>computeOccupiedPortSides</c>.</summary>
	private void ComputeOccupiedPortSides(int slLoop)
	{
		var model = _model;
		var hyperLoops = model.SelfHyperLoops;
		var currPortSide = model.Side(model.SelfLoopPorts.LPort(hyperLoops.LeftmostPort(slLoop)));
		var targetSide = model.Side(model.SelfLoopPorts.LPort(hyperLoops.RightmostPort(slLoop)));
		while (currPortSide != targetSide)
		{
			hyperLoops.AddOccupiedPortSide(slLoop, currPortSide);
			currPortSide = PortSides.Right(currPortSide);
		}

		hyperLoops.AddOccupiedPortSide(slLoop, currPortSide);
	}

	private void DetermineOneSideLoopRoutes(int slLoop)
	{
		var model = _model;
		var first = model.Lists.Get(model.SelfHyperLoops.SLPorts(slLoop), 0);
		var side = model.Side(model.SelfLoopPorts.LPort(first));
		AssignLeftmostRightmostPorts(slLoop, side, side);
	}

	private void DetermineTwoSideCornerLoopRoutes(int slLoop)
	{
		PortRestorer.SortedTwoSideLoopPortSides(_model.SelfHyperLoops, slLoop, _sides);
		AssignLeftmostRightmostPorts(slLoop, (PortSide)_sides[0], (PortSide)_sides[1]);
	}

	/// <summary>Takes the way round the node past the uninvolved side of the lower penalty, the first on a tie, as <c>determineTwoSideOpposingLoopRoutes</c>.</summary>
	private void DetermineTwoSideOpposingLoopRoutes(int slLoop)
	{
		PortRestorer.SortedTwoSideLoopPortSides(_model.SelfHyperLoops, slLoop, _sides);
		var side0 = (PortSide)_sides[0];
		var side1 = (PortSide)_sides[1];
		var hyperLoops = _model.SelfHyperLoops;
		var holder = hyperLoops.SLHolder(slLoop);

		var option1LeftmostPort = LowestPortOnSide(slLoop, side0);
		var option1RightmostPort = HighestPortOnSide(slLoop, side1);
		var option1Penalty = ComputeEdgePenalty(holder, option1LeftmostPort, option1RightmostPort);

		var option2LeftmostPort = LowestPortOnSide(slLoop, side1);
		var option2RightmostPort = HighestPortOnSide(slLoop, side0);
		var option2Penalty = ComputeEdgePenalty(holder, option2LeftmostPort, option2RightmostPort);

		if (option1Penalty <= option2Penalty)
		{
			hyperLoops.SetLeftmostPort(slLoop, option1LeftmostPort);
			hyperLoops.SetRightmostPort(slLoop, option1RightmostPort);
		}
		else
		{
			hyperLoops.SetLeftmostPort(slLoop, option2LeftmostPort);
			hyperLoops.SetRightmostPort(slLoop, option2RightmostPort);
		}
	}

	/// <summary>Runs from the side after the missing one clockwise to the side before it, as <c>determineThreeSideLoopRoutes</c>.</summary>
	private void DetermineThreeSideLoopRoutes(int slLoop)
	{
		var leftmostSide = PortSide.Undefined;
		var rightmostSide = PortSide.Undefined;
		switch (ComputeMissingPortSide(slLoop))
		{
			case PortSide.North:
				leftmostSide = PortSide.East;
				rightmostSide = PortSide.West;
				break;
			case PortSide.East:
				leftmostSide = PortSide.South;
				rightmostSide = PortSide.North;
				break;
			case PortSide.South:
				leftmostSide = PortSide.West;
				rightmostSide = PortSide.East;
				break;
			case PortSide.West:
				leftmostSide = PortSide.North;
				rightmostSide = PortSide.South;
				break;
		}

		AssignLeftmostRightmostPorts(slLoop, leftmostSide, rightmostSide);
	}

	private PortSide ComputeMissingPortSide(int slLoop)
	{
		var hyperLoops = _model.SelfHyperLoops;
		for (var side = (int)PortSide.North; side <= (int)PortSide.West; side++)
		{
			if (!hyperLoops.HasSLPortsOnSide(slLoop, (PortSide)side))
				return (PortSide)side;
		}

		throw new InvalidOperationException("A three-sided loop misses no side");
	}

	/// <summary>
	/// Breaks the ring of the loop's ports between the two neighbours with the highest penalty between them, the first
	/// such pair from the last and first port on, as <c>determineFourSideLoopRoutes</c>.
	/// </summary>
	private void DetermineFourSideLoopRoutes(int slLoop)
	{
		var model = _model;
		var lists = model.Lists;
		var hyperLoops = model.SelfHyperLoops;
		var sortedSLPorts = hyperLoops.SLPorts(slLoop);
		var holder = hyperLoops.SLHolder(slLoop);

		var worstLeftPort = lists.Get(sortedSLPorts, lists.Count(sortedSLPorts) - 1);
		var worstRightPort = lists.Get(sortedSLPorts, 0);
		var worstPenalty = ComputeEdgePenalty(holder, worstLeftPort, worstRightPort);
		for (var rightPortIndex = 1; rightPortIndex < lists.Count(sortedSLPorts); rightPortIndex++)
		{
			var currLeftPort = lists.Get(sortedSLPorts, rightPortIndex - 1);
			var currRightPort = lists.Get(sortedSLPorts, rightPortIndex);
			var currPenalty = ComputeEdgePenalty(holder, currLeftPort, currRightPort);
			if (currPenalty > worstPenalty)
			{
				worstLeftPort = currLeftPort;
				worstRightPort = currRightPort;
				worstPenalty = currPenalty;
			}
		}

		hyperLoops.SetLeftmostPort(slLoop, worstRightPort);
		hyperLoops.SetRightmostPort(slLoop, worstLeftPort);
	}

	private void AssignLeftmostRightmostPorts(int slLoop, PortSide leftmostSide, PortSide rightmostSide)
	{
		var hyperLoops = _model.SelfHyperLoops;
		hyperLoops.SetLeftmostPort(slLoop, LowestPortOnSide(slLoop, leftmostSide));
		hyperLoops.SetRightmostPort(slLoop, HighestPortOnSide(slLoop, rightmostSide));
	}

	/// <summary>The loop's port of the lowest id on the side, the first of them on a tie, as <c>Stream.min</c>.</summary>
	private int LowestPortOnSide(int slLoop, PortSide side)
	{
		var model = _model;
		var lists = model.Lists;
		var onSide = model.SelfHyperLoops.SLPortsBySide(slLoop, side);
		var best = lists.Get(onSide, 0);
		for (var i = 1; i < lists.Count(onSide); i++)
		{
			var slPort = lists.Get(onSide, i);
			if (CompareById(best, slPort) > 0)
				best = slPort;
		}

		return best;
	}

	/// <summary>The loop's port of the highest id on the side, the first of them on a tie, as <c>Stream.max</c>.</summary>
	private int HighestPortOnSide(int slLoop, PortSide side)
	{
		var model = _model;
		var lists = model.Lists;
		var onSide = model.SelfHyperLoops.SLPortsBySide(slLoop, side);
		var best = lists.Get(onSide, 0);
		for (var i = 1; i < lists.Count(onSide); i++)
		{
			var slPort = lists.Get(onSide, i);
			if (CompareById(best, slPort) < 0)
				best = slPort;
		}

		return best;
	}

	/// <summary>The penalty of a trunk from the leftmost port clockwise to the rightmost, as <c>computeEdgePenalty</c>.</summary>
	private int ComputeEdgePenalty(int holder, int leftmostPort, int rightmostPort)
	{
		if (!_penaltiesComputed)
			ComputePenalties(holder);

		var model = _model;
		var slPorts = model.SelfLoopPorts;
		var portCount = model.Lists.Count(model.Ports(model.SelfLoopHolders.LNode(holder)));
		var leftmostPortId = model.PortId[slPorts.LPort(leftmostPort)];
		var rightmostPortId = model.PortId[slPorts.LPort(rightmostPort)];
		var leftOfRightmostPortId = rightmostPortId - 1;
		if (leftOfRightmostPortId < 0)
			leftOfRightmostPortId = portCount - 1;

		if (leftmostPortId <= leftOfRightmostPortId)
			return _portPenalties[leftOfRightmostPortId] - _portPenalties[leftmostPortId];

		return _portPenalties[portCount - 1] - _portPenalties[leftmostPortId] + _portPenalties[leftOfRightmostPortId];
	}

	/// <summary>Sums the penalties of the node's ports along its port list, as <c>computePenalties</c>.</summary>
	private void ComputePenalties(int holder)
	{
		var model = _model;
		var lists = model.Lists;
		var ports = model.Ports(model.SelfLoopHolders.LNode(holder));
		var count = lists.Count(ports);
		_portPenalties = RrkScratch.GrowInts(_portPenalties, count);
		var penaltySum = 0;
		for (var i = 0; i < count; i++)
		{
			var currPort = lists.Get(ports, i);
			if (lists.Count(model.Incoming(currPort)) == 0 && lists.Count(model.Outgoing(currPort)) == 0)
				penaltySum += UnconnectedPortPenalty;
			else
				penaltySum += ConnectedPortPenalty;
			_portPenalties[i] = penaltySum;
		}

		_penaltiesComputed = true;
	}
}
