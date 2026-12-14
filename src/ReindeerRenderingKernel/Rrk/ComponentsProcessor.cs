// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>components.ComponentsProcessor</c>: <see cref="Split"/> splits a graph laid out with
/// <c>ElkLayered.doLayout</c> into its connected components, each a new graph with the graph's properties, in the order
/// of the first node of each in the graph's layerless nodes. Each node moves to its component's graph and stays in the
/// graph's list, as in ELK. <see cref="Combine"/> packs the laid out components back into the graph, with
/// <see cref="SimpleRowGraphPlacer"/>, or <see cref="ComponentGroupGraphPlacer"/> when the graph has external ports.
/// </summary>
/// <remarks>
/// Mermaid sets neither <c>separateConnectedComponents</c> nor <c>considerModelOrder.components</c>, and leaves the
/// graph's port constraints free, so the graph is always split and the components keep their order.
/// </remarks>
internal sealed class ComponentsProcessor
{
	private readonly SimpleRowGraphPlacer _simpleRowGraphPlacer;
	private readonly ComponentGroupGraphPlacer _componentGroupGraphPlacer = new ComponentGroupGraphPlacer();
	private bool[] _visited = RrkScratch.NoBools;

	/// <summary>ELK's <c>EXT_PORT_CONNECTIONS</c> of each component, the sides of the external ports it connects to, by graph.</summary>
	private int[] _extPortConnections = RrkScratch.NoInts;

	/// <summary>Whether the last <see cref="Split"/> chose <see cref="ComponentGroupGraphPlacer"/>.</summary>
	private bool _groups;

	public ComponentsProcessor(RrkScratch scratch)
	{
		_simpleRowGraphPlacer = new SimpleRowGraphPlacer(scratch);
	}

	/// <summary>The placer the last <see cref="Combine"/> used when it grouped the components, which a test reads.</summary>
	public ComponentGroupGraphPlacer GroupPlacer => _componentGroupGraphPlacer;

	/// <summary>Whether the last <see cref="Split"/> chose <see cref="ComponentGroupGraphPlacer"/>, as for a graph with external ports.</summary>
	public bool GroupsComponents => _groups;

	/// <summary>
	/// The sides of the external ports the component connects to, as a mask of the bits <c>1 &lt;&lt; side</c> of
	/// <see cref="PortSide"/>.
	/// </summary>
	public int ExtPortConnections(int component) => _extPortConnections[component];

	/// <summary>
	/// <c>split</c>: the list of the components' graphs. Each component has the graph's properties and padding, and no
	/// minimum size, as ELK drops <c>nodeSize.minimum</c> from a component.
	/// </summary>
	public int Split(RrkModel model, int graph)
	{
		var lists = model.Lists;
		_groups = false;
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
			model.GraphMinimumWidth[component] = 0.0;
			model.GraphMinimumHeight[component] = 0.0;
			_extPortConnections = RrkScratch.GrowInts(_extPortConnections, component + 1);
			_extPortConnections[component] = 0;
			Dfs(model, node, component);
			lists.Add(result, component);
		}

		if (model.HasGraphProperty(graph, GraphProperties.ExternalPorts))
			_groups = true;
		return result;
	}

	/// <summary><c>combine</c>: packs the components, laid out, into <paramref name="target"/> with the placer <see cref="Split"/> chose.</summary>
	public void Combine(RrkModel model, int components, int target)
	{
		if (_groups)
			_componentGroupGraphPlacer.Combine(model, components, target, _extPortConnections);
		else
			_simpleRowGraphPlacer.Combine(model, components, target);
	}

	/// <summary>
	/// Adds the node and every node it reaches to the component, through each port's incoming edges, then its outgoing
	/// ones, and the side of each external port dummy to the component's sides.
	/// </summary>
	private void Dfs(RrkModel model, int node, int component)
	{
		if (_visited[node])
			return;
		_visited[node] = true;
		var lists = model.Lists;
		lists.Add(model.LayerlessNodes(component), node);
		model.SetGraph(node, component);
		if (model.TypeOf(node) == NodeType.ExternalPort)
			_extPortConnections[component] |= 1 << (int)model.ExtPortSide(node);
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
