// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>GraphInfoHolder</c>: what <see cref="LayerSweepCrossingMinimizer"/> keeps of one graph of a run, its node
/// order, the copies of its best orders, its nested graphs, and the crossing counter, port distributor, constraint
/// resolver and barycenter heuristic it sweeps with, initialised by one walk of the node order.
/// </summary>
/// <remarks>
/// For the type <see cref="CrossMinType.Barycenter"/> its constructor draws one <c>nextBoolean</c> from the graph's
/// <see cref="RrkModel.GraphRandom"/>, in <c>ISweepPortDistributor.create</c>, to choose
/// <see cref="NodeRelativePortDistributor"/> or <see cref="LayerTotalPortDistributor"/>. Mermaid's options set
/// <c>crossingMinimization.forceNodeModelOrder</c> to false, so the heuristic is <see cref="BarycenterHeuristic"/> with a
/// <see cref="ForsterConstraintResolver"/>, and <c>ModelOrderBarycenterHeuristic</c> and <c>MedianHeuristic</c> are not
/// ported. For <see cref="CrossMinType.TwoSidedGreedySwitch"/> it draws nothing, and sweeps with
/// <see cref="GreedySwitchHeuristic"/> and <see cref="GreedyPortDistributor"/>. ELK's count of the ports for
/// <c>portPositions</c>, which nothing reads, is left out. <see cref="FirstTryWithInitialOrder"/> is the graph's
/// property of that name, which ELK declares twice under one key.
/// </remarks>
internal sealed class GraphInfoHolder
{
	/// <summary>The graph, ELK's <c>lGraph</c>.</summary>
	public readonly int Graph;

	/// <summary>The node order the sweeps change, a list of the layers' lists of nodes, ELK's <c>currentNodeOrder</c>.</summary>
	public readonly int CurrentNodeOrder;

	/// <summary>The order after the last sweep of a try that did not add crossings, ELK's <c>currentlyBestNodeAndPortOrder</c>.</summary>
	public readonly SweepCopy CurrentlyBest;

	/// <summary>The order of the try with the fewest crossings, ELK's <c>bestNodeAndPortOrder</c>.</summary>
	public readonly SweepCopy Best;

	/// <summary>The node whose nested graph this is, or -1.</summary>
	public readonly int Parent;

	public readonly GraphInfoHolder? ParentGraphData;

	/// <summary>Whether the graph's properties hold <see cref="GraphProperties.ExternalPorts"/>.</summary>
	public readonly bool HasExternalPorts;

	/// <summary>The list of the nested graphs of the nodes of the order, in its order.</summary>
	public readonly int ChildGraphs;

	public readonly AllCrossingsCounter CrossCounter;

	/// <summary>The barycenter type's port distributor, or null.</summary>
	public readonly AbstractBarycenterPortDistributor? PortDistributor;

	/// <summary>The barycenter type's heuristic, or null.</summary>
	public readonly BarycenterHeuristic? CrossMinimizer;

	/// <summary>The greedy switch's port distributor, or null.</summary>
	public readonly GreedyPortDistributor? GreedyDistributor;

	/// <summary>The greedy switch's heuristic, or null.</summary>
	public readonly GreedySwitchHeuristic? GreedySwitch;

	/// <summary>Whether the graph is swept on its own rather than from its parent's sweep, ELK's <c>dontSweepInto</c>.</summary>
	public readonly bool DontSweepInto;

	public bool HasCurrentlyBest;
	public bool HasBest;
	public bool FirstTryWithInitialOrder;

	public GraphInfoHolder(RrkScratch scratch, int graph, CrossMinType crossMinType, GraphInfoHolder? parentGraphData)
	{
		var model = scratch.Model;
		var lists = model.Lists;
		Graph = graph;
		CurrentNodeOrder = model.ToNodeArray(graph);
		CurrentlyBest = new SweepCopy(model);
		Best = new SweepCopy(model);
		Parent = model.ParentNode(graph);
		ParentGraphData = parentGraphData;
		HasExternalPorts = model.HasGraphProperty(graph, GraphProperties.ExternalPorts);
		ChildGraphs = lists.Create();

		var layers = lists.Count(CurrentNodeOrder);
		CrossCounter = new AllCrossingsCounter(scratch, CurrentNodeOrder);
		var typeDecider = new LayerSweepTypeDecider(model, graph, CurrentNodeOrder);
		if (crossMinType == CrossMinType.TwoSidedGreedySwitch)
		{
			PortDistributor = null;
			CrossMinimizer = null;
			GreedyDistributor = new GreedyPortDistributor(scratch);
			GreedySwitch = new GreedySwitchHeuristic(scratch, this);
			InitGreedy(model, typeDecider, GreedyDistributor, GreedySwitch);
		}
		else
		{
			var random = model.GraphRandom(graph);
			var portDistributor = CreatePortDistributor(scratch, random, layers);
			var constraintResolver = new ForsterConstraintResolver(model, layers);
			var crossMinimizer = new BarycenterHeuristic(scratch, constraintResolver, random, portDistributor);
			PortDistributor = portDistributor;
			CrossMinimizer = crossMinimizer;
			GreedyDistributor = null;
			GreedySwitch = null;
			Init(model, typeDecider, portDistributor, constraintResolver, crossMinimizer);
		}

		DontSweepInto = typeDecider.UseBottomUp(CrossMinDeterministic);
	}

