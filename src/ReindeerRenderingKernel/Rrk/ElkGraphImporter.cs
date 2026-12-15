// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

namespace ReindeerRenderingKernel;

/// <summary>
/// ELK's <c>ElkGraphImporter</c> for mermaid's input: builds the model of one layout run from <see cref="RrkGraph"/>.
/// Each node gets one port per edge end, made as its edges are read, model orders where the run's root or a
/// container considers them, and its graph the properties the import finds.
/// </summary>
/// <remarks>
/// Mermaid gives no ports, sections, partitions, comment boxes, hypernodes, inside self loops or <c>noLayout</c>, and
/// no port constraints, so the branches of ELK for them are left out, and every node's undefined constraints become
/// <see cref="PortConstraints.Free"/>.
/// </remarks>
internal sealed class ElkGraphImporter
{
	/// <summary><c>CoreOptions.SPACING_LABEL_LABEL</c>'s default, half the gap between the cells of inside labels.</summary>
	private const double LabelLabelSpacing = 0.0;

	/// <summary>
	/// Mermaid's <c>nodeLabels.placement</c>, <c>[H_CENTER V_TOP, INSIDE]</c>, which it sets on each node it gives a label,
	/// as bits of <see cref="NodeLabelPlacement"/>.
	/// </summary>
	private const int MermaidNodeLabelPlacement =
		(1 << (int)NodeLabelPlacement.HCenter) | (1 << (int)NodeLabelPlacement.VTop) | (1 << (int)NodeLabelPlacement.Inside);

	private readonly NodeLabelAndSizeCalculator _sizeCalculator = new NodeLabelAndSizeCalculator();
	private int[] _nodeAndPortMap = RrkScratch.NoInts;
	private int[] _queue = RrkScratch.NoInts;

	/// <summary>
	/// Imports the run whose root is <paramref name="elkgraph"/> into <paramref name="model"/>, which the caller has
	/// reset, and returns its top-level graph, as <c>importGraph</c>.
	/// </summary>
	public int ImportGraph(RrkGraph elk, RrkModel model, int elkgraph)
	{
		_nodeAndPortMap = RrkScratch.GrowInts(_nodeAndPortMap, elk.NodeCount);
		var calculateMinimumSize = elk.Parent(elkgraph) >= 0 && elk.HasSizeConstraints(elkgraph);
		if (calculateMinimumSize)
			MeasureTopLevelMinimumSize(elk, model, elkgraph);
		Array.Fill(_nodeAndPortMap, -1, 0, elk.NodeCount);
		var topLevelGraph = CreateLGraph(elk, model, elkgraph, -1);
		if (calculateMinimumSize)
			CalculateTopLevelMinimumGraphSize(elk, model, elkgraph, topLevelGraph);
		if (elk.HasSpacingBase(elkgraph))
			LayeredSpacings.ApplyBaseValue(model, topLevelGraph, elk.SpacingBase(elkgraph));
		if (elk.Hierarchy(elkgraph) == HierarchyHandling.IncludeChildren)
			ImportHierarchicalGraph(elk, model, elkgraph, topLevelGraph);
		else
			ImportFlatGraph(elk, model, elkgraph, topLevelGraph);
		return topLevelGraph;
	}

	/// <summary>The model's node for a node of the input, or -1 when this run made none.</summary>
	public int LNodeOf(int elknode) => _nodeAndPortMap[elknode];

	private void ImportFlatGraph(RrkGraph elk, RrkModel model, int elkgraph, int lgraph)
	{
		var index = 0;
		for (var child = elk.FirstChild(elkgraph); child >= 0; child = elk.NextSibling(child))
		{
			var order = -1;
			if (NeedsModelOrder(elk, child))
			{
				order = index;
				index++;
			}

			TransformNode(elk, model, child, lgraph, order);
		}

		model.SetMaxModelOrderNodes(lgraph, index);

		index = 0;
		for (var elkedge = elk.FirstContainedEdge(elkgraph); elkedge >= 0; elkedge = elk.NextContainedEdge(elkedge))
		{
			var order = -1;
			if (NeedsModelOrderBasedOnParent(elk, elkgraph))
			{
				order = index;
				index++;
			}

			var source = elk.Source(elkedge);
			var target = elk.Target(elkedge);
			var connectsSiblings = elk.Parent(source) == elkgraph && elk.Parent(source) == elk.Parent(target);
			// ELK's exclusive or of the two bools.
			var connectsToGraph = (elk.Parent(source) == elkgraph && target == elkgraph)
				!= (elk.Parent(target) == elkgraph && source == elkgraph);
			if (connectsToGraph || connectsSiblings)
				TransformEdge(elk, model, elkedge, lgraph, order);
		}
	}

