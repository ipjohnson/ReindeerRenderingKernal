namespace ReindeerRenderingKernel.Tests.Layout;

/// <summary>elkjs's graphs for the tests of <see cref="RrkLayout"/>, with the options mermaid.js gives a flowchart.</summary>
internal static class ElkTestGraphs
{
	/// <summary>The options mermaid.js 12.3.0 gives the root of a flowchart laid out in <paramref name="direction"/>.</summary>
	public static Dictionary<string, string> MermaidRoot(string direction = "DOWN") => new(StringComparer.Ordinal)
	{
		["elk.algorithm"] = "elk.layered",
		["elk.direction"] = direction,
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

	/// <summary>The options of a container laid out by ELK Layered: <c>DOWN</c>, its children in its parent's run.</summary>
	public static Dictionary<string, string> LayeredContainer() => new(StringComparer.Ordinal)
	{
		["elk.direction"] = "DOWN",
		["elk.hierarchyHandling"] = "INCLUDE_CHILDREN",
		["elk.layered.cycleBreaking.strategy"] = "DEPTH_FIRST",
		["elk.layered.nodePlacement.bk.fixedAlignment"] = "BALANCED",
		["spacing.baseValue"] = "40",
	};

	public static ElkNode Node(string id, double width, double height, Dictionary<string, string>? options = null, params ElkNode[] children) =>
		new() { Id = id, Width = width, Height = height, Children = [.. children], LayoutOptions = options ?? new(StringComparer.Ordinal) };

	public static ElkNode Leaf(string id, double width = 152, double height = 45) => Node(id, width, height);

	/// <summary>An edge with one centre label, inline, as mermaid.js gives every edge. A label of no size has no text.</summary>
	public static ElkEdge Edge(string id, string source, string target, double labelWidth = 0, double labelHeight = 0) =>
		new()
		{
			Id = id,
			Sources = [source],
			Targets = [target],
			Labels =
			[
				new ElkLabel
				{
					Text = labelWidth > 0 || labelHeight > 0 ? "label" : "",
					Width = labelWidth,
					Height = labelHeight,
					LayoutOptions = new(StringComparer.Ordinal) { ["edgeLabels.placement"] = "CENTER", ["edgeLabels.inline"] = "true" },
				},
			],
		};

	/// <summary>The nodes of the tree in preorder, the root first.</summary>
	public static IEnumerable<ElkNode> Preorder(ElkNode root)
	{
		var pending = new Stack<ElkNode>([root]);
		while (pending.TryPop(out var node))
		{
			yield return node;
			for (var i = node.Children.Count - 1; i >= 0; i--)
				pending.Push(node.Children[i]);
		}
	}

	/// <summary>Every number the layout wrote: each node's box, and each edge's container, points and label boxes.</summary>
	public static string Dump(ElkNode root)
	{
		var text = new System.Text.StringBuilder();
		foreach (var node in Preorder(root))
		{
			text.Append(System.Globalization.CultureInfo.InvariantCulture, $"{node.Id} {node.X:R} {node.Y:R} {node.Width:R} {node.Height:R}");
			foreach (var label in node.Labels)
				text.Append(System.Globalization.CultureInfo.InvariantCulture, $" [{label.X:R} {label.Y:R} {label.Width:R} {label.Height:R}]");
			text.Append('\n');
		}

		foreach (var edge in root.Edges)
		{
			text.Append(System.Globalization.CultureInfo.InvariantCulture, $"{edge.Id} {edge.Container}");
			foreach (var section in edge.Sections)
			{
				text.Append(System.Globalization.CultureInfo.InvariantCulture, $" {section.Id} {section.StartPoint.X:R},{section.StartPoint.Y:R}");
				foreach (var bend in section.BendPoints)
					text.Append(System.Globalization.CultureInfo.InvariantCulture, $" {bend.X:R},{bend.Y:R}");
				text.Append(System.Globalization.CultureInfo.InvariantCulture, $" {section.EndPoint.X:R},{section.EndPoint.Y:R}");
			}

			foreach (var label in edge.Labels)
				text.Append(System.Globalization.CultureInfo.InvariantCulture, $" [{label.X:R} {label.Y:R} {label.Width:R} {label.Height:R}]");
			text.Append('\n');
		}

		return text.ToString();
	}
}
