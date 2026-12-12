// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>p5edges.orthogonal.HyperEdgeCycleDetector</c>: finds the dependencies between segments whose removal or
/// reversal leaves no cycle, by Eades, Lin and Smyth's linear ordering of the segments. It marks sinks and sources as
/// it peels them off, and where neither is left takes a segment of the greatest outflow, drawn from the graph's random
/// source when there are several. A dependency that points from a higher mark to a lower one is in the result.
/// </summary>
/// <remarks>
/// ELK keeps the segments still to mark in a <c>TreeSet</c> ordered by their marks, which <c>initialize</c> sets to
/// -1, -2 and so on in list order, so the set iterates the list backwards, and <c>remove</c> finds a segment by its
/// mark at the time of the call. A segment can be queued as a sink or source twice and marked twice. Then its second
/// removal looks for its new mark, which takes out the segment that still holds that mark from
/// <c>initialize</c>, if one does. This class keeps the set as a flag per place in the list and removes by mark the same
/// way.
/// </remarks>
internal sealed class HyperEdgeCycleDetector
{
	private const int FirstLength = 16;

	private bool[] _unprocessed = new bool[FirstLength];
	private int _unprocessedCount;
	private int _sources;
	private int _sourcesHead;
	private int _sinks;
	private int _sinksHead;
	private int _maxSegments;
	private int _choices;

	/// <summary>The number of draws from the random source with more than one segment to choose from, which a test reads.</summary>
	public int Choices => _choices;

	/// <summary>Sets <see cref="Choices"/> to 0.</summary>
	public void ResetChoices() => _choices = 0;

	/// <summary>
	/// The dependencies of the segments of the list <paramref name="segmentList"/> whose reversal or removal leaves no
	/// cycle, among the critical ones only when <paramref name="criticalOnly"/>, as a new list of
	/// <see cref="HyperEdgeSegments.Lists"/>, as <c>detectCycles</c>.
	/// </summary>
	public int DetectCycles(HyperEdgeSegments segments, int segmentList, bool criticalOnly, JavaRandom random)
	{
		var lists = segments.Lists;
		var result = lists.Create();
		_sources = lists.Create();
		_sourcesHead = 0;
		_sinks = lists.Create();
		_sinksHead = 0;
		_maxSegments = lists.Create();

		Initialize(segments, segmentList, criticalOnly);
		ComputeLinearOrderingMarks(segments, segmentList, criticalOnly, random);

		var count = lists.Count(segmentList);
		for (var i = 0; i < count; i++)
		{
			var source = lists.Get(segmentList, i);
			var outgoing = segments.OutgoingDependencies(source);
			for (var d = 0; d < lists.Count(outgoing); d++)
			{
				var dependency = lists.Get(outgoing, d);
				if ((!criticalOnly || segments.IsCritical(dependency)) && segments.Mark(source) > segments.Mark(segments.DependencyTarget(dependency)))
					lists.Add(result, dependency);
			}
		}

		return result;
	}

	/// <summary>
	/// Marks the segments -1, -2 and so on, sums the weights of their dependencies, and queues those without outgoing
	/// weight as sinks and the others without incoming weight as sources, as <c>initialize</c>.
	/// </summary>
	private void Initialize(HyperEdgeSegments segments, int segmentList, bool criticalOnly)
	{
		var lists = segments.Lists;
		var nextMark = -1;
		var count = lists.Count(segmentList);
		for (var i = 0; i < count; i++)
		{
			var segment = lists.Get(segmentList, i);
			segments.SetMark(segment, nextMark);
			nextMark--;

			var criticalInWeight = 0;
			var allInWeight = 0;
			var incoming = segments.IncomingDependencies(segment);
			for (var d = 0; d < lists.Count(incoming); d++)
			{
				var dependency = lists.Get(incoming, d);
				allInWeight += segments.DependencyWeight(dependency);
				if (segments.IsCritical(dependency))
					criticalInWeight += segments.DependencyWeight(dependency);
			}

			var criticalOutWeight = 0;
			var allOutWeight = 0;
			var outgoing = segments.OutgoingDependencies(segment);
			for (var d = 0; d < lists.Count(outgoing); d++)
			{
				var dependency = lists.Get(outgoing, d);
				allOutWeight += segments.DependencyWeight(dependency);
				if (segments.IsCritical(dependency))
					criticalOutWeight += segments.DependencyWeight(dependency);
			}

			var inWeight = criticalOnly ? criticalInWeight : allInWeight;
			var outWeight = criticalOnly ? criticalOutWeight : allOutWeight;
			segments.SetInWeight(segment, inWeight);
			segments.SetCriticalInWeight(segment, criticalInWeight);
			segments.SetOutWeight(segment, outWeight);
			segments.SetCriticalOutWeight(segment, criticalOutWeight);

			if (outWeight == 0)
				lists.Add(_sinks, segment);
			else if (inWeight == 0)
				lists.Add(_sources, segment);
		}
	}

