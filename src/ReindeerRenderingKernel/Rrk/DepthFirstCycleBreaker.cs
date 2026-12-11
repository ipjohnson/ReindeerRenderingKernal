// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>p1cycles.DepthFirstCycleBreaker</c>: a depth-first search from each source in the order of the graph's
/// layerless nodes, then from each node it has not reached, walks each node's ports in order and each port's outgoing
/// edges in order. An edge into a node on the search's current path is a back edge, and every back edge is reversed
/// once the search is done, in the order it found them.
/// </summary>
/// <remarks>
/// ELK runs <c>SelfLoopPreProcessor</c> before this phase in a graph with a self loop, which takes the self loops of
/// every normal node out of their ports. It is not built yet, so a node whose only incoming edges are self loops counts
/// as a source here, as it does in ELK. The graph property <c>CYCLIC</c> ELK sets is read by none of the processors that
/// run for mermaid's options, and is left out.
/// </remarks>
internal sealed class DepthFirstCycleBreaker
{
	private const int FirstLength = 16;

	private int[] _index = new int[FirstLength];
	private bool[] _visited = new bool[FirstLength];
	private bool[] _active = new bool[FirstLength];
	private int[] _sources = new int[FirstLength];
	private int[] _edgesToBeReversed = new int[FirstLength];
	private int _edgesToBeReversedCount;

	public void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var nodes = model.LayerlessNodes(graph);
		var nodeCount = lists.Count(nodes);
		_index = RrkScratch.GrowInts(_index, model.NodeCount);
		_visited = RrkScratch.GrowBools(_visited, nodeCount);
		_active = RrkScratch.GrowBools(_active, nodeCount);
		_sources = RrkScratch.GrowInts(_sources, nodeCount);
		Array.Fill(_visited, false, 0, nodeCount);
		Array.Fill(_active, false, 0, nodeCount);
		_edgesToBeReversedCount = 0;

		var sourceCount = 0;
		for (var i = 0; i < nodeCount; i++)
		{
			var node = lists.Get(nodes, i);
			_index[node] = i;
			if (!HasIncomingEdges(model, node))
			{
				_sources[sourceCount] = node;
				sourceCount++;
			}
		}

		for (var i = 0; i < sourceCount; i++)
			Dfs(model, _sources[i]);

		for (var i = 0; i < nodeCount; i++)
		{
			if (!_visited[i])
				Dfs(model, lists.Get(nodes, i));
		}

		for (var i = 0; i < _edgesToBeReversedCount; i++)
			model.Reverse(_edgesToBeReversed[i]);
	}

	/// <summary>Whether an edge that is not a self loop enters one of the node's ports.</summary>
	private static bool HasIncomingEdges(RrkModel model, int node)
	{
		var lists = model.Lists;
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var incoming = model.Incoming(lists.Get(ports, p));
			for (var e = 0; e < lists.Count(incoming); e++)
			{
				if (!model.IsSelfLoop(lists.Get(incoming, e)))
					return true;
			}
		}

		return false;
	}

	private void Dfs(RrkModel model, int node)
	{
		var index = _index[node];
		if (_visited[index])
			return;
		_visited[index] = true;
		_active[index] = true;

		var lists = model.Lists;
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var outgoing = model.Outgoing(lists.Get(ports, p));
			for (var e = 0; e < lists.Count(outgoing); e++)
			{
				var edge = lists.Get(outgoing, e);
				if (model.IsSelfLoop(edge))
					continue;
				var target = model.PortNode(model.Target(edge));
				if (_active[_index[target]])
				{
					_edgesToBeReversed = RrkScratch.GrowInts(_edgesToBeReversed, _edgesToBeReversedCount + 1);
					_edgesToBeReversed[_edgesToBeReversedCount] = edge;
					_edgesToBeReversedCount++;
				}
				else
				{
					Dfs(model, target);
				}
			}
		}

		_active[index] = false;
	}
}