	private void ImportHierarchicalGraph(RrkGraph elk, RrkModel model, int elkgraph, int lgraph)
	{
		var parentGraphDirection = model.GraphDirection(lgraph);

		var index = 0;
		var head = 0;
		var tail = Enqueue(elk, elkgraph, 0);
		while (head < tail)
		{
			var elknode = _queue[head];
			head++;
			var order = -1;
			if (NeedsModelOrder(elk, elknode))
			{
				order = index;
				index++;
			}

			var parentLGraph = lgraph;
			var parentLNode = _nodeAndPortMap[elk.Parent(elknode)];
			if (parentLNode >= 0)
				parentLGraph = model.NestedGraph(parentLNode);

			// ELK makes the nested graph and its minimum size before the node, and nothing either makes reads the other.
			var lnode = TransformNode(elk, model, elknode, parentLGraph, order);
			if (elk.IsLayered(elknode) && elk.Hierarchy(elknode) == HierarchyHandling.IncludeChildren && elk.HasChildren(elknode))
			{
				var nestedGraph = CreateLGraph(elk, model, elknode, lnode);
				model.SetGraphDirection(nestedGraph, parentGraphDirection);
				if (elk.HasSpacingBase(elknode))
					LayeredSpacings.ApplyBaseValue(model, nestedGraph, elk.SpacingBase(elknode));
				if (elk.HasSizeConstraints(elknode))
					CalculateMinimumGraphSize(model, parentLGraph, lnode, nestedGraph);
				tail = Enqueue(elk, elknode, tail);
			}
		}

		model.SetMaxModelOrderNodes(lgraph, index);

		index = 0;
		head = 0;
		_queue = RrkScratch.GrowInts(_queue, 1);
		_queue[0] = elkgraph;
		tail = 1;
		while (head < tail)
		{
			var elkGraphNode = _queue[head];
			head++;
			for (var elkedge = elk.FirstContainedEdge(elkGraphNode); elkedge >= 0; elkedge = elk.NextContainedEdge(elkedge))
			{
				var order = -1;
				if (NeedsModelOrderBasedOnParent(elk, elkgraph))
				{
					order = index;
					index++;
				}

				var sourceNode = elk.Source(elkedge);
				var targetNode = elk.Target(elkedge);
				var parentElkGraph = elkGraphNode;
				if (elk.IsDescendant(targetNode, sourceNode))
					parentElkGraph = sourceNode;
				else if (elk.IsDescendant(sourceNode, targetNode))
					parentElkGraph = targetNode;

				var parentLGraph = lgraph;
				var parentLNode = _nodeAndPortMap[parentElkGraph];
				if (parentLNode >= 0)
					parentLGraph = model.NestedGraph(parentLNode);

				var ledge = TransformEdge(elk, model, elkedge, parentLGraph, order);
				model.SetCoordinateSystemOrigin(ledge, FindCoordinateSystemOrigin(elk, model, elkedge, elkgraph, lgraph));
			}

			if (elk.Hierarchy(elkGraphNode) == HierarchyHandling.IncludeChildren)
			{
				for (var child = elk.FirstChild(elkGraphNode); child >= 0; child = elk.NextSibling(child))
				{
					if (elk.IsLayered(child) && elk.Hierarchy(child) == HierarchyHandling.IncludeChildren)
					{
						if (tail == _queue.Length)
							_queue = RrkScratch.GrowInts(_queue, tail + 1);
						_queue[tail] = child;
						tail++;
					}
				}
			}
		}
	}

