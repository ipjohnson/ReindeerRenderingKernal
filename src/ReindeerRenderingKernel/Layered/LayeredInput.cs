// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

namespace SplashTheMusical.Layout.Layered;

/// <summary>
/// The graph the layered engine lays out: a tree of nodes under <paramref name="Root"/> and the edges between them. The
/// order of each node's children and of the edges is the model order that breaks ties in every stage.
/// </summary>
internal sealed record LayeredInput(LayeredNode Root, IReadOnlyList<LayeredEdge> Edges);

/// <param name="Graph">The options of the graph the node's children form. Set on the root and on every node with children.</param>
/// <param name="FirstLayer">Whether the node is pinned to the first layer of its graph.</param>
/// <param name="CenterPorts">
/// Whether the edge ends on each side of the node sit round the side's centre, as <c>elk.portAlignment.default</c>
/// <c>CENTER</c> puts them, rather than spread over the side.
/// </param>
internal sealed record LayeredNode(
	string Id,
	double Width,
	double Height,
	IReadOnlyList<LayeredNode> Children,
	LayeredGraphOptions? Graph = null,
	bool FirstLayer = false,
	bool CenterPorts = false);

/// <param name="Hierarchy">
/// For a node other than the root, whether its children are laid out in the run of its parent's graph or on their own.
/// </param>
/// <param name="SpacingBase">The value the spacings that are not given are taken from.</param>
/// <param name="Padding">The space between the node's border and its children. 12 on every side when null.</param>
/// <param name="MinimumSize">The least size of the node.</param>
/// <param name="Header">The size of the node's label, which sits inside the node above its children.</param>
internal record LayeredGraphOptions(
	LayeredDirection Direction,
	LayeredHierarchy Hierarchy,
	double SpacingBase,
	double? NodeNode = null,
	double? EdgeEdge = null,
	double? EdgeNodeBetweenLayers = null,
	LayeredPadding? Padding = null,
	double PortsSurrounding = 0,
	(double Width, double Height)? MinimumSize = null,
	(double Width, double Height)? Header = null);

/// <summary>
/// The options of a node whose children <c>elk.box</c> lays out in place of ELK Layered. Its
/// <see cref="LayeredGraphOptions.Padding"/> is 15 on every side when null.
/// </summary>
/// <remarks>
/// The options of <c>elk.box</c> are a record of their own, so the copies of <see cref="LayeredGraphOptions"/> that
/// <see cref="SeparateRuns"/> makes for each run stay their size.
/// </remarks>
internal sealed record LayeredBoxOptions : LayeredGraphOptions
{
	/// <param name="graph">The options the node has besides those of <c>elk.box</c>.</param>
	/// <param name="aspectRatio">The <c>elk.aspectRatio</c> the rows aim at, or null for the algorithm's default.</param>
	/// <param name="expandNodes">Whether each row's boxes grow to the row's height and its last box to the widest row.</param>
	/// <param name="contentAlignment">Where a box that grows keeps its children, as <c>elk.contentAlignment</c> says.</param>
	public LayeredBoxOptions(LayeredGraphOptions graph, double? aspectRatio, bool expandNodes, LayeredContentAlignment contentAlignment)
		: base(graph)
	{
		AspectRatio = aspectRatio;
		ExpandNodes = expandNodes;
		ContentAlignment = contentAlignment;
	}

	public double? AspectRatio { get; init; }

	public bool ExpandNodes { get; init; }

	public LayeredContentAlignment ContentAlignment { get; init; }
}

/// <summary><c>elk.contentAlignment</c>, a set of a vertical and a horizontal alignment.</summary>
[Flags]
internal enum LayeredContentAlignment
{
	None = 0,
	VTop = 1,
	VCenter = 2,
	VBottom = 4,
	HLeft = 8,
	HCenter = 16,
	HRight = 32,
	TopLeft = VTop | HLeft,
}

internal sealed record LayeredPadding(double Top, double Left, double Bottom, double Right)
{
	public static readonly LayeredPadding Default = new(12, 12, 12, 12);
}

/// <param name="Source">The id of the node the edge leaves.</param>
/// <param name="Target">The id of the node the edge enters.</param>
internal sealed record LayeredEdge(string Id, string Source, string Target, LayeredLabel[] Labels);

/// <param name="Inline">Whether the edge runs through a centre label rather than beside it.</param>
/// <param name="Blank">
/// Whether the label's text is white space and not empty. ELK lays such a centre label out though its size is 0, and
/// leaves out one whose text is empty.
/// </param>
internal sealed record LayeredLabel(double Width, double Height, LabelPlacement Placement, bool Inline, bool Blank = false);

/// <summary>The direction the layers follow each other in.</summary>
internal enum LayeredDirection
{
	Down,
	Up,
	Right,
	Left,
}

internal enum LayeredHierarchy
{
	IncludeChildren,
	SeparateChildren,
}

internal enum LabelPlacement
{
	Center,
	Head,
	Tail,
}
