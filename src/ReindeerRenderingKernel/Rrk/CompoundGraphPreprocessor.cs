// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>compound.CompoundGraphPreprocessor</c>: cuts each edge between nodes of different graphs of a run into one
/// segment per graph it passes, joined by external port dummies, so that each graph is laid out on its own. A dummy in a
/// nested graph stands for a port of the graph's parent node, a new one or one of the edge's own ends. The original edge
/// leaves the graph, and each of its labels moves to a segment. <see cref="CompoundGraphPostprocessor"/> joins the
/// segments back.
/// </summary>
/// <remarks>
/// <para>
/// This follows <c>transformHierarchyEdges</c>, <c>processInnerHierarchicalEdgeSegments</c>,
/// <c>processOuterHierarchicalEdgeSegments</c>, <c>connectChild</c>, <c>connectSiblings</c>,
/// <c>introduceHierarchicalEdgeSegment</c>, <c>createExternalPortDummy</c>, <c>createPortForDummy</c>,
/// <c>calculateNetFlow</c>, <c>moveLabelsAndRemoveOriginalEdges</c> with <c>CrossHierarchyEdgeComparator</c> and
/// <c>getShallowestEdgeSegment</c>, and <c>setSidesOfPortsToSidesOfDummyNodes</c>.
/// </para>
/// <para>
/// ELK's <c>CROSS_HIERARCHY_MAP</c> is <see cref="RrkModel.Segments"/> of each original edge, with the graph and type of
/// each segment on the segment's edge. Its <c>dummyNodeMap</c> is <see cref="RrkModel.PortDummy"/>, set as the map is
/// filled rather than at the end, as nothing reads it before then. ELK iterates both maps as hash maps, in loops whose
/// result does not depend on their order, so this iterates them in the order they were filled. Mermaid sets no
/// <c>insideSelfLoops.activate</c> and no port labels, so <c>processInsideSelfLoops</c> and the copies of port labels
/// are left out, and keeps <c>mergeHierarchyEdges</c> at its default of true.
/// </para>
/// </remarks>
internal sealed class CompoundGraphPreprocessor
{
	private const int FirstLength = 16;

	/// <summary><c>mergeHierarchyEdges</c>, which mermaid leaves at its default.</summary>
	private const bool MergeExternalPorts = true;

	private readonly RrkScratch _scratch;
	private readonly IntComparison _compareSegments;

	private int _externalPortCount;
	private int[] _origEdges = new int[FirstLength];
	private int[] _newEdge = new int[FirstLength];
	private int[] _dummyNode = new int[FirstLength];
	private int[] _dummyPort = new int[FirstLength];
	private int[] _type = new int[FirstLength];
	private bool[] _exported = new bool[FirstLength];

	private int _mapCount;
	private int[] _mapPorts = new int[FirstLength];

	private int[] _sorted = new int[FirstLength];
	private RrkModel? _model;
	private int _topLevelGraph;

	public CompoundGraphPreprocessor(RrkScratch scratch)
	{
		_scratch = scratch;
		_compareSegments = CompareSegments;
	}

	/// <summary>Cuts the edges across a border in the run whose top-level graph is <paramref name="graph"/>.</summary>
	public void Process(RrkModel model, int graph)
	{
		_externalPortCount = 0;
		_mapCount = 0;
		TransformHierarchyEdges(model, graph, -1);
		MoveLabelsAndRemoveOriginalEdges(model, graph);
		SetSidesOfPortsToSidesOfDummyNodes(model);
	}

	/// <summary>
	/// The segments of <paramref name="edge"/> in <see cref="CrossHierarchyEdgeComparator"/>'s order, in an array of this
	/// processor that the next call reuses: the output segments from the source's graph up, then the input segments down
	/// to the target's graph. Returns their number.
	/// </summary>
	public int SortedSegments(RrkModel model, int edge, int topLevelGraph)
	{
		var lists = model.Lists;
		var segments = model.Segments(edge);
		var count = lists.Count(segments);
		_sorted = RrkScratch.GrowInts(_sorted, count);
		for (var i = 0; i < count; i++)
			_sorted[i] = lists.Get(segments, i);
		_model = model;
		_topLevelGraph = topLevelGraph;
		_scratch.Sort(_sorted.AsSpan(0, count), _compareSegments);
		_model = null;
		return count;
	}

