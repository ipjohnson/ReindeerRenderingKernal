// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>p5edges.orthogonal.HyperEdgeSegmentSplitter</c>: breaks the cycles of critical dependencies by splitting a
/// segment of each into two, joined by a horizontal segment in a free area between the coordinates of all segments,
/// the one that causes the fewest crossings and dependencies, and the largest of those.
/// </summary>
/// <remarks>
/// ELK's <c>FreeArea</c>s are a list of start, end and size, and its <c>AreaRating</c> the two counts of
/// <see cref="RateArea"/>. Its <c>LinkedHashSet</c> of the segments to split is a list with a flag per segment.
/// </remarks>
internal sealed class HyperEdgeSegmentSplitter
{
	private const int FirstLength = 16;

	private readonly RrkScratch _scratch;
	private readonly OrthogonalRoutingGenerator _routingGenerator;
	private HyperEdgeSegments _segments;

	private double[] _areaStart = new double[FirstLength];
	private double[] _areaEnd = new double[FirstLength];
	private double[] _areaSize = new double[FirstLength];
	private int _areaCount;

	private double[] _coordinates = new double[FirstLength];
	private int[] _order = new int[FirstLength];
	private bool[] _toSplit = new bool[FirstLength];

	private int _ratingDependencies;
	private int _ratingCrossings;

	public HyperEdgeSegmentSplitter(RrkScratch scratch, OrthogonalRoutingGenerator routingGenerator)
	{
		_scratch = scratch;
		_routingGenerator = routingGenerator;
		_segments = routingGenerator.Segments;
	}

	/// <summary>
	/// Splits a segment of each dependency of the list <paramref name="dependencies"/>, adding the new segments to the
	/// list <paramref name="segmentList"/>, the shortest segment first, as <c>splitSegments</c>.
	/// </summary>
	public void SplitSegments(HyperEdgeSegments segments, int dependencies, int segmentList, double criticalConflictThreshold)
	{
		_segments = segments;
		var lists = segments.Lists;
		if (lists.Count(dependencies) == 0)
			return;

		FindFreeAreas(segmentList, criticalConflictThreshold);
		var toSplit = DecideWhichSegmentsToSplit(dependencies);
		_scratch.SortList(lists, toSplit, CompareLengths);
		for (var i = 0; i < lists.Count(toSplit); i++)
			Split(lists.Get(toSplit, i), segmentList, criticalConflictThreshold);
		for (var i = 0; i < lists.Count(toSplit); i++)
			_toSplit[lists.Get(toSplit, i)] = false;
	}

	private int CompareLengths(int left, int right) => JavaMath.Compare(_segments.Length(left), _segments.Length(right));

	private int CompareCoordinates(int left, int right) => JavaMath.Compare(_coordinates[left], _coordinates[right]);

	/// <summary>
	/// The areas between two neighbouring coordinates of all segments, incoming ones first, that are at least twice the
	/// threshold wide, less the threshold at each end, in rising order, as <c>findFreeAreas</c>.
	/// </summary>
	private void FindFreeAreas(int segmentList, double criticalConflictThreshold)
	{
		var segments = _segments;
		var lists = segments.Lists;
		_areaCount = 0;
		var count = 0;
		for (var pass = 0; pass < 2; pass++)
		{
			for (var s = 0; s < lists.Count(segmentList); s++)
			{
				var segment = lists.Get(segmentList, s);
				var coordinates = pass == 0 ? segments.IncomingCoordinates(segment) : segments.OutgoingCoordinates(segment);
				for (var c = 0; c < lists.Count(coordinates); c++)
				{
					_coordinates = RrkScratch.GrowDoubles(_coordinates, count + 1);
					_order = RrkScratch.GrowInts(_order, count + 1);
					_coordinates[count] = segments.ValueAt(coordinates, c);
					_order[count] = count;
					count++;
				}
			}
		}

		_scratch.Sort(_order.AsSpan(0, count), CompareCoordinates);
		for (var i = 1; i < count; i++)
		{
			var previous = _coordinates[_order[i - 1]];
			var current = _coordinates[_order[i]];
			if (current - previous >= 2 * criticalConflictThreshold)
				InsertArea(_areaCount, previous + criticalConflictThreshold, current - criticalConflictThreshold);
		}
	}

