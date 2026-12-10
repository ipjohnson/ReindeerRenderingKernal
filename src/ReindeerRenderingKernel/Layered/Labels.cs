// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

namespace SplashTheMusical.Layout.Layered;

/// <summary>
/// S8 of <c>docs/layered-layout/design.md</c>: the box of every label of an edge that is not a self loop, once
/// <see cref="Routing"/> has routed the edge. A sized centre label is the dummy of its layer, as the virtual node in the
/// middle of an edge of Gansner, Koutsofios, North and Vo (1993) is, and the edge runs through it, as
/// <c>edgeLabels.inline</c> asks. Its box starts <see cref="BeforeRun"/> before the run across the layout direction, and
/// is centred along it on the dummy's layer with the head and tail labels of its nodes, as <see cref="Centred"/> gives.
/// The dummy is the one <see cref="Placement.Vertices.LabelDummy"/> picks. A head or a tail label
/// sits beside the route's end at its node: <see cref="EndAcross"/> after the end across the layout direction, and
/// <see cref="Placement.EndLabelSpacing"/> from the node along it on the route's side, as the labels of
/// <c>class/parser-classdiagram-036</c> are.
/// </summary>
internal static class Labels
{
	/// <summary>How far a head or a tail label sits from its end of the route across the layout direction.</summary>
	public const double EndAcross = 5;

	private const double Epsilon = 0.01;

	/// <summary>
	/// Sets the labels of <see cref="LayeredGraphEdge.Route"/> of every routed edge that is not a self loop, in the order
	/// of the edge's labels. A label without a size gets the empty box at 0, 0, as ELK gives it.
	/// </summary>
	public static void Run(LayeredGraph graph, Placement.Geometry geometry)
	{
		var buffers = graph.Buffers;
		var vertices = geometry.Vertices;
		var horizontal = geometry.Direction is LayeredDirection.Right or LayeredDirection.Left;
		var layerOf = LayeredScratch.Sized(ref buffers.LayerOf, vertices.Count);
		Array.Fill(layerOf, -1, 0, vertices.Count);
		for (var i = 0; i < geometry.Layers.Count; i++)
		{
			foreach (var v in geometry.Layers[i])
			{
				layerOf[v] = i;
			}
		}

		var ends = buffers.Ends;
		var routed = buffers.Routed;
		ends.Clear();
		routed.Clear();
		for (var e = 0; e < graph.Edges.Count; e++)
		{
			var edge = graph.Edges[e];
			if (edge.Route is not { } route || SelfLoops.IsLoop(edge) || edge.Labels.Length == 0)
			{
				continue;
			}

			var boxes = new LayeredBox[edge.Labels.Length];
			routed.Add((edge, boxes));
			var dummy = Placement.Vertices.LabelDummy(edge);
			for (var i = 0; i < edge.Labels.Length; i++)
			{
				var label = edge.Labels[i];
				if (!Sized(label) && !(label.Blank && label.Placement == LabelPlacement.Center && dummy is not null))
				{
					continue;
				}

				if (label.Placement == LabelPlacement.Center && dummy is { } v && layerOf[v] is var layer and >= 0)
				{
					var along = Centred(geometry.Spans[layer], vertices.Along[v]);
					var start = geometry.Centre[v] - BeforeRun(vertices.Across[v], horizontal);
					var a = geometry.Point(start, along);
					var b = geometry.Point(start + vertices.Across[v], along + vertices.Along[v]);
					boxes[i] = new LayeredBox(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));
				}
				else if (label.Placement == LabelPlacement.Center)
				{
					boxes[i] = Middle(route.Points, label);
				}
				else
				{
					var head = label.Placement == LabelPlacement.Head;
					var points = route.Points;
					var (end, next) = head ? (points[^1], points[^2]) : (points[0], points[1]);
					var (endAcross, endAlong) = horizontal ? (end.Y, end.X) : (end.X, end.Y);
					var nextAlong = horizontal ? next.X : next.Y;
					var outward = nextAlong >= endAlong ? 1 : -1;
					ends.Add(((head ? edge.Target : edge.Source, outward), boxes, i, endAcross, endAlong, label));
				}
			}
		}

