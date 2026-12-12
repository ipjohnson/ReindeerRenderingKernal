// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.LabelSideSelector</c>: chooses the side of its edge each label goes on by the graph's
/// <see cref="EdgeLabelSideSelection"/>, and moves the ports of each label dummy for its side. mermaid makes every edge
/// label inline, so every label dummy takes <see cref="LabelSide.Inline"/> whatever side is chosen, and its ports move
/// to the middle of its label.
/// </summary>
/// <remarks>
/// The graph's selection is <see cref="EdgeLabelSideSelection.SmartDown"/>, or <see cref="EdgeLabelSideSelection.SmartUp"/>
/// where <see cref="GraphTransformer"/> transposes it. The sides of end labels it sets are read by no processor that
/// runs after it for mermaid's options, as <c>EndLabelPreprocessor</c> runs before it.
/// </remarks>
internal sealed class LabelSideSelector
{
	private const int FirstLength = 16;

	private readonly EndLabelPreprocessor _endLabels = new EndLabelPreprocessor();

	/// <summary>The run of consecutive dummies of the smart strategy, ELK's <c>dummyNodeQueue</c>.</summary>
	private int[] _dummyNodes = new int[FirstLength];

	private int _dummyNodeCount;

	/// <summary>ELK's <c>labelDummyRun</c>.</summary>
	private int[] _labelDummyRun = new int[FirstLength];

	private int _labelDummyRunCount;

	/// <summary>ELK's <c>endLabelQueue</c>: the labels of each of its lists, and where each list starts.</summary>
	private int[] _endLabelQueue = new int[FirstLength];

	private int[] _endLabelListStart = new int[FirstLength];
	private int _endLabelListCount;

	public void Process(RrkModel model, int graph)
	{
		var mode = model.GraphEdgeLabelSideSelection(graph);
		switch (mode)
		{
			case EdgeLabelSideSelection.AlwaysUp:
				SameSide(model, graph, LabelSide.Above);
				break;
			case EdgeLabelSideSelection.AlwaysDown:
				SameSide(model, graph, LabelSide.Below);
				break;
			case EdgeLabelSideSelection.DirectionUp:
				BasedOnDirection(model, graph, LabelSide.Above);
				break;
			case EdgeLabelSideSelection.DirectionDown:
				BasedOnDirection(model, graph, LabelSide.Below);
				break;
			case EdgeLabelSideSelection.SmartUp:
				Smart(model, graph, LabelSide.Above);
				break;
			case EdgeLabelSideSelection.SmartDown:
				Smart(model, graph, LabelSide.Below);
				break;
		}
	}

