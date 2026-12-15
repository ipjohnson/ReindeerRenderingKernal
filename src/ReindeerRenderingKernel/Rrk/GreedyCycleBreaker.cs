// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace ReindeerRenderingKernel;

/// <summary>
/// ELK's <c>p1cycles.GreedyCycleBreaker</c>, the default of <c>cycleBreaking.strategy</c>, after Eades, Lin and Smyth:
/// gives each of the graph's layerless nodes a mark. Sinks take marks from the right and sources from the left, and
/// when neither is left, a node of the largest outflow, drawn with <c>nextInt</c> from the graph's
/// <see cref="RrkModel.GraphRandom"/> among those of equal outflow, takes the next mark from the left. Every edge whose
/// source has a higher mark than its target is then reversed, in the order of the nodes, their ports and each port's
/// outgoing edges.
/// </summary>
/// <remarks>
/// Each edge weighs one in a node's degrees: mermaid sets no <c>priority.direction</c>, whose default 0 gives that
/// weight. Self loops count in neither degree. The graph property <c>CYCLIC</c> ELK sets is read by none of the
/// processors that run for mermaid's options, and is left out, as in <see cref="DepthFirstCycleBreaker"/>.
/// </remarks>
internal sealed class GreedyCycleBreaker
{
	private int[] _index = RrkScratch.NoInts;
	private int[] _indeg = RrkScratch.NoInts;
	private int[] _outdeg = RrkScratch.NoInts;
	private int[] _mark = RrkScratch.NoInts;
	private int[] _sources = RrkScratch.NoInts;
	private int _sourcesHead;
	private int _sourcesCount;
	private int[] _sinks = RrkScratch.NoInts;
	private int _sinksHead;
	private int _sinksCount;
	private int[] _maxNodes = RrkScratch.NoInts;
	private int[] _outgoing = RrkScratch.NoInts;

	public void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var nodes = model.LayerlessNodes(graph);
		var nodeCount = lists.Count(nodes);
		_index = RrkScratch.GrowInts(_index, model.NodeCount);
		_indeg = RrkScratch.GrowInts(_indeg, nodeCount);
		_outdeg = RrkScratch.GrowInts(_outdeg, nodeCount);
		_mark = RrkScratch.GrowInts(_mark, nodeCount);
		_maxNodes = RrkScratch.GrowInts(_maxNodes, nodeCount);
		Array.Fill(_indeg, 0, 0, nodeCount);
		Array.Fill(_outdeg, 0, 0, nodeCount);
		Array.Fill(_mark, 0, 0, nodeCount);
		_sourcesHead = 0;
		_sourcesCount = 0;
		_sinksHead = 0;
		_sinksCount = 0;

		var unprocessedNodeCount = nodeCount;
		for (var index = 0; index < nodeCount; index++)
		{
			var node = lists.Get(nodes, index);
			_index[node] = index;

			var ports = model.Ports(node);
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var port = lists.Get(ports, p);
				var incoming = model.Incoming(port);
				for (var e = 0; e < lists.Count(incoming); e++)
				{
					if (model.PortNode(model.Source(lists.Get(incoming, e))) != node)
						_indeg[index]++;
				}

				var outgoing = model.Outgoing(port);
				for (var e = 0; e < lists.Count(outgoing); e++)
				{
					if (model.PortNode(model.Target(lists.Get(outgoing, e))) != node)
						_outdeg[index]++;
				}
			}

			if (_outdeg[index] == 0)
				AddSink(node);
			else if (_indeg[index] == 0)
				AddSource(node);
		}

		var nextRight = -1;
		var nextLeft = 1;
		var random = model.GraphRandom(graph);

		while (unprocessedNodeCount > 0)
		{
			while (_sinksHead < _sinksCount)
			{
				var sink = _sinks[_sinksHead];
				_sinksHead++;
				_mark[_index[sink]] = nextRight;
				nextRight--;
				UpdateNeighbors(model, sink);
				unprocessedNodeCount--;
			}

			while (_sourcesHead < _sourcesCount)
			{
				var source = _sources[_sourcesHead];
				_sourcesHead++;
				_mark[_index[source]] = nextLeft;
				nextLeft++;
				UpdateNeighbors(model, source);
				unprocessedNodeCount--;
			}

			if (unprocessedNodeCount > 0)
			{
				var maxOutflow = int.MinValue;
				var maxCount = 0;
				for (var i = 0; i < nodeCount; i++)
				{
					var node = lists.Get(nodes, i);
					var index = _index[node];
					if (_mark[index] == 0)
					{
						var outflow = _outdeg[index] - _indeg[index];
						if (outflow >= maxOutflow)
						{
							if (outflow > maxOutflow)
							{
								maxCount = 0;
								maxOutflow = outflow;
							}

							_maxNodes[maxCount] = node;
							maxCount++;
						}
					}
				}

				var maxNode = _maxNodes[random.NextIntBounded(maxCount)];
				_mark[_index[maxNode]] = nextLeft;
				nextLeft++;
				UpdateNeighbors(model, maxNode);
				unprocessedNodeCount--;
			}
		}

		var shiftBase = nodeCount + 1;
		for (var index = 0; index < nodeCount; index++)
		{
			if (_mark[index] < 0)
				_mark[index] += shiftBase;
		}

		for (var i = 0; i < nodeCount; i++)
		{
			var node = lists.Get(nodes, i);
			var ports = model.Ports(node);
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var outgoing = model.Outgoing(lists.Get(ports, p));
				var outgoingCount = lists.Count(outgoing);
				_outgoing = RrkScratch.GrowInts(_outgoing, outgoingCount);
				for (var e = 0; e < outgoingCount; e++)
					_outgoing[e] = lists.Get(outgoing, e);

				for (var e = 0; e < outgoingCount; e++)
				{
					var edge = _outgoing[e];
					var targetIx = _index[model.PortNode(model.Target(edge))];
					if (_mark[_index[node]] > _mark[targetIx])
						model.Reverse(edge);
				}
			}
		}
	}

	/// <summary>
	/// Takes the node out of its unmarked neighbours' degrees, as <c>updateNeighbors</c>: each neighbour whose last
	/// incoming edge goes becomes a source, and each whose last outgoing edge goes becomes a sink.
	/// </summary>
	private void UpdateNeighbors(RrkModel model, int node)
	{
		var lists = model.Lists;
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var port = lists.Get(ports, p);
			var degree = model.Degree(port);
			for (var e = 0; e < degree; e++)
			{
				var edge = model.ConnectedEdge(port, e);
				var connectedPort = model.Source(edge) == port ? model.Target(edge) : model.Source(edge);
				var endpoint = model.PortNode(connectedPort);
				if (node == endpoint)
					continue;

				var index = _index[endpoint];
				if (_mark[index] == 0)
				{
					if (model.Target(edge) == connectedPort)
					{
						_indeg[index]--;
						if (_indeg[index] <= 0 && _outdeg[index] > 0)
							AddSource(endpoint);
					}
					else
					{
						_outdeg[index]--;
						if (_outdeg[index] <= 0 && _indeg[index] > 0)
							AddSink(endpoint);
					}
				}
			}
		}
	}

	private void AddSource(int node)
	{
		_sources = RrkScratch.GrowInts(_sources, _sourcesCount + 1);
		_sources[_sourcesCount] = node;
		_sourcesCount++;
	}

	private void AddSink(int node)
	{
		_sinks = RrkScratch.GrowInts(_sinks, _sinksCount + 1);
		_sinks[_sinksCount] = node;
		_sinksCount++;
	}
}
