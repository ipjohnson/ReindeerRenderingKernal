// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>BKCompactor</c>: places the blocks of one layout of <see cref="BKNodePlacer"/> as close as their nodes allow,
/// and the classes of blocks against each other along a longest path of the class graph. A class node of ELK's
/// <c>ClassNode</c> is a row of arrays, made the first time its sink is met, with its outgoing <c>ClassEdge</c>s as a
/// chain in the order they were added. ELK keeps the class nodes in a <c>HashMap</c> and iterates it; the class shifts
/// it computes do not depend on that order, so the compactor iterates them in the order they were made.
/// </summary>
internal sealed class BKCompactor
{
	private const int FirstLength = 16;

	private readonly NeighborhoodInformation _ni;
	private readonly ThresholdStrategy _threshStrategy = new ThresholdStrategy();
	private RrkModel? _model;
	private int _graph;

	private int[] _classOf = new int[FirstLength];
	private int _classCount;
	private int[] _classNode = new int[FirstLength];
	private double[] _classShift = new double[FirstLength];
	private bool[] _classHasShift = new bool[FirstLength];
	private int[] _classIndegree = new int[FirstLength];
	private int[] _classFirstEdge = new int[FirstLength];
	private int[] _classLastEdge = new int[FirstLength];
	private int _classEdgeCount;
	private int[] _edgeTarget = new int[FirstLength];
	private double[] _edgeSeparation = new double[FirstLength];
	private int[] _edgeNext = new int[FirstLength];
	private int[] _sinks = new int[FirstLength];

	public BKCompactor(NeighborhoodInformation ni)
	{
		_ni = ni;
	}

	/// <summary>ELK's constructor: the graph to compact and the threshold strategy its option asks for.</summary>
	public void Configure(RrkModel model, int graph)
	{
		_model = model;
		_graph = graph;
		_threshStrategy.SetStrategy(model.EdgeStraightening(graph));
	}

	/// <summary>
	/// <c>horizontalCompaction</c>: places every block in the layout's directions, compacts the classes, gives each node
	/// its block's place with its class's shift, and lets the threshold strategy move the blocks it postponed.
	/// </summary>
	public void HorizontalCompaction(BKAlignedLayout bal)
	{
		var model = _model!;
		var lists = model.Lists;
		var layers = model.Layers(_graph);
		var layerCount = lists.Count(layers);
		for (var l = 0; l < layerCount; l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var i = 0; i < lists.Count(nodes); i++)
			{
				var node = lists.Get(nodes, i);
				bal.Sink[model.NodeId[node]] = node;
				bal.Shift[model.NodeId[node]] = bal.VDir == BKVDirection.Up ? double.NegativeInfinity : double.PositiveInfinity;
			}
		}

		_classOf = RrkScratch.GrowInts(_classOf, _ni.NodeCount);
		Array.Fill(_classOf, -1, 0, _ni.NodeCount);
		_classCount = 0;
		_classEdgeCount = 0;

		_threshStrategy.Init(bal, _ni);
		Array.Fill(bal.Placed, false, 0, _ni.NodeCount);