	/// <summary>
	/// The segments whose split breaks the cycles of the dependencies, as <c>decideWhichSegmentsToSplit</c>: the source
	/// of each dependency whose segments are not chosen yet, or its target where only the source joins more than two
	/// ports, each remembering the other as the one that caused its split.
	/// </summary>
	private int DecideWhichSegmentsToSplit(int dependencies)
	{
		var segments = _segments;
		var lists = segments.Lists;
		var toSplit = lists.Create();
		_toSplit = RrkScratch.GrowBools(_toSplit, segments.SegmentCount);
		for (var d = 0; d < lists.Count(dependencies); d++)
		{
			var dependency = lists.Get(dependencies, d);
			var sourceSegment = segments.DependencySource(dependency);
			var targetSegment = segments.DependencyTarget(dependency);
			if (_toSplit[sourceSegment] || _toSplit[targetSegment])
				continue;

			var segmentToSplit = sourceSegment;
			var segmentCausingSplit = targetSegment;
			if (segments.RepresentsHyperedge(sourceSegment) && !segments.RepresentsHyperedge(targetSegment))
			{
				segmentToSplit = targetSegment;
				segmentCausingSplit = sourceSegment;
			}

			lists.Add(toSplit, segmentToSplit);
			_toSplit[segmentToSplit] = true;
			segments.SetSplitBy(segmentToSplit, segmentCausingSplit);
		}

		return toSplit;
	}

	/// <summary>Splits the segment at the best place, adds its partner to the list and makes their dependencies, as <c>split</c>.</summary>
	private void Split(int segment, int segmentList, double criticalConflictThreshold)
	{
		var splitPosition = ComputePositionToSplitAndUpdateFreeAreas(segment, criticalConflictThreshold);
		_segments.Lists.Add(segmentList, _segments.SplitAt(segment, splitPosition));
		UpdateDependencies(segment, segmentList);
	}

	/// <summary>
	/// Puts the segment's split cause between it and its partner, and makes the dependencies of both with every other
	/// segment, as <c>updateDependencies</c>.
	/// </summary>
	private void UpdateDependencies(int segment, int segmentList)
	{
		var segments = _segments;
		var lists = segments.Lists;
		var splitCausingSegment = segments.SplitBy(segment);
		var splitPartner = segments.SplitPartner(segment);
		segments.CreateCritical(segment, splitCausingSegment);
		segments.CreateCritical(splitCausingSegment, splitPartner);
		for (var i = 0; i < lists.Count(segmentList); i++)
		{
			var otherSegment = lists.Get(segmentList, i);
			if (otherSegment != splitCausingSegment && otherSegment != segment && otherSegment != splitPartner)
			{
				_routingGenerator.CreateDependencyIfNecessary(otherSegment, segment);
				_routingGenerator.CreateDependencyIfNecessary(otherSegment, splitPartner);
			}
		}
	}

	/// <summary>
	/// The centre of the best free area within the segment's reach, which it uses up, or the segment's own centre when
	/// there is none, as <c>computePositionToSplitAndUpdateFreeAreas</c>.
	/// </summary>
	private double ComputePositionToSplitAndUpdateFreeAreas(int segment, double criticalConflictThreshold)
	{
		var segments = _segments;
		var firstPossibleAreaIndex = -1;
		var lastPossibleAreaIndex = -1;
		for (var i = 0; i < _areaCount; i++)
		{
			if (_areaStart[i] > segments.EndCoordinate(segment))
				break;
			if (_areaEnd[i] >= segments.StartCoordinate(segment))
			{
				if (firstPossibleAreaIndex < 0)
					firstPossibleAreaIndex = i;
				lastPossibleAreaIndex = i;
			}
		}

		var splitPosition = Center(segments.StartCoordinate(segment), segments.EndCoordinate(segment));
		if (firstPossibleAreaIndex >= 0)
		{
			var bestAreaIndex = ChooseBestAreaIndex(segment, firstPossibleAreaIndex, lastPossibleAreaIndex);
			splitPosition = Center(_areaStart[bestAreaIndex], _areaEnd[bestAreaIndex]);
			UseArea(bestAreaIndex, criticalConflictThreshold);
		}

		return splitPosition;
	}

