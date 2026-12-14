namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// elkjs's graph of a recorded call as mermaid.js gave it to elkjs, which <see cref="RrkLayout"/> takes, and RRK's
/// result read back in the shape of <see cref="ElkDrawing.Result"/>.
/// </summary>
internal static class ElkGraphs
{
	/// <summary>The options mermaid.js 12.3.0 gives the root of a flowchart, besides its <c>elk.direction</c>.</summary>
	public static readonly IReadOnlyDictionary<string, string> MermaidRootOptions = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		["elk.algorithm"] = "elk.layered",
		["elk.hierarchyHandling"] = "INCLUDE_CHILDREN",
		["elk.layered.considerModelOrder.strategy"] = "NODES_AND_EDGES",
		["elk.layered.crossingMinimization.forceNodeModelOrder"] = "false",
		["elk.layered.cycleBreaking.strategy"] = "DEPTH_FIRST",
		["elk.layered.edgeRouting.selfLoopDistribution"] = "EQUALLY",
		["elk.layered.layering.coffmanGraham.layerBound"] = "4",
		["elk.layered.layering.strategy"] = "NETWORK_SIMPLEX",
		["elk.layered.mergeEdges"] = "false",
		["elk.layered.mergeHierarchyEdges"] = "true",
		["elk.layered.nodePlacement.bk.fixedAlignment"] = "BALANCED",
		["elk.layered.nodePlacement.strategy"] = "BRANDES_KOEPF",
		["elk.layered.unnecessaryBendpoints"] = "true",
		["elk.layered.wrapping.multiEdge.improveCuts"] = "true",
		["elk.layered.wrapping.multiEdge.improveWrappedEdges"] = "true",
		["elk.spacing.portsSurrounding"] = "[top=12,left=12,bottom=12,right=12]",
		["spacing.baseValue"] = "40",
	};

	/// <summary>
	/// The graph of <paramref name="input"/>: each node under its parent in input order, each edge in the <c>edges</c> of
	/// the node that held it, each label in index order, and each owner's <c>layoutOptions</c>. A size the recording
	/// leaves out is 0.
	/// </summary>
	public static ElkNode From(ElkInput input)
	{
		if (input.Ports.Count > 0)
			throw new FormatException("The ELK input has ports, which ElkNode does not hold.");
		var nodes = new Dictionary<string, ElkNode>(StringComparer.Ordinal);
		ElkNode? root = null;
		foreach (var node in input.Nodes)
		{
			var elk = new ElkNode { Id = node.Id, Width = node.Width ?? 0, Height = node.Height ?? 0 };
			nodes.Add(node.Id, elk);
			if (node.Parent is null)
				root = elk;
			else
				nodes[node.Parent].Children.Add(elk);
		}

		var edges = new Dictionary<string, ElkEdge>(StringComparer.Ordinal);
		foreach (var edge in input.Edges)
		{
			var elk = new ElkEdge { Id = edge.Id, Sources = [.. edge.Sources], Targets = [.. edge.Targets] };
			edges.Add(edge.Id, elk);
			nodes[edge.Container].Edges.Add(elk);
		}

		foreach (var label in input.Labels.OrderBy(l => l.Index))
		{
			var labels = label.OwnerKind switch
			{
				"node" => nodes[label.Owner].Labels,
				"edge" => edges[label.Owner].Labels,
				_ => throw new FormatException($"A label of the {label.OwnerKind} '{label.Owner}', which ElkNode does not hold."),
			};
			if (labels.Count != label.Index)
				throw new FormatException($"The labels of '{label.Owner}' skip the index {labels.Count}.");
			labels.Add(new ElkLabel { Text = label.Text, Width = label.Width ?? 0, Height = label.Height ?? 0 });
		}

		foreach (var option in input.Options.Where(o => !o.IsProperty))
		{
			var options = option.OwnerKind switch
			{
				"node" => nodes[option.Owner].LayoutOptions,
				"edge" => edges[option.Owner].LayoutOptions,
				"node-label" => nodes[option.Owner].Labels[option.LabelIndex ?? 0].LayoutOptions,
				"edge-label" => edges[option.Owner].Labels[option.LabelIndex ?? 0].LayoutOptions,
				_ => throw new FormatException($"An option of the {option.OwnerKind} '{option.Owner}', which ElkNode does not hold."),
			};
			options[option.Key] = option.Value;
		}

		return root ?? throw new FormatException("The ELK input has no root node.");
	}

	/// <summary>
	/// The laid-out <paramref name="graph"/> in the shape of <see cref="ElkDrawing.Result"/>: every node's box relative to
	/// its parent, and the route of every edge of the root, its container, its section's points and its labels' boxes.
	/// </summary>
	public static LayeredLayout Layout(ElkNode graph)
	{
		var boxes = new Dictionary<string, LayeredBox>(StringComparer.Ordinal);
		var pending = new Stack<ElkNode>([graph]);
		while (pending.TryPop(out var node))
		{
			boxes.TryAdd(node.Id, new LayeredBox(node.X, node.Y, node.Width, node.Height));
			foreach (var child in node.Children)
				pending.Push(child);
		}

		var routes = new Dictionary<string, LayeredRoute>(StringComparer.Ordinal);
		foreach (var edge in graph.Edges)
		{
			var points = new List<LayeredPoint>();
			if (edge.Sections.Count > 0)
			{
				var section = edge.Sections[0];
				points.Add(new LayeredPoint(section.StartPoint.X, section.StartPoint.Y));
				points.AddRange(section.BendPoints.Select(p => new LayeredPoint(p.X, p.Y)));
				points.Add(new LayeredPoint(section.EndPoint.X, section.EndPoint.Y));
			}

			routes.Add(edge.Id, new LayeredRoute(edge.Container ?? "", points, [.. edge.Labels.Select(l => new LayeredBox(l.X, l.Y, l.Width, l.Height))]));
		}

		return new LayeredLayout(boxes, routes);
	}

	/// <summary>RRK's layout of the recorded input, through <see cref="RrkLayout"/>.</summary>
	public static LayeredLayout Run(ElkInput input) => Layout(RrkLayout.Layout(From(input)));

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
}

/// <summary>The recordings' terms for an edge and an edge label of the graph, as mermaid.js sets them.</summary>
internal static class ElkGraphTerms
{
	extension(ElkEdge edge)
	{
		/// <summary>The edge's one source.</summary>
		public string Source => edge.Sources[0];

		/// <summary>The edge's one target.</summary>
		public string Target => edge.Targets[0];
	}

	extension(ElkLabel label)
	{
		/// <summary>The label's <c>edgeLabels.placement</c>, <see cref="EdgeLabelPlacement.Center"/> when it sets none.</summary>
		public EdgeLabelPlacement Placement => label.LayoutOptions.GetValueOrDefault("edgeLabels.placement") switch
		{
			"HEAD" => EdgeLabelPlacement.Head,
			"TAIL" => EdgeLabelPlacement.Tail,
			_ => EdgeLabelPlacement.Center,
		};

		/// <summary>Whether the label's text is white space and not empty. ELK lays out such a label though its size is 0.</summary>
		public bool Blank => label.Text.Length > 0 && label.Text.AsSpan().IsWhiteSpace();
	}
}