	/// <summary>
	/// Gives every segment a mark of a linear ordering, sinks above sources, as <c>computeLinearOrderingMarks</c>.
	/// </summary>
	private void ComputeLinearOrderingMarks(HyperEdgeSegments segments, int segmentList, bool criticalOnly, JavaRandom random)
	{
		var lists = segments.Lists;
		var count = lists.Count(segmentList);
		_unprocessed = RrkScratch.GrowBools(_unprocessed, count);
		for (var i = 0; i < count; i++)
			_unprocessed[i] = true;
		_unprocessedCount = count;

		var markBase = count;
		var nextSinkMark = markBase - 1;
		var nextSourceMark = markBase + 1;
		while (_unprocessedCount > 0)
		{
			while (_sinksHead < lists.Count(_sinks))
			{
				var sink = lists.Get(_sinks, _sinksHead);
				_sinksHead++;
				Remove(segments, sink, count);
				segments.SetMark(sink, nextSinkMark);
				nextSinkMark--;
				UpdateNeighbors(segments, sink, criticalOnly);
			}

			while (_sourcesHead < lists.Count(_sources))
			{
				var source = lists.Get(_sources, _sourcesHead);
				_sourcesHead++;
				Remove(segments, source, count);
				segments.SetMark(source, nextSourceMark);
				nextSourceMark++;
				UpdateNeighbors(segments, source, criticalOnly);
			}

			var maxOutflow = int.MinValue;
			for (var i = count - 1; i >= 0; i--)
			{
				if (!_unprocessed[i])
					continue;
				var segment = lists.Get(segmentList, i);
				if (!criticalOnly && segments.CriticalOutWeight(segment) > 0 && segments.CriticalInWeight(segment) <= 0)
				{
					lists.Clear(_maxSegments);
					lists.Add(_maxSegments, segment);
					break;
				}

				var outflow = segments.OutWeight(segment) - segments.InWeight(segment);
				if (outflow >= maxOutflow)
				{
					if (outflow > maxOutflow)
					{
						lists.Clear(_maxSegments);
						maxOutflow = outflow;
					}

					lists.Add(_maxSegments, segment);
				}
			}

			var choices = lists.Count(_maxSegments);
			if (choices > 0)
			{
				if (choices > 1)
					_choices++;
				var maxNode = lists.Get(_maxSegments, random.NextIntBounded(choices));
				Remove(segments, maxNode, count);
				segments.SetMark(maxNode, nextSourceMark);
				nextSourceMark++;
				UpdateNeighbors(segments, maxNode, criticalOnly);
				lists.Clear(_maxSegments);
			}
		}

		var shiftBase = count + 1;
		for (var i = 0; i < count; i++)
		{
			var node = lists.Get(segmentList, i);
			if (segments.Mark(node) < markBase)
				segments.SetMark(node, segments.Mark(node) + shiftBase);
		}
	}

	/// <summary>Takes out of the set the segment that holds the segment's current mark from <see cref="Initialize"/>, if one does.</summary>
	private void Remove(HyperEdgeSegments segments, int segment, int count)
	{
		var mark = segments.Mark(segment);
		if (mark >= 0 || mark < -count)
			return;
		var place = -mark - 1;
		if (!_unprocessed[place])
			return;
		_unprocessed[place] = false;
		_unprocessedCount--;
	}

	/// <summary>
	/// Takes the node's weight off its unmarked neighbours as if it were gone, and queues those that become sources or
	/// sinks, as <c>updateNeighbors</c>.
	/// </summary>
	private void UpdateNeighbors(HyperEdgeSegments segments, int node, bool criticalOnly)
	{
		var lists = segments.Lists;
		var outgoing = segments.OutgoingDependencies(node);
		for (var d = 0; d < lists.Count(outgoing); d++)
		{
			var dependency = lists.Get(outgoing, d);
			if (criticalOnly && !segments.IsCritical(dependency))
				continue;
			var target = segments.DependencyTarget(dependency);
			var weight = segments.DependencyWeight(dependency);
			if (segments.Mark(target) < 0 && weight > 0)
			{
				segments.SetInWeight(target, segments.InWeight(target) - weight);
				if (segments.IsCritical(dependency))
					segments.SetCriticalInWeight(target, segments.CriticalInWeight(target) - weight);
				if (segments.InWeight(target) <= 0 && segments.OutWeight(target) > 0)
					lists.Add(_sources, target);
			}
		}

		var incoming = segments.IncomingDependencies(node);
		for (var d = 0; d < lists.Count(incoming); d++)
		{
			var dependency = lists.Get(incoming, d);
			if (criticalOnly && !segments.IsCritical(dependency))
				continue;
			var source = segments.DependencySource(dependency);
			var weight = segments.DependencyWeight(dependency);
			if (segments.Mark(source) < 0 && weight > 0)
			{
				segments.SetOutWeight(source, segments.OutWeight(source) - weight);
				if (segments.IsCritical(dependency))
					segments.SetCriticalOutWeight(source, segments.CriticalOutWeight(source) - weight);
				if (segments.OutWeight(source) <= 0 && segments.InWeight(source) > 0)
					lists.Add(_sinks, source);
			}
		}
	}
}