	/// <summary>The segment at <paramref name="index"/> of the last <see cref="SortedSegments"/>.</summary>
	public int Sorted(int index) => _sorted[index];

	/// <summary>
	/// <c>CrossHierarchyEdgeComparator.compare</c>: an output segment before an input one, output segments from the
	/// deepest graph up and input segments from the shallowest down.
	/// </summary>
	private int CompareSegments(int edge1, int edge2)
	{
		var model = _model!;
		var type1 = model.SegmentType(edge1);
		var type2 = model.SegmentType(edge2);
		if (type1 == PortType.Output && type2 == PortType.Input)
			return -1;
		if (type1 == PortType.Input && type2 == PortType.Output)
			return 1;
		var level1 = HierarchyLevel(model, model.SegmentGraph(edge1), _topLevelGraph);
		var level2 = HierarchyLevel(model, model.SegmentGraph(edge2), _topLevelGraph);
		return type1 == PortType.Output ? level2 - level1 : level1 - level2;
	}

	/// <summary><c>CrossHierarchyEdgeComparator.hierarchyLevel</c>: how many parent nodes lie between the graph and the top-level graph.</summary>
	private static int HierarchyLevel(RrkModel model, int nestedGraph, int topLevelGraph)
	{
		var currentGraph = nestedGraph;
		var level = 0;
		while (true)
		{
			if (currentGraph == topLevelGraph)
				return level;
			var currentNode = model.ParentNode(currentGraph);
			if (currentNode < 0)
				throw new ArgumentException("The graph is not nested in the top-level graph.");
			currentGraph = model.NodeGraph(currentNode);
			level++;
		}
	}

	/// <summary>
	/// <c>transformHierarchyEdges</c>: the nested graphs first, depth first in node order, each of whose parent node's
	/// ports gets an external port dummy once the nested graph has external ports; then the segments in this graph.
	/// Returns the list of the external ports this graph exports to its parent's graph.
	/// </summary>
	private int TransformHierarchyEdges(RrkModel model, int graph, int parentNode)
	{
		var lists = model.Lists;
		var containedExternalPorts = lists.Create();
		var layerless = model.LayerlessNodes(graph);
		for (var i = 0; i < lists.Count(layerless); i++)
		{
			var node = lists.Get(layerless, i);
			var nestedGraph = model.NestedGraph(node);
			if (nestedGraph < 0)
				continue;
			var childPorts = TransformHierarchyEdges(model, nestedGraph, node);
			for (var k = 0; k < lists.Count(childPorts); k++)
				lists.Add(containedExternalPorts, lists.Get(childPorts, k));
			if (!model.HasGraphProperty(nestedGraph, GraphProperties.ExternalPorts))
				continue;

			var portConstraints = model.NodePortConstraints(node);
			var ports = model.Ports(node);
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var port = lists.Get(ports, p);
				if (model.PortDummy(port) >= 0)
					continue;
				var dummyNode = LGraphUtil.CreateExternalPortDummy(model, model.PortBorderOffset[port], portConstraints,
					model.Side(port), -model.NetFlow(port), 0, 0, model.PortWidth[port], model.PortHeight[port],
					model.GraphDirection(nestedGraph), nestedGraph);
				model.SetOriginPort(dummyNode, port);
				PutDummy(model, port, dummyNode);
				lists.Add(model.LayerlessNodes(nestedGraph), dummyNode);
			}
		}

