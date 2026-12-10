// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

namespace SplashTheMusical.Layout.Layered;

/// <summary>
/// S4 of <c>docs/layered-layout/design.md</c>: where each edge leaves and enters its nodes. An edge leaves a node on the
/// side that faces the next layer and enters on the side that faces the previous one, as the free ports of Schulze,
/// Spönemann and von Hanxleden (2014) do. The ends on one side are spread over it in the order of their other ends
/// across the layout direction, so that no two of them cross before they leave the side.
/// </summary>
internal static class Ports
{
	/// <summary>
	/// What the rule takes from a side's length before it spreads the side's edge ends over it: twice the graph's
	/// <see cref="LayeredGraphOptions.PortsSurrounding"/> less a tenth of its <see cref="LayeredGraphOptions.SpacingBase"/>,
	/// and never less than 0. That is 20 at the root's base of 40, as the probe file <c>ports.txt</c> shows, and 21.6 in
	/// a container whose base is 24, as <c>port-spread.txt</c> shows for widths 60, 136 and 200. Without the surrounding
	/// space the ends spread over the whole side.
	/// </summary>
	public static double Inset(LayeredGraphOptions options) => Math.Max(0, (2 * options.PortsSurrounding) - (options.SpacingBase / 10));

	/// <summary>
	/// The space between the ends on a side of a <see cref="LayeredGraphNode.CenterPorts"/> node: half the graph's
	/// <see cref="LayeredGraphOptions.SpacingBase"/>. That is 20 at the root's base of 40, as layouts 1 to 20 of the probe
	/// file <c>port-center.txt</c> show, and 12 in a container whose base is 24, as layouts 27 to 34 show.
	/// </summary>
	public static double Step(LayeredGraphOptions options) => options.SpacingBase / 2;

	/// <summary>
	/// Sets <see cref="Placement.Link.UpperOffset"/> and <see cref="Placement.Link.LowerOffset"/> of every link that ends
	/// on a node, from the order <see cref="Placement.Vertices.Position"/> gives the layers. A link that ends on a dummy,
	/// of an edge or of its centre label, keeps the offset 0 there, because the edge runs through the dummy's centre. A
	/// label narrower than the <see cref="Inset"/> shows it: in <c>er/docs-entityRelationshipDiagram-007</c> the edge runs
	/// straight through its label 10 wide.
	/// </summary>
	public static void Run(Placement.Vertices vertices)
	{
		for (var v = 0; v < vertices.Count; v++)
		{
			if (!vertices.IsDummy[v])
			{
				Spread(vertices, vertices.Down[v], v, upper: true);
				Spread(vertices, vertices.Up[v], v, upper: false);
			}
		}

		foreach (var link in vertices.Links)
		{
			var edge = vertices.Edges[link.Edge];
			var (from, to) = edge.Reversed ? (edge.TargetOffset, edge.SourceOffset) : (edge.SourceOffset, edge.TargetOffset);
			if (from is { } upper && link.Upper == edge.From)
			{
				link.UpperOffset = upper;
			}

			if (to is { } lower && link.Lower == edge.To)
			{
				link.LowerOffset = lower;
			}
		}

		for (var v = 0; v < vertices.Count; v++)
		{
			if (!vertices.IsDummy[v] && vertices.Nodes[v].PortSpacing > 0)
			{
				AfterFixed(vertices, vertices.Down[v], upper: true, vertices.Nodes[v].PortSpacing);
				AfterFixed(vertices, vertices.Up[v], upper: false, vertices.Nodes[v].PortSpacing);
			}
		}
	}

