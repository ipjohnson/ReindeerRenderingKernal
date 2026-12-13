// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>compound.CompoundGraphPostprocessor</c>: joins the segments <see cref="CompoundGraphPreprocessor"/> cut each
/// edge across a container's border into back into the original edge. The edge runs from the first segment's source to
/// the last segment's target, ports an external port dummy stands for replaced by the dummy's port, with the bend points
/// of every segment in the coordinates of the graph that holds the edge, a bend point at a segment's start where the
/// route turns there, the target's offset when its graph is another, and its labels back.
/// </summary>
/// <remarks>
/// Mermaid reads no junction points, which the model does not hold, so <c>clearJunctionPoints</c> and
/// <c>copyJunctionPoints</c> are left out. ELK iterates the original edges and the segments' edges as hash sets in loops
/// whose result does not depend on their order, so this iterates them by id.
/// </remarks>
internal sealed class CompoundGraphPostprocessor
{
	private readonly CompoundGraphPreprocessor _segments;

	public CompoundGraphPostprocessor(CompoundGraphPreprocessor segments)
	{
		_segments = segments;
	}

	public void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var addUnnecessaryBendpoints = model.UnnecessaryBendpoints(graph);
		var edgeCount = model.EdgeCount;
		for (var origEdge = 0; origEdge < edgeCount; origEdge++)
		{
			if (model.Segments(origEdge) < 0)
				continue;
			var count = _segments.SortedSegments(model, origEdge, graph);
			var sourcePort = ActualSource(model, _segments.Sorted(0));
			var targetPort = ActualTarget(model, _segments.Sorted(count - 1));
			var referenceNode = model.PortNode(sourcePort);
			var referenceGraph = model.IsDescendant(model.PortNode(targetPort), referenceNode)
				? model.NestedGraph(referenceNode)
				: model.NodeGraph(referenceNode);

			var bendPoints = model.BendPoints(origEdge);
			lists.Clear(bendPoints);
			var hasLastPoint = false;
			var lastX = 0.0;
			var lastY = 0.0;
			for (var i = 0; i < count; i++)
			{
				var ledge = _segments.Sorted(i);
				var segmentGraph = model.SegmentGraph(ledge);
				var offsetX = LGraphUtil.ChangeCoordSystemX(model, 0.0, segmentGraph, referenceGraph);
				var offsetY = LGraphUtil.ChangeCoordSystemY(model, 0.0, segmentGraph, referenceGraph);
				var ledgeBends = model.BendPoints(ledge);
				var bendCount = lists.Count(ledgeBends);
				var sourceX = model.AbsoluteAnchorX(model.Source(ledge)) + offsetX;
				var sourceY = model.AbsoluteAnchorY(model.Source(ledge)) + offsetY;
				var targetX = model.AbsoluteAnchorX(model.Target(ledge)) + offsetX;
				var targetY = model.AbsoluteAnchorY(model.Target(ledge)) + offsetY;

				if (hasLastPoint)
				{
					var nextX = targetX;
					var nextY = targetY;
					if (bendCount > 0)
					{
						var first = lists.Get(ledgeBends, 0);
						nextX = model.PointX[first] + offsetX;
						nextY = model.PointY[first] + offsetY;
					}

					var xDiffEnough = JavaMath.Abs(lastX - nextX) > OrthogonalRoutingGenerator.Tolerance;
					var yDiffEnough = JavaMath.Abs(lastY - nextY) > OrthogonalRoutingGenerator.Tolerance;
					if ((!addUnnecessaryBendpoints && xDiffEnough && yDiffEnough)
						|| (addUnnecessaryBendpoints && (xDiffEnough || yDiffEnough)))
						lists.Add(bendPoints, model.AddPoint(sourceX, sourceY));
				}

				for (var b = 0; b < bendCount; b++)
				{
					var bend = lists.Get(ledgeBends, b);
					var x = model.PointX[bend] + offsetX;
					var y = model.PointY[bend] + offsetY;
					lists.Add(bendPoints, model.AddPoint(x, y));
				}

				hasLastPoint = true;
				if (bendCount == 0)
				{
					lastX = sourceX;
					lastY = sourceY;
				}
				else
				{
					var last = lists.Get(ledgeBends, bendCount - 1);
					lastX = model.PointX[last] + offsetX;
					lastY = model.PointY[last] + offsetY;
				}

				if (ActualTarget(model, ledge) == targetPort)
				{
					var targetGraph = model.NodeGraph(model.PortNode(targetPort));
					if (targetGraph != segmentGraph)
					{
						offsetX = LGraphUtil.ChangeCoordSystemX(model, 0.0, targetGraph, referenceGraph);
						offsetY = LGraphUtil.ChangeCoordSystemY(model, 0.0, targetGraph, referenceGraph);
					}

					model.SetTargetOffset(origEdge, offsetX, offsetY);
				}

				CopyLabelsBack(model, ledge, origEdge, referenceGraph);
			}

			model.SetSource(origEdge, sourcePort);
			model.SetTarget(origEdge, targetPort);
		}

		for (var edge = 0; edge < model.EdgeCount; edge++)
		{
			if (model.SegmentGraph(edge) < 0)
				continue;
			model.SetSource(edge, -1);
			model.SetTarget(edge, -1);
		}
	}

	/// <summary><c>CrossHierarchyEdge.getActualSource</c>: the port an external port dummy at the segment's source stands for, or the source.</summary>
	private static int ActualSource(RrkModel model, int ledge)
	{
		var source = model.Source(ledge);
		var node = model.PortNode(source);
		return model.TypeOf(node) == NodeType.ExternalPort ? model.OriginPort(node) : source;
	}

	private static int ActualTarget(RrkModel model, int ledge)
	{
		var target = model.Target(ledge);
		var node = model.PortNode(target);
		return model.TypeOf(node) == NodeType.ExternalPort ? model.OriginPort(node) : target;
	}

	/// <summary>
	/// <c>copyLabelsBack</c>: moves each label the original edge gave the segment back to it, in the coordinates of the
	/// reference graph.
	/// </summary>
	private static void CopyLabelsBack(RrkModel model, int hierarchySegment, int origEdge, int referenceGraph)
	{
		var lists = model.Lists;
		var labels = model.EdgeLabels(hierarchySegment);
		var i = 0;
		while (i < lists.Count(labels))
		{
			var label = lists.Get(labels, i);
			if (model.OriginalLabelEdge(label) != origEdge)
			{
				i++;
				continue;
			}

			var segmentGraph = model.NodeGraph(model.PortNode(model.Source(hierarchySegment)));
			model.LabelX[label] = LGraphUtil.ChangeCoordSystemX(model, model.LabelX[label], segmentGraph, referenceGraph);
			model.LabelY[label] = LGraphUtil.ChangeCoordSystemY(model, model.LabelY[label], segmentGraph, referenceGraph);
			lists.RemoveAt(labels, i);
			lists.Add(model.EdgeLabels(origEdge), label);
		}
	}
}