	/// <summary>
	/// <c>calculateMinimumGraphSize</c> of a nested graph whose container has size constraints: the size
	/// <see cref="NodeLabelAndSizeCalculator"/> would give the container, without applying it, raises the graph's minimum
	/// size, which gets <c>MINIMUM_SIZE</c>. ELK computes it on the input node, whose spacings are its graph's without
	/// <c>spacing.baseValue</c>; those that differ are only read for ports, which mermaid's containers do not have here.
	/// The graph and the container share ELK's <c>KVector</c> of the minimum, so the container's grows too.
	/// </summary>
	private void CalculateMinimumGraphSize(RrkModel model, int parentLGraph, int lnode, int lgraph)
	{
		_sizeCalculator.MinimumSize(model, parentLGraph, lnode);
		model.SetGraphSizeConstraintBits(lgraph, model.GraphSizeConstraintBits(lgraph) | (1 << (int)SizeConstraint.MinimumSize));
		model.GraphMinimumWidth[lgraph] = JavaMath.Max(_sizeCalculator.Width, model.GraphMinimumWidth[lgraph]);
		model.GraphMinimumHeight[lgraph] = JavaMath.Max(_sizeCalculator.Height, model.GraphMinimumHeight[lgraph]);
		model.NodeMinimumWidth[lnode] = model.GraphMinimumWidth[lgraph];
		model.NodeMinimumHeight[lnode] = model.GraphMinimumHeight[lgraph];
	}

	/// <summary>
	/// The size <see cref="NodeLabelAndSizeCalculator"/> would give a separate run's root on its parent, which
	/// <c>calculateMinimumGraphSize</c> asks for on the input node. The model has no node for the root in its own run, so
	/// the root and a graph with its parent's options are made, measured and dropped with a reset of the model, which is
	/// empty before the import.
	/// </summary>
	private void MeasureTopLevelMinimumSize(RrkGraph elk, RrkModel model, int elkgraph)
	{
		var parentGraph = CreateLGraph(elk, model, elk.Parent(elkgraph), -1);
		var lnode = TransformNode(elk, model, elkgraph, parentGraph, -1);
		_sizeCalculator.MinimumSize(model, parentGraph, lnode);
		model.Reset();
	}

	/// <summary>
	/// <c>calculateMinimumGraphSize</c> of a separate run's root with size constraints: the size
	/// <see cref="MeasureTopLevelMinimumSize"/> measured raises the graph's minimum size, which gets <c>MINIMUM_SIZE</c>.
	/// The graph and the input node share ELK's <c>KVector</c> of the minimum, so the input node's grows too, and
	/// <see cref="ElkGraphLayoutTransferrer"/> resizes the node to it.
	/// </summary>
	private void CalculateTopLevelMinimumGraphSize(RrkGraph elk, RrkModel model, int elkgraph, int lgraph)
	{
		model.SetGraphSizeConstraintBits(lgraph, model.GraphSizeConstraintBits(lgraph) | (1 << (int)SizeConstraint.MinimumSize));
		model.GraphMinimumWidth[lgraph] = JavaMath.Max(_sizeCalculator.Width, model.GraphMinimumWidth[lgraph]);
		model.GraphMinimumHeight[lgraph] = JavaMath.Max(_sizeCalculator.Height, model.GraphMinimumHeight[lgraph]);
		elk.MinimumWidth[elkgraph] = model.GraphMinimumWidth[lgraph];
		elk.MinimumHeight[elkgraph] = model.GraphMinimumHeight[lgraph];
	}

	/// <summary>Whether the node's parent considers model order, which mermaid's options decide alone.</summary>
	private static bool NeedsModelOrder(RrkGraph elk, int child) => NeedsModelOrderBasedOnParent(elk, elk.Parent(child));

	/// <summary>
	/// Whether the graph's elements get model orders. Of the options ELK checks, mermaid sets only
	/// <c>considerModelOrder.strategy</c> to other than its default.
	/// </summary>
	private static bool NeedsModelOrderBasedOnParent(RrkGraph elk, int elkgraph) => elk.ConsidersModelOrder(elkgraph);

