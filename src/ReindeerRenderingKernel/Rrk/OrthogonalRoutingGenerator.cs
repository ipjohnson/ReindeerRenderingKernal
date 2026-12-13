// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>p5edges.orthogonal.OrthogonalRoutingGenerator</c>: routes the edges between two layers orthogonally, after
/// Sander's "Layout of Directed Hypergraphs with Orthogonal Hyperedges". Each set of joined ports is a
/// <see cref="HyperEdgeSegments"/> segment, the segments depend on each other where an order of two causes fewer
/// conflicts and crossings, cycles of critical dependencies are split and the others broken, and a topological
/// numbering gives each segment its routing slot, which the strategy of its <see cref="RoutingDirection"/> turns into
/// bend points.
/// </summary>
/// <remarks>The debug output of the dependency graph is left out, as elkjs leaves it out.</remarks>
internal sealed class OrthogonalRoutingGenerator
{
	/// <summary>Differences below this are taken as zero, ELK's <c>TOLERANCE</c>.</summary>
	public const double Tolerance = 1e-3;

	private const int FirstLength = 16;
	private const int CriticalConflictsDetected = -1;
	private const double ConflictThresholdFactor = 0.5;
	private const double CriticalConflictThresholdFactor = 0.2;
	private const int ConflictPenalty = 1;
	private const int CrossingPenalty = 16;

	/// <summary>The segments and dependencies of the last <see cref="RouteEdges"/>, which stay until the next.</summary>
	public readonly HyperEdgeSegments Segments = new HyperEdgeSegments();

	/// <summary>The cycle detector, whose count of random choices a test reads.</summary>
	public readonly HyperEdgeCycleDetector CycleDetector = new HyperEdgeCycleDetector();

	private readonly RrkScratch _scratch;
	private readonly HyperEdgeSegmentSplitter _segmentSplitter;

	private RoutingDirection _direction;
	private double _edgeSpacing;
	private double _conflictThreshold;
	private double _criticalConflictThreshold;
	private int _edgeSegments = -1;

	private int[] _portSegment = new int[FirstLength];
	private double[] _coordinates = new double[FirstLength];
	private int[] _order = new int[FirstLength];

	public OrthogonalRoutingGenerator(RrkScratch scratch)
	{
		_scratch = scratch;
		_segmentSplitter = new HyperEdgeSegmentSplitter(scratch, this);
		Array.Fill(_portSegment, -1);
	}

	/// <summary>The list of <see cref="HyperEdgeSegments.Lists"/> of the last <see cref="RouteEdges"/>'s segments, splits included.</summary>
	public int EdgeSegments => _edgeSegments;

	/// <summary>The threshold below which two horizontal segments overlap, set by each <see cref="RouteEdges"/>.</summary>
	public double CriticalConflictThreshold => _criticalConflictThreshold;

	/// <summary>Sets the direction, the space between edges and the threshold of conflicts from it, as the constructor does.</summary>
	public void Configure(RoutingDirection direction, double edgeSpacing)
	{
		_direction = direction;
		_edgeSpacing = edgeSpacing;
		_conflictThreshold = ConflictThresholdFactor * edgeSpacing;
	}

	/// <summary>
	/// Routes the edges between the layer <paramref name="sourceLayer"/> and the layer <paramref name="targetLayer"/>,
	/// either -1 where there is none, with the first routing slot at <paramref name="startPos"/>, and adds their bend
	/// points. Returns the number of routing slots, as <c>routeEdges</c>.
	/// </summary>
	public int RouteEdges(RrkModel model, int sourceLayer, int targetLayer, JavaRandom random, double startPos) =>
		RouteNodeEdges(model, sourceLayer < 0 ? -1 : model.LayerNodes(sourceLayer), targetLayer < 0 ? -1 : model.LayerNodes(targetLayer), random, startPos);

