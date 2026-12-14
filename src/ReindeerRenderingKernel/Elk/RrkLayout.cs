// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace ReindeerRenderingKernel;

/// <summary>
/// RRK's entry for elkjs's graph: <c>elk.layout(graph)</c> of elkjs, run on the same thread. It reads the graph as
/// <c>docs/api.md</c> says, lays it out with the port of ELK Layered and <c>elk.box</c>, and writes the result into the
/// graph as elkjs does.
/// </summary>
public static class RrkLayout
{
	/// <summary>
	/// Lays out <paramref name="graph"/> and writes the result into it: every node's position relative to its parent and
	/// its size, each node label's position relative to its node, and each edge's <see cref="ElkEdge.Container"/>, its
	/// section and its labels' positions relative to that container. Deterministic, and holds no state between calls. The
	/// result is the same with and without <paramref name="buffers"/> and <paramref name="check"/>.
	/// </summary>
	/// <param name="buffers">The caller's buffers, which the engine reuses, or null for new ones.</param>
	/// <param name="check">
	/// Called every few thousand iterations of the engine's loops and between its processors, so that it can stop the
	/// layout by throwing. Null for none.
	/// </param>
	/// <returns><paramref name="graph"/>.</returns>
	/// <exception cref="RrkOptionException">An option key or value RRK does not support, with the key named.</exception>
	/// <exception cref="RrkException">The graph is one RRK refuses, as the message says.</exception>
	public static ElkNode Layout(ElkNode graph, RrkBuffers? buffers = null, RrkCheck? check = null)
	{
		ArgumentNullException.ThrowIfNull(graph);
		buffers ??= new RrkBuffers();
		var builder = buffers.Builder;
		ElkGraphReader.Fill(builder, graph, buffers);
		try
		{
			builder.Layout(check);
		}
		catch (InvalidOperationException e)
		{
			throw new RrkException($"RRK does not lay out this graph: {e.Message}", e);
		}

		Write(builder, buffers.Nodes, buffers.Edges);
		return graph;
	}

	/// <summary>
	/// Lays out <paramref name="graph"/> as <see cref="Layout(ElkNode, RrkBuffers?, RrkCheck?)"/> does, and stops with
	/// <see cref="OperationCanceledException"/> once <paramref name="cancellationToken"/> is cancelled.
	/// </summary>
	public static ElkNode Layout(ElkNode graph, CancellationToken cancellationToken, RrkBuffers? buffers = null)
	{
		cancellationToken.ThrowIfCancellationRequested();
		return Layout(graph, buffers, cancellationToken.CanBeCanceled ? cancellationToken.ThrowIfCancellationRequested : null);
	}

	/// <summary>Writes the laid-out graph of <paramref name="builder"/> into the nodes and edges it was filled from.</summary>
	internal static void Write(RrkGraphBuilder builder, List<ElkNode> nodes, List<ElkEdge> edges)
	{
		for (var node = 0; node < nodes.Count; node++)
		{
			var elk = nodes[node];
			elk.X = builder.X(node);
			elk.Y = builder.Y(node);
			elk.Width = builder.Width(node);
			elk.Height = builder.Height(node);
			if (builder.NodeLabel(node) is var label and >= 0)
				WriteLabel(builder, label, elk.Labels[0]);
		}

		for (var edge = 0; edge < edges.Count; edge++)
		{
			var elk = edges[edge];
			var container = builder.Container(edge);
			elk.Container = container < 0 ? null : nodes[container].Id;
			var count = builder.SectionPointCount(edge);
			var sections = new List<ElkEdgeSection>(1);
			if (count >= 2)
			{
				var bends = new List<ElkPoint>(count - 2);
				for (var i = 1; i < count - 1; i++)
					bends.Add(new ElkPoint(builder.SectionX(edge, i), builder.SectionY(edge, i)));
				sections.Add(new ElkEdgeSection
				{
					Id = elk.Id + "_s0",
					StartPoint = new ElkPoint(builder.SectionX(edge, 0), builder.SectionY(edge, 0)),
					EndPoint = new ElkPoint(builder.SectionX(edge, count - 1), builder.SectionY(edge, count - 1)),
					BendPoints = bends,
					IncomingShape = elk.Sources[0],
					OutgoingShape = elk.Targets[0],
				});
			}

			elk.Sections = sections;
			var first = builder.EdgeFirstLabel(edge);
			for (var i = 0; i < builder.EdgeLabelCount(edge); i++)
				WriteLabel(builder, first + i, elk.Labels[i]);
		}
	}

	private static void WriteLabel(RrkGraphBuilder builder, int label, ElkLabel elk)
	{
		elk.X = builder.LabelX(label);
		elk.Y = builder.LabelY(label);
		elk.Width = builder.LabelWidth(label);
		elk.Height = builder.LabelHeight(label);
	}
}