	/// <summary>
	/// Moves the ends of a side that are not fixed past its last fixed end, <paramref name="spacing"/> apart in their
	/// order. In each layout of the probe file <c>crossing-ports.txt</c> but the second, an edge that ends on the
	/// container leaves it half the container's base value past where an edge from inside leaves it: 12 at a base of 24,
	/// as in <c>flowchart/mermaider-compat-flowchart-subgraph-edges-out</c>, and 20 at a base of 40.
	/// </summary>
	private static void AfterFixed(Placement.Vertices vertices, List<int>? side, bool upper, double spacing)
	{
		if (side is not { Count: > 1 })
		{
			return;
		}

		var last = double.NegativeInfinity;
		var free = 0;
		foreach (var l in side)
		{
			if (Fixed(vertices, vertices.Links[l], upper))
			{
				last = Math.Max(last, Offset(vertices.Links[l], upper));
			}
			else
			{
				free++;
			}
		}

		if (free == 0 || double.IsNegativeInfinity(last))
		{
			return;
		}

		var sorted = vertices.PortOrder(free);
		var count = 0;
		foreach (var l in side)
		{
			if (!Fixed(vertices, vertices.Links[l], upper))
			{
				var j = count - 1;
				while (j >= 0 && Offset(vertices.Links[sorted[j]], upper) > Offset(vertices.Links[l], upper))
				{
					sorted[j + 1] = sorted[j];
					j--;
				}

				sorted[j + 1] = l;
				count++;
			}
		}

		for (var i = 0; i < count; i++)
		{
			Set(vertices.Links[sorted[i]], upper, last + ((i + 1) * spacing));
		}
	}

	/// <summary>Whether the link's end on the side's node is fixed by its edge.</summary>
	private static bool Fixed(Placement.Vertices vertices, Placement.Link link, bool upper)
	{
		var edge = vertices.Edges[link.Edge];
		var (from, to) = edge.Reversed ? (edge.TargetOffset, edge.SourceOffset) : (edge.SourceOffset, edge.TargetOffset);
		return upper ? from is not null && link.Upper == edge.From : to is not null && link.Lower == edge.To;
	}

	private static double Offset(Placement.Link link, bool upper) => upper ? link.UpperOffset : link.LowerOffset;

	/// <summary>
	/// Whether link <paramref name="a"/> goes after link <paramref name="b"/> on a side of a node. Two links to the same
	/// other end go in the order of their fixed ends there, when both have one for a leaf inside, as the edges into the
	/// container <c>section</c> of <c>flowchart/e2e-flowchart-visual-check-default-theme-new-syntax</c> leave <c>B</c> in
	/// the order they run on to <c>G</c> and <c>C</c> inside it. Edges that end on containers inside keep their edge
	/// order and cross, as the edges from <c>LB</c> to <c>Inner1</c> and <c>Inner2</c> of
	/// <c>flowchart/mermaider-spec-flowchart-nested-subgraphs</c> do.
	/// </summary>
	private static bool After(Placement.Vertices vertices, Placement.Link a, Placement.Link b, bool upper, int sign)
	{
		var (placeA, placeB) = (OtherPosition(vertices, a, upper), OtherPosition(vertices, b, upper));
		if (placeA != placeB)
		{
			return placeA > placeB;
		}

		if (OtherFixed(vertices, a, upper) is { } fixedA && OtherFixed(vertices, b, upper) is { } fixedB && fixedA != fixedB)
		{
			return fixedA > fixedB;
		}

		return sign * a.Edge > sign * b.Edge;
	}

	/// <summary>The fixed end of the link's edge at its other end, when the link ends there and the end is fixed for a leaf.</summary>
	private static double? OtherFixed(Placement.Vertices vertices, Placement.Link link, bool upper)
	{
		var edge = vertices.Edges[link.Edge];
		var source = edge.SourceOnLeaf ? edge.SourceOffset : null;
		var target = edge.TargetOnLeaf ? edge.TargetOffset : null;
		var (from, to) = edge.Reversed ? (target, source) : (source, target);
		return upper ? (link.Lower == edge.To ? to : null) : (link.Upper == edge.From ? from : null);
	}

