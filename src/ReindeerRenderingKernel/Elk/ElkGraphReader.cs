// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace ReindeerRenderingKernel;

/// <summary>
/// Fills a <see cref="RrkGraphBuilder"/> from elkjs's graph: its nodes in preorder, the root first, with their options
/// and labels, then the root's edges in order. <c>docs/api.md</c> gives the options it reads and what it refuses.
/// </summary>
internal static class ElkGraphReader
{
	/// <summary>
	/// Fills <paramref name="builder"/> from <paramref name="root"/>, with each node and edge at its index in the
	/// lists of <paramref name="buffers"/>.
	/// </summary>
	/// <exception cref="RrkOptionException">An option key or value RRK does not support.</exception>
	/// <exception cref="RrkException">The graph is one RRK refuses.</exception>
	public static void Fill(RrkGraphBuilder builder, ElkNode root, RrkBuffers buffers)
	{
		builder.Clear();
		buffers.Nodes.Clear();
		buffers.Edges.Clear();
		buffers.Index.Clear();
		buffers.EdgeIds.Clear();
		var pending = buffers.Pending;
		pending.Clear();
		pending.Push((root, -1));
		while (pending.Count > 0)
		{
			var (node, parent) = pending.Pop();
			var id = AddNode(builder, node, parent, buffers);
			var children = node.Children;
			for (var i = children.Count - 1; i >= 0; i--)
				pending.Push((children[i], id));
		}

		for (var node = 1; node < buffers.Nodes.Count; node++)
		{
			if (buffers.Nodes[node].Edges.Count > 0)
				throw new RrkException($"The node '{buffers.Nodes[node].Id}' holds edges. RRK reads the edges of the root alone.");
		}

		foreach (var edge in root.Edges)
			AddEdge(builder, edge, buffers);

		builder.Resolve();
	}

