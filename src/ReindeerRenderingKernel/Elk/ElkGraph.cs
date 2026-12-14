// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace ReindeerRenderingKernel;

/// <summary>
/// A node of elkjs's graph, the root included. <see cref="RrkLayout.Layout(ElkNode, RrkBuffers?, RrkCheck?)"/> reads its
/// size, children, labels, edges and options, and writes its position and size. The names are elkjs's under camel case.
/// </summary>
public sealed class ElkNode
{
	public string Id { get; set; } = "";

	/// <summary>The node's x relative to its parent, which the layout writes.</summary>
	public double X { get; set; }

	/// <summary>The node's y relative to its parent, which the layout writes.</summary>
	public double Y { get; set; }

	public double Width { get; set; }

	public double Height { get; set; }

	/// <summary>The node's children, in the model order that breaks ties in every stage.</summary>
	public List<ElkNode> Children { get; set; } = [];

	/// <summary>The graph's edges. RRK reads the root's alone.</summary>
	public List<ElkEdge> Edges { get; set; } = [];

	/// <summary>The node's labels. RRK lays out one, placed by <c>nodeLabels.placement</c>.</summary>
	public List<ElkLabel> Labels { get; set; } = [];

	/// <summary>The node's options by key. <c>docs/api.md</c> lists the keys and values RRK reads. Any other throws.</summary>
	public Dictionary<string, string> LayoutOptions { get; set; } = new(StringComparer.Ordinal);
}

/// <summary>An edge of elkjs's graph, with one source and one target. The layout writes its container and section.</summary>
public sealed class ElkEdge
{
	public string Id { get; set; } = "";

	/// <summary>The id of the node the edge leaves. RRK takes one.</summary>
	public List<string> Sources { get; set; } = [];

	/// <summary>The id of the node the edge enters. RRK takes one.</summary>
	public List<string> Targets { get; set; } = [];

	public List<ElkLabel> Labels { get; set; } = [];

	/// <summary>The edge's options. RRK reads none, so any key throws.</summary>
	public Dictionary<string, string> LayoutOptions { get; set; } = new(StringComparer.Ordinal);

	/// <summary>The id of the node whose coordinates the section and the labels are in, which the layout writes.</summary>
	public string? Container { get; set; }

	/// <summary>The edge's route, which the layout writes: one section, or none when the edge has no route.</summary>
	public List<ElkEdgeSection> Sections { get; set; } = [];
}

/// <summary>A label of a node or an edge. The layout writes its position.</summary>
public sealed class ElkLabel
{
	public string? Id { get; set; }

	/// <summary>The label's text. ELK leaves out an edge label whose text is empty.</summary>
	public string Text { get; set; } = "";

	/// <summary>
	/// The label's x, which the layout writes: relative to its node for a node label, and to its edge's
	/// <see cref="ElkEdge.Container"/> for an edge label.
	/// </summary>
	public double X { get; set; }

	public double Y { get; set; }

	public double Width { get; set; }

	public double Height { get; set; }

	/// <summary>The label's options. An edge label takes <c>edgeLabels.placement</c> and <c>edgeLabels.inline</c>.</summary>
	public Dictionary<string, string> LayoutOptions { get; set; } = new(StringComparer.Ordinal);
}

/// <summary>An edge's route from its start through its bend points to its end, relative to its edge's container.</summary>
public sealed class ElkEdgeSection
{
	/// <summary>The edge's id and <c>_s0</c>, as ELK names an edge's first section.</summary>
	public string Id { get; set; } = "";

	public ElkPoint StartPoint { get; set; }

	public ElkPoint EndPoint { get; set; }

	public List<ElkPoint> BendPoints { get; set; } = [];

	/// <summary>The id of the edge's source.</summary>
	public string? IncomingShape { get; set; }

	/// <summary>The id of the edge's target.</summary>
	public string? OutgoingShape { get; set; }
}

public readonly record struct ElkPoint(double X, double Y);