	/// <summary>The place of the link's other end in its layer.</summary>
	private static int OtherPosition(Placement.Vertices vertices, Placement.Link link, bool upper) =>
		vertices.Position[upper ? link.Lower : link.Upper];

	private static void Set(Placement.Link link, bool upper, double offset)
	{
		if (upper)
		{
			link.UpperOffset = offset;
		}
		else
		{
			link.LowerOffset = offset;
		}
	}

	/// <summary>
	/// The ends of the links on one side of a node, spread (w − <see cref="Inset"/>) / (k + 1) apart round the side's
	/// centre in the order of their other ends, as the probe file <c>ports.txt</c> shows for widths 30, 60 and 200. On a
	/// side shorter than the <see cref="Inset"/> the gap is negative, so the ends go back from half of it in the opposite
	/// order, and a lone end sits half of it from the side's start. The start and end circles of the state recordings
	/// show both, as in <c>state/docs-stateDiagram-001</c>. Ends whose other ends tie go in edge order, or in its reverse
	/// without <see cref="LayeredGraph.ModelOrder"/>.
	/// </summary>
	/// <param name="upper">Whether the side is the one the links leave from, so that each link's other end is its lower one.</param>
	private static void Spread(Placement.Vertices vertices, List<int>? side, int v, bool upper)
	{
		if (side is not { Count: > 0 })
		{
			return;
		}

		var links = vertices.Links;
		var sign = vertices.ModelOrder ? 1 : -1;
		var across = vertices.Across[v];
		var center = vertices.Nodes[v].CenterPorts;
		if (side.Count == 1 && !center)
		{
			Set(links[side[0]], upper, Math.Max(0, (vertices.PortInset - across) / 2));
			return;
		}

		// A stable sort by the place of the other end, then by where both other ends are fixed, then by the edge's index
		// times the sign.
		var sorted = vertices.PortOrder(side.Count);
		for (var i = 0; i < side.Count; i++)
		{
			var link = side[i];
			var j = i - 1;
			while (j >= 0 && After(vertices, links[sorted[j]], links[link], upper, sign))
			{
				sorted[j + 1] = sorted[j];
				j--;
			}

			sorted[j + 1] = link;
		}

		if (center)
		{
			Center(vertices, sorted, side.Count, upper, across);
			return;
		}

		var gap = (across - vertices.PortInset) / (side.Count + 1);
		for (var i = 0; i < side.Count; i++)
		{
			Set(links[sorted[i]], upper, (vertices.PortInset / 2) + ((i + 1) * gap) - (across / 2));
		}
	}

	/// <summary>
	/// The <paramref name="count"/> ends of a <see cref="LayeredGraphNode.CenterPorts"/> node's side, in their order in
	/// <paramref name="sorted"/>: <see cref="Step"/> apart round the side's centre when that fits inside the <see cref="Inset"/>, and otherwise
	/// from half the inset to the side's length less half of it, evenly. In <c>port-center.txt</c> three ends on a side 58
	/// long sit at 10, 29 and 48, as on <c>Start</c> of <c>usecase/e2e-usecase-nightly-check-05-association-markers</c>,
	/// two sit at 19 and 39, and on a side shorter than the inset a lone end sits at half the inset.
	/// </summary>
	private static void Center(Placement.Vertices vertices, int[] sorted, int count, bool upper, double across)
	{
		var inset = vertices.PortInset;
		var step = Step(vertices.Nodes[LayeredGraph.Root].Options!);
		if ((count - 1) * step <= across - inset)
		{
			for (var i = 0; i < count; i++)
			{
				Set(vertices.Links[sorted[i]], upper, (i - ((count - 1) / 2.0)) * step);
			}

			return;
		}

		var gap = count > 1 ? (across - inset) / (count - 1) : 0;
		for (var i = 0; i < count; i++)
		{
			Set(vertices.Links[sorted[i]], upper, (inset / 2) + (i * gap) - (across / 2));
		}
	}
}