	private static int AddNode(RrkGraphBuilder builder, ElkNode node, int parent, RrkBuffers buffers)
	{
		ArgumentNullException.ThrowIfNull(node);
		var nodes = buffers.Nodes;
		if (buffers.Index.TryGetValue(node.Id, out var other))
		{
			throw new RrkException(ReferenceEquals(nodes[other], node)
				? $"The node '{node.Id}' appears twice in the tree."
				: $"Two nodes have the id '{node.Id}'.");
		}

		var owner = $"the node '{node.Id}'";
		if (!IsSize(node.Width) || !IsSize(node.Height))
			throw new RrkException($"The node '{node.Id}' has the size {node.Width} x {node.Height}.");
		var id = builder.AddNode(parent, node.Width, node.Height);
		nodes.Add(node);
		buffers.Index.Add(node.Id, id);

		var box = false;
		var depthFirst = false;
		var labelsPlacement = false;
		var minimumConstraint = false;
		var minimum = (Width: 0.0, Height: 0.0);
		string? boxKey = null;
		foreach (var (key, value) in node.LayoutOptions)
		{
			switch (ElkOptions.NodeOption(key, value, owner))
			{
				case RrkOption.Algorithm:
					box = ElkOptions.OneOf(key, value, owner, "layered", "elk.layered", "org.eclipse.elk.layered", "box", "elk.box", "org.eclipse.elk.box").EndsWith("box", StringComparison.Ordinal);
					break;
				case RrkOption.Direction:
					builder.SetDirection(id, ElkOptions.OneOf(key, value, owner, "UNDEFINED", "RIGHT", "LEFT", "DOWN", "UP") switch
					{
						"RIGHT" => Direction.Right,
						"LEFT" => Direction.Left,
						"DOWN" => Direction.Down,
						"UP" => Direction.Up,
						_ => Direction.Undefined,
					});
					break;
				case RrkOption.HierarchyHandling:
					builder.SetHierarchy(id, ElkOptions.OneOf(key, value, owner, "INHERIT", "INCLUDE_CHILDREN", "SEPARATE_CHILDREN") switch
					{
						"INCLUDE_CHILDREN" => HierarchyHandling.IncludeChildren,
						"SEPARATE_CHILDREN" => HierarchyHandling.SeparateChildren,
						_ => HierarchyHandling.Inherit,
					});
					break;
				case RrkOption.SpacingBaseValue:
					builder.SetSpacingBase(id, ElkOptions.Number(key, value, owner));
					break;
				case RrkOption.SpacingNodeNode:
					builder.SetNodeNodeSpacing(id, ElkOptions.Number(key, value, owner));
					break;
				case RrkOption.SpacingEdgeEdge:
					builder.SetEdgeEdgeSpacing(id, ElkOptions.Number(key, value, owner));
					break;
				case RrkOption.SpacingEdgeNodeBetweenLayers:
					builder.SetEdgeNodeBetweenLayersSpacing(id, ElkOptions.Number(key, value, owner));
					break;
				case RrkOption.Padding:
					var padding = ElkOptions.Sides(key, value, owner);
					builder.SetPadding(id, padding.Top, padding.Left, padding.Bottom, padding.Right);
					break;
				case RrkOption.PortsSurrounding:
					var ports = ElkOptions.Sides(key, value, owner);
					if (ports.Left != ports.Top || ports.Bottom != ports.Top || ports.Right != ports.Top)
						throw ElkOptions.Unsupported(key, value, owner, "the same value on every side");
					builder.SetPortsSurrounding(id, ports.Top);
					break;
				case RrkOption.NodeSizeMinimum:
					minimum = ElkOptions.Vector(key, value, owner);
					break;
				case RrkOption.NodeSizeConstraints:
					if (ElkOptions.IsSet(value, "MINIMUM_SIZE", "NODE_LABELS"))
						minimumConstraint = true;
					else if (!ElkOptions.IsSet(value))
						throw ElkOptions.Unsupported(key, value, owner, "[MINIMUM_SIZE, NODE_LABELS] or []");
					break;
				case RrkOption.NodeLabelsPlacement:
					labelsPlacement = ElkOptions.IsSet(value, "H_CENTER", "V_TOP", "INSIDE")
						? true
						: throw ElkOptions.Unsupported(key, value, owner, "[H_CENTER V_TOP, INSIDE]");
					break;
				case RrkOption.LayerConstraint:
					builder.SetFirstLayer(id, ElkOptions.OneOf(key, value, owner, "NONE", "FIRST") == "FIRST");
					break;
				case RrkOption.PortAlignmentDefault:
					builder.SetCenterPorts(id, ElkOptions.OneOf(key, value, owner, "DISTRIBUTED", "CENTER") == "CENTER");
					break;
				case RrkOption.ConsiderModelOrderStrategy:
					builder.SetConsiderModelOrder(id, ElkOptions.OneOf(key, value, owner, "NONE", "NODES_AND_EDGES") == "NODES_AND_EDGES");
					break;
				case RrkOption.UnnecessaryBendpoints:
					builder.SetUnnecessaryBendpoints(id, ElkOptions.Boolean(key, value, owner));
					break;
				case RrkOption.FixedAlignment:
					builder.SetFixedAlignment(id, ElkOptions.OneOf(key, value, owner, "NONE", "LEFTUP", "RIGHTUP", "LEFTDOWN", "RIGHTDOWN", "BALANCED") switch
					{
						"LEFTUP" => FixedAlignment.LeftUp,
						"RIGHTUP" => FixedAlignment.RightUp,
						"LEFTDOWN" => FixedAlignment.LeftDown,
						"RIGHTDOWN" => FixedAlignment.RightDown,
						"BALANCED" => FixedAlignment.Balanced,
						_ => FixedAlignment.None,
					});
					break;
				case RrkOption.ForceNodeModelOrder:
				case RrkOption.MergeEdges:
					if (ElkOptions.Boolean(key, value, owner))
						throw ElkOptions.Unsupported(key, value, owner, "false");
					break;
				case RrkOption.MergeHierarchyEdges:
					if (!ElkOptions.Boolean(key, value, owner))
						throw ElkOptions.Unsupported(key, value, owner, "true");
					break;
				case RrkOption.CycleBreakingStrategy:
					depthFirst = ElkOptions.OneOf(key, value, owner, "DEPTH_FIRST") == "DEPTH_FIRST";
					break;
				case RrkOption.LayeringStrategy:
					ElkOptions.OneOf(key, value, owner, "NETWORK_SIMPLEX");
					break;
				case RrkOption.NodePlacementStrategy:
					ElkOptions.OneOf(key, value, owner, "BRANDES_KOEPF");
					break;
				case RrkOption.SelfLoopDistribution:
					// The root has no self loop, so its value changes nothing. Every other node keeps ELK's default.
					if (parent < 0)
						ElkOptions.OneOf(key, value, owner, "NORTH", "NORTH_SOUTH", "EQUALLY");
					else
						ElkOptions.OneOf(key, value, owner, "NORTH");
					break;
				case RrkOption.CoffmanGrahamLayerBound:
					ElkOptions.Integer(key, value, owner);
					break;
				case RrkOption.NodeFlexibility:
					ElkOptions.OneOf(key, value, owner, "NONE", "PORT_POSITION", "NODE_SIZE_WHERE_SPACE_PERMITS", "NODE_SIZE");
					break;
				case RrkOption.ImproveCuts:
				case RrkOption.ImproveWrappedEdges:
					ElkOptions.Boolean(key, value, owner);
					break;
				case RrkOption.AspectRatio:
					boxKey ??= key;
					builder.SetAspectRatio(id, ElkOptions.Number(key, value, owner));
					break;
				case RrkOption.ExpandNodes:
					boxKey ??= key;
					builder.SetExpandNodes(id, ElkOptions.Boolean(key, value, owner));
					break;
				case RrkOption.ContentAlignment:
					boxKey ??= key;
					var (vertical, horizontal) = ContentAlignments(key, value, owner);
					builder.SetContentAlignment(id, vertical, horizontal);
					break;
				default:
					throw ElkOptions.NotRead(key, value, owner);
			}
		}

		if (box)
			builder.SetBox(id);
		else if (boxKey is not null)
			throw new RrkOptionException(boxKey, node.LayoutOptions[boxKey], $"The node '{node.Id}' sets the option '{boxKey}', which RRK reads on a node of elk.box alone.");
		if (node.Children.Count > 0 && !box && !depthFirst)
		{
			throw new RrkOptionException(
				ElkOptions.CycleBreakingKey,
				null,
				$"The node '{node.Id}' has children that ELK Layered lays out, and leaves the option '{ElkOptions.CycleBreakingKey}' at ELK's default GREEDY, which RRK does not have. Set it to DEPTH_FIRST.");
		}

		if (minimumConstraint)
			builder.SetMinimumSize(id, minimum.Width, minimum.Height);

		var labels = node.Labels;
		if (labels.Count > 1)
			throw new RrkException($"The node '{node.Id}' has {labels.Count} labels. RRK lays out one label of a node.");
		if (labels.Count == 1)
		{
			var label = labels[0];
			if (!labelsPlacement)
			{
				throw new RrkOptionException(
					ElkOptions.NodeLabelsPlacementKey,
					null,
					$"The node '{node.Id}' has a label and does not set the option '{ElkOptions.NodeLabelsPlacementKey}' to [H_CENTER V_TOP, INSIDE], the one placement RRK lays out.");
			}

			foreach (var (key, value) in label.LayoutOptions)
				throw ElkOptions.NotRead(key, value, $"the label of the node '{node.Id}'");
			if (!IsSize(label.Width) || !IsSize(label.Height))
				throw new RrkException($"The label of the node '{node.Id}' has the size {label.Width} x {label.Height}.");
			builder.SetNodeLabel(id, label.Width, label.Height);
		}

		return id;
	}

