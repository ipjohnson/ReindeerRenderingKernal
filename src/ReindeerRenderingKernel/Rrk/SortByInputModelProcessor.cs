// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>SortByInputModelProcessor</c>: sorts each layer by <see cref="ModelOrderNodeComparator"/> with an insertion
/// sort, then each node's ports by <see cref="ModelOrderPortComparator"/> unless their order is fixed, then the layer
/// again, layer by layer from the first. Each layer's <see cref="RrkModel.LayerId"/> becomes its index as it is sorted.
/// </summary>
/// <remarks>
/// ELK logs each node's ports as it sorts them. The trace records the same, from <see cref="StartTrace"/>: for each
/// port, the port at the other end of its first edge with its index in its node's ports, and that node's index in its
/// layer, at that moment.
/// </remarks>
internal sealed class SortByInputModelProcessor
{
	private const int FirstLength = 16;

	private readonly RrkScratch _scratch;
	private readonly ModelOrderNodeComparator _nodes;
	private readonly ModelOrderPortComparator _ports;
	private readonly IntComparison _comparePorts;

	private bool _tracing;
	private int _traceNodeCount;
	private int[] _traceNode = new int[FirstLength];
	private int[] _traceFirstPort = new int[FirstLength];
	private int _tracePortCount;
	private int[] _tracePort = new int[FirstLength];
	private int[] _traceOtherPort = new int[FirstLength];
	private int[] _traceOtherPortIndex = new int[FirstLength];
	private int[] _traceOtherNodeIndex = new int[FirstLength];

	public SortByInputModelProcessor(RrkScratch scratch)
	{
		_scratch = scratch;
		_nodes = new ModelOrderNodeComparator(scratch.Model);
		_ports = new ModelOrderPortComparator(scratch.Model);
		_comparePorts = _ports.Compare;
	}

	/// <summary>The number of nodes whose ports were sorted since <see cref="StartTrace"/>.</summary>
	public int TraceNodeCount => _traceNodeCount;

	/// <summary>Starts recording each node whose ports are sorted, with its ports, until <see cref="StopTrace"/>.</summary>
	public void StartTrace()
	{
		_tracing = true;
		_traceNodeCount = 0;
		_tracePortCount = 0;
	}

	public void StopTrace() => _tracing = false;

	/// <summary>The node whose ports were sorted at <paramref name="index"/> of the trace.</summary>
	public int TraceNode(int index) => _traceNode[index];

	/// <summary>The first of the node's ports in the trace's ports.</summary>
	public int TraceFirstPort(int index) => _traceFirstPort[index];

	/// <summary>The number of the node's ports in the trace's ports.</summary>
	public int TracePortCount(int index) =>
		(index + 1 < _traceNodeCount ? _traceFirstPort[index + 1] : _tracePortCount) - _traceFirstPort[index];

	public int TracePort(int port) => _tracePort[port];

	/// <summary>The port at the other end of the port's first edge, or -1 for a port without edges.</summary>
	public int TraceOtherPort(int port) => _traceOtherPort[port];

	/// <summary>The other port's index in its node's ports when the node was traced.</summary>
	public int TraceOtherPortIndex(int port) => _traceOtherPortIndex[port];

	/// <summary>The index of the other port's node in its layer when the node was traced.</summary>
	public int TraceOtherNodeIndex(int port) => _traceOtherNodeIndex[port];

	public void Process(int graph)
	{
		var model = _scratch.Model;
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var layerIndex = 0; layerIndex < lists.Count(layers); layerIndex++)
		{
			var layer = lists.Get(layers, layerIndex);
			model.LayerId[layer] = layerIndex;
			var previousLayer = lists.Get(layers, layerIndex == 0 ? 0 : layerIndex - 1);
			var nodes = model.LayerNodes(layer);

			_nodes.Prepare(previousLayer, true);
			InsertionSort(model, nodes, _nodes);
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var node = lists.Get(nodes, n);
				var constraints = model.NodePortConstraints(node);
				if (constraints == PortConstraints.FixedOrder || constraints == PortConstraints.FixedPos)
					continue;
				_ports.Prepare(previousLayer);
				LongEdgeTargetNodePreprocessing(model, node, _ports);
				_scratch.SortList(lists, model.Ports(node), _comparePorts);
				if (_tracing)
					Record(model, node);
			}