	/// <summary>The best area from <paramref name="fromIndex"/> to <paramref name="toIndex"/>, both included, as <c>chooseBestAreaIndex</c>.</summary>
	private int ChooseBestAreaIndex(int segment, int fromIndex, int toIndex)
	{
		var bestAreaIndex = fromIndex;
		if (fromIndex < toIndex)
		{
			var splitSegment = _segments.SimulateSplit(segment);
			var splitPartner = _segments.SplitPartner(splitSegment);
			RateArea(segment, splitSegment, splitPartner, bestAreaIndex);
			var bestDependencies = _ratingDependencies;
			var bestCrossings = _ratingCrossings;
			for (var i = fromIndex + 1; i <= toIndex; i++)
			{
				RateArea(segment, splitSegment, splitPartner, i);
				if (IsBetter(i, bestAreaIndex, bestDependencies, bestCrossings))
				{
					bestAreaIndex = i;
					bestDependencies = _ratingDependencies;
					bestCrossings = _ratingCrossings;
				}
			}
		}

		return bestAreaIndex;
	}

	/// <summary>
	/// Counts in <c>_ratingDependencies</c> and <c>_ratingCrossings</c> what joining the simulated halves through the
	/// area's centre would give, as <c>rateArea</c>. The halves keep the extents <see cref="HyperEdgeSegments.SimulateSplit"/>
	/// gave them, as in ELK.
	/// </summary>
	private void RateArea(int segment, int splitSegment, int splitPartner, int area)
	{
		var segments = _segments;
		var lists = segments.Lists;
		var areaCentre = Center(_areaStart[area], _areaEnd[area]);
		lists.Clear(segments.OutgoingCoordinates(splitSegment));
		segments.AddValue(segments.OutgoingCoordinates(splitSegment), areaCentre);
		lists.Clear(segments.IncomingCoordinates(splitPartner));
		segments.AddValue(segments.IncomingCoordinates(splitPartner), areaCentre);

		_ratingDependencies = 0;
		_ratingCrossings = 0;
		var incoming = segments.IncomingDependencies(segment);
		for (var d = 0; d < lists.Count(incoming); d++)
		{
			var otherSegment = segments.DependencySource(lists.Get(incoming, d));
			UpdateConsideringBothOrderings(splitSegment, otherSegment);
			UpdateConsideringBothOrderings(splitPartner, otherSegment);
		}

		var outgoing = segments.OutgoingDependencies(segment);
		for (var d = 0; d < lists.Count(outgoing); d++)
		{
			var otherSegment = segments.DependencyTarget(lists.Get(outgoing, d));
			UpdateConsideringBothOrderings(splitSegment, otherSegment);
			UpdateConsideringBothOrderings(splitPartner, otherSegment);
		}

		_ratingDependencies += 2;
		_ratingCrossings += CountCrossingsForSingleOrdering(splitSegment, segments.SplitBy(segment));
		_ratingCrossings += CountCrossingsForSingleOrdering(segments.SplitBy(segment), splitPartner);
	}

