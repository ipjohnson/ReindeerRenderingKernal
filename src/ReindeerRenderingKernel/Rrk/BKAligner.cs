// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>BKAligner</c>: groups the nodes of one layout of <see cref="BKNodePlacer"/> into blocks that are drawn
/// straight, and shifts each node inside its block so the edges of the block run straight between its ports.
/// </summary>
internal sealed class BKAligner
{
	private const int FirstLength = 16;

	private readonly NeighborhoodInformation _ni;
	private int[] _blockRoots = new int[FirstLength];
	private bool[] _isBlockRoot = new bool[FirstLength];

	public BKAligner(NeighborhoodInformation ni)
	{
		_ni = ni;
	}

	/// <summary>
	/// <c>verticalAlignment</c>: walks the layers and their nodes in the layout's directions, and adds each node to the
	/// block of its median neighbour, or of the first of its two median neighbours that is free, unless the edge to it is
	/// marked as a type 1 conflict or crosses an alignment made before in the layer.
	/// </summary>
	public void VerticalAlignment(BKAlignedLayout bal, bool[] markedEdges)
	{
		var model = bal.Model;
		var lists = model.Lists;
		var layers = model.Layers(bal.Graph);
		var layerCount = lists.Count(layers);
		for (var l = 0; l < layerCount; l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var i = 0; i < lists.Count(nodes); i++)
			{
				var v = lists.Get(nodes, i);
				bal.Root[model.NodeId[v]] = v;
				bal.Align[model.NodeId[v]] = v;
				bal.InnerShift[model.NodeId[v]] = 0.0;
			}
		}