		// The end labels of each node's side, the sides in the order of their first label, as a dictionary of lists keeps them.
		var done = LayeredScratch.Cleared(ref buffers.EndLabelDone, ends.Count);
		for (var s = 0; s < ends.Count; s++)
		{
			if (done[s])
			{
				continue;
			}

			var key = ends[s].Key;
			var count = 0;
			for (var l = s; l < ends.Count; l++)
			{
				if (ends[l].Key == key)
				{
					var label = ends[l].Label;
					LayeredScratch.Grown(ref buffers.StackItems, count + 1)[count++] =
						(ends[l].End + EndAcross, horizontal ? label.Height : label.Width, horizontal ? label.Width : label.Height);
				}
			}

			var offsets = LayeredScratch.Sized(ref buffers.StackOffsets, count).AsSpan(0, count);
			Stack(buffers.StackItems.AsSpan(0, count), offsets);
			var j = 0;
			for (var l = s; l < ends.Count; l++)
			{
				if (ends[l].Key != key)
				{
					continue;
				}

				done[l] = true;
				var (_, boxes, index, end, side, label) = ends[l];
				var length = horizontal ? label.Width : label.Height;
				var along = key.Outward > 0 ? side + offsets[j] : side - offsets[j] - length;
				var across = end + EndAcross;
				boxes[index] = horizontal ? new LayeredBox(along, across, label.Width, label.Height) : new LayeredBox(across, along, label.Width, label.Height);
				j++;
			}
		}

		foreach (var (edge, boxes) in routed)
		{
			edge.Route = edge.Route! with { Labels = boxes };
		}

		ends.Clear();
		routed.Clear();
	}

	/// <summary>
	/// How far each head or tail label on one side of a node sits from the side along the layout direction, from its
	/// start, size across the layout direction and length along it, in edge order. A label sits
	/// <see cref="Placement.EndLabelSpacing"/> from the side, or beyond each earlier label it would overlap. In
	/// <c>class/e2e-class-diagram-pr-check-2-should-render-a-simple-class-diagrams-with-cardinality-3</c> the head label
	/// of <c>Class08</c> to <c>C2</c> sits beyond the head label of the edge before it, whose end on <c>C2</c> is 7 away.
	/// </summary>
	public static double[] Stack(IReadOnlyList<(double Start, double Size, double Length)> labels)
	{
		var offsets = new double[labels.Count];
		Stack([.. labels], offsets);
		return offsets;
	}

	/// <summary><see cref="Stack(IReadOnlyList{ValueTuple{double, double, double}})"/> into <paramref name="offsets"/>.</summary>
	public static void Stack(ReadOnlySpan<(double Start, double Size, double Length)> labels, Span<double> offsets)
	{
		for (var i = 0; i < labels.Length; i++)
		{
			offsets[i] = Placement.EndLabelSpacing;
			var moved = true;
			while (moved)
			{
				moved = false;
				for (var j = 0; j < i; j++)
				{
					var across = Math.Min(labels[i].Start + labels[i].Size, labels[j].Start + labels[j].Size) - Math.Max(labels[i].Start, labels[j].Start);
					var along = Math.Min(offsets[i] + labels[i].Length, offsets[j] + labels[j].Length) - Math.Max(offsets[i], offsets[j]);
					if (across > Epsilon && along > Epsilon)
					{
						offsets[i] = offsets[j] + labels[j].Length;
						moved = true;
					}
				}
			}
		}
	}

	/// <summary>
	/// The start along the layout direction of a centre label <paramref name="size"/> long in a layer that takes
	/// <paramref name="span"/>: centred on the layer with the head and tail labels of its nodes, as the label of
	/// <c>Galaxy</c> to <c>Star</c> in <c>class/docs-classDiagram-023</c> is, whose layer starts with two head labels.
	/// </summary>
	public static double Centred((double Start, double End) span, double size) => span.Start + ((span.End - span.Start - size) / 2);

	/// <summary>
	/// How far a centre label <paramref name="size"/> long across the layout direction starts before the edge's run
	/// through it: half of the size rounded up, and half a unit more in a graph laid out right or left. The rule gives
	/// ELK's box exactly for all 1,784 centre labels of the flat recordings.
	/// </summary>
	public static double BeforeRun(double size, bool horizontal) => horizontal ? (Math.Ceiling(size) + 1) / 2 : Math.Ceiling(size) / 2;

	/// <summary>Whether the label has a size, so that it takes room in the layout.</summary>
	public static bool Sized(LayeredLabel label) => label.Width > 0 || label.Height > 0;

	/// <summary>
	/// Whether a centre label takes a layer and a dummy: when it is <see cref="Sized"/> or
	/// <see cref="LayeredLabel.Blank"/>, as the labels <c>" "</c> and <c>"  "</c> of
	/// <c>er/e2e-er-diagram-visual-check-an-er-diagram-with-blank-or-empty-labels-elk-layout</c> do and its label <c>""</c>
	/// does not.
	/// </summary>
	public static bool TakesALayer(LayeredLabel label) => label.Placement == LabelPlacement.Center && (Sized(label) || label.Blank);

	/// <summary>A centre label without a dummy, on an edge within one layer, centred on the middle of its route.</summary>
	private static LayeredBox Middle(IReadOnlyList<LayeredPoint> points, LayeredLabel label)
	{
		var (a, b) = (points[0], points[^1]);
		var (x, y) = ((a.X + b.X) / 2, (a.Y + b.Y) / 2);
		return new LayeredBox(x - (label.Width / 2), y - (label.Height / 2), label.Width, label.Height);
	}
}