	/// <summary>
	/// <c>routeEdges</c> on the nodes of the list <paramref name="sourceNodes"/> and those of the list
	/// <paramref name="targetNodes"/>, either -1 where there are none, as <c>HierarchicalPortOrthogonalEdgeRouter</c> calls
	/// it with the nodes of external ports.
	/// </summary>
	public int RouteNodeEdges(RrkModel model, int sourceNodes, int targetNodes, JavaRandom random, double startPos)
	{
		var segments = Segments;
		var lists = segments.Lists;
		segments.Reset();
		if (_portSegment.Length < model.PortCount)
		{
			var old = _portSegment.Length;
			_portSegment = RrkScratch.GrowInts(_portSegment, model.PortCount);
			Array.Fill(_portSegment, -1, old, _portSegment.Length - old);
		}

		var edgeSegments = lists.Create();
		_edgeSegments = edgeSegments;
		CreateHyperEdgeSegments(model, sourceNodes, BaseRoutingDirectionStrategy.SourcePortSide(_direction), edgeSegments);
		CreateHyperEdgeSegments(model, targetNodes, BaseRoutingDirectionStrategy.TargetPortSide(_direction), edgeSegments);
		_criticalConflictThreshold = CriticalConflictThresholdFactor * MinimumHorizontalSegmentDistance(edgeSegments);

		var criticalDependencyCount = 0;
		for (var firstIdx = 0; firstIdx < lists.Count(edgeSegments) - 1; firstIdx++)
		{
			var firstSegment = lists.Get(edgeSegments, firstIdx);
			for (var secondIdx = firstIdx + 1; secondIdx < lists.Count(edgeSegments); secondIdx++)
				criticalDependencyCount += CreateDependencyIfNecessary(firstSegment, lists.Get(edgeSegments, secondIdx));
		}

		if (criticalDependencyCount >= 2)
			BreakCriticalCycles(edgeSegments, random);
		BreakNonCriticalCycles(CycleDetector, segments, edgeSegments, random);
		TopologicalNumbering(edgeSegments);

		var rankCount = -1;
		for (var i = 0; i < lists.Count(edgeSegments); i++)
		{
			var node = lists.Get(edgeSegments, i);
			if (JavaMath.Abs(segments.StartCoordinate(node) - segments.EndCoordinate(node)) < Tolerance)
				continue;
			rankCount = JavaMath.MaxInt(rankCount, segments.RoutingSlot(node));
			BaseRoutingDirectionStrategy.CalculateBendPoints(_direction, model, segments, node, startPos, _edgeSpacing);
		}

		for (var i = 0; i < lists.Count(edgeSegments); i++)
		{
			var ports = segments.Ports(lists.Get(edgeSegments, i));
			for (var p = 0; p < lists.Count(ports); p++)
				_portSegment[lists.Get(ports, p)] = -1;
		}

		return rankCount + 1;
	}

	/// <summary>
	/// The least distance between two neighbouring incoming coordinates or two neighbouring outgoing coordinates of the
	/// segments, or <c>Double.MAX_VALUE</c> when neither has two, as <c>minimumHorizontalSegmentDistance</c>.
	/// </summary>
	private double MinimumHorizontalSegmentDistance(int edgeSegments)
	{
		var minIncomingDistance = MinimumDifference(edgeSegments, true);
		var minOutgoingDistance = MinimumDifference(edgeSegments, false);
		return JavaMath.Min(minIncomingDistance, minOutgoingDistance);
	}

	/// <summary>The least difference between two of the distinct coordinates, sorted, as <c>minimumDifference</c>.</summary>
	private double MinimumDifference(int edgeSegments, bool incoming)
	{
		var segments = Segments;
		var lists = segments.Lists;
		var count = 0;
		for (var s = 0; s < lists.Count(edgeSegments); s++)
		{
			var segment = lists.Get(edgeSegments, s);
			var coordinates = incoming ? segments.IncomingCoordinates(segment) : segments.OutgoingCoordinates(segment);
			for (var c = 0; c < lists.Count(coordinates); c++)
			{
				_coordinates = RrkScratch.GrowDoubles(_coordinates, count + 1);
				_order = RrkScratch.GrowInts(_order, count + 1);
				_coordinates[count] = segments.ValueAt(coordinates, c);
				_order[count] = count;
				count++;
			}
		}

		_scratch.Sort(_order.AsSpan(0, count), CompareCoordinates);
		var minDifference = double.MaxValue;
		var previous = 0.0;
		var distinct = 0;
		for (var i = 0; i < count; i++)
		{
			var current = _coordinates[_order[i]];
			if (distinct > 0 && current == previous)
				continue;
			if (distinct > 0)
				minDifference = JavaMath.Min(minDifference, current - previous);
			previous = current;
			distinct++;
		}

		return minDifference;
	}

	private int CompareCoordinates(int left, int right) => JavaMath.Compare(_coordinates[left], _coordinates[right]);