		for (var li = 0; li < layerCount; li++)
		{
			var layer = lists.Get(layers, bal.HDir == BKHDirection.Left ? layerCount - 1 - li : li);
			var r = -1;
			var nodes = model.LayerNodes(layer);
			var nodeCount = lists.Count(nodes);
			if (bal.VDir == BKVDirection.Up)
				r = int.MaxValue;

			for (var ni = 0; ni < nodeCount; ni++)
			{
				var vik = lists.Get(nodes, bal.VDir == BKVDirection.Up ? nodeCount - 1 - ni : ni);
				var left = bal.HDir != BKHDirection.Left;
				var d = left ? _ni.LeftNeighborCount(vik) : _ni.RightNeighborCount(vik);
				if (d <= 0)
					continue;

				var low = ((int)JavaMath.Floor((d + 1.0) / 2.0)) - 1;
				var high = ((int)JavaMath.Ceil((d + 1.0) / 2.0)) - 1;
				if (bal.VDir == BKVDirection.Up)
				{
					for (var m = high; m >= low; m--)
					{
						if (bal.Align[model.NodeId[vik]] != vik)
							continue;
						var um = left ? _ni.LeftNeighbor(vik, m) : _ni.RightNeighbor(vik, m);
						var umEdge = left ? _ni.LeftNeighborEdge(vik, m) : _ni.RightNeighborEdge(vik, m);
						if (!markedEdges[umEdge] && r > _ni.NodeIndex(um))
						{
							Join(bal, um, vik);
							r = _ni.NodeIndex(um);
						}
					}
				}
				else
				{
					for (var m = low; m <= high; m++)
					{
						if (bal.Align[model.NodeId[vik]] != vik)
							continue;
						var um = left ? _ni.LeftNeighbor(vik, m) : _ni.RightNeighbor(vik, m);
						var umEdge = left ? _ni.LeftNeighborEdge(vik, m) : _ni.RightNeighborEdge(vik, m);
						if (!markedEdges[umEdge] && r < _ni.NodeIndex(um))
						{
							Join(bal, um, vik);
							r = _ni.NodeIndex(um);
						}
					}
				}
			}
		}
	}

	/// <summary>Adds <paramref name="vik"/> to the block of its neighbour <paramref name="um"/>.</summary>
	private static void Join(BKAlignedLayout bal, int um, int vik)
	{
		var model = bal.Model;
		bal.Align[model.NodeId[um]] = vik;
		bal.Root[model.NodeId[vik]] = bal.Root[model.NodeId[um]];
		bal.Align[model.NodeId[vik]] = bal.Root[model.NodeId[vik]];
		var rootId = model.NodeId[bal.Root[model.NodeId[vik]]];
		bal.Od[rootId] = bal.Od[rootId] && model.TypeOf(vik) == NodeType.LongEdge;
	}

	/// <summary>
	/// <c>insideBlockShift</c>: places each block's root at 0, shifts each next node of the block so the edge
	/// <see cref="BKNodePlacer.GetEdge"/> finds between it and the node before runs straight, and sets the block's size
	/// from the room its nodes and their margins take above and below the root.
	/// </summary>
	public void InsideBlockShift(BKAlignedLayout bal)
	{
		var model = bal.Model;
		var blockCount = GetBlockRoots(bal);
		for (var b = 0; b < blockCount; b++)
		{
			var root = _blockRoots[b];
			var spaceAbove = 0.0;
			var spaceBelow = 0.0;

			spaceAbove = model.NodeMargin[root * 4 + RrkModel.Top];
			spaceBelow = model.NodeHeight[root] + model.NodeMargin[root * 4 + RrkModel.Bottom];
			bal.InnerShift[model.NodeId[root]] = 0.0;

			var current = root;
			var next = bal.Align[model.NodeId[current]];
			while (next != root)
			{
				var edge = BKNodePlacer.GetEdge(model, current, next);
				var source = model.Source(edge);
				var target = model.Target(edge);
				var portPosDiff = 0.0;
				if (bal.HDir == BKHDirection.Left)
				{
					portPosDiff = model.PortY[target] + model.PortAnchorY[target]
						- model.PortY[source] - model.PortAnchorY[source];
				}
				else
				{
					portPosDiff = model.PortY[source] + model.PortAnchorY[source]
						- model.PortY[target] - model.PortAnchorY[target];
				}

				var nextInnerShift = bal.InnerShift[model.NodeId[current]] + portPosDiff;
				bal.InnerShift[model.NodeId[next]] = nextInnerShift;

				spaceAbove = JavaMath.Max(spaceAbove, model.NodeMargin[next * 4 + RrkModel.Top] - nextInnerShift);
				spaceBelow = JavaMath.Max(spaceBelow, nextInnerShift + model.NodeHeight[next] + model.NodeMargin[next * 4 + RrkModel.Bottom]);

				current = next;
				next = bal.Align[model.NodeId[current]];
			}

			current = root;
			do
			{
				bal.InnerShift[model.NodeId[current]] = bal.InnerShift[model.NodeId[current]] + spaceAbove;
				current = bal.Align[model.NodeId[current]];
			}
			while (current != root);

			bal.BlockSize[model.NodeId[root]] = spaceAbove + spaceBelow;
		}
	}

	/// <summary>
	/// The keys of <c>BKNodePlacer.getBlocks</c>, a <c>LinkedHashMap</c>: each block's root, in the order the layers and
	/// their nodes first meet the block. Returns their number.
	/// </summary>
	private int GetBlockRoots(BKAlignedLayout bal)
	{
		var model = bal.Model;
		var lists = model.Lists;
		var layers = model.Layers(bal.Graph);
		_isBlockRoot = RrkScratch.GrowBools(_isBlockRoot, _ni.NodeCount);
		Array.Fill(_isBlockRoot, false, 0, _ni.NodeCount);
		var count = 0;
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var i = 0; i < lists.Count(nodes); i++)
			{
				var root = bal.Root[model.NodeId[lists.Get(nodes, i)]];
				if (_isBlockRoot[model.NodeId[root]])
					continue;
				_isBlockRoot[model.NodeId[root]] = true;
				_blockRoots = RrkScratch.GrowInts(_blockRoots, count + 1);
				_blockRoots[count] = root;
				count++;
			}
		}

		return count;
	}
}