	/// <summary>
	/// The graph the edge's result is relative to when that is not the graph of its source, as
	/// <c>findCoordinateSystemOrigin</c>: the graph of the node that contains the edge, for an edge between nodes that are
	/// neither siblings nor the source and a descendant of it.
	/// </summary>
	private int FindCoordinateSystemOrigin(RrkGraph elk, RrkModel model, int elkedge, int topLevelElkGraph, int topLevelLGraph)
	{
		var source = elk.Source(elkedge);
		var target = elk.Target(elkedge);
		if (elk.Parent(source) == elk.Parent(target))
			return -1;
		if (elk.IsDescendant(target, source))
			return -1;
		var origin = elk.Container(elkedge);
		if (origin == topLevelElkGraph)
			return topLevelLGraph;
		var lnode = _nodeAndPortMap[origin];
		if (lnode >= 0)
		{
			var lgraph = model.NestedGraph(lnode);
			if (lgraph >= 0)
				return lgraph;
		}

		return -1;
	}

	/// <summary>
	/// A new graph for the node's children, as <c>createLGraph</c>: the node's spacings and direction, and its padding
	/// with room for its inside label. With <paramref name="parentLNode"/>, the graph is that node's nested graph.
	/// </summary>
	private static int CreateLGraph(RrkGraph elk, RrkModel model, int elkgraph, int parentLNode)
	{
		var lgraph = model.AddGraph(parentLNode);
		for (var option = 0; option < RrkModel.SpacingOptions; option++)
		{
			if (elk.HasSpacing(elkgraph, (SpacingOption)option))
				model.SetSpacing(lgraph, (SpacingOption)option, elk.Spacing(elkgraph, (SpacingOption)option));
		}

		model.SetGraphDirection(lgraph, GetDirection(elk.DirectionOf(elkgraph)));
		model.SetGraphOrigin(lgraph, elkgraph);
		model.SetGraphHierarchy(lgraph, elk.Hierarchy(elkgraph));
		model.SetConsidersModelOrder(lgraph, elk.ConsidersModelOrder(elkgraph));
		model.GraphPortsSurrounding[lgraph] = elk.PortsSurrounding(elkgraph);
		model.SetUnnecessaryBendpoints(lgraph, elk.UnnecessaryBendpoints(elkgraph));
		model.SetRandomSeed(lgraph, elk.RandomSeed(elkgraph));
		model.SetThoroughness(lgraph, elk.Thoroughness(elkgraph));
		model.SetGraphFixedAlignment(lgraph, elk.FixedAlignmentOf(elkgraph));
		model.SetGraphCycleBreaking(lgraph, elk.CycleBreakingOf(elkgraph));
		model.SetGraphSizeConstraintBits(lgraph, SizeConstraintBits(elk, elkgraph));
		model.GraphMinimumWidth[lgraph] = elk.MinimumWidth[elkgraph];
		model.GraphMinimumHeight[lgraph] = elk.MinimumHeight[elkgraph];

		var labelTop = InsideNodeLabelPaddingTop(elk, elkgraph);
		var padding = lgraph * 4;
		var nodePadding = elkgraph * 4;
		model.GraphPadding[padding + RrkModel.Top] = 0.0 + elk.Padding[nodePadding + RrkModel.Top] + labelTop;
		model.GraphPadding[padding + RrkModel.Bottom] = 0.0 + elk.Padding[nodePadding + RrkModel.Bottom] + 0.0;
		model.GraphPadding[padding + RrkModel.Left] = 0.0 + elk.Padding[nodePadding + RrkModel.Left] + 0.0;
		model.GraphPadding[padding + RrkModel.Right] = 0.0 + elk.Padding[nodePadding + RrkModel.Right] + 0.0;
		return lgraph;
	}

