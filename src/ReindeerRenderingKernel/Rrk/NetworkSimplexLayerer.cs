// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>p2layers.NetworkSimplexLayerer</c>: layers each connected component of a graph's layerless nodes with
/// <see cref="NetworkSimplex"/> and its balance step, the largest component first, and puts each node at the end of its
/// layer in the order the network simplex leaves its nodes. A component after the first is balanced with the nodes the
/// layers already hold.
/// </summary>
/// <remarks>
/// Mermaid sets neither <c>thoroughness</c> nor <c>priority.shortness</c>, so the iteration limit is 7 × 4 times the
/// square root of the component's size, and every edge weighs 1.
/// </remarks>
internal sealed class NetworkSimplexLayerer
{
	/// <summary><c>LayeredOptions.THOROUGHNESS</c>'s default.</summary>
	private const int Thoroughness = 7;

	/// <summary>The factor by which the thoroughness gives the iteration limit.</summary>
	private const int IterLimitFactor = 4;

	/// <summary><c>LayeredOptions.PRIORITY_SHORTNESS</c>'s default.</summary>
	private const int PriorityShortness = 0;

	private const int FirstLength = 16;

	private readonly NetworkSimplex _simplex = new NetworkSimplex();

	private int[] _nodeId = new int[FirstLength];
	private bool[] _nodeVisited = new bool[FirstLength];
	private int[] _nnodeOf = new int[FirstLength];
	private int[] _componentNodes = new int[FirstLength];
	private int _componentNodeCount;
	private int[] _componentStart = new int[FirstLength];
	private int[] _componentCount = new int[FirstLength];
	private int[] _components = new int[FirstLength];
	private int _componentsCount;
	private int[] _previousLayeringNodeCounts = new int[FirstLength];

	/// <summary>Layers the graph's layerless nodes into new layers of the graph and empties its layerless nodes, as <c>process</c>.</summary>
	public void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var thoroughness = Thoroughness * IterLimitFactor;

		var theNodes = model.LayerlessNodes(graph);
		if (lists.Count(theNodes) < 1)
			return;

		ConnectedComponents(model, theNodes);
		var previousLayers = 0;
		for (var c = 0; c < _componentsCount; c++)
		{
			var component = _components[c];
			var start = _componentStart[component];
			var size = _componentCount[component];

			var iterLimit = thoroughness * (int)JavaMath.Sqrt(size);

			Initialize(model, start, size);

			_simplex.WithIterationLimit(iterLimit);
			_simplex.WithPreviousLayering(_previousLayeringNodeCounts, previousLayers);
			_simplex.WithBalancing(true);
			_simplex.Execute();

			var layers = model.Layers(graph);
			for (var i = 0; i < _simplex.NodeCount; i++)
			{
				var nNode = _simplex.NodeAt(i);
				var layer = _simplex.Layer(nNode);
				while (lists.Count(layers) <= layer)
					lists.Add(layers, model.AddLayer(graph));
				model.SetLayer(_simplex.Origin(nNode), lists.Get(layers, layer));
			}

			if (_componentsCount > 1)
			{
				previousLayers = lists.Count(layers);
				_previousLayeringNodeCounts = RrkScratch.GrowInts(_previousLayeringNodeCounts, previousLayers);
				for (var l = 0; l < previousLayers; l++)
					_previousLayeringNodeCounts[l] = lists.Count(model.LayerNodes(lists.Get(layers, l)));
			}
		}

