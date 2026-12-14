// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>ForsterConstraintResolver</c>: once <see cref="BarycenterHeuristic"/> has sorted a layer by barycenter, it
/// merges each pair of groups whose order breaks an in-layer successor constraint into one group at the mean of their
/// barycenters, until no constraint is broken. It also holds every node's barycenter state, ELK's
/// <c>BarycenterHeuristic.BarycenterState</c>, which the heuristic reads and writes.
/// </summary>
/// <remarks>
/// It is an <c>IInitializable</c> of ELK, which the caller initialises as <see cref="AllCrossingsCounter"/> says. A
/// node's state and its group of one are read by the <see cref="RrkModel.LayerId"/> of its layer and its
/// <see cref="RrkModel.NodeId"/>, as ELK reads them. A group is a number: the groups of one node come first, in the order
/// of their states, and the groups a call merges follow them and are forgotten by the next call, as ELK's are. Their
/// lists of constraints are lists of the resolver's own <see cref="RrkLists"/>, and -1 stands for ELK's null list.
/// Mermaid's options make no <c>IN_LAYER_LAYOUT_UNIT</c>, which only <c>NorthSouthPortPreprocessor</c> sets, and no
/// <c>IN_LAYER_SUCCESSOR_CONSTRAINTS_BETWEEN_NON_DUMMIES</c>, which only <c>SemiInteractiveCrossMinProcessor</c> sets, so
/// the constraints between layout units and the processing in two stages are not ported.
/// </remarks>
internal sealed class ForsterConstraintResolver
{
	private const int FirstLength = 16;

	private readonly RrkModel _model;
	private readonly RrkLists _groupLists = new RrkLists();
	private int[] _layerStart = RrkScratch.NoInts;
	private int _stateCount;

	/// <summary>
	/// Each node's state by node, which <see cref="InitAtNodeLevel"/> records. A state is read by the node's layer id and
	/// node id, and nothing sets either between the walk and the end of the sweeps, so the state stays the recorded one.
	/// </summary>
	private int[] _nodeState = RrkScratch.NoInts;

	/// <summary>Each state's summed weight, by <see cref="StateOf"/>.</summary>
	public double[] SummedWeight = RrkScratch.NoDoubles;

	/// <summary>Each state's number of ports counted in its barycenter.</summary>
	public int[] Degree = RrkScratch.NoInts;

	/// <summary>Each state's barycenter, which counts only where <see cref="HasBarycenter"/> holds.</summary>
	public double[] Barycenter = RrkScratch.NoDoubles;

	/// <summary>Whether the state's barycenter is set, where ELK's <c>Double</c> is not null.</summary>
	public bool[] HasBarycenter = RrkScratch.NoBools;

	public bool[] Visited = RrkScratch.NoBools;

	private int _groupCount;
	private double[] _groupSummedWeight = RrkScratch.NoDoubles;
	private int[] _groupDegree = RrkScratch.NoInts;
	private int[] _groupNodeStart = RrkScratch.NoInts;
	private int[] _groupNodeCount = RrkScratch.NoInts;
	private int[] _groupNodes = RrkScratch.NoInts;
	private int _groupNodesUsed;
	private int[] _outgoing = RrkScratch.NoInts;
	private int[] _incoming = RrkScratch.NoInts;
	private int[] _incomingCount = RrkScratch.NoInts;
	private int _violatedFirst;
	private int _violatedSecond;

	/// <summary>A resolver for a graph of <paramref name="numLayers"/> layers, as <c>new ForsterConstraintResolver(currentNodeOrder)</c>.</summary>
	public ForsterConstraintResolver(RrkModel model, int numLayers)
	{
		_model = model;
		Reset(numLayers);
	}

	/// <summary>Readies the resolver for a graph of <paramref name="numLayers"/> layers as a new one, keeping its arrays.</summary>
	public void Reset(int numLayers)
	{
		_layerStart = RrkScratch.GrowInts(_layerStart, numLayers);
		Array.Clear(_layerStart, 0, numLayers);
		_stateCount = 0;
	}

	/// <summary>The index of the node's barycenter state, as <c>stateOf</c>.</summary>
	public int StateOf(int node) => _nodeState[node];

