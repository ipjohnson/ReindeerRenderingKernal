// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>BarycenterHeuristic</c>: orders a free layer by the barycenters of its nodes, the mean rank of the ports of
/// the fixed layer before it that they connect to, with a small random amount added to each, and then lets
/// <see cref="ForsterConstraintResolver"/> repair the order where it breaks a successor constraint.
/// <see cref="SetFirstLayerOrder"/> orders the first layer of a sweep by a random barycenter per node.
/// </summary>
/// <remarks>
/// It draws from the <see cref="JavaRandom"/> of its graph where ELK draws: a <c>nextDouble</c> per node of a randomised
/// first layer, a <c>nextFloat</c> per node with a barycenter, and a <c>nextFloat</c> per node without one in a layer
/// that was not ordered before. It is an <c>IInitializable</c> of ELK, initialised after the distributor and the
/// resolver. ELK keeps the amount, <c>0.07f</c>, as a <c>float</c>, which elkjs holds as the double nearest to it. ELK's
/// insertion sort for <c>crossingMinimization.forceNodeModelOrder</c>, which mermaid sets to false, and the
/// <c>BARYCENTER_ASSOCIATES</c> that only <c>NorthSouthPortPreprocessor</c> sets, are not ported. ELK sorts a copy of
/// the layer and writes it back. This sorts the layer's list in place, which gives the same order, because nothing reads
/// the list while it is sorted.
/// </remarks>
internal sealed class BarycenterHeuristic
{
	/// <summary>ELK's <c>RANDOM_AMOUNT</c>, <c>0.07f</c>, as elkjs holds it.</summary>
	private const double RandomAmount = 0.07000000029802322;

	private readonly RrkScratch _scratch;
	private readonly RrkModel _model;
	private readonly ForsterConstraintResolver _constraintResolver;
	private JavaRandom _random;
	private readonly AbstractBarycenterPortDistributor _portDistributor;
	private readonly IntComparison _compareStates;
	private double[] _portRanks;

	public BarycenterHeuristic(RrkScratch scratch, ForsterConstraintResolver constraintResolver, JavaRandom random, AbstractBarycenterPortDistributor portDistributor)
	{
		_scratch = scratch;
		_model = scratch.Model;
		_constraintResolver = constraintResolver;
		_random = random;
		_portDistributor = portDistributor;
		_portRanks = portDistributor.PortRanks;
		_compareStates = CompareStates;
	}

	/// <summary>Readies the heuristic to draw from <paramref name="random"/> as a new one over its resolver and distributor.</summary>
	public void Reset(JavaRandom random)
	{
		_random = random;
		_portRanks = _portDistributor.PortRanks;
	}

	/// <summary>
	/// Orders the layer at <paramref name="freeLayerIndex"/> by its barycenters, from the ranks of the layer before it in
	/// the sweep's direction unless it is the sweep's first layer. Its barycenters are filled in between their neighbours
	/// unless it is the first sweep of a try and its first node is not an external port dummy. Returns false, as ELK does.
	/// </summary>
	public bool MinimizeCrossings(int order, int freeLayerIndex, bool forwardSweep, bool isFirstSweep)
	{
		var model = _model;
		var lists = model.Lists;
		if (!IsFirstLayer(lists.Count(order), freeLayerIndex, forwardSweep))
		{
			var fixedLayer = lists.Get(order, freeLayerIndex - ChangeIndex(forwardSweep));
			_portDistributor.CalculatePortRanks(fixedLayer, PortTypeFor(forwardSweep));
		}

		var layer = lists.Get(order, freeLayerIndex);
		var firstNodeInLayer = lists.Get(layer, 0);
		var preOrdered = !isFirstSweep || model.TypeOf(firstNodeInLayer) == NodeType.ExternalPort;
		MinimizeLayerCrossings(layer, preOrdered, false, forwardSweep);
		return false;
	}

