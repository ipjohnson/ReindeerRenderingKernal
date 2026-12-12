// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>BKAlignedLayout</c>: one of the four layouts of <see cref="BKNodePlacer"/>, by its vertical and horizontal
/// directions. Each array is indexed by a node's <see cref="RrkModel.NodeId"/>, and an array of nodes holds model node
/// ids where ELK holds <c>LNode</c>s. <see cref="Placed"/> stands for ELK's <c>y[id] != null</c>, and
/// <see cref="Reset"/> for its constructor, so the four layouts of a placer are made once and reused.
/// </summary>
internal sealed class BKAlignedLayout
{
	private const int FirstLength = 16;

	/// <summary>The root node of each node's block.</summary>
	public int[] Root = new int[FirstLength];

	/// <summary>The size of a block, by its root.</summary>
	public double[] BlockSize = new double[FirstLength];

	/// <summary>The next node in a block, or the root after the last, forming a ring.</summary>
	public int[] Align = new int[FirstLength];

	/// <summary>How far a node is shifted inside its block to keep its block's edges straight.</summary>
	public double[] InnerShift = new double[FirstLength];

	/// <summary>The root node of a block's class, by the block's root.</summary>
	public int[] Sink = new int[FirstLength];

	/// <summary>How far a class is shifted for a more compact placement, by its sink.</summary>
	public double[] Shift = new double[FirstLength];

	/// <summary>The y coordinate of every node.</summary>
	public double[] Y = new double[FirstLength];

	/// <summary>Whether a block, by its root, has a place in <see cref="Y"/> yet.</summary>
	public bool[] Placed = new bool[FirstLength];

	/// <summary>Blocks, by their root, that are part of a straightened edge.</summary>
	public bool[] Su = new bool[FirstLength];

	/// <summary>Blocks, by their root, made only of dummy nodes.</summary>
	public bool[] Od = new bool[FirstLength];

	public BKVDirection VDir;
	public BKHDirection HDir;

	private RrkModel? _model;
	private int _graph;

	public RrkModel Model => _model!;

	public int Graph => _graph;

	/// <summary>ELK's constructor: a layout of the graph's nodes in the given directions, with no block straightened and every block made only of dummies.</summary>
	public void Reset(RrkModel model, int graph, int nodeCount, BKVDirection vdir, BKHDirection hdir)
	{
		_model = model;
		_graph = graph;
		Root = RrkScratch.GrowInts(Root, nodeCount);
		BlockSize = RrkScratch.GrowDoubles(BlockSize, nodeCount);
		Align = RrkScratch.GrowInts(Align, nodeCount);
		InnerShift = RrkScratch.GrowDoubles(InnerShift, nodeCount);
		Sink = RrkScratch.GrowInts(Sink, nodeCount);
		Shift = RrkScratch.GrowDoubles(Shift, nodeCount);
		Y = RrkScratch.GrowDoubles(Y, nodeCount);
		Placed = RrkScratch.GrowBools(Placed, nodeCount);
		Su = RrkScratch.GrowBools(Su, nodeCount);
		Od = RrkScratch.GrowBools(Od, nodeCount);
		Array.Fill(Root, -1, 0, nodeCount);
		Array.Fill(Align, -1, 0, nodeCount);
		Array.Fill(Sink, -1, 0, nodeCount);
		Array.Fill(BlockSize, 0.0, 0, nodeCount);
		Array.Fill(InnerShift, 0.0, 0, nodeCount);
		Array.Fill(Shift, 0.0, 0, nodeCount);
		Array.Fill(Y, 0.0, 0, nodeCount);
		Array.Fill(Placed, false, 0, nodeCount);
		Array.Fill(Su, false, 0, nodeCount);
		Array.Fill(Od, true, 0, nodeCount);
		VDir = vdir;
		HDir = hdir;
	}

	/// <summary>
	/// <c>layoutSize</c>: from the least y of a node to the greatest y of a node plus its block's size.
	/// </summary>
	public double LayoutSize()
	{
		var model = _model!;
		var lists = model.Lists;
		var min = double.PositiveInfinity;
		var max = double.NegativeInfinity;
		var layers = model.Layers(_graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var i = 0; i < lists.Count(nodes); i++)
			{
				var n = lists.Get(nodes, i);
				var yMin = Y[model.NodeId[n]];
				var yMax = yMin + BlockSize[model.NodeId[Root[model.NodeId[n]]]];
				min = JavaMath.Min(min, yMin);
				max = JavaMath.Max(max, yMax);
			}
		}

