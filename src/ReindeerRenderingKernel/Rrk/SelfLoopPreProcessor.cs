// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>SelfLoopPreProcessor</c>: gives each normal node with a self loop its <see cref="SelfLoopHolder"/>, takes
/// the node's self loops off their ports, and takes each port that had only self loops off the node, so that the phases
/// before P4 see neither, as ELK's do.
/// </summary>
/// <remarks>
/// A node keeps its ports when their order is fixed or when its nested graph has external ports, as in ELK.
/// <see cref="SelfLoopPortRestorer"/> puts the hidden ports back before P4. <c>SelfLoopPostProcessor</c>, which puts the
/// loops back after P5, is not ported yet, so the loops stay off their ports.
/// </remarks>
internal sealed class SelfLoopPreProcessor
{
	public void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var nodes = model.LayerlessNodes(graph);
		for (var n = 0; n < lists.Count(nodes); n++)
		{
			var node = lists.Get(nodes, n);
			if (!SelfLoopHolder.NeedsSelfLoopProcessing(model, node))
				continue;
			var holder = model.SelfLoopHolders.Install(node);
			HideSelfLoops(model, holder);
			HidePorts(model, holder);
		}
	}

	/// <summary>Takes every self loop of the holder off its ports, as <c>hideSelfLoops</c>.</summary>
	private static void HideSelfLoops(RrkModel model, int holder)
	{
		var lists = model.Lists;
		var loops = model.SelfLoopHolders.SLHyperLoops(holder);
		for (var l = 0; l < lists.Count(loops); l++)
		{
			var edges = model.SelfHyperLoops.SLEdges(lists.Get(loops, l));
			for (var e = 0; e < lists.Count(edges); e++)
			{
				var lEdge = model.SelfLoopEdges.LEdge(lists.Get(edges, e));
				model.SetSource(lEdge, -1);
				model.SetTarget(lEdge, -1);
			}
		}
	}

	/// <summary>
	/// Takes each port that had only self loops off the node and marks it and the holder hidden, unless the node's port
	/// order is fixed or its nested graph has external ports, as <c>hidePorts</c>.
	/// </summary>
	private static void HidePorts(RrkModel model, int holder)
	{
		var holders = model.SelfLoopHolders;
		var node = holders.LNode(holder);
		var nested = model.NestedGraph(node);
		var orderFixed = PortConstraintsPredicates.IsOrderFixed(model.NodePortConstraints(node));
		var hierarchyMode = nested >= 0 && model.HasGraphProperty(nested, GraphProperties.ExternalPorts);
		if (orderFixed || hierarchyMode)
			return;

		var lists = model.Lists;
		var selfLoopPorts = model.SelfLoopPorts;
		var slPorts = holders.SLPorts(holder);
		for (var p = 0; p < lists.Count(slPorts); p++)
		{
			var slPort = lists.Get(slPorts, p);
			if (!selfLoopPorts.HadOnlySelfLoops(slPort))
				continue;
			model.SetNode(selfLoopPorts.LPort(slPort), -1);
			selfLoopPorts.SetHidden(slPort, true);
			holders.SetPortsHidden(holder, true);
		}
	}
}
