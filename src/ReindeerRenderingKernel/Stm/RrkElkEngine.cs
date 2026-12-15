// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using Stm = global::SplashTheMusical.Layout.Elk;

namespace ReindeerRenderingKernel;

/// <summary>
/// SplashTheMusical's <see cref="Stm.IElkLayoutEngine"/> over RRK. It copies the ELK graph STM builds into RRK's
/// <see cref="ElkNode"/>, lays that out with <see cref="RrkLayout"/>, and writes RRK's result into STM's graph: every
/// node's position and size, every label's position and size, and every edge's container and sections. STM's graph is
/// unchanged when the layout throws.
/// </summary>
public sealed class RrkElkEngine : Stm.IElkLayoutEngine
{
	/// <summary>The options of a node, edge or label whose <c>LayoutOptions</c> is null. RRK only reads them.</summary>
	private static readonly Dictionary<string, string> NoOptions = new(StringComparer.Ordinal);

	/// <summary>The buffers of the layouts on this thread, which run one at a time.</summary>
	[ThreadStatic]
	private static Buffers? t_buffers;

	private RrkElkEngine()
	{
	}

	/// <summary>
	/// The engine, for <c>new Mermaid(elkEngine: RrkElkEngine.Default)</c> without a container. It holds no state between
	/// calls and serves calls on several threads at once.
	/// </summary>
	public static RrkElkEngine Default { get; } = new();

	/// <summary>
	/// Lays out <paramref name="graph"/> with RRK and writes the result into it. RRK reads the option keys and values
	/// mermaid.js gives elkjs, as <c>docs/api.md</c> lists them, and refuses the others.
	/// </summary>
	/// <exception cref="Stm.ElkLayoutException">
	/// RRK refuses the graph, such as an option it does not read or an edge that ends on a node the graph lacks. The
	/// inner exception is the <see cref="RrkException"/> or <see cref="RrkOptionException"/> that says why.
	/// </exception>
	/// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
	public void Layout(Stm.ElkNode graph, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(graph);
		var buffers = t_buffers ??= new Buffers();
		try
		{
			RrkLayout.Layout(Read(graph, buffers), cancellationToken, buffers.Kernel);
			Write(buffers);
		}
		catch (RrkException e)
		{
			throw new Stm.ElkLayoutException(e.Message, e);
		}
		finally
		{
			buffers.Release();
		}
	}

	/// <summary>RRK's graph of <paramref name="graph"/>, with each node, edge and label paired with STM's in <paramref name="buffers"/>.</summary>
	private static ElkNode Read(Stm.ElkNode graph, Buffers buffers)
	{
		buffers.Release();
		var root = Node(graph, buffers);
		var pending = buffers.Pending;
		pending.Push((graph, root));
		while (pending.TryPop(out var pair))
		{
			var (node, own) = pair;
			if (node.Labels is { } labels)
			{
				foreach (var label in labels)
					own.Labels.Add(Label(label, buffers));
			}

			if (node.Children is { } children)
			{
				foreach (var child in children)
				{
					ArgumentNullException.ThrowIfNull(child, nameof(graph));
					var ownChild = Node(child, buffers);
					own.Children.Add(ownChild);
					pending.Push((child, ownChild));
				}
			}

			if (node.Edges is { } edges)
			{
				foreach (var edge in edges)
				{
					ArgumentNullException.ThrowIfNull(edge, nameof(graph));
					var ownEdge = new ElkEdge
					{
						Id = edge.Id,
						Sources = [.. edge.Sources],
						Targets = [.. edge.Targets],
						LayoutOptions = Options(edge.LayoutOptions),
					};
					if (edge.Labels is { } edgeLabels)
					{
						foreach (var label in edgeLabels)
							ownEdge.Labels.Add(Label(label, buffers));
					}

					own.Edges.Add(ownEdge);
					buffers.Edges.Add((edge, ownEdge));
				}
			}
		}

		return root;
	}

	private static ElkNode Node(Stm.ElkNode node, Buffers buffers)
	{
		var own = new ElkNode
		{
			Id = node.Id,
			X = node.X ?? 0,
			Y = node.Y ?? 0,
			Width = node.Width ?? 0,
			Height = node.Height ?? 0,
			LayoutOptions = Options(node.LayoutOptions),
		};
		buffers.Nodes.Add((node, own));
		return own;
	}

	private static ElkLabel Label(Stm.ElkLabel label, Buffers buffers)
	{
		ArgumentNullException.ThrowIfNull(label);
		var own = new ElkLabel
		{
			Id = label.Id,
			Text = label.Text ?? "",
			X = label.X ?? 0,
			Y = label.Y ?? 0,
			Width = label.Width ?? 0,
			Height = label.Height ?? 0,
			LayoutOptions = Options(label.LayoutOptions),
		};
		buffers.Labels.Add((label, own));
		return own;
	}

	/// <summary>The options as RRK takes them. RRK only reads them, so STM's own dictionary goes through without a copy.</summary>
	private static Dictionary<string, string> Options(IReadOnlyDictionary<string, string>? options) => options switch
	{
		null => NoOptions,
		Dictionary<string, string> dictionary => dictionary,
		_ => new Dictionary<string, string>(options, StringComparer.Ordinal),
	};

	private static void Write(Buffers buffers)
	{
		foreach (var (node, own) in buffers.Nodes)
		{
			node.X = own.X;
			node.Y = own.Y;
			node.Width = own.Width;
			node.Height = own.Height;
		}

		foreach (var (label, own) in buffers.Labels)
		{
			label.X = own.X;
			label.Y = own.Y;
			label.Width = own.Width;
			label.Height = own.Height;
		}

		foreach (var (edge, own) in buffers.Edges)
		{
			edge.Container = own.Container;
			var sections = new List<Stm.ElkEdgeSection>(own.Sections.Count);
			foreach (var section in own.Sections)
			{
				var bends = new List<Stm.ElkPoint>(section.BendPoints.Count);
				foreach (var bend in section.BendPoints)
					bends.Add(new Stm.ElkPoint(bend.X, bend.Y));
				sections.Add(new Stm.ElkEdgeSection
				{
					Id = section.Id,
					StartPoint = new Stm.ElkPoint(section.StartPoint.X, section.StartPoint.Y),
					EndPoint = new Stm.ElkPoint(section.EndPoint.X, section.EndPoint.Y),
					BendPoints = bends,
				});
			}

			edge.Sections = sections;
		}
	}

	/// <summary>RRK's buffers, and STM's nodes, labels and edges of one layout paired with RRK's.</summary>
	private sealed class Buffers
	{
		public readonly RrkBuffers Kernel = new();
		public readonly List<(Stm.ElkNode Node, ElkNode Own)> Nodes = [];
		public readonly List<(Stm.ElkLabel Label, ElkLabel Own)> Labels = [];
		public readonly List<(Stm.ElkEdge Edge, ElkEdge Own)> Edges = [];
		public readonly Stack<(Stm.ElkNode Node, ElkNode Own)> Pending = new();

		/// <summary>Lets go of the last graph's objects and keeps the room.</summary>
		public void Release()
		{
			Kernel.Release();
			Nodes.Clear();
			Labels.Clear();
			Edges.Clear();
			Pending.Clear();
		}
	}
}