	/// <summary>Whether the heuristic is deterministic, as <c>crossMinDeterministic</c>: the greedy switch is, and the barycenter heuristic is not.</summary>
	public bool CrossMinDeterministic => GreedySwitch != null;

	/// <summary>
	/// The copy whose order the run keeps, as <c>getBestSweep</c> gives it: the order of the last sweep for a
	/// deterministic heuristic, and of the try with the fewest crossings for another, or null.
	/// </summary>
	public SweepCopy? BestSweep => CrossMinDeterministic ? (HasCurrentlyBest ? CurrentlyBest : null) : (HasBest ? Best : null);

	/// <summary>
	/// <c>ISweepPortDistributor.create</c> for the type <c>BARYCENTER</c>: a <see cref="NodeRelativePortDistributor"/>
	/// when the draw is true, and a <see cref="LayerTotalPortDistributor"/> otherwise.
	/// </summary>
	private static AbstractBarycenterPortDistributor CreatePortDistributor(RrkScratch scratch, JavaRandom random, int layers) =>
		random.NextBoolean()
			? NodeRelativePortDistributor.Create(scratch, layers)
			: LayerTotalPortDistributor.Create(scratch, layers);

	/// <summary>
	/// <c>IInitializable.init</c> over this holder, the counter, the type decider, the distributor, the resolver and the
	/// heuristic, in that order at each layer, node, port and edge, and then after the walk.
	/// </summary>
	private void Init(RrkModel model, LayerSweepTypeDecider typeDecider, AbstractBarycenterPortDistributor portDistributor,
		ForsterConstraintResolver constraintResolver, BarycenterHeuristic crossMinimizer)
	{
		var lists = model.Lists;
		var order = CurrentNodeOrder;
		for (var l = 0; l < lists.Count(order); l++)
		{
			typeDecider.InitAtLayerLevel(l, order);
			portDistributor.InitAtLayerLevel(l, order);
			constraintResolver.InitAtLayerLevel(l, order);
			crossMinimizer.InitAtLayerLevel(l, order);
			var layer = lists.Get(order, l);
			for (var n = 0; n < lists.Count(layer); n++)
			{
				var node = lists.Get(layer, n);
				var nested = model.NestedGraph(node);
				if (nested >= 0)
					lists.Add(ChildGraphs, nested);
				CrossCounter.InitAtNodeLevel(l, n, order);
				typeDecider.InitAtNodeLevel(l, n, order);
				portDistributor.InitAtNodeLevel(l, n, order);
				constraintResolver.InitAtNodeLevel(l, n, order);
				var ports = model.Ports(node);
				for (var p = 0; p < lists.Count(ports); p++)
				{
					CrossCounter.InitAtPortLevel(l, n, p, order);
					portDistributor.InitAtPortLevel(l, n, p, order);
					var port = lists.Get(ports, p);
					for (var e = 0; e < model.Degree(port); e++)
						CrossCounter.InitAtEdgeLevel(l, n, p, e, model.ConnectedEdge(port, e), order);
				}
			}
		}

		CrossCounter.InitAfterTraversal();
		portDistributor.InitAfterTraversal();
		crossMinimizer.InitAfterTraversal();
	}

	/// <summary>
	/// <c>IInitializable.init</c> for the greedy switch over this holder, the counter, the type decider, the distributor
	/// and the heuristic, in that order at each layer, node, port and edge, and then after the walk.
	/// </summary>
	private void InitGreedy(RrkModel model, LayerSweepTypeDecider typeDecider, GreedyPortDistributor portDistributor, GreedySwitchHeuristic crossMinimizer)
	{
		var lists = model.Lists;
		var order = CurrentNodeOrder;
		for (var l = 0; l < lists.Count(order); l++)
		{
			typeDecider.InitAtLayerLevel(l, order);
			crossMinimizer.InitAtLayerLevel(l, order);
			var layer = lists.Get(order, l);
			for (var n = 0; n < lists.Count(layer); n++)
			{
				var node = lists.Get(layer, n);
				var nested = model.NestedGraph(node);
				if (nested >= 0)
					lists.Add(ChildGraphs, nested);
				CrossCounter.InitAtNodeLevel(l, n, order);
				typeDecider.InitAtNodeLevel(l, n, order);
				portDistributor.InitAtNodeLevel(l, n, order);
				var ports = model.Ports(node);
				for (var p = 0; p < lists.Count(ports); p++)
				{
					CrossCounter.InitAtPortLevel(l, n, p, order);
					crossMinimizer.InitAtPortLevel();
					var port = lists.Get(ports, p);
					for (var e = 0; e < model.Degree(port); e++)
						CrossCounter.InitAtEdgeLevel(l, n, p, e, model.ConnectedEdge(port, e), order);
				}
			}
		}

		CrossCounter.InitAfterTraversal();
		portDistributor.InitAfterTraversal();
		crossMinimizer.InitAfterTraversal();
	}
}