			_nodes.Prepare(previousLayer, false);
			InsertionSort(model, nodes, _nodes);
		}
	}

	/// <summary>
	/// Sets the <see cref="RrkModel.LongEdgeTargetNode"/> of each port of the node with an outgoing edge, and gives the
	/// comparator the lowest model order of the edges that are not reversed to each such target node.
	/// </summary>
	public static void LongEdgeTargetNodePreprocessing(RrkModel model, int node, ModelOrderPortComparator comparator)
	{
		comparator.StartTargetNodeModelOrder();
		var lists = model.Lists;
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var port = lists.Get(ports, p);
			var outgoing = model.Outgoing(port);
			if (lists.Count(outgoing) == 0)
				continue;
			var targetNode = GetTargetNode(model, port);
			model.SetLongEdgeTargetNode(port, targetNode);
			if (targetNode < 0)
				continue;
			var previousOrder = int.MaxValue;
			if (comparator.HasTargetNodeModelOrder(targetNode))
				previousOrder = comparator.TargetNodeModelOrder(targetNode);
			var edge = lists.Get(outgoing, 0);
			if (!model.IsReversed(edge))
				comparator.PutTargetNodeModelOrder(targetNode, JavaMath.MinInt(model.EdgeModelOrder(edge), previousOrder));
		}
	}

	/// <summary>
	/// The node the long edge of the port's first outgoing edge ends at: a dummy's <see cref="RrkModel.LongEdgeTarget"/>
	/// node, the first normal node along the edges, or -1 when a dummy without one has no outgoing edge.
	/// </summary>
	public static int GetTargetNode(RrkModel model, int port)
	{
		var lists = model.Lists;
		var edge = lists.Get(model.Outgoing(port), 0);
		var node = -1;
		do
		{
			node = model.PortNode(model.Target(edge));
			var longEdgeTarget = model.LongEdgeTarget(node);
			if (longEdgeTarget >= 0)
				return model.PortNode(longEdgeTarget);
			if (model.TypeOf(node) != NodeType.Normal)
			{
				var next = FirstOutgoingEdge(model, node);
				if (next < 0)
					return -1;
				edge = next;
			}
		}
		while (node >= 0 && model.TypeOf(node) != NodeType.Normal);

		return node;
	}

	/// <summary>Sorts the list as ELK's <c>insertionSort</c> does, then clears the comparator's decisions.</summary>
	private static void InsertionSort(RrkModel model, int list, ModelOrderNodeComparator comparator)
	{
		var lists = model.Lists;
		for (var i = 1; i < lists.Count(list); i++)
		{
			var temp = lists.Get(list, i);
			var j = i;
			while (j > 0 && comparator.Compare(lists.Get(list, j - 1), temp) > 0)
			{
				lists.Set(list, j, lists.Get(list, j - 1));
				j--;
			}

			lists.Set(list, j, temp);
		}

		comparator.ClearTransitiveOrdering();
	}

	/// <summary>The first edge of the node's outgoing edges, in port order, or -1.</summary>
	private static int FirstOutgoingEdge(RrkModel model, int node)
	{
		var lists = model.Lists;
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var outgoing = model.Outgoing(lists.Get(ports, p));
			if (lists.Count(outgoing) > 0)
				return lists.Get(outgoing, 0);
		}

		return -1;
	}

	private void Record(RrkModel model, int node)
	{
		var lists = model.Lists;
		var ports = model.Ports(node);
		var count = lists.Count(ports);
		var index = _traceNodeCount;
		_traceNode = RrkScratch.GrowInts(_traceNode, index + 1);
		_traceFirstPort = RrkScratch.GrowInts(_traceFirstPort, index + 1);
		_traceNode[index] = node;
		_traceFirstPort[index] = _tracePortCount;
		_traceNodeCount = index + 1;

		var end = _tracePortCount + count;
		_tracePort = RrkScratch.GrowInts(_tracePort, end);
		_traceOtherPort = RrkScratch.GrowInts(_traceOtherPort, end);
		_traceOtherPortIndex = RrkScratch.GrowInts(_traceOtherPortIndex, end);
		_traceOtherNodeIndex = RrkScratch.GrowInts(_traceOtherNodeIndex, end);
		for (var p = 0; p < count; p++)
		{
			var port = lists.Get(ports, p);
			var at = _tracePortCount + p;
			_tracePort[at] = port;
			var other = -1;
			if (lists.Count(model.Outgoing(port)) > 0)
				other = model.Target(lists.Get(model.Outgoing(port), 0));
			else if (lists.Count(model.Incoming(port)) > 0)
				other = model.Source(lists.Get(model.Incoming(port), 0));
			_traceOtherPort[at] = other;
			_traceOtherPortIndex[at] = other < 0 ? -1 : model.PortIndex(other);
			_traceOtherNodeIndex[at] = other < 0 ? -1 : model.NodeIndex(model.PortNode(other));
		}

		_tracePortCount = end;
	}
}