		lists.Clear(theNodes);
	}

	/// <summary>
	/// The connected components of the nodes in <c>_components</c>, each found by a depth-first search from its first
	/// node in the list, as <c>connectedComponents</c>. A component larger than the first so far goes first, and any
	/// other last.
	/// </summary>
	private void ConnectedComponents(RrkModel model, int theNodes)
	{
		var lists = model.Lists;
		var count = lists.Count(theNodes);
		_nodeVisited = RrkScratch.GrowBools(_nodeVisited, count);
		Array.Clear(_nodeVisited, 0, count);
		_nodeId = RrkScratch.GrowInts(_nodeId, model.NodeCount);
		for (var i = 0; i < count; i++)
			_nodeId[lists.Get(theNodes, i)] = i;

		_componentNodes = RrkScratch.GrowInts(_componentNodes, count);
		_componentNodeCount = 0;
		_componentsCount = 0;
		for (var i = 0; i < count; i++)
		{
			var node = lists.Get(theNodes, i);
			if (_nodeVisited[_nodeId[node]])
				continue;
			var component = _componentsCount;
			_componentStart = RrkScratch.GrowInts(_componentStart, component + 1);
			_componentCount = RrkScratch.GrowInts(_componentCount, component + 1);
			_components = RrkScratch.GrowInts(_components, component + 1);
			_componentStart[component] = _componentNodeCount;
			ConnectedComponentsDfs(model, node);
			_componentCount[component] = _componentNodeCount - _componentStart[component];
			if (_componentsCount == 0 || _componentCount[_components[0]] < _componentCount[component])
			{
				Array.Copy(_components, 0, _components, 1, _componentsCount);
				_components[0] = component;
			}
			else
			{
				_components[_componentsCount] = component;
			}

			_componentsCount++;
		}
	}

	/// <summary>Adds the node and every node it reaches to the component, through each port's incoming edges, then its outgoing ones, as <c>connectedComponentsDFS</c>.</summary>
	private void ConnectedComponentsDfs(RrkModel model, int node)
	{
		_nodeVisited[_nodeId[node]] = true;
		_componentNodes[_componentNodeCount] = node;
		_componentNodeCount++;

		var lists = model.Lists;
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var port = lists.Get(ports, p);
			var incoming = model.Incoming(port);
			for (var e = 0; e < lists.Count(incoming); e++)
			{
				var opposite = model.PortNode(GetOpposite(model, port, lists.Get(incoming, e)));
				if (!_nodeVisited[_nodeId[opposite]])
					ConnectedComponentsDfs(model, opposite);
			}

			var outgoing = model.Outgoing(port);
			for (var e = 0; e < lists.Count(outgoing); e++)
			{
				var opposite = model.PortNode(GetOpposite(model, port, lists.Get(outgoing, e)));
				if (!_nodeVisited[_nodeId[opposite]])
					ConnectedComponentsDfs(model, opposite);
			}
		}
	}

	/// <summary>The network simplex's graph of the component's nodes and their outgoing edges but self loops, as <c>initialize</c>.</summary>
	private void Initialize(RrkModel model, int start, int size)
	{
		var lists = model.Lists;
		_simplex.Reset();
		_nnodeOf = RrkScratch.GrowInts(_nnodeOf, model.NodeCount);
		Array.Fill(_nnodeOf, -1, 0, model.NodeCount);
		for (var i = start; i < start + size; i++)
		{
			var lNode = _componentNodes[i];
			_nnodeOf[lNode] = _simplex.AddNode(lNode);
		}

		for (var i = start; i < start + size; i++)
		{
			var ports = model.Ports(_componentNodes[i]);
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var outgoing = model.Outgoing(lists.Get(ports, p));
				for (var e = 0; e < lists.Count(outgoing); e++)
				{
					var lEdge = lists.Get(outgoing, e);
					if (model.IsSelfLoop(lEdge))
						continue;
					_simplex.AddEdge(
						1 * JavaMath.MaxInt(1, PriorityShortness),
						1,
						_nnodeOf[model.PortNode(model.Source(lEdge))],
						_nnodeOf[model.PortNode(model.Target(lEdge))]);
				}
			}
		}
	}

	/// <summary>The port at the other end of the edge from <paramref name="port"/>, as <c>getOpposite</c>.</summary>
	private static int GetOpposite(RrkModel model, int port, int edge)
	{
		if (model.Source(edge) == port)
			return model.Target(edge);
		if (model.Target(edge) == port)
			return model.Source(edge);
		throw new ArgumentException("Input edge is not connected to the input port.");
	}
}
