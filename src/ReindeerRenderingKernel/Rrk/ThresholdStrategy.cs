// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>ThresholdStrategy</c> with its two kinds, <c>NullThresholdStrategy</c> for
/// <see cref="EdgeStraighteningStrategy.None"/> and <c>SimpleThresholdStrategy</c> for
/// <see cref="EdgeStraighteningStrategy.ImproveStraightness"/>: the bound <see cref="BKCompactor"/> gives a block's place
/// so that one more edge of the block's first or last node runs straight, and the blocks it postpones and moves once
/// every block is placed. ELK's <c>Postprocessable</c>s are rows of four arrays, its queue a run of ids with a head and
/// its stack a run with a top.
/// </summary>
internal sealed class ThresholdStrategy
{
	private const int FirstLength = 16;
	private const double Threshold = double.MaxValue;

	private bool _simple;
	private BKAlignedLayout? _bal;
	private NeighborhoodInformation? _ni;
	private bool[] _blockFinished = new bool[FirstLength];
	private int[] _queue = new int[FirstLength];
	private int _queueHead;
	private int _queueCount;
	private int[] _stack = new int[FirstLength];
	private int _stackCount;
	private int _postprocessableCount;
	private int[] _free = new int[FirstLength];
	private bool[] _isRoot = new bool[FirstLength];
	private bool[] _hasEdges = new bool[FirstLength];
	private int[] _edge = new int[FirstLength];

	/// <summary>Picks the kind of strategy, as <c>BKCompactor</c>'s constructor does from the option.</summary>
	public void SetStrategy(EdgeStraighteningStrategy strategy) => _simple = strategy == EdgeStraighteningStrategy.ImproveStraightness;

	/// <summary><c>init</c>: resets the state for the layout.</summary>
	public void Init(BKAlignedLayout theBal, NeighborhoodInformation theNi)
	{
		_bal = theBal;
		_ni = theNi;
		_blockFinished = RrkScratch.GrowBools(_blockFinished, theNi.NodeCount);
		Array.Fill(_blockFinished, false, 0, theNi.NodeCount);
		_queueHead = 0;
		_queueCount = 0;
		_stackCount = 0;
		_postprocessableCount = 0;
	}

	/// <summary><c>finishBlock</c>: marks the block of root <paramref name="n"/> as placed.</summary>
	public void FinishBlock(int n) => _blockFinished[_bal!.Model.NodeId[n]] = true;

	/// <summary>
	/// <c>calculateThreshold</c>: a bound on the block's place that would draw one more edge straight, or
	/// <paramref name="oldThresh"/>. The null strategy gives a bound with no effect.
	/// </summary>
	public double CalculateThreshold(double oldThresh, int blockRoot, int currentNode)
	{
		var bal = _bal!;
		if (!_simple)
			return bal.VDir == BKVDirection.Up ? double.PositiveInfinity : double.NegativeInfinity;

		var isRoot = blockRoot == currentNode;
		var isLast = bal.Align[bal.Model.NodeId[currentNode]] == blockRoot;
		if (!(isRoot || isLast))
			return oldThresh;

		var t = oldThresh;
		if (bal.HDir == BKHDirection.Right)
		{
			if (isRoot)
				t = GetBound(blockRoot, true);
			if (IsInfinite(t) && isLast)
				t = GetBound(currentNode, false);
		}
		else
		{
			if (isRoot)
				t = GetBound(blockRoot, true);
			if (IsInfinite(t) && isLast)
				t = GetBound(currentNode, false);
		}

		return t;
	}

	/// <summary>
	/// <c>postProcess</c>: tries to straighten an edge of each postponed block in the order they were postponed, then
	/// those that did not move in reverse order. The null strategy does nothing.
	/// </summary>
	public void PostProcess()
	{
		if (!_simple)
			return;
		var bal = _bal!;
		var model = bal.Model;
		while (_queueCount > 0)
		{
			var pp = _queue[_queueHead];
			_queueHead++;
			_queueCount--;
			PickEdge(pp);
			if (_edge[pp] < 0)
				continue;

			var edge = _edge[pp];
			var onlyDummies = bal.Od[model.NodeId[bal.Root[model.NodeId[_free[pp]]]]];
			if (!onlyDummies && model.IsInLayerEdge(edge))
				continue;

			var moved = Process(pp);
			if (!moved)
			{
				_stack = RrkScratch.GrowInts(_stack, _stackCount + 1);
				_stack[_stackCount] = pp;
				_stackCount++;
			}
		}

		while (_stackCount > 0)
		{
			_stackCount--;
			Process(_stack[_stackCount]);
		}
	}

	/// <summary>A new <c>Postprocessable</c> of the node, by its id.</summary>
	private int NewPostprocessable(int free, bool isRoot)
	{
		var pp = _postprocessableCount;
		_free = RrkScratch.GrowInts(_free, pp + 1);
		_isRoot = RrkScratch.GrowBools(_isRoot, pp + 1);
		_hasEdges = RrkScratch.GrowBools(_hasEdges, pp + 1);
		_edge = RrkScratch.GrowInts(_edge, pp + 1);
		_free[pp] = free;
		_isRoot[pp] = isRoot;
		_hasEdges[pp] = false;
		_edge[pp] = -1;
		_postprocessableCount = pp + 1;
		return pp;
	}