	/// <summary>Adds the dependencies and crossings the better order of the two segments would give, as <c>updateConsideringBothOrderings</c>.</summary>
	private void UpdateConsideringBothOrderings(int s1, int s2)
	{
		var crossingsS1LeftOfS2 = CountCrossingsForSingleOrdering(s1, s2);
		var crossingsS2LeftOfS1 = CountCrossingsForSingleOrdering(s2, s1);
		if (crossingsS1LeftOfS2 == crossingsS2LeftOfS1)
		{
			if (crossingsS1LeftOfS2 > 0)
			{
				_ratingDependencies += 2;
				_ratingCrossings += crossingsS1LeftOfS2;
			}
		}
		else
		{
			_ratingDependencies += 1;
			_ratingCrossings += JavaMath.MinInt(crossingsS1LeftOfS2, crossingsS2LeftOfS1);
		}
	}

	/// <summary>The crossings of a left and a right segment, as <c>countCrossingsForSingleOrdering</c>.</summary>
	private int CountCrossingsForSingleOrdering(int left, int right)
	{
		var segments = _segments;
		return OrthogonalRoutingGenerator.CountCrossings(segments, segments.OutgoingCoordinates(left), segments.StartCoordinate(right), segments.EndCoordinate(right))
			+ OrthogonalRoutingGenerator.CountCrossings(segments, segments.IncomingCoordinates(right), segments.StartCoordinate(left), segments.EndCoordinate(left));
	}

	/// <summary>Whether the rating of <c>_ratingCrossings</c> and <c>_ratingDependencies</c> for the area beats the best's, as <c>isBetter</c>.</summary>
	private bool IsBetter(int area, int bestArea, int bestDependencies, int bestCrossings)
	{
		if (_ratingCrossings < bestCrossings)
			return true;
		if (_ratingCrossings == bestCrossings)
		{
			if (_ratingDependencies < bestDependencies)
				return true;
			if (_ratingDependencies == bestDependencies && _areaSize[area] > _areaSize[bestArea])
				return true;
		}

		return false;
	}

	/// <summary>Takes out the used area and puts back the parts beside its centre that are still wide enough, as <c>useArea</c>.</summary>
	private void UseArea(int usedAreaIndex, double criticalConflictThreshold)
	{
		var oldStart = _areaStart[usedAreaIndex];
		var oldEnd = _areaEnd[usedAreaIndex];
		var oldSize = _areaSize[usedAreaIndex];
		RemoveArea(usedAreaIndex);
		if (oldSize / 2 >= criticalConflictThreshold)
		{
			var insertIndex = usedAreaIndex;
			var oldAreaCentre = Center(oldStart, oldEnd);
			var newEnd1 = oldAreaCentre - criticalConflictThreshold;
			if (oldStart <= oldAreaCentre - criticalConflictThreshold)
			{
				InsertArea(insertIndex, oldStart, newEnd1);
				insertIndex++;
			}

			var newStart2 = oldAreaCentre + criticalConflictThreshold;
			if (newStart2 <= oldEnd)
				InsertArea(insertIndex, newStart2, oldEnd);
		}
	}

	private void InsertArea(int index, double start, double end)
	{
		_areaStart = RrkScratch.GrowDoubles(_areaStart, _areaCount + 1);
		_areaEnd = RrkScratch.GrowDoubles(_areaEnd, _areaCount + 1);
		_areaSize = RrkScratch.GrowDoubles(_areaSize, _areaCount + 1);
		var moved = _areaCount - index;
		Array.Copy(_areaStart, index, _areaStart, index + 1, moved);
		Array.Copy(_areaEnd, index, _areaEnd, index + 1, moved);
		Array.Copy(_areaSize, index, _areaSize, index + 1, moved);
		_areaStart[index] = start;
		_areaEnd[index] = end;
		_areaSize[index] = end - start;
		_areaCount++;
	}

	private void RemoveArea(int index)
	{
		var moved = _areaCount - index - 1;
		Array.Copy(_areaStart, index + 1, _areaStart, index, moved);
		Array.Copy(_areaEnd, index + 1, _areaEnd, index, moved);
		Array.Copy(_areaSize, index + 1, _areaSize, index, moved);
		_areaCount--;
	}

	private static double Center(double p1, double p2) => (p1 + p2) / 2;
}
