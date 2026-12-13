// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.SelfLoopRouter</c>: for each normal node of the layers with a <see cref="SelfLoopHolder"/>,
/// picks the way each hyper loop runs round the node with <see cref="RoutingDirector"/>, places its labels with
/// <see cref="LabelPlacer"/>, gives it routing slots with <see cref="RoutingSlotAssigner"/>, and routes it with
/// <see cref="OrthogonalSelfLoopRouter"/>, which widens the node's margins.
/// </summary>
/// <remarks>
/// ELK picks the router by <c>edgeRouting</c>. Mermaid's is ELK's default, <c>ORTHOGONAL</c>, so the polyline and
/// spline routers are not ported.
/// </remarks>
internal sealed class SelfLoopRouter
{
	private readonly RrkModel _model;
	private readonly RoutingDirector _routingDirector;
	private readonly LabelPlacer _labelPlacer;
	private readonly RoutingSlotAssigner _routingSlotAssigner;
	private readonly OrthogonalSelfLoopRouter _router;

	public SelfLoopRouter(RrkScratch scratch)
	{
		_model = scratch.Model;
		_routingDirector = new RoutingDirector(scratch);
		_labelPlacer = new LabelPlacer(scratch);
		_routingSlotAssigner = new RoutingSlotAssigner(scratch);
		_router = new OrthogonalSelfLoopRouter(scratch);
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
				var holder = model.NodeSelfLoopHolder(node);
				if (model.TypeOf(node) == NodeType.Normal && holder >= 0)
					ProcessNode(holder);
			}
		}
	}

	private void ProcessNode(int holder)
	{
		_routingDirector.DetermineLoopRoutes(holder);
		_labelPlacer.PlaceLabels(holder);
		_routingSlotAssigner.AssignRoutingSlots(holder);
		_router.RouteSelfLoops(holder);
	}
}
