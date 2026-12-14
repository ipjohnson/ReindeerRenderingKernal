// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>SweepCopy</c>: the order of the nodes of a node order and of each node's ports, kept while the sweeps change
/// them, and written back to the graph once <see cref="LayerSweepCrossingMinimizer"/> has kept its best try.
/// </summary>
/// <remarks>
/// ELK makes a new copy each time it keeps one. This one copies into its own arrays, which grow and are reused, so
/// <see cref="Copy"/> and <see cref="CopyFrom"/> stand for its two constructors. The ports of the node at a place are
/// kept by the place, as ELK keeps a list of port lists per layer. A <see cref="NodeType.NorthSouthPort"/> dummy, whose
/// port sides ELK checks on the way back, is refused, as mermaid's options make none.
/// </remarks>
internal sealed class SweepCopy
{
	private const int FirstLength = 16;

	private readonly RrkModel _model;
	private int _layerCount;
	private int[] _layerStart = RrkScratch.NoInts;
	private int[] _nodes = RrkScratch.NoInts;
	private int[] _portStart = RrkScratch.NoInts;
	private int[] _ports = RrkScratch.NoInts;

	public SweepCopy(RrkModel model)
	{
		_model = model;
	}

	/// <summary>The number of layers of the copy.</summary>
	public int LayerCount => _layerCount;

	/// <summary>The number of nodes in the copy's layer <paramref name="l"/>.</summary>
	public int LayerLength(int l) => _layerStart[l + 1] - _layerStart[l];

	/// <summary>The node at <paramref name="j"/> of the copy's layer <paramref name="l"/>, as <c>nodes()[l][j]</c>.</summary>
	public int Node(int l, int j) => _nodes[_layerStart[l] + j];

	/// <summary>Copies the node order and each of its nodes' port lists as they are, as <c>new SweepCopy(LNode[][])</c>.</summary>
	public void Copy(int nodeOrder)
	{
		var model = _model;
		var lists = model.Lists;
		var layerCount = lists.Count(nodeOrder);
		_layerStart = RrkScratch.GrowInts(_layerStart, layerCount + 1);
		var nodeCount = 0;
		var portCount = 0;
		var items = lists.Items;
		for (var l = 0; l < layerCount; l++)
		{
			var layer = lists.Get(nodeOrder, l);
			var layerNodesStart = lists.Start(layer);
			var layerNodesCount = lists.Count(layer);
			var layerNodes = items.AsSpan(layerNodesStart, layerNodesCount);
			nodeCount += layerNodes.Length;
			for (var n = 0; n < layerNodes.Length; n++)
				portCount += lists.Count(model.Ports(layerNodes[n]));
		}

		_nodes = RrkScratch.GrowInts(_nodes, nodeCount);
		_portStart = RrkScratch.GrowInts(_portStart, nodeCount + 1);
		_ports = RrkScratch.GrowInts(_ports, portCount);
		var place = 0;
		var portPlace = 0;
		for (var l = 0; l < layerCount; l++)
		{
			_layerStart[l] = place;
			var layer = lists.Get(nodeOrder, l);
			var layerNodesStart = lists.Start(layer);
			var layerNodesCount = lists.Count(layer);
			var layerNodes = items.AsSpan(layerNodesStart, layerNodesCount);
			for (var n = 0; n < layerNodes.Length; n++)
			{
				var node = layerNodes[n];
				_nodes[place] = node;
				_portStart[place] = portPlace;
				var ports = model.Ports(node);
				var portStartOfNode = lists.Start(ports);
				var portCountOfNode = lists.Count(ports);
				Array.Copy(items, portStartOfNode, _ports, portPlace, portCountOfNode);
				portPlace += portCountOfNode;
				place++;
			}
		}

		_layerStart[layerCount] = place;
		_portStart[place] = portPlace;
		_layerCount = layerCount;
	}

	/// <summary>Copies another copy, as <c>new SweepCopy(SweepCopy)</c>.</summary>
	public void CopyFrom(SweepCopy other)
	{
		var layerCount = other._layerCount;
		var nodeCount = other._layerStart[layerCount];
		var portCount = other._portStart[nodeCount];
		_layerStart = RrkScratch.GrowInts(_layerStart, layerCount + 1);
		_nodes = RrkScratch.GrowInts(_nodes, nodeCount);
		_portStart = RrkScratch.GrowInts(_portStart, nodeCount + 1);
		_ports = RrkScratch.GrowInts(_ports, portCount);
		Array.Copy(other._layerStart, _layerStart, layerCount + 1);
		Array.Copy(other._nodes, _nodes, nodeCount);
		Array.Copy(other._portStart, _portStart, nodeCount + 1);
		Array.Copy(other._ports, _ports, portCount);
		_layerCount = layerCount;
	}

	/// <summary>
	/// Puts the graph's layers in the copy's order, each node's id its index in its layer, gives each node the copy's port
	/// order, and with <paramref name="setPortConstraints"/> fixes the order of every node's ports whose order is not
	/// fixed, as <c>transferNodeAndPortOrdersToGraph</c>.
	/// </summary>
	public void TransferNodeAndPortOrdersToGraph(int graph, bool setPortConstraints)
	{
		var model = _model;
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var i = 0; i < lists.Count(layers); i++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, i));
			for (var j = 0; j < lists.Count(nodes); j++)
			{
				var place = _layerStart[i] + j;
				var node = _nodes[place];
				model.NodeId[node] = j;
				if (model.TypeOf(node) == NodeType.NorthSouthPort)
					throw new InvalidOperationException("A north or south port dummy needs assertCorrectPortSides, which is not ported.");
				lists.Set(nodes, j, node);
				var ports = model.Ports(node);
				lists.Clear(ports);
				for (var p = _portStart[place]; p < _portStart[place + 1]; p++)
					lists.Add(ports, _ports[p]);
				if (setPortConstraints && !PortConstraintsPredicates.IsOrderFixed(model.NodePortConstraints(node)))
					model.SetPortConstraints(node, PortConstraints.FixedOrder);
			}
		}
	}
}
