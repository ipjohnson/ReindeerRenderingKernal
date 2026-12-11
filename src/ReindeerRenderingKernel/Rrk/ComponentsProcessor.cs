// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>ComponentsProcessor.split</c>: splits a graph laid out with <c>ElkLayered.doLayout</c> into its connected
/// components, each a new graph with the graph's properties, in the order of the first node of each in the graph's
/// layerless nodes. Each node moves to its component's graph and stays in the graph's list, as in ELK.
/// </summary>
/// <remarks>
/// Mermaid sets neither <c>separateConnectedComponents</c> nor <c>considerModelOrder.components</c>, so the graph is
/// always split and the components keep their order. A separate run has no external ports, so no component records the
/// sides of its external ports. <c>combine</c> and its <c>SimpleRowGraphPlacer</c> are not built yet.
/// </remarks>
internal sealed class ComponentsProcessor
{
	private bool[] _visited = new bool[16];

	/// <summary>The list of the components' graphs.</summary>
	public int Split(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var nodes = model.LayerlessNodes(graph);
		_visited = RrkScratch.GrowBools(_visited, model.NodeCount);
		for (var i = 0; i < lists.Count(nodes); i++)
			_visited[lists.Get(nodes, i)] = false;

		var result = lists.Create();
		for (var i = 0; i < lists.Count(nodes); i++)
		{
			var node = lists.Get(nodes, i);
			if (_visited[node])
				continue;
			var component = model.AddGraph(-1);
			model.CopyGraphProperties(graph, component);
			Dfs(model, node, component);
			lists.Add(result, component);
		}

		return result;
	}

	/// <summary>Adds the node and every node it reaches to the component, through each port's incoming edges, then its outgoing ones.</summary>
	private void Dfs(RrkModel model, int node, int component)
	{
		if (_visited[node])
			return;
		_visited[node] = true;
		var lists = model.Lists;
		lists.Add(model.LayerlessNodes(component), node);
		model.SetGraph(node, component);
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var port = lists.Get(ports, p);
			var incoming = model.Incoming(port);
			for (var e = 0; e < lists.Count(incoming); e++)
				Dfs(model, model.PortNode(model.Source(lists.Get(incoming, e))), component);
			var outgoing = model.Outgoing(port);
			for (var e = 0; e < lists.Count(outgoing); e++)
				Dfs(model, model.PortNode(model.Target(lists.Get(outgoing, e))), component);
		}
	}
}