	/// <summary>
	/// The top of <c>NodeLabelAndSizeCalculator.computeInsideNodeLabelPadding</c> for mermaid's one node label at the
	/// node's top: the label cell's height, then the inside labels' padding and gap when it is above 0. Its bottom, left
	/// and right are 0.
	/// </summary>
	private static double InsideNodeLabelPaddingTop(RrkGraph elk, int node)
	{
		var top = 0.0;
		var label = elk.NodeLabel(node);
		if (label >= 0)
		{
			var cellHeight = 0.0 + elk.LabelHeight[label] + 0.0 + 0.0;
			top = JavaMath.Max(top, cellHeight);
		}

		if (top > 0)
		{
			top += NodeLabelAndSizeCalculator.NodeLabelsPadding;
			top += 2 * LabelLabelSpacing;
		}

		return top;
	}

	/// <summary>
	/// <c>LGraphUtil.getDirection</c> of a graph whose direction is undefined: <c>RIGHT</c> for the default aspect ratio
	/// of 1.6, which mermaid sets only for <c>elk.box</c>.
	/// </summary>
	private static Direction GetDirection(Direction direction) => direction == Direction.Undefined ? Direction.Right : direction;

	/// <summary>A new node of the graph for a node of the input, with its size, position and label, as <c>transformNode</c>.</summary>
	private int TransformNode(RrkGraph elk, RrkModel model, int elknode, int lgraph, int modelOrder)
	{
		var lnode = model.AddNode(lgraph);
		model.SetNodeOrigin(lnode, elknode);
		model.SetNodeModelOrder(lnode, modelOrder);
		model.SetPortConstraints(lnode, PortConstraints.Free);
		model.NodeWidth[lnode] = elk.Width[elknode];
		model.NodeHeight[lnode] = elk.Height[elknode];
		model.NodeX[lnode] = elk.X[elknode];
		model.NodeY[lnode] = elk.Y[elknode];
		model.NodeMinimumWidth[lnode] = elk.MinimumWidth[elknode];
		model.NodeMinimumHeight[lnode] = elk.MinimumHeight[elknode];
		if (elk.IsFirstLayer(elknode))
			model.SetLayerConstraint(lnode, LayerConstraint.First);
		model.SetSizeConstraintBits(lnode, SizeConstraintBits(elk, elknode));
		if (elk.CentersPorts(elknode))
			model.SetPortAlignment(lnode, PortAlignment.Center);
		if (elk.NodeLabel(elknode) >= 0)
			model.SetNodeLabelPlacementBits(lnode, MermaidNodeLabelPlacement);
		model.Lists.Add(model.LayerlessNodes(lgraph), lnode);
		_nodeAndPortMap[elknode] = lnode;
		if (elk.HasChildren(elknode))
			model.SetCompound(lnode, true);

		var elklabel = elk.NodeLabel(elknode);
		if (elklabel >= 0 && elk.HasText(elklabel))
			model.Lists.Add(model.NodeLabels(lnode), TransformLabel(elk, model, elklabel));
		return lnode;
	}

	/// <summary>
	/// A new edge of the graph between new ports of its ends' nodes, with its labels, as <c>transformEdge</c>. Its
	/// source's port takes the side of <paramref name="lgraph"/>'s direction, and its target's the opposite side of the
	/// direction of the target's graph.
	/// </summary>
	private int TransformEdge(RrkGraph elk, RrkModel model, int elkedge, int lgraph, int modelOrder)
	{
		var sourceLNode = _nodeAndPortMap[elk.Source(elkedge)];
		var targetLNode = _nodeAndPortMap[elk.Target(elkedge)];
		if (sourceLNode < 0 || targetLNode < 0)
			throw new InvalidOperationException("The source or the target of an edge is not in the layout run.");

		var ledge = model.AddEdge();
		model.SetEdgeOrigin(ledge, elkedge);
		model.SetEdgeModelOrder(ledge, modelOrder);
		if (sourceLNode == targetLNode)
			model.AddGraphProperty(lgraph, GraphProperties.SelfLoops);

		var sourceLPort = CreatePort(model, sourceLNode, true, lgraph);
		var targetLPort = CreatePort(model, targetLNode, false, model.NodeGraph(targetLNode));
		model.SetSource(ledge, sourceLPort);
		model.SetTarget(ledge, targetLPort);

		var lists = model.Lists;
		if (lists.Count(model.Incoming(sourceLPort)) > 1 || lists.Count(model.Outgoing(sourceLPort)) > 1
			|| lists.Count(model.Incoming(targetLPort)) > 1 || lists.Count(model.Outgoing(targetLPort)) > 1)
			model.AddGraphProperty(lgraph, GraphProperties.Hyperedges);

		var first = elk.EdgeFirstLabel(elkedge);
		var count = elk.EdgeLabelCount(elkedge);
		for (var elklabel = first; elklabel < first + count; elklabel++)
		{
			if (!elk.HasText(elklabel))
				continue;
			var llabel = TransformLabel(elk, model, elklabel);
			model.Lists.Add(model.EdgeLabels(ledge), llabel);
			switch (elk.Placement(elklabel))
			{
				case EdgeLabelPlacement.Head or EdgeLabelPlacement.Tail:
					model.AddGraphProperty(lgraph, GraphProperties.EndLabels);
					break;
				case EdgeLabelPlacement.Center:
					model.AddGraphProperty(lgraph, GraphProperties.CenterLabels);
					break;
			}
		}

		return ledge;
	}

