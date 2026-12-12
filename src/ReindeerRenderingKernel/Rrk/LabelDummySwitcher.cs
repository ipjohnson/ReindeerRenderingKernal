// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.LabelDummySwitcher</c> with its default strategy <c>MEDIAN_LAYER</c>, which mermaid does not
/// change: each label dummy trades places with the long-edge dummy of its edge in the lower median of the layers the
/// edge's dummies span, and the long-edge dummies before it are marked as such.
/// </summary>
/// <remarks>
/// The width-based strategies are not ported, so the layer widths ELK keeps for them are not either. Nor is the
/// <c>INCLUDE_LABEL</c> property ELK sets on each represented label, which only ELK's analyses read.
/// </remarks>
internal sealed class LabelDummySwitcher
{
	private const int FirstLength = 16;

	private int _infoCount;
	private int[] _labelDummy = new int[FirstLength];
	private int[] _leftStart = new int[FirstLength];
	private int[] _leftCount = new int[FirstLength];
	private int[] _rightStart = new int[FirstLength];
	private int[] _rightCount = new int[FirstLength];
	private int[] _leftmostLayerId = new int[FirstLength];
	private int[] _rightmostLayerId = new int[FirstLength];

	/// <summary>The long-edge dummies of every info, each info's left ones in layer order and then its right ones.</summary>
	private int _dummyCount;

	private int[] _dummies = new int[FirstLength];
	private int[] _edges = new int[FirstLength];

	public void Process(RrkModel model, int graph)
	{
		AssignIdsToLayers(model, graph);
		GatherLabelDummyInfos(model, graph);
		for (var i = 0; i < _infoCount; i++)
		{
			AssignLayer(model, i, FindMedianLayerTargetId(i));
			UpdateLongEdgeSourceLabelDummyInfo(model, i);
		}
	}

	private static void AssignIdsToLayers(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
			model.LayerId[lists.Get(layers, l)] = l;
	}