	public void InitAtLayerLevel(int l, int nodeOrder)
	{
		var lists = _model.Lists;
		if (l == 0)
			_stateCount = 0;
		_layerStart[l] = _stateCount;
		_stateCount += lists.Count(lists.Get(nodeOrder, l));
		SummedWeight = RrkScratch.GrowDoubles(SummedWeight, _stateCount);
		Degree = RrkScratch.GrowInts(Degree, _stateCount);
		Barycenter = RrkScratch.GrowDoubles(Barycenter, _stateCount);
		HasBarycenter = RrkScratch.GrowBools(HasBarycenter, _stateCount);
		Visited = RrkScratch.GrowBools(Visited, _stateCount);
		GrowGroups(_stateCount);
		_groupNodes = RrkScratch.GrowInts(_groupNodes, _stateCount);
	}

	/// <summary>Gives the node at <paramref name="n"/> of layer <paramref name="l"/> a new barycenter state and a group of its own.</summary>
	public void InitAtNodeLevel(int l, int n, int nodeOrder)
	{
		var lists = _model.Lists;
		var node = lists.Get(lists.Get(nodeOrder, l), n);
		var index = _layerStart[l] + n;
		_nodeState = RrkScratch.GrowInts(_nodeState, _model.NodeCount);
		_nodeState[node] = index;
		_groupNodes[index] = node;
		_groupNodeStart[index] = index;
		_groupNodeCount[index] = 1;
		_groupSummedWeight[index] = 0.0;
		_groupDegree[index] = 0;
		_outgoing[index] = -1;
		_incoming[index] = -1;
		_incomingCount[index] = 0;
		SummedWeight[index] = 0.0;
		Degree[index] = 0;
		Barycenter[index] = 0.0;
		HasBarycenter[index] = false;
		Visited[index] = false;
	}

	/// <summary>
	/// Merges the groups of the layer list <paramref name="nodes"/> of <paramref name="lists"/> until no successor
	/// constraint is broken, then writes the nodes back group by group, each with its group's barycenter.
	/// </summary>
	public void ProcessConstraints(RrkLists lists, int nodes)
	{
		if (!HasConstraints(lists, nodes))
			return;
		_groupLists.Reset();
		_groupCount = _stateCount;
		_groupNodesUsed = _stateCount;
		var groups = _groupLists.Create();
		for (var i = 0; i < lists.Count(nodes); i++)
			_groupLists.Add(groups, StateOf(lists.Get(nodes, i)));

		BuildConstraintsGraph(groups);
		while (FindViolatedConstraint(groups))
			HandleViolatedConstraint(_violatedFirst, _violatedSecond, groups);

		lists.Clear(nodes);
		for (var g = 0; g < _groupLists.Count(groups); g++)
		{
			var group = _groupLists.Get(groups, g);
			for (var k = 0; k < _groupNodeCount[group]; k++)
			{
				var node = _groupNodes[_groupNodeStart[group] + k];
				lists.Add(nodes, node);
				var first = StateOf(_groupNodes[_groupNodeStart[group]]);
				var state = StateOf(node);
				Barycenter[state] = Barycenter[first];
				HasBarycenter[state] = HasBarycenter[first];
			}
		}
	}

	/// <summary>
	/// Whether a node of the layer has a successor constraint. Without one no constraint is violated, every group keeps its
	/// one node, and writing the nodes back leaves the layer and the barycenters as they are.
	/// </summary>
	private bool HasConstraints(RrkLists lists, int nodes)
	{
		var model = _model;
		var modelLists = model.Lists;
		var layerNodesStart = lists.Start(nodes);
		var layerNodesCount = lists.Count(nodes);
		var layerNodes = lists.Items.AsSpan(layerNodesStart, layerNodesCount);
		for (var i = 0; i < layerNodes.Length; i++)
		{
			var successors = model.InLayerSuccessors(layerNodes[i]);
			if (successors >= 0 && modelLists.Count(successors) > 0)
				return true;
		}

		return false;
	}