	/// <summary>Orders the sweep's first layer by a random barycenter per node. Returns false, as ELK does.</summary>
	public bool SetFirstLayerOrder(int order, bool isForwardSweep)
	{
		var lists = _model.Lists;
		var startIndex = StartIndex(isForwardSweep, lists.Count(order));
		MinimizeLayerCrossings(lists.Get(order, startIndex), false, true, isForwardSweep);
		return false;
	}

	public void InitAtLayerLevel(int l, int nodeOrder)
	{
		var model = _model;
		var lists = model.Lists;
		model.LayerId[model.Layer(lists.Get(lists.Get(nodeOrder, l), 0))] = l;
	}

	public void InitAfterTraversal() => _portRanks = _portDistributor.PortRanks;

	/// <summary>ELK's <c>minimizeCrossings</c> of a list: the barycenters, then the sort and the constraints.</summary>
	private void MinimizeLayerCrossings(int layer, bool preOrdered, bool randomize, bool forward)
	{
		if (randomize)
		{
			RandomizeBarycenters(layer);
		}
		else
		{
			CalculateBarycenters(layer, forward);
			FillInUnknownBarycenters(layer, preOrdered);
		}

		var lists = _model.Lists;
		if (lists.Count(layer) > 1)
		{
			_scratch.SortList(lists, layer, _compareStates);
			_constraintResolver.ProcessConstraints(lists, layer);
		}
	}

	private void RandomizeBarycenters(int layer)
	{
		var lists = _model.Lists;
		var resolver = _constraintResolver;
		for (var n = 0; n < lists.Count(layer); n++)
		{
			var state = resolver.StateOf(lists.Get(layer, n));
			resolver.Barycenter[state] = _random.NextDouble();
			resolver.HasBarycenter[state] = true;
			resolver.SummedWeight[state] = resolver.Barycenter[state];
			resolver.Degree[state] = 1;
		}
	}

	/// <summary>
	/// Gives each node without a barycenter one: in a layer ordered before, the mean of the barycenters before and after
	/// it, and otherwise a random one up to two past the greatest.
	/// </summary>
	private void FillInUnknownBarycenters(int layer, bool preOrdered)
	{
		var lists = _model.Lists;
		var resolver = _constraintResolver;
		var count = lists.Count(layer);
		var nodesStart = lists.Start(layer);
		var nodes = lists.Items.AsSpan(nodesStart, count);
		if (preOrdered)
		{
			var lastValue = -1.0;
			for (var n = 0; n < count; n++)
			{
				var state = resolver.StateOf(nodes[n]);
				var value = resolver.Barycenter[state];
				if (!resolver.HasBarycenter[state])
				{
					var nextValue = lastValue + 1;
					for (var next = n + 1; next < count; next++)
					{
						var nextState = resolver.StateOf(nodes[next]);
						if (resolver.HasBarycenter[nextState])
						{
							nextValue = resolver.Barycenter[nextState];
							break;
						}
					}

					value = (lastValue + nextValue) / 2;
					resolver.Barycenter[state] = value;
					resolver.HasBarycenter[state] = true;
					resolver.SummedWeight[state] = value;
					resolver.Degree[state] = 1;
				}

				lastValue = value;
			}
		}
		else
		{
			var maxBary = 0.0;
			for (var n = 0; n < count; n++)
			{
				var state = resolver.StateOf(nodes[n]);
				if (resolver.HasBarycenter[state])
					maxBary = JavaMath.Max(maxBary, resolver.Barycenter[state]);
			}

			maxBary += 2;
			for (var n = 0; n < count; n++)
			{
				var state = resolver.StateOf(nodes[n]);
				if (!resolver.HasBarycenter[state])
				{
					var value = _random.NextFloat() * maxBary - 1;
					resolver.Barycenter[state] = value;
					resolver.HasBarycenter[state] = true;
					resolver.SummedWeight[state] = value;
					resolver.Degree[state] = 1;
				}
			}
		}
	}

