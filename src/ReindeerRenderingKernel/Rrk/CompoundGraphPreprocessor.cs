// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// The graph properties ELK's <c>CompoundGraphPreprocessor</c> leaves on the graphs of a run, which
/// <see cref="GraphConfigurator"/> reads after it. ELK cuts each edge between nodes of different graphs into one segment
/// per graph it passes, joined by external port dummies. A graph that gets a dummy gets <c>EXTERNAL_PORTS</c>, and the
/// graph of its container <c>NON_FREE_PORTS</c>, because the container's ports get fixed sides. Each label of the edge
/// moves to a segment, whose graph gets both <c>END_LABELS</c> and <c>CENTER_LABELS</c>, as ELK adds them.
/// </summary>
/// <remarks>
/// This follows <c>transformHierarchyEdges</c>, <c>processInnerHierarchicalEdgeSegments</c>,
/// <c>processOuterHierarchicalEdgeSegments</c>, <c>moveLabelsAndRemoveOriginalEdges</c> with
/// <c>CrossHierarchyEdgeComparator</c> and <c>getShallowestEdgeSegment</c>, and
/// <c>setSidesOfPortsToSidesOfDummyNodes</c>, for the graphs they mark alone. The dummies, the segments and the moves
/// themselves are not built yet, and the model keeps each edge as the import made it. Mermaid sets no
/// <c>insideSelfLoops.activate</c>, so <c>processInsideSelfLoops</c> marks nothing.
/// </remarks>
internal sealed class CompoundGraphPreprocessor
{
	private int[] _segmentGraph = new int[16];
	private int _segments;

	/// <summary>Marks the graphs of the run whose top-level graph is <paramref name="graph"/>.</summary>
	public void Process(RrkModel model, int graph)
	{
		for (var edge = 0; edge < model.EdgeCount; edge++)
		{
			var source = model.PortNode(model.Source(edge));
			var target = model.PortNode(model.Target(edge));
			if (source < 0 || target < 0 || model.NodeGraph(source) == model.NodeGraph(target))
				continue;

			_segments = 0;
			OutputSegments(model, source, target);
			var firstInput = _segments;
			InputSegments(model, source, target);
			Reverse(firstInput, _segments - 1);
			if (_segments > 0)
				MoveLabels(model, edge, firstInput);
		}
	}

	/// <summary>
	/// The segments from the source up, deepest first, as <c>CrossHierarchyEdgeComparator</c> sorts the type
	/// <c>OUTPUT</c>: one in each graph the edge leaves through its container, then the one that reaches the target's
	/// graph or a sibling container of the target's.
	/// </summary>
	private void OutputSegments(RrkModel model, int source, int target)
	{
		var graph = model.NodeGraph(source);
		var parent = model.ParentNode(graph);
		if (parent < 0 || model.IsDescendant(target, parent))
			return;
		IntroduceSegment(model, graph);
		if (target == parent)
			return;
		graph = model.NodeGraph(parent);
		while (true)
		{
			if (model.NodeGraph(target) == graph)
			{
				AddSegment(graph);
				return;
			}

			parent = model.ParentNode(graph);
			if (parent < 0 || model.IsDescendant(target, parent))
			{
				AddSegment(graph);
				return;
			}

			IntroduceSegment(model, graph);
			if (target == parent)
				return;
			graph = model.NodeGraph(parent);
		}
	}

	/// <summary>
	/// The segments from the target up, deepest first: one in each graph the edge enters through its container, and the
	/// one in the source's graph. Where the source is in a sibling container, the output's last segment joins them.
	/// </summary>
	private void InputSegments(RrkModel model, int source, int target)
	{
		var graph = model.NodeGraph(target);
		var parent = model.ParentNode(graph);
		if (parent < 0 || model.IsDescendant(source, parent))
			return;
		IntroduceSegment(model, graph);
		if (source == parent)
			return;
		graph = model.NodeGraph(parent);
		while (true)
		{
			if (model.NodeGraph(source) == graph)
			{
				AddSegment(graph);
				return;
			}

			parent = model.ParentNode(graph);
			if (parent < 0 || model.IsDescendant(source, parent))
				return;
			IntroduceSegment(model, graph);
			if (source == parent)
				return;
			graph = model.NodeGraph(parent);
		}
	}

	/// <summary>A segment that <c>introduceHierarchicalEdgeSegment</c> makes, with an external port dummy in the graph.</summary>
	private void IntroduceSegment(RrkModel model, int graph)
	{
		model.AddGraphProperty(graph, GraphProperties.ExternalPorts);
		model.AddGraphProperty(model.NodeGraph(model.ParentNode(graph)), GraphProperties.NonFreePorts);
		AddSegment(graph);
	}

	private void AddSegment(int graph)
	{
		if (_segments == _segmentGraph.Length)
			_segmentGraph = RrkScratch.GrowInts(_segmentGraph, _segments + 1);
		_segmentGraph[_segments] = graph;
		_segments++;
	}

	private void Reverse(int from, int to)
	{
		var low = from;
		var high = to;
		while (low < high)
		{
			var swap = _segmentGraph[low];
			_segmentGraph[low] = _segmentGraph[high];
			_segmentGraph[high] = swap;
			low++;
			high--;
		}
	}

	/// <summary>
	/// Marks the graph of the segment each label moves to, as <c>moveLabelsAndRemoveOriginalEdges</c>: the last segment
	/// for a head label, the first for a tail label, and the shallowest for a centre label.
	/// </summary>
	private void MoveLabels(RrkModel model, int edge, int firstInput)
	{
		var labels = model.EdgeLabels(edge);
		for (var i = 0; i < model.Lists.Count(labels); i++)
		{
			var placement = model.LabelPlacement(model.Lists.Get(labels, i));
			var index = placement switch
			{
				EdgeLabelPlacement.Head => _segments - 1,
				EdgeLabelPlacement.Tail => 0,
				_ => ShallowestEdgeSegment(firstInput),
			};
			model.AddGraphProperty(_segmentGraph[index], GraphProperties.EndLabels);
			model.AddGraphProperty(_segmentGraph[index], GraphProperties.CenterLabels);
		}
	}

	/// <summary><c>getShallowestEdgeSegment</c>: the one before the first input segment, or the last segment.</summary>
	private int ShallowestEdgeSegment(int firstInput)
	{
		if (firstInput < _segments)
			return firstInput == 0 ? 0 : firstInput - 1;
		return _segments - 1;
	}
}