	/// <summary><c>sameSide</c>: every label dummy and the labels of every edge take <paramref name="labelSide"/>.</summary>
	private static void SameSide(RrkModel model, int graph, LabelSide labelSide)
	{
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var node = lists.Get(nodes, n);
				if (model.TypeOf(node) == NodeType.Label)
					ApplyLabelSide(model, node, labelSide);
				var ports = model.Ports(node);
				for (var p = 0; p < lists.Count(ports); p++)
				{
					var outgoing = model.Outgoing(lists.Get(ports, p));
					for (var e = 0; e < lists.Count(outgoing); e++)
						ApplyEdgeLabelSide(model, lists.Get(outgoing, e), labelSide);
				}
			}
		}
	}

	/// <summary>
	/// <c>basedOnDirection</c>: a label dummy or edge that points right takes <paramref name="sideForRightwardEdges"/>,
	/// and one that points left the opposite side.
	/// </summary>
	private static void BasedOnDirection(RrkModel model, int graph, LabelSide sideForRightwardEdges)
	{
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var node = lists.Get(nodes, n);
				if (model.TypeOf(node) == NodeType.Label)
				{
					var pointsRight = !model.IsReversed(model.FirstIncomingEdge(node)) || !model.IsReversed(model.FirstOutgoingEdge(node));
					ApplyLabelSide(model, node, pointsRight ? sideForRightwardEdges : Opposite(sideForRightwardEdges));
				}

				var ports = model.Ports(node);
				for (var p = 0; p < lists.Count(ports); p++)
				{
					var outgoing = model.Outgoing(lists.Get(ports, p));
					for (var e = 0; e < lists.Count(outgoing); e++)
					{
						var edge = lists.Get(outgoing, e);
						ApplyEdgeLabelSide(model, edge, !model.IsReversed(edge) ? sideForRightwardEdges : Opposite(sideForRightwardEdges));
					}
				}
			}
		}
	}

	/// <summary>
	/// <c>smart</c>: walks each layer, gives the end labels of each normal node their sides, and the label dummies of
	/// each run of consecutive dummies theirs by where the run lies in the layer.
	/// </summary>
	private void Smart(RrkModel model, int graph, LabelSide defaultSide)
	{
		_dummyNodeCount = 0;
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var topGroup = true;
			var labelDummiesInQueue = 0;
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var node = lists.Get(nodes, n);
				var type = model.TypeOf(node);
				if (type == NodeType.Label || type == NodeType.LongEdge)
				{
					if (type == NodeType.Label)
						labelDummiesInQueue++;
					_dummyNodes = RrkScratch.GrowInts(_dummyNodes, _dummyNodeCount + 1);
					_dummyNodes[_dummyNodeCount] = node;
					_dummyNodeCount++;
					continue;
				}

				if (type == NodeType.Normal)
					SmartForRegularNode(model, node, defaultSide);
				if (_dummyNodeCount > 0)
					SmartForConsecutiveDummyNodeRun(model, labelDummiesInQueue, topGroup, false, defaultSide);
				topGroup = false;
				labelDummiesInQueue = 0;
			}

			if (_dummyNodeCount > 0)
				SmartForConsecutiveDummyNodeRun(model, labelDummiesInQueue, topGroup, true, defaultSide);
		}
	}

	/// <summary>
	/// <c>smartForConsecutiveDummyNodeRun</c>: a lone label dummy at the top of a run at the top of its layer goes above
	/// its edge, and one at the bottom of a run at the bottom below. Of a run of two, the first goes above and the
	/// second below. Any other run takes the default side, but for pairs of label dummies of one long edge.
	/// </summary>
	private void SmartForConsecutiveDummyNodeRun(RrkModel model, int labelDummyCount, bool topGroup, bool bottomGroup, LabelSide defaultSide)
	{
		var size = _dummyNodeCount;
		var first = _dummyNodes[0];
		var last = _dummyNodes[size - 1];
		if (topGroup && (!bottomGroup || size > 1) && labelDummyCount == 1 && model.TypeOf(first) == NodeType.Label)
		{
			ApplyLabelSide(model, first, LabelSide.Above);
		}
		else if (bottomGroup && (!topGroup || size > 1) && labelDummyCount == 1 && model.TypeOf(last) == NodeType.Label)
		{
			ApplyLabelSide(model, last, LabelSide.Below);
		}
		else if (size == 2)
		{
			ApplyLabelSide(model, first, LabelSide.Above);
			ApplyLabelSide(model, last, LabelSide.Below);
		}
		else
		{
			ApplyForDummyNodeRunWithSimpleLoops(model, defaultSide);
		}

		_dummyNodeCount = 0;
	}

	/// <summary>
	/// <c>applyForDummyNodeRunWithSimpleLoops</c>: cuts the run where the ends of the dummies' long edges change, and
	/// gives each piece its sides.
	/// </summary>
	private void ApplyForDummyNodeRunWithSimpleLoops(RrkModel model, LabelSide defaultSide)
	{
		_labelDummyRunCount = 0;
		var prevLongEdgeSource = -1;
		var prevLongEdgeTarget = -1;
		for (var i = 0; i < _dummyNodeCount; i++)
		{
			var currentDummy = _dummyNodes[i];
			var currLongEdgeSource = LongEdgeEndNode(model, model.LongEdgeSource(currentDummy));
			var currLongEdgeTarget = LongEdgeEndNode(model, model.LongEdgeTarget(currentDummy));
			if (prevLongEdgeSource != currLongEdgeSource || prevLongEdgeTarget != currLongEdgeTarget)
			{
				ApplyLabelSidesToLabelDummyRun(model, defaultSide);
				prevLongEdgeSource = currLongEdgeSource;
				prevLongEdgeTarget = currLongEdgeTarget;
			}

			_labelDummyRun = RrkScratch.GrowInts(_labelDummyRun, _labelDummyRunCount + 1);
			_labelDummyRun[_labelDummyRunCount] = currentDummy;
			_labelDummyRunCount++;
		}

		ApplyLabelSidesToLabelDummyRun(model, defaultSide);
	}

	/// <summary><c>getLongEdgeEndNode</c>: the node of the port, or -1 where ELK has null.</summary>
	private static int LongEdgeEndNode(RrkModel model, int port) => port < 0 ? -1 : model.PortNode(port);

	/// <summary>
	/// <c>applyLabelSidesToLabelDummyRun</c>: of a piece of two dummies the first goes above and the second below, and
	/// any other piece takes the default side. Empties the piece.
	/// </summary>
	private void ApplyLabelSidesToLabelDummyRun(RrkModel model, LabelSide defaultSide)
	{
		if (_labelDummyRunCount == 0)
			return;
		if (_labelDummyRunCount == 2)
		{
			ApplyLabelSide(model, _labelDummyRun[0], LabelSide.Above);
			ApplyLabelSide(model, _labelDummyRun[1], LabelSide.Below);
		}
		else
		{
			for (var i = 0; i < _labelDummyRunCount; i++)
				ApplyLabelSide(model, _labelDummyRun[i], defaultSide);
		}

		_labelDummyRunCount = 0;
	}

	/// <summary>
	/// <c>smartForRegularNode</c>: over the node's ports in their order, side by side, gathers the end labels of each
	/// port with an edge and gives them their sides.
	/// </summary>
	private void SmartForRegularNode(RrkModel model, int node, LabelSide defaultSide)
	{
		_endLabelListCount = 0;
		var labelCount = 0;
		var currentPortSide = PortSide.Undefined;
		var hasCurrentPortSide = false;
		var lists = model.Lists;
		var ports = model.Ports(node);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var port = lists.Get(ports, p);
			if (!hasCurrentPortSide || model.Side(port) != currentPortSide)
			{
				if (_endLabelListCount > 0)
					SmartForRegularNodePortEndLabels(model, labelCount, currentPortSide, defaultSide);
				_endLabelListCount = 0;
				labelCount = 0;
				currentPortSide = model.Side(port);
				hasCurrentPortSide = true;
			}

			if (_endLabels.GatherLabels(model, port))
			{
				_endLabelListStart = RrkScratch.GrowInts(_endLabelListStart, _endLabelListCount + 1);
				_endLabelListStart[_endLabelListCount] = labelCount;
				_endLabelListCount++;
				_endLabelQueue = RrkScratch.GrowInts(_endLabelQueue, labelCount + _endLabels.LabelCount);
				for (var i = 0; i < _endLabels.LabelCount; i++)
					_endLabelQueue[labelCount + i] = _endLabels.Labels[i];
				labelCount += _endLabels.LabelCount;
			}
		}

		if (_endLabelListCount > 0)
			SmartForRegularNodePortEndLabels(model, labelCount, currentPortSide, defaultSide);
	}

	/// <summary>
	/// <c>smartForRegularNodePortEndLabels</c>: of the end labels of two ports of one side, those of the first go above
	/// and those of the second below on the north and east sides, and the other way round on the others. The labels of
	/// one port or of three or more take the default side.
	/// </summary>
	private void SmartForRegularNodePortEndLabels(RrkModel model, int labelCount, PortSide portSide, LabelSide defaultSide)
	{
		if (_endLabelListCount == 2)
		{
			var firstSide = portSide == PortSide.North || portSide == PortSide.East ? LabelSide.Above : LabelSide.Below;
			var secondSide = firstSide == LabelSide.Above ? LabelSide.Below : LabelSide.Above;
			var second = _endLabelListStart[1];
			for (var i = 0; i < second; i++)
				model.SetLabelSide(_endLabelQueue[i], firstSide);
			for (var i = second; i < labelCount; i++)
				model.SetLabelSide(_endLabelQueue[i], secondSide);
		}
		else
		{
			for (var i = 0; i < labelCount; i++)
				model.SetLabelSide(_endLabelQueue[i], defaultSide);
		}
	}

	/// <summary><c>applyLabelSide(LEdge, LabelSide)</c>: every label of the edge takes the side.</summary>
	private static void ApplyEdgeLabelSide(RrkModel model, int edge, LabelSide side)
	{
		var lists = model.Lists;
		var labels = model.EdgeLabels(edge);
		for (var i = 0; i < lists.Count(labels); i++)
			model.SetLabelSide(lists.Get(labels, i), side);
	}

	/// <summary><c>LabelSide.opposite</c>.</summary>
	private static LabelSide Opposite(LabelSide side) => side switch
	{
		LabelSide.Above => LabelSide.Below,
		LabelSide.Below => LabelSide.Above,
		LabelSide.Inline => LabelSide.Inline,
		_ => LabelSide.Unknown,
	};

	/// <summary>
	/// <c>LabelSideSelector.applyLabelSide(LNode, LabelSide)</c>: a label dummy whose labels are all inline takes
	/// <see cref="LabelSide.Inline"/>, and a side other than <see cref="LabelSide.Below"/> moves its ports. Returns the
	/// side the dummy takes, or <see cref="LabelSide.Unknown"/> for a node that is not a label dummy, which it leaves.
	/// </summary>
	public static LabelSide ApplyLabelSide(RrkModel model, int labelDummy, LabelSide side)
	{
		if (model.TypeOf(labelDummy) != NodeType.Label)
			return LabelSide.Unknown;

		var effectiveSide = IsInlineEdgeLabel(model, labelDummy) ? LabelSide.Inline : side;
		model.SetNodeLabelSide(labelDummy, effectiveSide);
		if (effectiveSide != LabelSide.Below)
		{
			var thickness = model.EdgeThickness[model.NodeOriginEdge(labelDummy)];
			var portPos = 0.0;
			if (effectiveSide == LabelSide.Above)
			{
				portPos = model.NodeHeight[labelDummy] - JavaMath.Ceil(thickness / 2);
			}
			else if (effectiveSide == LabelSide.Inline)
			{
				var edgeLabelSpacing = model.Spacing(model.NodeGraph(labelDummy), SpacingOption.EdgeLabel);
				portPos = JavaMath.Ceil(model.NodeHeight[labelDummy] - edgeLabelSpacing - thickness) / 2.0;
				model.NodeHeight[labelDummy] -= edgeLabelSpacing;
				model.NodeHeight[labelDummy] -= thickness;
			}

			var lists = model.Lists;
			var ports = model.Ports(labelDummy);
			for (var i = 0; i < lists.Count(ports); i++)
				model.PortY[lists.Get(ports, i)] = portPos;
		}

		return effectiveSide;
	}

	/// <summary><c>LNode.isInlineEdgeLabel</c>: a label dummy whose represented labels are all inline.</summary>
	public static bool IsInlineEdgeLabel(RrkModel model, int node)
	{
		if (model.TypeOf(node) != NodeType.Label)
			return false;
		var lists = model.Lists;
		var labels = model.RepresentedLabels(node);
		for (var i = 0; i < lists.Count(labels); i++)
		{
			if (!model.IsInline(lists.Get(labels, i)))
				return false;
		}

		return true;
	}
}
