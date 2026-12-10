// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

namespace SplashTheMusical.Layout.Layered;

/// <summary>
/// S6 of <c>docs/layered-layout/design.md</c>: the orthogonal route of every edge between layers once
/// <see cref="Placement"/> has placed the vertices. A route leaves its port along the layout direction, runs through
/// the across position of each of its dummies, and between two layers either runs straight on, when its two ends there
/// line up, or jogs across on a track of the gap between them. The tracks follow Sander (2003): jogs whose runs across
/// the layout direction overlap take different tracks, in the order that crosses fewer of the other's ends.
/// </summary>
internal static class Routing
{
	private const double Epsilon = 0.01;

	/// <summary>A link of <see cref="Placement.Vertices.Links"/> whose two ends do not line up, from its upper end to its lower one across the layout direction.</summary>
	internal readonly record struct Jog(int Link, double Start, double End);

	/// <summary>
	/// The tracks of the jogs of one gap.
	/// </summary>
	/// <param name="Count">How many tracks the gap needs.</param>
	/// <param name="Track">The track of each jog, counted from the earlier layer.</param>
	/// <param name="Split">
	/// For a jog split round another, the track of its second piece, and -1 for any other. A split jog runs across to the
	/// middle of its two ends on its first track, along to the second, and across to its end there.
	/// </param>
	internal sealed record TrackPlan(int Count, int[] Track, int[] Split);

	/// <summary>
	/// Sets <see cref="LayeredGraphEdge.Route"/> of every edge that has a link in <paramref name="geometry"/>, in the
	/// root's coordinates, from the edge's source to its target. Points on a straight run are left out, as
	/// <c>layered.unnecessaryBendpoints</c> asks.
	/// </summary>
	public static void Run(LayeredGraph graph, Placement.Geometry geometry)
	{
		var buffers = graph.Buffers;
		var vertices = geometry.Vertices;
		var spacing = geometry.Spacing;
		var links = vertices.Links;
		var kind = LayeredScratch.Cleared(ref buffers.BendKind, links.Count);
		var bends = LayeredScratch.Sized(ref buffers.Bends, links.Count);
		for (var i = 0; i + 1 < geometry.Layers.Count; i++)
		{
			var jogs = Jogs(geometry.Layers[i], vertices, geometry.Centre, buffers.Jogs);
			var count = Tracks(buffers, jogs, spacing.EdgeEdge);
			var (start, end) = geometry.Gaps[i];
			var first = start + ((end - start - ((count - 1) * spacing.EdgeEdge)) / 2);
			for (var j = 0; j < jogs.Count; j++)
			{
				var jog = jogs[j];
				var track = first + (buffers.Track[j] * spacing.EdgeEdge);
				if (buffers.Split[j] < 0)
				{
					kind[jog.Link] = 1;
					bends[jog.Link] = (jog.Start, jog.End, track, track, 0);
					continue;
				}

				kind[jog.Link] = 2;
				bends[jog.Link] = (jog.Start, jog.End, track, first + (buffers.Split[j] * spacing.EdgeEdge), (jog.Start + jog.End) / 2);
			}
		}

		// The links of an edge follow each other in Links, so each edge's points are gathered at once.
		var root = graph.Nodes[LayeredGraph.Root].Id;
		var points = buffers.Points;
		for (var l = 0; l < links.Count;)
		{
			var e = links[l].Edge;
			points.Clear();
			for (; l < links.Count && links[l].Edge == e; l++)
			{
				var link = links[l];
				var (upper, lower) = (link.Upper, link.Lower);
				Add(points, geometry.Point(geometry.Centre[upper] + link.UpperOffset, geometry.Along[upper] + vertices.Along[upper]));
				var (jogStart, jogEnd, track, second, middle) = bends[l];
				switch (kind[l])
				{
					case 1:
						Add(points, geometry.Point(jogStart, track));
						Add(points, geometry.Point(jogEnd, track));
						break;
					case 2:
						Add(points, geometry.Point(jogStart, track));
						Add(points, geometry.Point(middle, track));
						Add(points, geometry.Point(middle, second));
						Add(points, geometry.Point(jogEnd, second));
						break;
				}

				Add(points, geometry.Point(geometry.Centre[lower] + link.LowerOffset, geometry.Along[lower]));
			}

			if (graph.Edges[e].Reversed)
			{
				points.Reverse();
			}

			graph.Edges[e].Route = new LayeredRoute(root, points.ToArray(), []);
		}

		points.Clear();
	}

	/// <summary>The links from <paramref name="layer"/> to the next layer whose ends do not line up, in the layer's order.</summary>
	/// <param name="centre">The centre of each vertex across the layout direction.</param>
	public static List<Jog> Jogs(List<int> layer, Placement.Vertices vertices, double[] centre) => [.. Jogs(layer, vertices, centre, [])];

	/// <summary><see cref="Jogs(List{int}, Placement.Vertices, double[])"/> in <paramref name="jogs"/>, which is emptied first.</summary>
	internal static List<Jog> Jogs(List<int> layer, Placement.Vertices vertices, double[] centre, List<Jog> jogs)
	{
		jogs.Clear();
		foreach (var v in layer)
		{
			if (vertices.Down[v] is not { } down)
			{
				continue;
			}

			foreach (var link in down)
			{
				var l = vertices.Links[link];
				var (start, end) = (centre[l.Upper] + l.UpperOffset, centre[l.Lower] + l.LowerOffset);
				if (Math.Abs(start - end) > Epsilon)
				{
					jogs.Add(new Jog(link, start, end));
				}
			}
		}

		return jogs;
	}