		return max - min;
	}

	/// <summary>
	/// <c>calculateDelta</c>: how far the target port lies below the source port, so a delta above 0 moves the target's
	/// block up to straighten the edge.
	/// </summary>
	public double CalculateDelta(int src, int tgt)
	{
		var model = _model!;
		var srcNode = model.NodeId[model.PortNode(src)];
		var tgtNode = model.NodeId[model.PortNode(tgt)];
		var srcPos = Y[srcNode] + InnerShift[srcNode] + model.PortY[src] + model.PortAnchorY[src];
		var tgtPos = Y[tgtNode] + InnerShift[tgtNode] + model.PortY[tgt] + model.PortAnchorY[tgt];
		return tgtPos - srcPos;
	}

	/// <summary><c>shiftBlock</c>: moves every node of the block by <paramref name="delta"/>.</summary>
	public void ShiftBlock(int rootNode, double delta)
	{
		var model = _model!;
		var current = rootNode;
		do
		{
			var newPos = Y[model.NodeId[current]] + delta;
			Y[model.NodeId[current]] = newPos;
			current = Align[model.NodeId[current]];
		}
		while (current != rootNode);
	}

	/// <summary>
	/// <c>checkSpaceAbove</c>: how far up to <paramref name="delta"/> the block can move without overlapping the node
	/// above any of its nodes.
	/// </summary>
	public double CheckSpaceAbove(int blockRoot, double delta, NeighborhoodInformation ni)
	{
		var model = _model!;
		var availableSpace = delta;
		var rootNode = blockRoot;
		var current = rootNode;
		do
		{
			current = Align[model.NodeId[current]];
			var minYCurrent = GetMinY(current);
			var neighbor = GetUpperNeighbor(current, ni);
			if (neighbor >= 0)
			{
				var maxYNeighbor = GetMaxY(neighbor);
				availableSpace = JavaMath.Min(
					availableSpace,
					minYCurrent - (maxYNeighbor + model.NodeTypeSpacings.VerticalSpacing(current, neighbor)));
			}
		}
		while (rootNode != current);

		return availableSpace;
	}

	/// <summary>
	/// <c>checkSpaceBelow</c>: how far down to <paramref name="delta"/> the block can move without overlapping the node
	/// below any of its nodes.
	/// </summary>
	public double CheckSpaceBelow(int blockRoot, double delta, NeighborhoodInformation ni)
	{
		var model = _model!;
		var availableSpace = delta;
		var rootNode = blockRoot;
		var current = rootNode;
		do
		{
			current = Align[model.NodeId[current]];
			var maxYCurrent = GetMaxY(current);
			var neighbor = GetLowerNeighbor(current, ni);
			if (neighbor >= 0)
			{
				var minYNeighbor = GetMinY(neighbor);
				availableSpace = JavaMath.Min(
					availableSpace,
					minYNeighbor - (maxYCurrent + model.NodeTypeSpacings.VerticalSpacing(current, neighbor)));
			}
		}
		while (rootNode != current);

		return availableSpace;
	}

	/// <summary><c>getMinY</c>: the top of the node with its margin, from its block root's place and its inner shift.</summary>
	public double GetMinY(int n)
	{
		var model = _model!;
		var rootNode = Root[model.NodeId[n]];
		return Y[model.NodeId[rootNode]] + InnerShift[model.NodeId[n]] - model.NodeMargin[n * 4 + RrkModel.Top];
	}

	/// <summary><c>getMaxY</c>: the bottom of the node with its margin.</summary>
	public double GetMaxY(int n)
	{
		var model = _model!;
		var rootNode = Root[model.NodeId[n]];
		return Y[model.NodeId[rootNode]] + InnerShift[model.NodeId[n]] + model.NodeHeight[n] + model.NodeMargin[n * 4 + RrkModel.Bottom];
	}

	/// <summary><c>getLowerNeighbor</c>: the next node of the node's layer, or -1.</summary>
	private int GetLowerNeighbor(int n, NeighborhoodInformation ni)
	{
		var model = _model!;
		var l = model.LayerNodes(model.Layer(n));
		var layerIndex = ni.NodeIndex(n);
		if (layerIndex < model.Lists.Count(l) - 1)
			return model.Lists.Get(l, layerIndex + 1);
		return -1;
	}

	/// <summary><c>getUpperNeighbor</c>: the node before the node in its layer, or -1.</summary>
	private int GetUpperNeighbor(int n, NeighborhoodInformation ni)
	{
		var model = _model!;
		var l = model.LayerNodes(model.Layer(n));
		var layerIndex = ni.NodeIndex(n);
		if (layerIndex > 0)
			return model.Lists.Get(l, layerIndex - 1);
		return -1;
	}
}