	private void CalculateBarycenters(int layer, bool forward)
	{
		var lists = _model.Lists;
		var resolver = _constraintResolver;
		var nodesStart = lists.Start(layer);
		var nodesCount = lists.Count(layer);
		var nodes = lists.Items.AsSpan(nodesStart, nodesCount);
		var visited = resolver.Visited;
		for (var n = 0; n < nodes.Length; n++)
			visited[resolver.StateOf(nodes[n])] = false;
		for (var n = 0; n < nodes.Length; n++)
			CalculateBarycenter(nodes[n], forward);
	}

	/// <summary>
	/// The node's barycenter from the ranks of the ports its edges come from on a forward sweep, or go to on a backward
	/// one. A neighbour in the same layer gives its own barycenter's weight and degree, computed first, and a self loop
	/// counts nothing.
	/// </summary>
	private void CalculateBarycenter(int node, bool forward)
	{
		var model = _model;
		var lists = model.Lists;
		var resolver = _constraintResolver;
		var state = resolver.StateOf(node);
		if (resolver.Visited[state])
			return;
		resolver.Visited[state] = true;
		resolver.Degree[state] = 0;
		resolver.SummedWeight[state] = 0.0;
		resolver.HasBarycenter[state] = false;

		var layer = model.Layer(node);
		var ports = model.Ports(node);
		var items = lists.Items;
		var nodePortsStart = lists.Start(ports);
		var nodePortsCount = lists.Count(ports);
		var nodePorts = items.AsSpan(nodePortsStart, nodePortsCount);
		for (var p = 0; p < nodePorts.Length; p++)
		{
			var freePort = nodePorts[p];
			var edges = forward ? model.Incoming(freePort) : model.Outgoing(freePort);
			var portEdgesStart = lists.Start(edges);
			var portEdgesCount = lists.Count(edges);
			var portEdges = items.AsSpan(portEdgesStart, portEdgesCount);
			for (var e = 0; e < portEdges.Length; e++)
			{
				var edge = portEdges[e];
				var fixedPort = forward ? model.Source(edge) : model.Target(edge);
				var fixedNode = model.PortNode(fixedPort);
				if (model.Layer(fixedNode) == layer)
				{
					if (fixedNode != node)
					{
						CalculateBarycenter(fixedNode, forward);
						var fixedState = resolver.StateOf(fixedNode);
						resolver.Degree[state] += resolver.Degree[fixedState];
						resolver.SummedWeight[state] += resolver.SummedWeight[fixedState];
					}
				}
				else
				{
					resolver.SummedWeight[state] += _portRanks[model.PortId[fixedPort]];
					resolver.Degree[state]++;
				}
			}
		}

		if (resolver.Degree[state] > 0)
		{
			resolver.SummedWeight[state] += _random.NextFloat() * RandomAmount - RandomAmount / 2;
			resolver.Barycenter[state] = resolver.SummedWeight[state] / resolver.Degree[state];
			resolver.HasBarycenter[state] = true;
		}
	}

	/// <summary>Orders two nodes by barycenter, a node with one before a node without, as <c>barycenterStateComparator</c>.</summary>
	private int CompareStates(int node1, int node2)
	{
		var resolver = _constraintResolver;
		var s1 = resolver.StateOf(node1);
		var s2 = resolver.StateOf(node2);
		var has1 = resolver.HasBarycenter[s1];
		var has2 = resolver.HasBarycenter[s2];
		if (has1 && has2)
			return JavaMath.Compare(resolver.Barycenter[s1], resolver.Barycenter[s2]);
		if (has1)
			return -1;
		if (has2)
			return 1;
		return 0;
	}

	private static int ChangeIndex(bool forward) => forward ? 1 : -1;

	private static PortType PortTypeFor(bool forward) => forward ? PortType.Output : PortType.Input;

	private static int StartIndex(bool forward, int length) => forward ? 0 : JavaMath.MaxInt(0, length - 1);

	private static bool IsFirstLayer(int length, int currentIndex, bool forwardSweep) =>
		currentIndex == StartIndex(forwardSweep, length);
}