	/// <summary>
	/// The tracks of the jogs of one gap, after Sander (2003): two jogs whose runs across the layout direction overlap
	/// take different tracks, in the order that crosses the fewest of the other's ends, and a track holds the jogs of one
	/// layer of the longest path through that order. Runs that would lie along each other count before crossings. When
	/// both orders lay runs along each other, the later jog is split round the earlier one and takes the tracks before
	/// and after it, as <c>e1</c> of layout 3 of the probe file <c>order-tie.txt</c> and <c>L_E_F_0</c> of
	/// <c>flowchart/parser-flow-node-data-007</c> are.
	/// </summary>
	public static TrackPlan Tracks(IReadOnlyList<Jog> jogs, double edgeEdge)
	{
		var buffers = new LayeredScratch();
		var count = Tracks(buffers, jogs, edgeEdge);
		return new TrackPlan(count, buffers.Track[..jogs.Count], buffers.Split[..jogs.Count]);
	}

	/// <summary>
	/// <see cref="Tracks(IReadOnlyList{Jog}, double)"/> in the arrays <see cref="LayeredScratch.Track"/> and
	/// <see cref="LayeredScratch.Split"/> of <paramref name="buffers"/>. Returns the count of tracks.
	/// </summary>
	internal static int Tracks(LayeredScratch buffers, IReadOnlyList<Jog> jogs, double edgeEdge)
	{
		static bool Inside(double value, Jog jog) =>
			value > Math.Min(jog.Start, jog.End) + Epsilon && value < Math.Max(jog.Start, jog.End) - Epsilon;

		// above[i] holds the pieces whose tracks come before piece i's. A piece past the jogs is the second piece of a
		// split jog, owner[i] of it.
		var above = buffers.Above;
		var pieces = jogs.Count;
		var owner = buffers.Owner;
		owner.Clear();
		for (var i = 0; i < jogs.Count; i++)
		{
			LayeredScratch.List(above, i);
			owner.Add(i);
		}

		for (var i = 0; i < jogs.Count; i++)
		{
			for (var j = i + 1; j < jogs.Count; j++)
			{
				buffers.Check.Tick();
				var (a, b) = (jogs[i], jogs[j]);
				var overlap = Math.Min(Math.Max(a.Start, a.End), Math.Max(b.Start, b.End)) - Math.Max(Math.Min(a.Start, a.End), Math.Min(b.Start, b.End));
				// With i first, i's run to its end and j's run from its start share the stretch between the tracks: they
				// cross the other's jog when inside it, and lie along each other when closer than half the edge spacing.
				var iAlong = Math.Abs(a.End - b.Start) < edgeEdge / 2;
				var jAlong = Math.Abs(b.End - a.Start) < edgeEdge / 2;

				// Jogs whose runs do not overlap share a track, unless one's run to its end and the other's run from its
				// start would lie along each other, as n00's jogs to n22 and n33 in the shape-themes flowcharts do. Two
				// jogs that leave one node apart share it, as a's in flowchart/docs-flowchart-083 do.
				if (overlap <= Epsilon && !iAlong && !jAlong)
				{
					continue;
				}

				var iFirst = (iAlong ? jogs.Count : 0) + (Inside(a.End, b) ? 1 : 0) + (Inside(b.Start, a) ? 1 : 0);
				var jFirst = (jAlong ? jogs.Count : 0) + (Inside(b.End, a) ? 1 : 0) + (Inside(a.Start, b) ? 1 : 0);
				if (iAlong && jAlong)
				{
					above[i].Add(j);
					LayeredScratch.List(above, pieces++).Add(i);
					owner.Add(j);
				}
				else if (jFirst <= iFirst)
				{
					above[i].Add(j);
				}
				else
				{
					above[j].Add(i);
				}
			}
		}

		var depth = LayeredScratch.Cleared(ref buffers.Depth, pieces);
		var state = LayeredScratch.Cleared(ref buffers.DepthState, pieces);
		var count = 0;
		var track = LayeredScratch.Cleared(ref buffers.Track, jogs.Count);
		var split = LayeredScratch.Sized(ref buffers.Split, jogs.Count);
		Array.Fill(split, -1, 0, jogs.Count);
		for (var i = 0; i < pieces; i++)
		{
			var d = Depth(above, depth, state, i);
			count = Math.Max(count, d);
			if (i < jogs.Count)
			{
				track[i] = d - 1;
			}
			else
			{
				split[owner[i]] = d - 1;
			}
		}

		return count;
	}

	/// <summary>The number of pieces on the longest path through <paramref name="above"/> that ends at piece <paramref name="i"/>.</summary>
	private static int Depth(List<List<int>> above, int[] depth, int[] state, int i)
	{
		if (state[i] == 2)
		{
			return depth[i];
		}

		state[i] = 1;
		var best = 0;
		foreach (var j in above[i])
		{
			if (state[j] != 1)
			{
				best = Math.Max(best, Depth(above, depth, state, j));
			}
		}

		state[i] = 2;
		depth[i] = best + 1;
		return depth[i];
	}

	/// <summary>Adds <paramref name="point"/> to the route, leaving out a repeated point and a point on a straight run.</summary>
	private static void Add(List<LayeredPoint> points, LayeredPoint point)
	{
		if (points.Count > 0 && Math.Abs(points[^1].X - point.X) <= Epsilon && Math.Abs(points[^1].Y - point.Y) <= Epsilon)
		{
			return;
		}

		if (points.Count >= 2)
		{
			var (a, b) = (points[^2], points[^1]);
			var straight = (Math.Abs(a.X - b.X) <= Epsilon && Math.Abs(b.X - point.X) <= Epsilon)
				|| (Math.Abs(a.Y - b.Y) <= Epsilon && Math.Abs(b.Y - point.Y) <= Epsilon);
			if (straight)
			{
				points[^1] = point;
				return;
			}
		}

		points.Add(point);
	}
}