	/// <summary>
	/// <c>pickEdge</c>: the first edge of the node's incoming or outgoing edges, in port order, whose other end's block
	/// is placed, unless the node's block is straightened already. Says in the postprocessable whether the node had a
	/// candidate edge at all.
	/// </summary>
	private void PickEdge(int pp)
	{
		var bal = _bal!;
		var model = bal.Model;
		var lists = model.Lists;
		var free = _free[pp];
		var incoming = _isRoot[pp] ? bal.HDir == BKHDirection.Right : bal.HDir == BKHDirection.Left;
		var hasEdges = false;
		var ports = model.Ports(free);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var port = lists.Get(ports, p);
			var edges = incoming ? model.Incoming(port) : model.Outgoing(port);
			for (var i = 0; i < lists.Count(edges); i++)
			{
				var e = lists.Get(edges, i);
				var freeRoot = model.NodeId[bal.Root[model.NodeId[free]]];
				var onlyDummies = bal.Od[freeRoot];
				if (!onlyDummies && model.IsInLayerEdge(e))
					continue;

				if (bal.Su[freeRoot] || bal.Su[freeRoot])
					continue;

				hasEdges = true;
				if (_blockFinished[model.NodeId[bal.Root[model.NodeId[model.OtherNode(e, free)]]]])
				{
					_hasEdges[pp] = true;
					_edge[pp] = e;
					return;
				}
			}
		}

		_hasEdges[pp] = hasEdges;
		_edge[pp] = -1;
	}

	/// <summary>
	/// <c>getBound</c>: the place of the block that draws the picked edge of its first or last node straight, with both
	/// ends' blocks marked as straightened. When the node has candidate edges and none is picked yet, the node is
	/// postponed. Otherwise a bound with no effect.
	/// </summary>
	private double GetBound(int blockNode, bool isRoot)
	{
		var bal = _bal!;
		var model = bal.Model;
		var invalid = bal.VDir == BKVDirection.Up ? double.PositiveInfinity : double.NegativeInfinity;

		var pick = NewPostprocessable(blockNode, isRoot);
		PickEdge(pick);

		if (_edge[pick] < 0 && _hasEdges[pick])
		{
			_queue = RrkScratch.GrowInts(_queue, _queueHead + _queueCount + 1);
			_queue[_queueHead + _queueCount] = pick;
			_queueCount++;
			return invalid;
		}
		else if (_edge[pick] >= 0)
		{
			double threshold;
			var left = model.Source(_edge[pick]);
			var right = model.Target(_edge[pick]);

			if (isRoot)
			{
				var rootPort = bal.HDir == BKHDirection.Right ? right : left;
				var otherPort = bal.HDir == BKHDirection.Right ? left : right;

				var otherRoot = bal.Root[model.NodeId[model.PortNode(otherPort)]];
				threshold = bal.Y[model.NodeId[otherRoot]]
					+ bal.InnerShift[model.NodeId[model.PortNode(otherPort)]]
					+ model.PortY[otherPort]
					+ model.PortAnchorY[otherPort]
					- bal.InnerShift[model.NodeId[model.PortNode(rootPort)]]
					- model.PortY[rootPort]
					- model.PortAnchorY[rootPort];
			}
			else
			{
				var rootPort = bal.HDir == BKHDirection.Left ? right : left;
				var otherPort = bal.HDir == BKHDirection.Left ? left : right;

				threshold = bal.Y[model.NodeId[bal.Root[model.NodeId[model.PortNode(otherPort)]]]]
					+ bal.InnerShift[model.NodeId[model.PortNode(otherPort)]]
					+ model.PortY[otherPort]
					+ model.PortAnchorY[otherPort]
					- bal.InnerShift[model.NodeId[model.PortNode(rootPort)]]
					- model.PortY[rootPort]
					- model.PortAnchorY[rootPort];
			}

			bal.Su[model.NodeId[bal.Root[model.NodeId[model.PortNode(left)]]]] = true;
			bal.Su[model.NodeId[bal.Root[model.NodeId[model.PortNode(right)]]]] = true;
			return threshold;
		}

		return invalid;
	}

	/// <summary>
	/// <c>SimpleThresholdStrategy.process</c>: moves the postponed node's block up or down towards the place that draws its
	/// picked edge straight, as far as its neighbours in the layers allow, and says whether it moved.
	/// </summary>
	private bool Process(int pp)
	{
		var bal = _bal!;
		var model = bal.Model;
		var edge = _edge[pp];
		var free = _free[pp];
		var fix = model.PortNode(model.Source(edge)) == free ? model.Target(edge) : model.Source(edge);
		var block = model.PortNode(model.Source(edge)) == free ? model.Source(edge) : model.Target(edge);

		var delta = bal.CalculateDelta(fix, block);
		if (delta > 0 && delta < Threshold)
		{
			var availableSpace = bal.CheckSpaceAbove(model.PortNode(block), delta, _ni!);
			bal.ShiftBlock(model.PortNode(block), -availableSpace);
			return availableSpace > 0;
		}
		else if (delta < 0 && -delta < Threshold)
		{
			var availableSpace = bal.CheckSpaceBelow(model.PortNode(block), -delta, _ni!);
			bal.ShiftBlock(model.PortNode(block), availableSpace);
			return availableSpace > 0;
		}

		return false;
	}

	private static bool IsInfinite(double value) => value == double.PositiveInfinity || value == double.NegativeInfinity;
}