	private void BuildConstraintsGraph(int groups)
	{
		var model = _model;
		var lists = model.Lists;
		for (var g = 0; g < _groupLists.Count(groups); g++)
		{
			var group = _groupLists.Get(groups, g);
			_outgoing[group] = -1;
			_incomingCount[group] = 0;
		}

		for (var g = 0; g < _groupLists.Count(groups); g++)
		{
			var group = _groupLists.Get(groups, g);
			var successors = model.InLayerSuccessors(_groupNodes[_groupNodeStart[group]]);
			if (successors < 0)
				continue;
			for (var s = 0; s < lists.Count(successors); s++)
			{
				var successorGroup = StateOf(lists.Get(successors, s));
				_groupLists.Add(Outgoing(group), successorGroup);
				_incomingCount[successorGroup]++;
			}
		}
	}

	/// <summary>
	/// Walks the constraints from the groups without a predecessor and finds a predecessor with a greater barycenter, or
	/// an equal one and a later place, which it leaves in <c>_violatedFirst</c> and <c>_violatedSecond</c>.
	/// </summary>
	private bool FindViolatedConstraint(int groups)
	{
		var active = -1;
		for (var g = 0; g < _groupLists.Count(groups); g++)
		{
			var group = _groupLists.Get(groups, g);
			_incoming[group] = -1;
			if (HasOutgoing(group) && _incomingCount[group] == 0)
			{
				if (active < 0)
					active = _groupLists.Create();
				_groupLists.Add(active, group);
			}
		}

		if (active < 0)
			return false;
		while (_groupLists.Count(active) != 0)
		{
			var group = _groupLists.Get(active, 0);
			_groupLists.RemoveAt(active, 0);
			if (HasIncoming(group))
			{
				var incoming = _incoming[group];
				for (var i = 0; i < _groupLists.Count(incoming); i++)
				{
					var predecessor = _groupLists.Get(incoming, i);
					var predecessorBary = BarycenterOf(predecessor);
					var groupBary = BarycenterOf(group);
					if (predecessorBary == groupBary)
					{
						if (_groupLists.IndexOf(groups, predecessor) > _groupLists.IndexOf(groups, group))
							return Violated(predecessor, group);
					}
					else if (predecessorBary > groupBary)
					{
						return Violated(predecessor, group);
					}
				}
			}

			var outgoing = Outgoing(group);
			for (var i = 0; i < _groupLists.Count(outgoing); i++)
			{
				var successor = _groupLists.Get(outgoing, i);
				var successorIncoming = Incoming(successor);
				_groupLists.Insert(successorIncoming, 0, group);
				if (_incomingCount[successor] == _groupLists.Count(successorIncoming))
					_groupLists.Add(active, successor);
			}
		}

		return false;
	}

	private bool Violated(int first, int second)
	{
		_violatedFirst = first;
		_violatedSecond = second;
		return true;
	}

	/// <summary>
	/// Replaces the two groups by their merge, which goes before the first group with a greater barycenter, and moves the
	/// constraints of the groups before it from the two to the merge.
	/// </summary>
	private void HandleViolatedConstraint(int firstGroup, int secondGroup, int groups)
	{
		var newGroup = Merge(firstGroup, secondGroup);
		var alreadyInserted = false;
		var i = 0;
		while (i < _groupLists.Count(groups))
		{
			var group = _groupLists.Get(groups, i);
			if (group == firstGroup || group == secondGroup)
			{
				_groupLists.RemoveAt(groups, i);
				continue;
			}

			if (!alreadyInserted && BarycenterOf(group) > BarycenterOf(newGroup))
			{
				_groupLists.Insert(groups, i, newGroup);
				alreadyInserted = true;
			}
			else if (HasOutgoing(group))
			{
				var outgoing = _outgoing[group];
				var firstConstraint = _groupLists.Remove(outgoing, firstGroup);
				var secondConstraint = _groupLists.Remove(outgoing, secondGroup);
				if (firstConstraint || secondConstraint)
				{
					_groupLists.Add(outgoing, newGroup);
					_incomingCount[newGroup]++;
				}
			}

			i++;
		}

		if (!alreadyInserted)
			_groupLists.Add(groups, newGroup);
	}

