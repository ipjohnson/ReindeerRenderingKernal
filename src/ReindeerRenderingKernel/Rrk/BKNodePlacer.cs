// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// The part of ELK's <c>BKNodePlacer</c> that builds Brandes and Köpf's layouts: the neighbourhood information, the
/// type 1 conflicts, and each layout the fixed alignment asks for, aligned into blocks and compacted. The choice
/// between the layouts, their balanced combination, the order check and the placing of the nodes are not ported yet,
/// and the driver does not run the placer. The four layouts are made once and reused, so a call allocates nothing once
/// its arrays are long enough.
/// </summary>
internal sealed class BKNodePlacer
{
	private const int FirstLength = 16;

	/// <summary>The minimum number of layers that can have conflicts.</summary>
	private const int MinLayersForConflicts = 3;

	/// <summary>The neighbourhood information of the graph last placed.</summary>
	public readonly NeighborhoodInformation Ni;

	private readonly BKAligner _aligner;
	private readonly BKCompactor _compactor;
	private readonly BKAlignedLayout _rightDown = new BKAlignedLayout();
	private readonly BKAlignedLayout _rightUp = new BKAlignedLayout();
	private readonly BKAlignedLayout _leftDown = new BKAlignedLayout();
	private readonly BKAlignedLayout _leftUp = new BKAlignedLayout();
	private readonly BKAlignedLayout[] _layouts = new BKAlignedLayout[4];
	private int _layoutCount;
	private bool[] _markedEdges = new bool[FirstLength];
	private int[] _layerSize = new int[FirstLength];

	public BKNodePlacer(RrkScratch scratch)
	{
		Ni = new NeighborhoodInformation(scratch);
		_aligner = new BKAligner(Ni);
		_compactor = new BKCompactor(Ni);
	}

	/// <summary>The number of layouts the last call built: one for a fixed alignment, otherwise four.</summary>
	public int LayoutCount => _layoutCount;

	/// <summary>The layouts in ELK's order: right-down, right-up, left-down, left-up, or the one of a fixed alignment.</summary>
	public BKAlignedLayout Layout(int index)
	{
		if (index < 0 || index >= _layoutCount)
			throw new ArgumentOutOfRangeException(nameof(index), "The placer built no such layout.");
		return _layouts[index];
	}

	/// <summary>Whether the last call marked the edge as a type 1 conflict.</summary>
	public bool IsMarked(int edge) => _markedEdges[edge];

	/// <summary>
	/// The first half of <c>BKNodePlacer.process</c>: builds the neighbourhood information, marks the type 1 conflicts,
	/// makes the layouts <paramref name="alignment"/> asks for, aligns each into blocks with its inner shifts, and then
	/// compacts each.
	/// </summary>
	public void PlaceLayouts(RrkModel model, int graph, FixedAlignment alignment)
	{
		Ni.BuildFor(model, graph);

		_markedEdges = RrkScratch.GrowBools(_markedEdges, model.EdgeCount);
		Array.Fill(_markedEdges, false, 0, model.EdgeCount);
		MarkConflicts(model, graph);

		_layoutCount = 0;
		switch (alignment)
		{
			case FixedAlignment.LeftDown:
				_leftDown.Reset(model, graph, Ni.NodeCount, BKVDirection.Down, BKHDirection.Left);
				AddLayout(_leftDown);
				break;
			case FixedAlignment.LeftUp:
				_leftUp.Reset(model, graph, Ni.NodeCount, BKVDirection.Up, BKHDirection.Left);
				AddLayout(_leftUp);
				break;
			case FixedAlignment.RightDown:
				_rightDown.Reset(model, graph, Ni.NodeCount, BKVDirection.Down, BKHDirection.Right);
				AddLayout(_rightDown);
				break;
			case FixedAlignment.RightUp:
				_rightUp.Reset(model, graph, Ni.NodeCount, BKVDirection.Up, BKHDirection.Right);
				AddLayout(_rightUp);
				break;
			default:
				_leftDown.Reset(model, graph, Ni.NodeCount, BKVDirection.Down, BKHDirection.Left);
				_leftUp.Reset(model, graph, Ni.NodeCount, BKVDirection.Up, BKHDirection.Left);
				_rightDown.Reset(model, graph, Ni.NodeCount, BKVDirection.Down, BKHDirection.Right);
				_rightUp.Reset(model, graph, Ni.NodeCount, BKVDirection.Up, BKHDirection.Right);
				AddLayout(_rightDown);
				AddLayout(_rightUp);
				AddLayout(_leftDown);
				AddLayout(_leftUp);
				break;
		}

		for (var i = 0; i < _layoutCount; i++)
		{
			_aligner.VerticalAlignment(_layouts[i], _markedEdges);
			_aligner.InsideBlockShift(_layouts[i]);
		}

		_compactor.Configure(model, graph);
		for (var i = 0; i < _layoutCount; i++)
			_compactor.HorizontalCompaction(_layouts[i]);
	}