	/// <summary>
	/// A new port on the node, as <c>LGraphUtil.createPort</c> makes one without an end point: on the side the graph's
	/// direction points to for an outgoing edge, and on the opposite side for an incoming one.
	/// </summary>
	private static int CreatePort(RrkModel model, int node, bool output, int lgraph)
	{
		var direction = GetDirection(model.GraphDirection(lgraph));
		var port = model.AddPort();
		model.SetNode(port, node);
		var defaultSide = PortSides.FromDirection(direction);
		model.SetSide(port, output ? defaultSide : PortSides.Opposed(defaultSide));

		var portSide = model.Side(port);
		switch (direction)
		{
			case Direction.Left or Direction.Right:
				if (portSide == PortSide.North || portSide == PortSide.South)
					model.AddGraphProperty(lgraph, GraphProperties.NorthSouthPorts);
				break;
			case Direction.Up or Direction.Down:
				if (portSide == PortSide.East || portSide == PortSide.West)
					model.AddGraphProperty(lgraph, GraphProperties.NorthSouthPorts);
				break;
		}

		return port;
	}

	/// <summary>The node's <c>nodeSize.constraints</c> as the bits of <see cref="SizeConstraint"/>.</summary>
	private static int SizeConstraintBits(RrkGraph elk, int elknode)
	{
		var constraints = 0;
		if (elk.HasNodeLabelsConstraint(elknode))
			constraints |= 1 << (int)SizeConstraint.NodeLabels;
		if (elk.HasMinimumSizeConstraint(elknode))
			constraints |= 1 << (int)SizeConstraint.MinimumSize;
		return constraints;
	}

	/// <summary>A new label with the input label's size and position, as <c>transformLabel</c>.</summary>
	private static int TransformLabel(RrkGraph elk, RrkModel model, int elklabel)
	{
		var llabel = model.AddLabel();
		model.SetLabelOrigin(llabel, elklabel);
		model.SetLabelPlacement(llabel, elk.Placement(elklabel));
		model.SetInline(llabel, elk.IsInline(elklabel));
		model.LabelWidth[llabel] = elk.LabelWidth[elklabel];
		model.LabelHeight[llabel] = elk.LabelHeight[elklabel];
		model.LabelX[llabel] = elk.LabelX[elklabel];
		model.LabelY[llabel] = elk.LabelY[elklabel];
		return llabel;
	}

	/// <summary>Puts the node's children at <paramref name="tail"/> of the queue and returns the new tail.</summary>
	private int Enqueue(RrkGraph elk, int node, int tail)
	{
		var end = tail;
		for (var child = elk.FirstChild(node); child >= 0; child = elk.NextSibling(child))
		{
			if (end == _queue.Length)
				_queue = RrkScratch.GrowInts(_queue, end + 1);
			_queue[end] = child;
			end++;
		}

		return end;
	}
}