	private static void AddEdge(RrkGraphBuilder builder, ElkEdge edge, RrkBuffers buffers)
	{
		ArgumentNullException.ThrowIfNull(edge);
		if (!buffers.EdgeIds.Add(edge.Id))
			throw new RrkException($"Two edges have the id '{edge.Id}'.");
		if (edge.Sources.Count != 1 || edge.Targets.Count != 1)
			throw new RrkException($"The edge '{edge.Id}' has {edge.Sources.Count} sources and {edge.Targets.Count} targets. RRK lays out an edge of one source and one target.");
		var source = End(edge, edge.Sources[0], buffers);
		var target = End(edge, edge.Targets[0], buffers);
		foreach (var (key, value) in edge.LayoutOptions)
			throw ElkOptions.NotRead(key, value, $"the edge '{edge.Id}'");
		builder.AddEdge(source, target);
		buffers.Edges.Add(edge);

		var owner = $"a label of the edge '{edge.Id}'";
		foreach (var label in edge.Labels)
		{
			var placement = EdgeLabelPlacement.Center;
			var inline = false;
			foreach (var (key, value) in label.LayoutOptions)
			{
				if (ElkOptions.EdgeLabelOption(key, value, owner) == RrkOption.EdgeLabelsPlacement)
				{
					placement = ElkOptions.OneOf(key, value, owner, "CENTER", "HEAD", "TAIL") switch
					{
						"HEAD" => EdgeLabelPlacement.Head,
						"TAIL" => EdgeLabelPlacement.Tail,
						_ => EdgeLabelPlacement.Center,
					};
				}
				else
				{
					inline = ElkOptions.Boolean(key, value, owner);
				}
			}

			if (!IsSize(label.Width) || !IsSize(label.Height))
				throw new RrkException($"A label of the edge '{edge.Id}' has the size {label.Width} x {label.Height}.");
			builder.AddEdgeLabel(label.Width, label.Height, placement, inline, !string.IsNullOrEmpty(label.Text));
		}
	}