	/// <summary>
	/// <c>getEdge</c>: the first edge of <paramref name="source"/>'s ports, in port order and each port's incoming edges
	/// before its outgoing ones, with <paramref name="target"/> at either end, or -1.
	/// </summary>
	public static int GetEdge(RrkModel model, int source, int target)
	{
		var lists = model.Lists;
		var ports = model.Ports(source);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var port = lists.Get(ports, p);
			var incoming = model.Incoming(port);
			for (var i = 0; i < lists.Count(incoming); i++)
			{
				var edge = lists.Get(incoming, i);
				if (model.PortNode(model.Target(edge)) == target || model.PortNode(model.Source(edge)) == target)
					return edge;
			}

			var outgoing = model.Outgoing(port);
			for (var i = 0; i < lists.Count(outgoing); i++)
			{
				var edge = lists.Get(outgoing, i);
				if (model.PortNode(model.Target(edge)) == target || model.PortNode(model.Source(edge)) == target)
					return edge;
			}
		}

		return -1;
	}

	private void AddLayout(BKAlignedLayout layout)
	{
		_layouts[_layoutCount] = layout;
		_layoutCount++;
	}

	/// <summary>
	/// <c>markConflicts</c>: marks each edge from a node that is not on an inner segment to a left neighbour outside the
	/// range the inner segments around it leave, a type 1 conflict, so the alignment keeps long edges straight.
	/// </summary>
	private void MarkConflicts(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var layers = model.Layers(graph);
		var numberOfLayers = lists.Count(layers);
		if (numberOfLayers < MinLayersForConflicts)
			return;

		_layerSize = RrkScratch.GrowInts(_layerSize, numberOfLayers);
		for (var layerIndex = 0; layerIndex < numberOfLayers; layerIndex++)
			_layerSize[layerIndex] = lists.Count(model.LayerNodes(lists.Get(layers, layerIndex)));

		for (var i = 1; i < numberOfLayers - 1; i++)
		{
			var currentLayer = model.LayerNodes(lists.Get(layers, i + 1));
			var k0 = 0;
			var l = 0;
			for (var l1 = 0; l1 < _layerSize[i + 1]; l1++)
			{
				var vli = lists.Get(currentLayer, l1);
				if (l1 == _layerSize[i + 1] - 1 || IncidentToInnerSegment(model, vli, i + 1, i))
				{
					var k1 = _layerSize[i] - 1;
					if (IncidentToInnerSegment(model, vli, i + 1, i))
						k1 = Ni.NodeIndex(Ni.LeftNeighbor(vli, 0));

					while (l <= l1)
					{
						var vl = lists.Get(currentLayer, l);
						if (!IncidentToInnerSegment(model, vl, i + 1, i))
						{
							for (var m = 0; m < Ni.LeftNeighborCount(vl); m++)
							{
								var k = Ni.NodeIndex(Ni.LeftNeighbor(vl, m));
								if (k < k0 || k > k1)
									_markedEdges[Ni.LeftNeighborEdge(vl, m)] = true;
							}
						}

						l++;
					}

					k0 = k1;
				}
			}
		}
	}

	/// <summary>
	/// <c>incidentToInnerSegment</c>: whether the node is a long edge dummy of layer <paramref name="layer1"/> with an
	/// incoming edge from a long edge dummy of layer <paramref name="layer2"/>.
	/// </summary>
	private bool IncidentToInnerSegment(RrkModel model, int node, int layer1, int layer2)
	{
		if (model.TypeOf(node) != NodeType.LongEdge)
			return false;
		var lists = model.Lists;
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var incoming = model.Incoming(lists.Get(ports, p));
			for (var i = 0; i < lists.Count(incoming); i++)
			{
				var sourceNode = model.PortNode(model.Source(lists.Get(incoming, i)));
				if (model.TypeOf(sourceNode) == NodeType.LongEdge
					&& Ni.LayerIndex(model.Layer(sourceNode)) == layer2
					&& Ni.LayerIndex(model.Layer(node)) == layer1)
				{
					return true;
				}
			}
		}

		return false;
	}
}