	/// <summary>A new group of the nodes of both, with their successors but each other, as <c>new ConstraintGroup(nodeGroup1, nodeGroup2)</c>.</summary>
	private int Merge(int group1, int group2)
	{
		var group = _groupCount;
		_groupCount++;
		GrowGroups(_groupCount);
		var length1 = _groupNodeCount[group1];
		var length2 = _groupNodeCount[group2];
		_groupNodes = RrkScratch.GrowInts(_groupNodes, _groupNodesUsed + length1 + length2);
		_groupNodeStart[group] = _groupNodesUsed;
		_groupNodeCount[group] = length1 + length2;
		Array.Copy(_groupNodes, _groupNodeStart[group1], _groupNodes, _groupNodesUsed, length1);
		Array.Copy(_groupNodes, _groupNodeStart[group2], _groupNodes, _groupNodesUsed + length1, length2);
		_groupNodesUsed += length1 + length2;
		_outgoing[group] = -1;
		_incoming[group] = -1;
		_incomingCount[group] = 0;

		if (_outgoing[group1] >= 0)
		{
			var outgoing = CopyList(_outgoing[group1]);
			_outgoing[group] = outgoing;
			_groupLists.Remove(outgoing, group2);
			if (_outgoing[group2] >= 0)
			{
				var other = _outgoing[group2];
				for (var i = 0; i < _groupLists.Count(other); i++)
				{
					var candidate = _groupLists.Get(other, i);
					if (candidate == group1)
						continue;
					if (_groupLists.IndexOf(outgoing, candidate) >= 0)
						_incomingCount[candidate]--;
					else
						_groupLists.Add(outgoing, candidate);
				}
			}
		}
		else if (_outgoing[group2] >= 0)
		{
			var outgoing = CopyList(_outgoing[group2]);
			_outgoing[group] = outgoing;
			_groupLists.Remove(outgoing, group1);
		}

		_groupSummedWeight[group] = _groupSummedWeight[group1] + _groupSummedWeight[group2];
		_groupDegree[group] = _groupDegree[group1] + _groupDegree[group2];
		var has1 = HasBarycenterOf(group1);
		var has2 = HasBarycenterOf(group2);
		if (_groupDegree[group] > 0)
			SetBarycenter(group, _groupSummedWeight[group] / _groupDegree[group]);
		else if (has1 && has2)
			SetBarycenter(group, (BarycenterOf(group1) + BarycenterOf(group2)) / 2);
		else if (has1)
			SetBarycenter(group, BarycenterOf(group1));
		else if (has2)
			SetBarycenter(group, BarycenterOf(group2));
		return group;
	}

	private int CopyList(int list)
	{
		var copy = _groupLists.Create();
		for (var i = 0; i < _groupLists.Count(list); i++)
			_groupLists.Add(copy, _groupLists.Get(list, i));
		return copy;
	}

	private void SetBarycenter(int group, double barycenter)
	{
		for (var k = 0; k < _groupNodeCount[group]; k++)
		{
			var state = StateOf(_groupNodes[_groupNodeStart[group] + k]);
			Barycenter[state] = barycenter;
			HasBarycenter[state] = true;
		}
	}

	private double BarycenterOf(int group) => Barycenter[StateOf(_groupNodes[_groupNodeStart[group]])];

	private bool HasBarycenterOf(int group) => HasBarycenter[StateOf(_groupNodes[_groupNodeStart[group]])];

	/// <summary>The group's outgoing constraints, made empty when it has none, as <c>getOutgoingConstraints</c>.</summary>
	private int Outgoing(int group)
	{
		if (_outgoing[group] < 0)
			_outgoing[group] = _groupLists.Create();
		return _outgoing[group];
	}

	private int Incoming(int group)
	{
		if (_incoming[group] < 0)
			_incoming[group] = _groupLists.Create();
		return _incoming[group];
	}

	private bool HasOutgoing(int group) => _outgoing[group] >= 0 && _groupLists.Count(_outgoing[group]) > 0;

	private bool HasIncoming(int group) => _incoming[group] >= 0 && _groupLists.Count(_incoming[group]) > 0;

	private void GrowGroups(int length)
	{
		_groupSummedWeight = RrkScratch.GrowDoubles(_groupSummedWeight, length);
		_groupDegree = RrkScratch.GrowInts(_groupDegree, length);
		_groupNodeStart = RrkScratch.GrowInts(_groupNodeStart, length);
		_groupNodeCount = RrkScratch.GrowInts(_groupNodeCount, length);
		_outgoing = RrkScratch.GrowInts(_outgoing, length);
		_incoming = RrkScratch.GrowInts(_incoming, length);
		_incomingCount = RrkScratch.GrowInts(_incomingCount, length);
	}
}
