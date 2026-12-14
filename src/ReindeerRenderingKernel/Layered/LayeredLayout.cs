// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

namespace SplashTheMusical.Layout.Layered;

/// <summary>The layered engine's result, in the shape ELK gives its result.</summary>
/// <param name="Nodes">The box of every node, the root included, with x and y relative to the node's parent.</param>
/// <param name="Edges">The route of every edge, by its id.</param>
internal sealed record LayeredLayout(
	IReadOnlyDictionary<string, LayeredBox> Nodes,
	IReadOnlyDictionary<string, LayeredRoute> Edges);

internal readonly record struct LayeredBox(double X, double Y, double Width, double Height);

internal readonly record struct LayeredPoint(double X, double Y);

/// <param name="Container">The id of the node whose coordinates the points and labels are in.</param>
/// <param name="Points">The route's start, bends and end.</param>
/// <param name="Labels">The box of each label of the edge, in the order of the edge's labels.</param>
internal sealed record LayeredRoute(
	string Container,
	IReadOnlyList<LayeredPoint> Points,
	IReadOnlyList<LayeredBox> Labels);

/// <summary>A graph the layered engine refuses to lay out.</summary>
internal sealed class LayeredException : Exception
{
	public LayeredException(string message)
		: base(message)
	{
	}

	public LayeredException(string message, Exception inner)
		: base(message, inner)
	{
	}
}
