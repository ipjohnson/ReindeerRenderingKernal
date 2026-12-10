// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

namespace SplashTheMusical.Layout.Layered;

/// <summary>
/// The placement of a graph without edges, from the recordings of <c>docs/layered-layout/design.md</c>. The children of
/// each node form one layer, in the order of <see cref="ConnectedComponents"/> when the node is laid out on its own and
/// in model order when it is in its parent's run. They follow each other across the layout direction and are centred
/// on the layer along it. A node with children takes the size of its layer, grown by its padding and header and to its
/// minimum size.
/// </summary>
internal static class EdgeFreePlacement
{
	/// <summary>The space between a header and the children below it, read from the recordings.</summary>
	public const double HeaderSpacing = 5;

	public static void Run(LayeredGraph graph)
	{
		for (var node = graph.Nodes.Count - 1; node >= 0; node--)
		{
			if (graph.Nodes[node].Children.Count > 0)
			{
				Place(graph, node);
			}
		}
	}

	/// <summary>
	/// Places the children of <paramref name="node"/> and sizes it. The children are already sized, because they come
	/// after it in model order.
	/// </summary>
	private static void Place(LayeredGraph graph, int node)
	{
		var container = graph.Nodes[node];
		var options = container.Options!;
		var horizontal = graph.DirectionOf(node) is LayeredDirection.Right or LayeredDirection.Left;
		var separate = graph.IsSeparate(node);
		var order = separate ? [.. ConnectedComponents.Run(graph, node, graph.Buffers).SelectMany(c => c)] : container.Children;
		var spacing = separate ? options.SpacingBase : options.NodeNode ?? options.SpacingBase;

		double Along(LayeredGraphNode n) => horizontal ? n.Width : n.Height;
		double Across(LayeredGraphNode n) => horizontal ? n.Height : n.Width;

		if (separate && node != LayeredGraph.Root)
		{
			Pack(graph, node, order, spacing, Across, Along);
			return;
		}

		var layer = 0.0;
		foreach (var child in order)
		{
			layer = Math.Max(layer, Along(graph.Nodes[child]));
		}

		var padding = options.Padding ?? LayeredPadding.Default;
		var header = options.Header is { Height: > 0 } label ? label.Height + HeaderSpacing : 0;
		var cursor = 0.0;
		for (var i = 0; i < order.Count; i++)
		{
			var child = graph.Nodes[order[i]];
			child.Layer = 0;
			child.Order = i;
			var free = layer - Along(child);
			var along = child.EnteredFromOutside == child.LeftToOutside ? free / 2 : child.LeftToOutside ? free : 0;
			(child.X, child.Y) = horizontal ? (along, cursor) : (cursor, along);
			child.X += padding.Left;
			child.Y += padding.Top + header;
			cursor += Across(child) + spacing;
		}

		var across = order.Count > 0 ? cursor - spacing : 0;
		var width = (horizontal ? layer : across) + padding.Left + padding.Right;
		var height = (horizontal ? across : layer) + padding.Top + header + padding.Bottom;
		if (options.MinimumSize is { } minimum)
		{
			if (width < minimum.Width)
			{
				var grow = (minimum.Width - width) / 2;
				foreach (var child in order)
				{
					graph.Nodes[child].X += grow;
				}

				width = minimum.Width;
			}

			height = Math.Max(height, minimum.Height);
		}

		container.Width = width;
		container.Height = height;
	}

	/// <summary>
	/// Places the children of a container laid out on its own as <see cref="SeparateRuns"/> places its components: in
	/// rows by <see cref="Hierarchy.Pack"/>, each child at the start of its row. ELK stacks the empty divider of a state's
	/// concurrent regions above the region in <c>state/fuzz-0064da32fd6cb3d4</c>, because the two do not fit one row.
	/// </summary>
	private static void Pack(LayeredGraph graph, int node, List<int> order, double spacing, Func<LayeredGraphNode, double> across, Func<LayeredGraphNode, double> along)
	{
		var container = graph.Nodes[node];
		var direction = graph.DirectionOf(node);
		var sizes = order.Select(c => (across(graph.Nodes[c]), along(graph.Nodes[c]))).ToList();
		var (offsets, width, length) = Hierarchy.Pack(sizes, spacing);
		var box = Hierarchy.Border(container.Options!, direction, width, length);
		for (var i = 0; i < order.Count; i++)
		{
			var child = graph.Nodes[order[i]];
			child.Layer = 0;
			child.Order = i;
			var (a, b) = offsets[i];
			var childAlong = sizes[i].Item2;
			(child.X, child.Y) = direction switch
			{
				LayeredDirection.Up => (box.X + a, box.Y + length - b - childAlong),
				LayeredDirection.Right => (box.X + b, box.Y + a),
				LayeredDirection.Left => (box.X + length - b - childAlong, box.Y + a),
				_ => (box.X + a, box.Y + b),
			};
		}

		(container.Width, container.Height) = (box.Width, box.Height);
	}
}