	private static int End(ElkEdge edge, string id, RrkBuffers buffers)
	{
		if (!buffers.Index.TryGetValue(id, out var node))
			throw new RrkException($"The edge '{edge.Id}' ends on '{id}', which is not a node of the graph.");
		if (node == 0)
			throw new RrkException($"The edge '{edge.Id}' ends on the root '{id}'. RRK lays out edges between the root's descendants.");
		return node;
	}

	/// <summary>A value of <c>elk.contentAlignment</c> such as <c>H_CENTER V_TOP</c>: one vertical and one horizontal alignment.</summary>
	private static (ContentAlignment Vertical, ContentAlignment Horizontal) ContentAlignments(string key, string value, string owner)
	{
		ContentAlignment? vertical = null;
		ContentAlignment? horizontal = null;
		foreach (var word in ElkOptions.Words(value))
		{
			switch (word)
			{
				case "V_TOP" or "V_CENTER" or "V_BOTTOM" when vertical is null:
					vertical = word == "V_TOP" ? ContentAlignment.VTop : word == "V_CENTER" ? ContentAlignment.VCenter : ContentAlignment.VBottom;
					break;
				case "H_LEFT" or "H_CENTER" or "H_RIGHT" when horizontal is null:
					horizontal = word == "H_LEFT" ? ContentAlignment.HLeft : word == "H_CENTER" ? ContentAlignment.HCenter : ContentAlignment.HRight;
					break;
				default:
					throw ElkOptions.Unsupported(key, value, owner, "one of V_TOP, V_CENTER and V_BOTTOM with one of H_LEFT, H_CENTER and H_RIGHT");
			}
		}

		return vertical is { } v && horizontal is { } h
			? (v, h)
			: throw ElkOptions.Unsupported(key, value, owner, "one of V_TOP, V_CENTER and V_BOTTOM with one of H_LEFT, H_CENTER and H_RIGHT");
	}

	private static bool IsSize(double value) => double.IsFinite(value) && value >= 0;
}