	/// <summary>
	/// <c>gatherLabelDummyInfos</c>: an info for each label dummy, over the layers in order, with the long-edge dummies
	/// of its edge on each side and the ids of the first and last layer they span.
	/// </summary>
	private void GatherLabelDummyInfos(RrkModel model, int graph)
	{
		_infoCount = 0;
		_dummyCount = 0;
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var node = lists.Get(nodes, n);
				if (model.TypeOf(node) == NodeType.Label)
					AddInfo(model, node);
			}
		}
	}

	/// <summary>The constructor of <c>LabelDummyInfo</c>.</summary>
	private void AddInfo(RrkModel model, int labelDummy)
	{
		var info = _infoCount;
		if (info == _labelDummy.Length)
		{
			_labelDummy = RrkScratch.GrowInts(_labelDummy, info + 1);
			_leftStart = RrkScratch.GrowInts(_leftStart, info + 1);
			_leftCount = RrkScratch.GrowInts(_leftCount, info + 1);
			_rightStart = RrkScratch.GrowInts(_rightStart, info + 1);
			_rightCount = RrkScratch.GrowInts(_rightCount, info + 1);
			_leftmostLayerId = RrkScratch.GrowInts(_leftmostLayerId, info + 1);
			_rightmostLayerId = RrkScratch.GrowInts(_rightmostLayerId, info + 1);
		}

		_labelDummy[info] = labelDummy;

		// gatherLeftLongEdgeDummies collects them backwards and reverses the list.
		_leftStart[info] = _dummyCount;
		var source = labelDummy;
		do
		{
			source = model.PortNode(model.Source(model.FirstIncomingEdge(source)));
			if (model.TypeOf(source) == NodeType.LongEdge)
				PushDummy(source);
		}
		while (model.TypeOf(source) == NodeType.LongEdge);
		_leftCount[info] = _dummyCount - _leftStart[info];
		var leftStart = _leftStart[info];
		for (var low = 0; low < _leftCount[info] / 2; low++)
		{
			var high = _dummyCount - 1 - low;
			var swap = _dummies[leftStart + low];
			_dummies[leftStart + low] = _dummies[high];
			_dummies[high] = swap;
		}

		_rightStart[info] = _dummyCount;
		var target = labelDummy;
		do
		{
			target = model.PortNode(model.Target(model.FirstOutgoingEdge(target)));
			if (model.TypeOf(target) == NodeType.LongEdge)
				PushDummy(target);
		}
		while (model.TypeOf(target) == NodeType.LongEdge);
		_rightCount[info] = _dummyCount - _rightStart[info];

		var labelLayerId = model.LayerId[model.Layer(labelDummy)];
		_leftmostLayerId[info] = _leftCount[info] == 0 ? labelLayerId : model.LayerId[model.Layer(_dummies[_leftStart[info]])];
		_rightmostLayerId[info] = _rightCount[info] == 0
			? labelLayerId
			: model.LayerId[model.Layer(_dummies[_rightStart[info] + _rightCount[info] - 1])];
		_infoCount = info + 1;
	}

	private void PushDummy(int node)
	{
		_dummies = RrkScratch.GrowInts(_dummies, _dummyCount + 1);
		_dummies[_dummyCount] = node;
		_dummyCount++;
	}

	/// <summary><c>findMedianLayerTargetId</c>: the lower median of the layers the edge's dummies span.</summary>
	private int FindMedianLayerTargetId(int info)
	{
		var layers = TotalDummyCount(info);
		var lowerMedian = (layers - 1) / 2;
		return _leftmostLayerId[info] + lowerMedian;
	}

	private int TotalDummyCount(int info) => _rightmostLayerId[info] - _leftmostLayerId[info] + 1;

	/// <summary><c>ithDummyNode</c>: the dummy at <paramref name="i"/> along the edge, the label dummy among the long-edge dummies.</summary>
	private int IthDummyNode(int info, int i)
	{
		var left = _leftCount[info];
		if (i < left)
			return _dummies[_leftStart[info] + i];
		if (i == left)
			return _labelDummy[info];
		return _dummies[_rightStart[info] + i - left - 1];
	}

	/// <summary><c>assignLayer</c>: swaps the label dummy with the dummy of its edge in the target layer where that is another.</summary>
	private void AssignLayer(RrkModel model, int info, int targetLayerIndex)
	{
		if (targetLayerIndex != _leftmostLayerId[info] + _leftCount[info])
			SwapNodes(model, _labelDummy[info], IthDummyNode(info, targetLayerIndex - _leftmostLayerId[info]));
	}

	/// <summary>
	/// <c>swapNodes</c>: each dummy takes the other's layer and place in it, and the edges of each are moved to the
	/// other's input and output ports.
	/// </summary>
	private void SwapNodes(RrkModel model, int labelDummy, int longEdgeDummy)
	{
		var lists = model.Lists;
		var layer1 = model.Layer(labelDummy);
		var layer2 = model.Layer(longEdgeDummy);
		var dummy1LayerPosition = lists.IndexOf(model.LayerNodes(layer1), labelDummy);
		var dummy2LayerPosition = lists.IndexOf(model.LayerNodes(layer2), longEdgeDummy);

		var inputPort1 = FirstPort(model, labelDummy, PortType.Input);
		var outputPort1 = FirstPort(model, labelDummy, PortType.Output);
		var inputPort2 = FirstPort(model, longEdgeDummy, PortType.Input);
		var outputPort2 = FirstPort(model, longEdgeDummy, PortType.Output);

		// LGraphUtil.toEdgeArray: the four lists as they are before any edge moves.
		var incoming1 = model.Incoming(inputPort1);
		var outgoing1 = model.Outgoing(outputPort1);
		var incoming2 = model.Incoming(inputPort2);
		var outgoing2 = model.Outgoing(outputPort2);
		var incoming1Count = lists.Count(incoming1);
		var outgoing1Count = lists.Count(outgoing1);
		var incoming2Count = lists.Count(incoming2);
		var outgoing2Count = lists.Count(outgoing2);
		var total = incoming1Count + outgoing1Count + incoming2Count + outgoing2Count;
		_edges = RrkScratch.GrowInts(_edges, total);
		var start = incoming1Count + outgoing1Count;
		for (var i = 0; i < incoming1Count; i++)
			_edges[i] = lists.Get(incoming1, i);
		for (var i = 0; i < outgoing1Count; i++)
			_edges[incoming1Count + i] = lists.Get(outgoing1, i);
		for (var i = 0; i < incoming2Count; i++)
			_edges[start + i] = lists.Get(incoming2, i);
		for (var i = 0; i < outgoing2Count; i++)
			_edges[start + incoming2Count + i] = lists.Get(outgoing2, i);

		model.SetLayerAt(labelDummy, dummy2LayerPosition, layer2);
		for (var i = 0; i < incoming2Count; i++)
			model.SetTarget(_edges[start + i], inputPort1);
		for (var i = 0; i < outgoing2Count; i++)
			model.SetSource(_edges[start + incoming2Count + i], outputPort1);

		model.SetLayerAt(longEdgeDummy, dummy1LayerPosition, layer1);
		for (var i = 0; i < incoming1Count; i++)
			model.SetTarget(_edges[i], inputPort2);
		for (var i = 0; i < outgoing1Count; i++)
			model.SetSource(_edges[incoming1Count + i], outputPort2);
	}

	/// <summary>
	/// <c>updateLongEdgeSourceLabelDummyInfo</c>: marks each long-edge dummy before the label dummy, as ELK walks back
	/// from it over each node's first incoming edge.
	/// </summary>
	private void UpdateLongEdgeSourceLabelDummyInfo(RrkModel model, int info)
	{
		var longEdgeDummy = model.PortNode(model.Source(model.FirstIncomingEdge(_labelDummy[info])));
		while (model.TypeOf(longEdgeDummy) == NodeType.LongEdge)
		{
			model.SetLongEdgeBeforeLabelDummy(longEdgeDummy, true);
			longEdgeDummy = model.PortNode(model.Source(model.FirstIncomingEdge(longEdgeDummy)));
		}
	}

	/// <summary>
	/// The node's first port with incoming edges for <see cref="PortType.Input"/>, or with outgoing edges for
	/// <see cref="PortType.Output"/>, as <c>getPorts(PortType).iterator().next()</c>, which fails when there is none.
	/// </summary>
	private static int FirstPort(RrkModel model, int node, PortType type)
	{
		var lists = model.Lists;
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var port = lists.Get(ports, p);
			var edges = type == PortType.Input ? model.Incoming(port) : model.Outgoing(port);
			if (lists.Count(edges) > 0)
				return port;
		}

		throw new InvalidOperationException("The dummy has no port of that type.");
	}
}
