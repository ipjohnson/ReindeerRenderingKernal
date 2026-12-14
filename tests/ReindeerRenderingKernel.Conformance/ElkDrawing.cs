namespace ReindeerRenderingKernel.Conformance;

/// <summary>ELK's recorded result in the engine's shape, which the conformance tests compare the engine's layout with.</summary>
internal static class ElkDrawing
{
	/// <summary>
	/// ELK's recorded result in the shape of <see cref="LayeredEngine.Run"/>'s: every node's box relative to its parent,
	/// and every edge's first section with its labels' boxes in the order of the edge's labels. An edge without
	/// sections has no points.
	/// </summary>
	public static LayeredLayout Result(ElkRecord record)
	{
		var nodes = new Dictionary<string, LayeredBox>(StringComparer.Ordinal);
		foreach (var place in record.Output.Places)
		{
			nodes.TryAdd(place.Id, new LayeredBox(place.X, place.Y, place.Width, place.Height));
		}

		var labelCounts = record.Input.Labels
			.Where(label => label.OwnerKind == "edge")
			.GroupBy(label => label.Owner, StringComparer.Ordinal)
			.ToDictionary(group => group.Key, group => group.Max(label => label.Index) + 1, StringComparer.Ordinal);
		var edges = new Dictionary<string, LayeredRoute>(StringComparer.Ordinal);
		foreach (var route in record.Output.Routes)
		{
			var points = new List<LayeredPoint>();
			if (route.Sections.Count > 0 && route.Sections[0] is { Start: { } start, End: { } end } section)
			{
				points.Add(new LayeredPoint(start.X, start.Y));
				points.AddRange(section.BendPoints.Select(p => new LayeredPoint(p.X, p.Y)));
				points.Add(new LayeredPoint(end.X, end.Y));
			}

			var labels = new LayeredBox[labelCounts.GetValueOrDefault(route.Id)];
			Array.Fill(labels, new LayeredBox(double.NaN, double.NaN, double.NaN, double.NaN));
			foreach (var label in record.Output.Labels)
			{
				if (label.OwnerKind == "edge" && label.Owner == route.Id && label.Index < labels.Length)
				{
					labels[label.Index] = new LayeredBox(label.X, label.Y, label.Width, label.Height);
				}
			}

			edges.TryAdd(route.Id, new LayeredRoute(route.ElkContainer ?? route.Container, points, labels));
		}

		return new LayeredLayout(nodes, edges);
	}
}