	/// <summary>
	/// A segment for each port of the list's nodes on the side that has outgoing edges and no segment yet, in the order
	/// of the list and of each node's ports, as <c>createHyperEdgeSegments</c>.
	/// </summary>
	private void CreateHyperEdgeSegments(RrkModel model, int nodes, PortSide portSide, int hyperEdges)
	{
		if (nodes < 0)
			return;
		var lists = model.Lists;
		for (var n = 0; n < lists.Count(nodes); n++)
		{
			var ports = model.Ports(lists.Get(nodes, n));
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var port = lists.Get(ports, p);
				if (model.Side(port) != portSide || lists.Count(model.Outgoing(port)) == 0 || _portSegment[port] >= 0)
					continue;
				var hyperEdge = Segments.Create();
				Segments.Lists.Add(hyperEdges, hyperEdge);
				Segments.AddPortPositions(_direction, model, port, hyperEdge, _portSegment);
			}
		}
	}

	/// <summary>
	/// Makes the dependencies of two segments that the order of the two calls for, and returns how many of them are
	/// critical, as <c>createDependencyIfNecessary</c>. A straight segment takes no slot and makes none.
	/// </summary>
	public int CreateDependencyIfNecessary(int he1, int he2)
	{
		var segments = Segments;
		if (JavaMath.Abs(segments.StartCoordinate(he1) - segments.EndCoordinate(he1)) < Tolerance
			|| JavaMath.Abs(segments.StartCoordinate(he2) - segments.EndCoordinate(he2)) < Tolerance)
		{
			return 0;
		}

		var conflicts1 = CountConflicts(segments.OutgoingCoordinates(he1), segments.IncomingCoordinates(he2));
		var conflicts2 = CountConflicts(segments.OutgoingCoordinates(he2), segments.IncomingCoordinates(he1));
		var criticalDependencyCount = 0;
		if (conflicts1 == CriticalConflictsDetected || conflicts2 == CriticalConflictsDetected)
		{
			if (conflicts1 == CriticalConflictsDetected)
			{
				segments.CreateCritical(he2, he1);
				criticalDependencyCount++;
			}

			if (conflicts2 == CriticalConflictsDetected)
			{
				segments.CreateCritical(he1, he2);
				criticalDependencyCount++;
			}
		}
		else
		{
			var crossings1 = CountCrossings(segments, segments.OutgoingCoordinates(he1), segments.StartCoordinate(he2), segments.EndCoordinate(he2));
			crossings1 += CountCrossings(segments, segments.IncomingCoordinates(he2), segments.StartCoordinate(he1), segments.EndCoordinate(he1));
			var crossings2 = CountCrossings(segments, segments.OutgoingCoordinates(he2), segments.StartCoordinate(he1), segments.EndCoordinate(he1));
			crossings2 += CountCrossings(segments, segments.IncomingCoordinates(he1), segments.StartCoordinate(he2), segments.EndCoordinate(he2));

			var depValue1 = ConflictPenalty * conflicts1 + CrossingPenalty * crossings1;
			var depValue2 = ConflictPenalty * conflicts2 + CrossingPenalty * crossings2;
			if (depValue1 < depValue2)
			{
				segments.CreateRegular(he1, he2, depValue2 - depValue1);
			}
			else if (depValue1 > depValue2)
			{
				segments.CreateRegular(he2, he1, depValue1 - depValue2);
			}
			else if (depValue1 > 0 && depValue2 > 0)
			{
				segments.CreateRegular(he1, he2, 0);
				segments.CreateRegular(he2, he1, 0);
			}
		}

		return criticalDependencyCount;
	}

	/// <summary>
	/// The number of pairs of the two sorted lists that come closer than the conflict threshold, or
	/// <c>CRITICAL_CONFLICTS_DETECTED</c> at the first pair closer than the critical one, as <c>countConflicts</c>.
	/// </summary>
	private int CountConflicts(int posis1, int posis2)
	{
		var segments = Segments;
		var lists = segments.Lists;
		var count1 = lists.Count(posis1);
		var count2 = lists.Count(posis2);
		var conflicts = 0;
		if (count1 > 0 && count2 > 0)
		{
			var index1 = 0;
			var index2 = 0;
			var pos1 = segments.ValueAt(posis1, 0);
			var pos2 = segments.ValueAt(posis2, 0);
			var hasMore = true;
			do
			{
				if (pos1 > pos2 - _criticalConflictThreshold && pos1 < pos2 + _criticalConflictThreshold)
					return CriticalConflictsDetected;
				if (pos1 > pos2 - _conflictThreshold && pos1 < pos2 + _conflictThreshold)
					conflicts++;

				if (pos1 <= pos2 && index1 + 1 < count1)
				{
					index1++;
					pos1 = segments.ValueAt(posis1, index1);
				}
				else if (pos2 <= pos1 && index2 + 1 < count2)
				{
					index2++;
					pos2 = segments.ValueAt(posis2, index2);
				}
				else
				{
					hasMore = false;
				}
			}
			while (hasMore);
		}

		return conflicts;
	}

	/// <summary>The number of the sorted coordinates from <paramref name="start"/> to <paramref name="end"/>, as <c>countCrossings</c>.</summary>
	public static int CountCrossings(HyperEdgeSegments segments, int posis, double start, double end)
	{
		var lists = segments.Lists;
		var crossings = 0;
		for (var i = 0; i < lists.Count(posis); i++)
		{
			var pos = segments.ValueAt(posis, i);
			if (pos > end)
				break;
			if (pos >= start)
				crossings++;
		}

		return crossings;
	}

	/// <summary>Splits a segment of each cycle of critical dependencies, as <c>breakCriticalCycles</c>.</summary>
	private void BreakCriticalCycles(int edgeSegments, JavaRandom random)
	{
		var cycleDependencies = CycleDetector.DetectCycles(Segments, edgeSegments, true, random);
		_segmentSplitter.SplitSegments(Segments, cycleDependencies, edgeSegments, _criticalConflictThreshold);
	}

	/// <summary>
	/// Breaks the other cycles: removes each dependency <paramref name="cycleDetector"/> finds that has no weight, and
	/// reverses the rest, as <c>breakNonCriticalCycles</c>, which <see cref="RoutingSlotAssigner"/> calls too.
	/// </summary>
	public static void BreakNonCriticalCycles(HyperEdgeCycleDetector cycleDetector, HyperEdgeSegments segments, int edgeSegments, JavaRandom random)
	{
		var lists = segments.Lists;
		var cycleDependencies = cycleDetector.DetectCycles(segments, edgeSegments, false, random);
		for (var i = 0; i < lists.Count(cycleDependencies); i++)
		{
			var cycleDependency = lists.Get(cycleDependencies, i);
			if (segments.DependencyWeight(cycleDependency) == 0)
				segments.RemoveDependency(cycleDependency);
			else
				segments.ReverseDependency(cycleDependency);
		}
	}

	/// <summary>
	/// Gives each segment the routing slot of a topological numbering of the dependencies, then moves the segments whose
	/// horizontal parts all point right as far right as they go, as <c>topologicalNumbering</c>.
	/// </summary>
	private void TopologicalNumbering(int edgeSegments)
	{
		var segments = Segments;
		var lists = segments.Lists;
		var sources = lists.Create();
		var sourcesHead = 0;
		var rightwardTargets = lists.Create();
		var rightwardHead = 0;
		for (var i = 0; i < lists.Count(edgeSegments); i++)
		{
			var node = lists.Get(edgeSegments, i);
			segments.SetInWeight(node, lists.Count(segments.IncomingDependencies(node)));
			segments.SetOutWeight(node, lists.Count(segments.OutgoingDependencies(node)));
			if (segments.InWeight(node) == 0)
				lists.Add(sources, node);
			if (segments.OutWeight(node) == 0 && lists.Count(segments.IncomingCoordinates(node)) == 0)
				lists.Add(rightwardTargets, node);
		}

		var maxRank = -1;
		while (sourcesHead < lists.Count(sources))
		{
			var node = lists.Get(sources, sourcesHead);
			sourcesHead++;
			var outgoing = segments.OutgoingDependencies(node);
			for (var d = 0; d < lists.Count(outgoing); d++)
			{
				var target = segments.DependencyTarget(lists.Get(outgoing, d));
				segments.SetRoutingSlot(target, JavaMath.MaxInt(segments.RoutingSlot(target), segments.RoutingSlot(node) + 1));
				maxRank = JavaMath.MaxInt(maxRank, segments.RoutingSlot(target));
				segments.SetInWeight(target, segments.InWeight(target) - 1);
				if (segments.InWeight(target) == 0)
					lists.Add(sources, target);
			}
		}

		if (maxRank > -1)
		{
			var initial = lists.Count(rightwardTargets);
			for (var i = 0; i < initial; i++)
				segments.SetRoutingSlot(lists.Get(rightwardTargets, i), maxRank);

			while (rightwardHead < lists.Count(rightwardTargets))
			{
				var node = lists.Get(rightwardTargets, rightwardHead);
				rightwardHead++;
				var incoming = segments.IncomingDependencies(node);
				for (var d = 0; d < lists.Count(incoming); d++)
				{
					var source = segments.DependencySource(lists.Get(incoming, d));
					if (lists.Count(segments.IncomingCoordinates(source)) > 0)
						continue;
					segments.SetRoutingSlot(source, JavaMath.MinInt(segments.RoutingSlot(source), segments.RoutingSlot(node) - 1));
					segments.SetOutWeight(source, segments.OutWeight(source) - 1);
					if (segments.OutWeight(source) == 0)
						lists.Add(rightwardTargets, source);
				}
			}
		}
	}
}