		for (var li = 0; li < layerCount; li++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, bal.HDir == BKHDirection.Left ? layerCount - 1 - li : li));
			var nodeCount = lists.Count(nodes);
			for (var ni = 0; ni < nodeCount; ni++)
			{
				var v = lists.Get(nodes, bal.VDir == BKVDirection.Up ? nodeCount - 1 - ni : ni);
				if (bal.Root[model.NodeId[v]] == v)
					PlaceBlock(v, bal);
			}
		}

		PlaceClasses(bal);

		for (var li = 0; li < layerCount; li++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, bal.HDir == BKHDirection.Left ? layerCount - 1 - li : li));
			for (var i = 0; i < lists.Count(nodes); i++)
			{
				var v = lists.Get(nodes, i);
				bal.Y[model.NodeId[v]] = bal.Y[model.NodeId[bal.Root[model.NodeId[v]]]];
				if (v == bal.Root[model.NodeId[v]])
				{
					var sinkShift = bal.Shift[model.NodeId[bal.Sink[model.NodeId[v]]]];
					if ((bal.VDir == BKVDirection.Up && sinkShift > double.NegativeInfinity)
						|| (bal.VDir == BKVDirection.Down && sinkShift < double.PositiveInfinity))
					{
						bal.Y[model.NodeId[v]] = bal.Y[model.NodeId[v]] + sinkShift;
					}
				}
			}
		}

		_threshStrategy.PostProcess();
	}

	/// <summary>
	/// <c>placeBlock</c>: places the block of <paramref name="root"/> after the block above or below each of its nodes,
	/// against that block when both are of one class, and otherwise records the space the two classes need in the class
	/// graph.
	/// </summary>
	private void PlaceBlock(int root, BKAlignedLayout bal)
	{
		var model = _model!;
		var lists = model.Lists;
		var rootId = model.NodeId[root];
		if (bal.Placed[rootId])
			return;

		var isInitialAssignment = true;
		bal.Y[rootId] = 0.0;
		bal.Placed[rootId] = true;

		var currentNode = root;
		var thresh = bal.VDir == BKVDirection.Down ? double.NegativeInfinity : double.PositiveInfinity;
		do
		{
			var currentIndexInLayer = _ni.NodeIndex(currentNode);
			var layerNodes = model.LayerNodes(model.Layer(currentNode));
			var currentLayerSize = lists.Count(layerNodes);

			if ((bal.VDir == BKVDirection.Down && currentIndexInLayer > 0)
				|| (bal.VDir == BKVDirection.Up && currentIndexInLayer < (currentLayerSize - 1)))
			{
				var neighbor = bal.VDir == BKVDirection.Up
					? lists.Get(layerNodes, currentIndexInLayer + 1)
					: lists.Get(layerNodes, currentIndexInLayer - 1);
				var neighborRoot = bal.Root[model.NodeId[neighbor]];

				PlaceBlock(neighborRoot, bal);

				thresh = _threshStrategy.CalculateThreshold(thresh, root, currentNode);

				if (bal.Sink[rootId] == root)
					bal.Sink[rootId] = bal.Sink[model.NodeId[neighborRoot]];

				var current = model.NodeId[currentNode];
				var near = model.NodeId[neighbor];
				var nearRoot = model.NodeId[neighborRoot];
				if (bal.Sink[rootId] == bal.Sink[nearRoot])
				{
					var spacing = model.NodeTypeSpacings.VerticalSpacing(currentNode, neighbor);
					if (bal.VDir == BKVDirection.Up)
					{
						var currentBlockPosition = bal.Y[rootId];
						var newPosition = bal.Y[nearRoot]
							+ bal.InnerShift[near]
							- model.NodeMargin[neighbor * 4 + RrkModel.Top]
							- spacing
							- model.NodeMargin[currentNode * 4 + RrkModel.Bottom]
							- model.NodeHeight[currentNode]
							- bal.InnerShift[current];

						if (isInitialAssignment)
						{
							isInitialAssignment = false;
							bal.Y[rootId] = JavaMath.Min(newPosition, thresh);
						}
						else
						{
							bal.Y[rootId] = JavaMath.Min(currentBlockPosition, JavaMath.Min(newPosition, thresh));
						}
					}
					else
					{
						var currentBlockPosition = bal.Y[rootId];
						var newPosition = bal.Y[nearRoot]
							+ bal.InnerShift[near]
							+ model.NodeHeight[neighbor]
							+ model.NodeMargin[neighbor * 4 + RrkModel.Bottom]
							+ spacing
							+ model.NodeMargin[currentNode * 4 + RrkModel.Top]
							- bal.InnerShift[current];

						if (isInitialAssignment)
						{
							isInitialAssignment = false;
							bal.Y[rootId] = JavaMath.Max(newPosition, thresh);
						}
						else
						{
							bal.Y[rootId] = JavaMath.Max(currentBlockPosition, JavaMath.Max(newPosition, thresh));
						}
					}
				}
				else
				{
					var spacing = model.Spacing(_graph, SpacingOption.NodeNode);
					var sinkNode = GetOrCreateClassNode(bal.Sink[rootId]);
					var neighborSink = GetOrCreateClassNode(bal.Sink[nearRoot]);

					if (bal.VDir == BKVDirection.Up)
					{
						var requiredSpace = bal.Y[rootId]
							+ bal.InnerShift[current]
							+ model.NodeHeight[currentNode]
							+ model.NodeMargin[currentNode * 4 + RrkModel.Bottom]
							+ spacing
							- (bal.Y[nearRoot]
								+ bal.InnerShift[near]
								- model.NodeMargin[neighbor * 4 + RrkModel.Top]);
						AddClassEdge(sinkNode, neighborSink, requiredSpace);
					}
					else
					{
						var requiredSpace = bal.Y[rootId]
							+ bal.InnerShift[current]
							- model.NodeMargin[currentNode * 4 + RrkModel.Top]
							- bal.Y[nearRoot]
							- bal.InnerShift[near]
							- model.NodeHeight[neighbor]
							- model.NodeMargin[neighbor * 4 + RrkModel.Bottom]
							- spacing;
						AddClassEdge(sinkNode, neighborSink, requiredSpace);
					}
				}
			}
			else
			{
				thresh = _threshStrategy.CalculateThreshold(thresh, root, currentNode);
			}

			currentNode = bal.Align[model.NodeId[currentNode]];
		}
		while (currentNode != root);

		_threshStrategy.FinishBlock(root);
	}

	/// <summary>
	/// <c>placeClasses</c>: shifts each class along a longest path of the class graph from its sources, each by the
	/// least (down) or greatest (up) of its predecessors' shifts plus their separations.
	/// </summary>
	private void PlaceClasses(BKAlignedLayout bal)
	{
		var model = _model!;
		_sinks = RrkScratch.GrowInts(_sinks, _classCount);
		var head = 0;
		var tail = 0;
		for (var n = 0; n < _classCount; n++)
		{
			if (_classIndegree[n] == 0)
			{
				_sinks[tail] = n;
				tail++;
			}
		}

		while (head < tail)
		{
			var n = _sinks[head];
			head++;
			if (!_classHasShift[n])
			{
				_classShift[n] = 0.0;
				_classHasShift[n] = true;
			}

			for (var e = _classFirstEdge[n]; e >= 0; e = _edgeNext[e])
			{
				var target = _edgeTarget[e];
				if (!_classHasShift[target])
				{
					_classShift[target] = _classShift[n] + _edgeSeparation[e];
					_classHasShift[target] = true;
				}
				else if (bal.VDir == BKVDirection.Down)
				{
					_classShift[target] = JavaMath.Min(_classShift[target], _classShift[n] + _edgeSeparation[e]);
				}
				else
				{
					_classShift[target] = JavaMath.Max(_classShift[target], _classShift[n] + _edgeSeparation[e]);
				}

				_classIndegree[target]--;
				if (_classIndegree[target] == 0)
				{
					_sinks[tail] = target;
					tail++;
				}
			}
		}

		for (var n = 0; n < _classCount; n++)
		{
			if (!_classHasShift[n])
				throw new InvalidOperationException("The class graph of a Brandes and Köpf layout has a cycle, which the port does not place.");
			bal.Shift[model.NodeId[_classNode[n]]] = _classShift[n];
		}
	}

	/// <summary><c>getOrCreateClassNode</c>: the class node of a sink, by its index.</summary>
	private int GetOrCreateClassNode(int sinkNode)
	{
		var id = _model!.NodeId[sinkNode];
		if (_classOf[id] >= 0)
			return _classOf[id];

		var node = _classCount;
		_classNode = RrkScratch.GrowInts(_classNode, node + 1);
		_classShift = RrkScratch.GrowDoubles(_classShift, node + 1);
		_classHasShift = RrkScratch.GrowBools(_classHasShift, node + 1);
		_classIndegree = RrkScratch.GrowInts(_classIndegree, node + 1);
		_classFirstEdge = RrkScratch.GrowInts(_classFirstEdge, node + 1);
		_classLastEdge = RrkScratch.GrowInts(_classLastEdge, node + 1);
		_classNode[node] = sinkNode;
		_classShift[node] = 0.0;
		_classHasShift[node] = false;
		_classIndegree[node] = 0;
		_classFirstEdge[node] = -1;
		_classLastEdge[node] = -1;
		_classOf[id] = node;
		_classCount = node + 1;
		return node;
	}

	/// <summary><c>ClassNode.addEdge</c>.</summary>
	private void AddClassEdge(int source, int target, double separation)
	{
		var edge = _classEdgeCount;
		_edgeTarget = RrkScratch.GrowInts(_edgeTarget, edge + 1);
		_edgeSeparation = RrkScratch.GrowDoubles(_edgeSeparation, edge + 1);
		_edgeNext = RrkScratch.GrowInts(_edgeNext, edge + 1);
		_edgeTarget[edge] = target;
		_edgeSeparation[edge] = separation;
		_edgeNext[edge] = -1;
		_classEdgeCount = edge + 1;
		_classIndegree[target]++;
		if (_classLastEdge[source] < 0)
			_classFirstEdge[source] = edge;
		else
			_edgeNext[_classLastEdge[source]] = edge;
		_classLastEdge[source] = edge;
	}
}
