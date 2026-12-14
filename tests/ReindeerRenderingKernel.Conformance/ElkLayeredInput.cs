using System.Globalization;

namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The layered engine's input for a recorded ELK call, read from the option strings mermaid.js gave ELK, and the
/// engine's result in the terms of <see cref="ElkLayoutComparer"/>. The core's ELK glue builds the same input from a
/// diagram in a later rollout step.
/// </summary>
internal static class ElkLayeredInput
{
	/// <summary>The spacing base value of a graph that sets none, ELK's default <c>spacing.nodeNode</c>.</summary>
	public const double DefaultSpacingBase = 20;

	/// <summary>Whether a label's text is white space and not empty, as <see cref="LayeredLabel.Blank"/> says.</summary>
	public static bool IsBlank(string text) => text.Length > 0 && text.AsSpan().IsWhiteSpace();

	public static LayeredInput From(ElkInput input)
	{
		var root = input.Nodes.FirstOrDefault(n => n.Parent is null) ?? throw new FormatException("The ELK input has no root node.");
		var children = input.Nodes.Where(n => n.Parent is not null).ToLookup(n => n.Parent!, StringComparer.Ordinal);
		var options = input.Options.Where(o => o.OwnerKind == "node" && !o.IsProperty).ToLookup(o => o.Owner, StringComparer.Ordinal);
		var headers = input.Labels.Where(l => l.OwnerKind == "node" && l.Index == 0).ToDictionary(l => l.Owner, StringComparer.Ordinal);

		LayeredNode Node(ElkNodeInput node, LayeredDirection direction)
		{
			var own = options[node.Id].ToDictionary(o => o.Key, o => o.Value, StringComparer.Ordinal);
			var kids = children[node.Id].ToList();
			LayeredGraphOptions? graph = null;
			if (node.Parent is null || kids.Count > 0)
			{
				direction = own.TryGetValue("elk.direction", out var d) ? Direction(d) : direction;
				graph = new LayeredGraphOptions(
					direction,
					own.GetValueOrDefault("elk.hierarchyHandling") == "SEPARATE_CHILDREN" ? LayeredHierarchy.SeparateChildren : LayeredHierarchy.IncludeChildren,
					Number(own, "spacing.baseValue") ?? DefaultSpacingBase,
					Number(own, "spacing.nodeNode"),
					Number(own, "elk.spacing.edgeEdge"),
					Number(own, "elk.layered.spacing.edgeNodeBetweenLayers"),
					own.TryGetValue("elk.padding", out var padding) ? Padding(padding) : null,
					own.TryGetValue("elk.spacing.portsSurrounding", out var ports) ? Padding(ports).Top : 0,
					own.TryGetValue("nodeSize.minimum", out var minimum) ? Pair(minimum) : null,
					own.ContainsKey("nodeLabels.placement") && headers.TryGetValue(node.Id, out var label) ? (label.Width ?? 0, label.Height ?? 0) : null);
				if (own.GetValueOrDefault("elk.algorithm") == "elk.box")
				{
					graph = new LayeredBoxOptions(
						graph,
						Number(own, "elk.aspectRatio"),
						own.GetValueOrDefault("elk.expandNodes") == "true",
						own.TryGetValue("elk.contentAlignment", out var alignment) ? Alignment(alignment) : LayeredContentAlignment.TopLeft);
				}
			}

			return new LayeredNode(
				node.Id,
				node.Width ?? 0,
				node.Height ?? 0,
				[.. kids.Select(k => Node(k, direction))],
				graph,
				own.GetValueOrDefault("elk.layered.layering.layerConstraint") == "FIRST",
				own.GetValueOrDefault("elk.portAlignment.default") == "CENTER");
		}

		var labelOptions = input.Options.Where(o => o.OwnerKind == "edge-label").ToLookup(o => (o.Owner, o.LabelIndex ?? 0));
		var edges = input.Edges.Select(e =>
		{
			if (e.Sources.Count != 1 || e.Targets.Count != 1)
			{
				throw new FormatException($"The edge '{e.Id}' has {e.Sources.Count} sources and {e.Targets.Count} targets.");
			}

			var labels = input.Labels
				.Where(l => l.OwnerKind == "edge" && l.Owner == e.Id)
				.OrderBy(l => l.Index)
				.Select(l =>
				{
					var own = labelOptions[(e.Id, l.Index)].ToDictionary(o => o.Key, o => o.Value, StringComparer.Ordinal);
					var placement = own.GetValueOrDefault("edgeLabels.placement") switch
					{
						"HEAD" => LabelPlacement.Head,
						"TAIL" => LabelPlacement.Tail,
						_ => LabelPlacement.Center,
					};
					return new LayeredLabel(l.Width ?? 0, l.Height ?? 0, placement, own.GetValueOrDefault("edgeLabels.inline") == "true", IsBlank(l.Text));
				})
				.ToArray();
			return new LayeredEdge(e.Id, e.Sources[0], e.Targets[0], labels);
		}).ToList();

		return new LayeredInput(Node(root, LayeredDirection.Down), edges);
	}