		var exportedExternalPorts = lists.Create();
		ProcessInnerHierarchicalEdgeSegments(model, graph, parentNode, containedExternalPorts, exportedExternalPorts);
		if (parentNode >= 0)
			ProcessOuterHierarchicalEdgeSegments(model, graph, parentNode, exportedExternalPorts);
		return exportedExternalPorts;
	}

	/// <summary>
	/// <c>processInnerHierarchicalEdgeSegments</c>: continues each edge of the external ports the nested graphs export,
	/// to its other end in this graph, to the external port of a sibling nested graph, or out of this graph through a
	/// new segment.
	/// </summary>
	private void ProcessInnerHierarchicalEdgeSegments(RrkModel model, int graph, int parentNode, int containedExternalPorts, int exportedExternalPorts)
	{
		var lists = model.Lists;
		var createdExternalPorts = lists.Create();
		for (var i = 0; i < lists.Count(containedExternalPorts); i++)
		{
			var externalPort = lists.Get(containedExternalPorts, i);
			var currentExternalPort = -1;
			var origEdges = _origEdges[externalPort];
			if ((PortType)_type[externalPort] == PortType.Output)
			{
				for (var e = 0; e < lists.Count(origEdges); e++)
				{
					var outEdge = lists.Get(origEdges, e);
					var targetNode = model.PortNode(model.Target(outEdge));
					if (model.NodeGraph(targetNode) == graph)
					{
						ConnectChild(model, graph, externalPort, outEdge, _dummyPort[externalPort], model.Target(outEdge));
					}
					else if (parentNode < 0 || model.IsDescendant(targetNode, parentNode))
					{
						ConnectSiblings(model, graph, externalPort, containedExternalPorts, outEdge);
					}
					else
					{
						var newExternalPort = IntroduceHierarchicalEdgeSegment(model, graph, parentNode, outEdge,
							_dummyPort[externalPort], PortType.Output, currentExternalPort);
						if (newExternalPort != currentExternalPort)
							lists.Add(createdExternalPorts, newExternalPort);
						if (_exported[newExternalPort])
							currentExternalPort = newExternalPort;
					}
				}
			}
			else
			{
				for (var e = 0; e < lists.Count(origEdges); e++)
				{
					var inEdge = lists.Get(origEdges, e);
					var sourceNode = model.PortNode(model.Source(inEdge));
					if (model.NodeGraph(sourceNode) == graph)
					{
						ConnectChild(model, graph, externalPort, inEdge, model.Source(inEdge), _dummyPort[externalPort]);
					}
					else if (parentNode < 0 || model.IsDescendant(sourceNode, parentNode))
					{
						continue;
					}
					else
					{
						var newExternalPort = IntroduceHierarchicalEdgeSegment(model, graph, parentNode, inEdge,
							_dummyPort[externalPort], PortType.Input, currentExternalPort);
						if (newExternalPort != currentExternalPort)
							lists.Add(createdExternalPorts, newExternalPort);
						if (_exported[newExternalPort])
							currentExternalPort = newExternalPort;
					}
				}
			}
		}

		AddCreatedExternalPorts(model, graph, createdExternalPorts, exportedExternalPorts);
	}

	/// <summary><c>connectChild</c>: a segment in this graph between two ports of nodes of it.</summary>
	private void ConnectChild(RrkModel model, int graph, int externalPort, int origEdge, int sourcePort, int targetPort)
	{
		var dummyEdge = CreateDummyEdge(model, origEdge);
		model.SetSource(dummyEdge, sourcePort);
		model.SetTarget(dummyEdge, targetPort);
		Put(model, origEdge, dummyEdge, graph, (PortType)_type[externalPort]);
	}

	/// <summary>
	/// <c>connectSiblings</c>: a segment in this graph from an exported output port of one nested graph to the input port
	/// of another that carries the same edge.
	/// </summary>
	private void ConnectSiblings(RrkModel model, int graph, int externalOutputPort, int containedExternalPorts, int origEdge)
	{
		var lists = model.Lists;
		var targetExternalPort = -1;
		for (var i = 0; i < lists.Count(containedExternalPorts); i++)
		{
			var externalPort2 = lists.Get(containedExternalPorts, i);
			if (externalPort2 != externalOutputPort && lists.IndexOf(_origEdges[externalPort2], origEdge) >= 0)
			{
				targetExternalPort = externalPort2;
				break;
			}
		}

		var dummyEdge = CreateDummyEdge(model, origEdge);
		model.SetSource(dummyEdge, _dummyPort[externalOutputPort]);
		model.SetTarget(dummyEdge, _dummyPort[targetExternalPort]);
		Put(model, origEdge, dummyEdge, graph, (PortType)_type[externalOutputPort]);
	}

	/// <summary>
	/// <c>processOuterHierarchicalEdgeSegments</c>: a segment out of this graph for each edge of a node of it whose other
	/// end lies outside the graph's parent node. A port's edges are read before the segments add to them.
	/// </summary>
	private void ProcessOuterHierarchicalEdgeSegments(RrkModel model, int graph, int parentNode, int exportedExternalPorts)
	{
		var lists = model.Lists;
		var createdExternalPorts = lists.Create();
		var layerless = model.LayerlessNodes(graph);
		for (var i = 0; i < lists.Count(layerless); i++)
		{
			var childNode = lists.Get(layerless, i);
			var ports = model.Ports(childNode);
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var childPort = lists.Get(ports, p);
				var currentExternalOutputPort = -1;
				var outgoing = model.Outgoing(childPort);
				var outgoingCount = lists.Count(outgoing);
				for (var e = 0; e < outgoingCount; e++)
				{
					var outEdge = lists.Get(outgoing, e);
					if (model.IsDescendant(model.PortNode(model.Target(outEdge)), parentNode))
						continue;
					var newExternalPort = IntroduceHierarchicalEdgeSegment(model, graph, parentNode, outEdge,
						model.Source(outEdge), PortType.Output, currentExternalOutputPort);
					if (newExternalPort != currentExternalOutputPort)
						lists.Add(createdExternalPorts, newExternalPort);
					if (_exported[newExternalPort])
						currentExternalOutputPort = newExternalPort;
				}

				var currentExternalInputPort = -1;
				var incoming = model.Incoming(childPort);
				var incomingCount = lists.Count(incoming);
				for (var e = 0; e < incomingCount; e++)
				{
					var inEdge = lists.Get(incoming, e);
					if (model.IsDescendant(model.PortNode(model.Source(inEdge)), parentNode))
						continue;
					var newExternalPort = IntroduceHierarchicalEdgeSegment(model, graph, parentNode, inEdge,
						model.Target(inEdge), PortType.Input, currentExternalInputPort);
					if (newExternalPort != currentExternalInputPort)
						lists.Add(createdExternalPorts, newExternalPort);
					if (_exported[newExternalPort])
						currentExternalInputPort = newExternalPort;
				}
			}
		}

		AddCreatedExternalPorts(model, graph, createdExternalPorts, exportedExternalPorts);
	}

	/// <summary>Puts the dummy of each new external port in the graph once, and lists the exported ones.</summary>
	private void AddCreatedExternalPorts(RrkModel model, int graph, int createdExternalPorts, int exportedExternalPorts)
	{
		var lists = model.Lists;
		var layerless = model.LayerlessNodes(graph);
		for (var i = 0; i < lists.Count(createdExternalPorts); i++)
		{
			var externalPort = lists.Get(createdExternalPorts, i);
			if (lists.IndexOf(layerless, _dummyNode[externalPort]) < 0)
				lists.Add(layerless, _dummyNode[externalPort]);
			if (_exported[externalPort])
				lists.Add(exportedExternalPorts, externalPort);
		}
	}

	/// <summary>
	/// <c>introduceHierarchicalEdgeSegment</c>: a segment in this graph between <paramref name="oppositePort"/> and an
	/// external port dummy, or the edge added to <paramref name="defaultExternalPort"/>, whose segment it then shares.
	/// An edge that ends at the parent node itself gets a dummy for that end's port, which is not exported.
	/// </summary>
	private int IntroduceHierarchicalEdgeSegment(RrkModel model, int graph, int parentNode, int origEdge, int oppositePort,
		PortType portType, int defaultExternalPort)
	{
		var parentEndPort = -1;
		if (portType == PortType.Input && model.PortNode(model.Source(origEdge)) == parentNode)
			parentEndPort = model.Source(origEdge);
		else if (portType == PortType.Output && model.PortNode(model.Target(origEdge)) == parentNode)
			parentEndPort = model.Target(origEdge);

		var externalPort = defaultExternalPort;
		if (externalPort < 0 || !MergeExternalPorts || parentEndPort >= 0)
		{
			var externalPortSide = PortSide.Undefined;
			if (parentEndPort >= 0)
				externalPortSide = model.Side(parentEndPort);
			else if (PortConstraintsPredicates.IsSideFixed(model.NodePortConstraints(parentNode)))
				externalPortSide = portType == PortType.Input ? PortSide.West : PortSide.East;

			var dummyNode = CreateExternalPortDummy(model, graph, parentNode, portType, externalPortSide, origEdge);
			var dummyEdge = CreateDummyEdge(model, origEdge);
			var dummyNodePort = model.Lists.Get(model.Ports(dummyNode), 0);
			if (portType == PortType.Input)
			{
				model.SetSource(dummyEdge, dummyNodePort);
				model.SetTarget(dummyEdge, oppositePort);
			}
			else
			{
				model.SetSource(dummyEdge, oppositePort);
				model.SetTarget(dummyEdge, dummyNodePort);
			}

			externalPort = AddExternalPort(model, origEdge, dummyEdge, dummyNode, model.OriginPort(dummyNode), portType, parentEndPort < 0);
		}
		else
		{
			model.Lists.Add(_origEdges[externalPort], origEdge);
			var newEdge = _newEdge[externalPort];
			model.EdgeThickness[newEdge] = JavaMath.Max(model.EdgeThickness[newEdge], model.EdgeThickness[origEdge]);
		}

		Put(model, origEdge, _newEdge[externalPort], graph, portType);
		return externalPort;
	}

	/// <summary><c>createDummyEdge</c>: a new edge with the original edge's properties and no junction points.</summary>
	private static int CreateDummyEdge(RrkModel model, int origEdge)
	{
		var dummyEdge = model.AddEdge();
		model.CopyEdgeProperties(origEdge, dummyEdge);
		return dummyEdge;
	}

	/// <summary>
	/// <c>calculateNetFlow</c> of a port of a parent node, with no inside self loops: an edge counts as output when it
	/// leaves the node outwards or enters it from inside, a self loop as output when it leaves the port and input when it
	/// enters it.
	/// </summary>
	private static int CalculateNetFlow(RrkModel model, int port)
	{
		var lists = model.Lists;
		var node = model.PortNode(port);
		var outputPortVote = 0;
		var inputPortVote = 0;
		var outgoing = model.Outgoing(port);
		for (var i = 0; i < lists.Count(outgoing); i++)
		{
			var outgoingEdge = lists.Get(outgoing, i);
			var targetNode = model.PortNode(model.Target(outgoingEdge));
			if (model.IsSelfLoop(outgoingEdge))
				outputPortVote++;
			else if (model.ParentNode(model.NodeGraph(targetNode)) == node)
				inputPortVote++;
			else
				outputPortVote++;
		}

		var incoming = model.Incoming(port);
		for (var i = 0; i < lists.Count(incoming); i++)
		{
			var incomingEdge = lists.Get(incoming, i);
			var sourceNode = model.PortNode(model.Source(incomingEdge));
			if (model.IsSelfLoop(incomingEdge))
				inputPortVote++;
			else if (model.ParentNode(model.NodeGraph(sourceNode)) == node)
				outputPortVote++;
			else
				inputPortVote++;
		}

		return outputPortVote - inputPortVote;
	}

	/// <summary>
	/// <c>createExternalPortDummy</c> of this class: the dummy of the edge's end at the parent node when it ends there,
	/// made once per port, or else a dummy for a new port of the parent node, with half the graph's edge spacing as its
	/// border offset and no size. The graph gets <c>EXTERNAL_PORTS</c> and port constraints of its own.
	/// </summary>
	private int CreateExternalPortDummy(RrkModel model, int graph, int parentNode, PortType portType, PortSide portSide, int edge)
	{
		var outsidePort = portType == PortType.Input ? model.Source(edge) : model.Target(edge);
		var layoutDirection = LGraphUtil.GetDirection(model, graph);
		int dummyNode;
		if (model.PortNode(outsidePort) == parentNode)
		{
			dummyNode = model.PortDummy(outsidePort);
			if (dummyNode < 0)
			{
				dummyNode = LGraphUtil.CreateExternalPortDummy(model, model.PortBorderOffset[outsidePort],
					model.NodePortConstraints(parentNode), portSide, CalculateNetFlow(model, outsidePort),
					model.PortX[outsidePort], model.PortY[outsidePort], model.PortWidth[outsidePort], model.PortHeight[outsidePort],
					layoutDirection, graph);
				model.SetOriginPort(dummyNode, outsidePort);
				PutDummy(model, outsidePort, dummyNode);
			}
		}
		else
		{
			var offset = model.Spacing(graph, SpacingOption.EdgeEdge) / 2;
			dummyNode = LGraphUtil.CreateExternalPortDummy(model, offset, model.NodePortConstraints(parentNode), portSide,
				portType == PortType.Input ? -1 : 1, 0, 0, 0, 0, layoutDirection, graph);
			var dummyPort = CreatePortForDummy(model, dummyNode, parentNode, portType);
			model.SetOriginPort(dummyNode, dummyPort);
			PutDummy(model, dummyPort, dummyNode);
		}

		model.AddGraphProperty(graph, GraphProperties.ExternalPorts);
		model.SetGraphPortConstraints(graph,
			PortConstraintsPredicates.IsSideFixed(model.GraphPortConstraints(graph)) ? PortConstraints.FixedSide : PortConstraints.Free);
		return dummyNode;
	}

	/// <summary>
	/// <c>createPortForDummy</c>: a new port of the parent node on the side its graph's direction gives the port type,
	/// with the dummy's border offset.
	/// </summary>
	private static int CreatePortForDummy(RrkModel model, int dummyNode, int parentNode, PortType type)
	{
		var layoutDirection = LGraphUtil.GetDirection(model, model.NodeGraph(parentNode));
		var port = model.AddPort();
		model.SetNode(port, parentNode);
		switch (type)
		{
			case PortType.Input:
				model.SetSide(port, PortSides.Opposed(PortSides.FromDirection(layoutDirection)));
				break;
			case PortType.Output:
				model.SetSide(port, PortSides.FromDirection(layoutDirection));
				break;
		}

		model.PortBorderOffset[port] = model.NodePortBorderOffset[dummyNode];
		return port;
	}

	/// <summary>
	/// <c>moveLabelsAndRemoveOriginalEdges</c>: moves each label of an edge across a border to a segment, a head label to
	/// the last, a tail label to the first and a centre label to the shallowest, marks the graph of the segment's source,
	/// and takes the original edge out of the graph.
	/// </summary>
	private void MoveLabelsAndRemoveOriginalEdges(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var edgeCount = model.EdgeCount;
		for (var origEdge = 0; origEdge < edgeCount; origEdge++)
		{
			if (model.Segments(origEdge) < 0)
				continue;
			var labels = model.EdgeLabels(origEdge);
			if (lists.Count(labels) > 0)
			{
				var count = SortedSegments(model, origEdge, graph);
				var i = 0;
				while (i < lists.Count(labels))
				{
					var label = lists.Get(labels, i);
					var placement = model.LabelPlacement(label);
					var targetDummyEdgeIndex = placement switch
					{
						EdgeLabelPlacement.Head => count - 1,
						EdgeLabelPlacement.Center => ShallowestEdgeSegment(model, count),
						EdgeLabelPlacement.Tail => 0,
						_ => -1,
					};
					if (targetDummyEdgeIndex == -1)
					{
						i++;
						continue;
					}

					var targetSegment = _sorted[targetDummyEdgeIndex];
					lists.Add(model.EdgeLabels(targetSegment), label);
					var segmentGraph = model.NodeGraph(model.PortNode(model.Source(targetSegment)));
					model.AddGraphProperty(segmentGraph, GraphProperties.EndLabels);
					model.AddGraphProperty(segmentGraph, GraphProperties.CenterLabels);
					lists.RemoveAt(labels, i);
					model.SetOriginalLabelEdge(label, origEdge);
				}
			}

			model.SetSource(origEdge, -1);
			model.SetTarget(origEdge, -1);
		}
	}

	/// <summary><c>getShallowestEdgeSegment</c>: the segment before the first input segment, or the last segment.</summary>
	private int ShallowestEdgeSegment(RrkModel model, int count)
	{
		var result = -1;
		for (var index = 0; index < count; index++)
		{
			if (model.SegmentType(_sorted[index]) == PortType.Input)
			{
				result = index == 0 ? 0 : index - 1;
				break;
			}

			if (index == count - 1)
				result = index;
		}

		return result;
	}

	/// <summary>
	/// <c>setSidesOfPortsToSidesOfDummyNodes</c>: each port with a dummy takes its dummy's side and has inside
	/// connections, its node's port sides become fixed, and the node's graph gets <c>NON_FREE_PORTS</c>.
	/// </summary>
	private void SetSidesOfPortsToSidesOfDummyNodes(RrkModel model)
	{
		for (var i = 0; i < _mapCount; i++)
		{
			var externalPort = _mapPorts[i];
			var dummyNode = model.PortDummy(externalPort);
			model.SetInsideConnections(externalPort, true);
			model.SetSide(externalPort, model.ExtPortSide(dummyNode));
			var node = model.PortNode(externalPort);
			model.SetPortConstraints(node, PortConstraints.FixedSide);
			model.AddGraphProperty(model.NodeGraph(node), GraphProperties.NonFreePorts);
		}
	}

	/// <summary>Puts the port and its dummy in ELK's <c>dummyNodeMap</c>.</summary>
	private void PutDummy(RrkModel model, int port, int dummyNode)
	{
		model.SetPortDummy(port, dummyNode);
		_mapPorts = RrkScratch.GrowInts(_mapPorts, _mapCount + 1);
		_mapPorts[_mapCount] = port;
		_mapCount++;
	}

	/// <summary>Puts a segment of the original edge in ELK's <c>CROSS_HIERARCHY_MAP</c>.</summary>
	private static void Put(RrkModel model, int origEdge, int segment, int graph, PortType type)
	{
		var segments = model.Segments(origEdge);
		if (segments < 0)
		{
			segments = model.Lists.Create();
			model.SetSegments(origEdge, segments);
		}

		model.Lists.Add(segments, segment);
		model.SetSegment(segment, graph, type);
	}

	/// <summary>A new <c>ExternalPort</c> of one original edge.</summary>
	private int AddExternalPort(RrkModel model, int origEdge, int newEdge, int dummyNode, int dummyPort, PortType type, bool exported)
	{
		var externalPort = _externalPortCount;
		if (externalPort == _newEdge.Length)
		{
			_origEdges = RrkScratch.GrowInts(_origEdges, externalPort + 1);
			_newEdge = RrkScratch.GrowInts(_newEdge, externalPort + 1);
			_dummyNode = RrkScratch.GrowInts(_dummyNode, externalPort + 1);
			_dummyPort = RrkScratch.GrowInts(_dummyPort, externalPort + 1);
			_type = RrkScratch.GrowInts(_type, externalPort + 1);
			_exported = RrkScratch.GrowBools(_exported, externalPort + 1);
		}

		_origEdges[externalPort] = model.Lists.Create();
		model.Lists.Add(_origEdges[externalPort], origEdge);
		_newEdge[externalPort] = newEdge;
		_dummyNode[externalPort] = dummyNode;
		_dummyPort[externalPort] = dummyPort;
		_type[externalPort] = (int)type;
		_exported[externalPort] = exported;
		_externalPortCount = externalPort + 1;
		return externalPort;
	}
}
