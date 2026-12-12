// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>SelfLoopPreProcessor</c>, its hiding half: takes each self loop of a normal node out of the graph, and each
/// port that had only self loops off its node, so that the phases before P4 see neither, as ELK's do.
/// </summary>
/// <remarks>
/// A node keeps its ports when their order is fixed or when its nested graph has external ports, as in ELK. ELK keeps
/// the loops and their ports in the node's <c>SelfLoopHolder</c>, from which <c>SelfLoopPortRestorer</c> puts the ports
/// back before P4 and <c>SelfLoopPostProcessor</c> the loops after P5. Neither is ported yet, so the loops and ports stay
/// out of the graph after this runs.
/// </remarks>
internal sealed class SelfLoopPreProcessor
{
	private const int FirstLength = 16;

	private int[] _edges = new int[FirstLength];
	private int[] _ports = new int[FirstLength];
	private bool[] _onlySelfLoops = new bool[FirstLength];

	public void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var nodes = model.LayerlessNodes(graph);
		for (var n = 0; n < lists.Count(nodes); n++)
		{
			var node = lists.Get(nodes, n);
			if (model.TypeOf(node) == NodeType.Normal)
				Hide(model, node);
		}
	}

	/// <summary>
	/// Collects the node's outgoing self loops and their ports in ELK's order, notes which ports had only self loops,
	/// then takes the loops out and hides those ports.
	/// </summary>
	private void Hide(RrkModel model, int node)
	{
		var lists = model.Lists;
		var edgeCount = 0;
		var portCount = 0;
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var outgoing = model.Outgoing(lists.Get(ports, p));
			for (var e = 0; e < lists.Count(outgoing); e++)
			{
				var edge = lists.Get(outgoing, e);
				if (!model.IsSelfLoop(edge))
					continue;
				_edges = RrkScratch.GrowInts(_edges, edgeCount + 1);
				_edges[edgeCount] = edge;
				edgeCount++;
				portCount = AddPort(model, model.Source(edge), portCount);
				portCount = AddPort(model, model.Target(edge), portCount);
			}
		}

		if (edgeCount == 0)
			return;
		for (var e = 0; e < edgeCount; e++)
		{
			model.SetSource(_edges[e], -1);
			model.SetTarget(_edges[e], -1);
		}

		var nested = model.NestedGraph(node);
		var orderFixed = PortConstraintsPredicates.IsOrderFixed(model.NodePortConstraints(node));
		var hierarchyMode = nested >= 0 && model.HasGraphProperty(nested, GraphProperties.ExternalPorts);
		if (orderFixed || hierarchyMode)
			return;
		for (var p = 0; p < portCount; p++)
		{
			if (_onlySelfLoops[p])
				model.SetNode(_ports[p], -1);
		}
	}

	/// <summary>Adds the port once, with whether all its edges are self loops, as <c>selfLoopPortFor</c> makes a <c>SelfLoopPort</c>.</summary>
	private int AddPort(RrkModel model, int port, int portCount)
	{
		for (var p = 0; p < portCount; p++)
		{
			if (_ports[p] == port)
				return portCount;
		}

		_ports = RrkScratch.GrowInts(_ports, portCount + 1);
		_onlySelfLoops = RrkScratch.GrowBools(_onlySelfLoops, portCount + 1);
		_ports[portCount] = port;
		var onlySelfLoops = true;
		for (var e = 0; e < model.Degree(port); e++)
		{
			if (!model.IsSelfLoop(model.ConnectedEdge(port, e)))
				onlySelfLoops = false;
		}

		_onlySelfLoops[portCount] = onlySelfLoops;
		return portCount + 1;
	}
}