	/// <summary>The engine's layout with every box in the root's coordinates, as <see cref="ElkLayoutComparer"/> takes it.</summary>
	public static CandidateLayout Candidate(ElkInput input, LayeredLayout layout)
	{
		var parents = input.Nodes.Where(n => n.Parent is not null).ToDictionary(n => n.Id, n => n.Parent!, StringComparer.Ordinal);
		var boxes = new Dictionary<string, LayoutBox>(StringComparer.Ordinal);
		foreach (var (id, box) in layout.Nodes)
		{
			var (x, y) = (box.X, box.Y);
			for (var parent = parents.GetValueOrDefault(id); parent is not null; parent = parents.GetValueOrDefault(parent))
			{
				x += layout.Nodes[parent].X;
				y += layout.Nodes[parent].Y;
			}

			boxes[id] = new LayoutBox(x, y, box.Width, box.Height);
		}

		var root = input.Nodes.First(n => n.Parent is null).Id;
		var edges = layout.Edges.ToDictionary(
			p => p.Key,
			p =>
			{
				var (x, y) = boxes.TryGetValue(p.Value.Container, out var c) && p.Value.Container != root ? (c.X, c.Y) : (0.0, 0.0);
				return (IReadOnlyList<(double X, double Y)>)[.. p.Value.Points.Select(q => (q.X + x, q.Y + y))];
			},
			StringComparer.Ordinal);
		return new CandidateLayout(layout.Nodes[root].Width, layout.Nodes[root].Height, boxes, edges);
	}

	private static LayeredDirection Direction(string value) => value switch
	{
		"UP" => LayeredDirection.Up,
		"RIGHT" => LayeredDirection.Right,
		"LEFT" => LayeredDirection.Left,
		_ => LayeredDirection.Down,
	};

	/// <summary>A value such as <c>H_CENTER V_TOP</c>.</summary>
	private static LayeredContentAlignment Alignment(string value) =>
		value.Split([' ', ',', '[', ']'], StringSplitOptions.RemoveEmptyEntries).Aggregate(LayeredContentAlignment.None, (all, word) => all | word switch
		{
			"V_TOP" => LayeredContentAlignment.VTop,
			"V_CENTER" => LayeredContentAlignment.VCenter,
			"V_BOTTOM" => LayeredContentAlignment.VBottom,
			"H_LEFT" => LayeredContentAlignment.HLeft,
			"H_CENTER" => LayeredContentAlignment.HCenter,
			"H_RIGHT" => LayeredContentAlignment.HRight,
			_ => throw new FormatException($"The content alignment '{word}' is not ELK's."),
		});

	private static double? Number(Dictionary<string, string> options, string key) =>
		options.TryGetValue(key, out var value) ? double.Parse(value, CultureInfo.InvariantCulture) : null;

	/// <summary>A value such as <c>[top=24,left=24,bottom=24,right=24]</c>.</summary>
	private static LayeredPadding Padding(string value)
	{
		var (top, left, bottom, right) = (12.0, 12.0, 12.0, 12.0);
		foreach (var part in value.Trim('[', ']').Split(','))
		{
			var pair = part.Split('=');
			var number = double.Parse(pair[1], CultureInfo.InvariantCulture);
			switch (pair[0].Trim())
			{
				case "top": top = number; break;
				case "left": left = number; break;
				case "bottom": bottom = number; break;
				case "right": right = number; break;
			}
		}

		return new LayeredPadding(top, left, bottom, right);
	}

	/// <summary>A value such as <c>(48.6875, 39)</c>.</summary>
	private static (double, double) Pair(string value)
	{
		var parts = value.Trim('(', ')').Split(',');
		return (double.Parse(parts[0], CultureInfo.InvariantCulture), double.Parse(parts[1], CultureInfo.InvariantCulture));
	}
}
