using System.Collections.ObjectModel;
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Stm = SplashTheMusical.Layout.Elk;

namespace ReindeerRenderingKernel.Tests.Layout;

/// <summary>
/// <see cref="RrkElkEngine"/>, RRK as SplashTheMusical's <see cref="Stm.IElkLayoutEngine"/>: it writes the numbers
/// <see cref="RrkLayout"/> gives into STM's graph, reads a null as RRK's default, turns RRK's refusals into
/// <see cref="Stm.ElkLayoutException"/>, stops on its token, and <see cref="RrkServices.AddReindeerRenderingKernel"/>
/// registers it once.
/// </summary>
public sealed class RrkElkEngineTests
{
	/// <summary>A flowchart of a container <c>G</c> holding <c>b</c> and <c>c</c>, with <c>a</c> before it and a label on <c>a-b</c>.</summary>
	private static ElkNode Flowchart()
	{
		var group = ElkTestGraphs.Node("G", 0, 0, ElkTestGraphs.LayeredContainer(), ElkTestGraphs.Leaf("b", 80, 40), ElkTestGraphs.Leaf("c", 80, 40));
		group.LayoutOptions["elk.padding"] = "[top=24,left=24,bottom=24,right=24]";
		group.LayoutOptions["nodeLabels.placement"] = "[H_CENTER V_TOP, INSIDE]";
		group.Labels = [new ElkLabel { Text = "G", Width = 10, Height = 19 }];
		var root = ElkTestGraphs.Node("root", 0, 0, ElkTestGraphs.MermaidRoot(), ElkTestGraphs.Leaf("a", 80, 40), group);
		root.Edges = [ElkTestGraphs.Edge("a-b", "a", "b", 30, 19), ElkTestGraphs.Edge("b-c", "b", "c")];
		return root;
	}

	private static string Expected() => ElkTestGraphs.Dump(RrkLayout.Layout(Flowchart()));

	[VerifyTest]
	public void TheEngineWritesRrkLayoutsNumbersIntoStmsGraph()
	{
		var graph = ToStm(Flowchart());

		RrkElkEngine.Default.Layout(graph);

		Dump(graph).Should().Be(Expected());
		var ab = graph.Edges![0];
		ab.Container.Should().Be("root");
		ab.Sections!.Single().Id.Should().Be("a-b_s0");
		graph.Edges[1].Container.Should().Be("G");
	}

	[VerifyTest]
	public void OptionsThatAreNotADictionaryGiveTheSameNumbers()
	{
		var graph = ToStm(Flowchart(), readOnlyOptions: true);

		RrkElkEngine.Default.Layout(graph);

		Dump(graph).Should().Be(Expected());
	}

	[VerifyTest]
	public void ANullSizeOrTextIsReadAsZeroOrEmpty()
	{
		var graph = ToStm(Flowchart());
		graph.Width = null;
		graph.Children![1].Width = null;
		graph.Children[1].Height = null;
		var label = graph.Edges![1].Labels![0];
		(label.Text, label.Width, label.Height) = (null, null, null);

		RrkElkEngine.Default.Layout(graph);

		Dump(graph).Should().Be(Expected());
		(label.Width, label.Height).Should().Be(((double?)0, (double?)0));
	}

	[VerifyTest]
	public void AnOptionRrkDoesNotReadIsAnElkLayoutExceptionAndLeavesTheGraphUnchanged()
	{
		var rrk = Flowchart();
		rrk.Children[0].LayoutOptions["elk.unknown"] = "1";
		var graph = ToStm(rrk);

		var failure = Throws<Stm.ElkLayoutException>(() => RrkElkEngine.Default.Layout(graph));

		var inner = (RrkOptionException)failure.InnerException!;
		inner.Key.Should().Be("elk.unknown");
		failure.Message.Should().Be(inner.Message);
		Untouched(graph).Should().BeTrue();
	}

	[VerifyTest]
	public void AnEdgeToANodeTheGraphLacksIsAnElkLayoutException()
	{
		var rrk = Flowchart();
		rrk.Edges[1].Targets = ["missing"];
		var graph = ToStm(rrk);

		var failure = Throws<Stm.ElkLayoutException>(() => RrkElkEngine.Default.Layout(graph));

		failure.InnerException.Should().BeOfType<RrkException>();
		failure.Message.Should().Contain("missing");
		Untouched(graph).Should().BeTrue();
	}

	[VerifyTest]
	public void ALayoutAfterARefusalGivesTheSameNumbers()
	{
		var rrk = Flowchart();
		rrk.Edges[1].Targets = ["missing"];
		Throws<Stm.ElkLayoutException>(() => RrkElkEngine.Default.Layout(ToStm(rrk)));
		var graph = ToStm(Flowchart());

		RrkElkEngine.Default.Layout(graph);

		Dump(graph).Should().Be(Expected());
	}

	[VerifyTest]
	public void ACancelledTokenStopsTheLayoutAndLeavesTheGraphUnchanged()
	{
		var graph = ToStm(Flowchart());
		using var source = new CancellationTokenSource();
		source.Cancel();

		Throws<OperationCanceledException>(() => RrkElkEngine.Default.Layout(graph, source.Token));

		Untouched(graph).Should().BeTrue();
	}

	[VerifyTest]
	public void ANullGraphThrows()
	{
		Throws<ArgumentNullException>(() => RrkElkEngine.Default.Layout(null!));
	}

	[VerifyTest]
	public void LayoutsOnSeveralThreadsGiveTheSameNumbers()
	{
		var expected = Expected();
		var dumps = new string[64];

		Parallel.For(0, dumps.Length, i =>
		{
			var graph = ToStm(Flowchart());
			RrkElkEngine.Default.Layout(graph);
			dumps[i] = Dump(graph);
		});

		dumps.Should().OnlyContain(d => d == expected);
	}

	[VerifyTest]
	public void AddReindeerRenderingKernelRegistersTheEngineOnce()
	{
		var services = new ServiceCollection();

		ReferenceEquals(services.AddReindeerRenderingKernel(), services).Should().BeTrue();
		services.AddReindeerRenderingKernel();

		services.Count(d => d.ServiceType == typeof(Stm.IElkLayoutEngine)).Should().Be(1);
		using var provider = services.BuildServiceProvider();
		provider.GetRequiredService<Stm.IElkLayoutEngine>().Should().BeSameAs(RrkElkEngine.Default);
	}

	[VerifyTest]
	public void AddReindeerRenderingKernelRefusesANullCollection()
	{
		Throws<ArgumentNullException>(() => RrkServices.AddReindeerRenderingKernel(null!));
	}

	/// <summary>
	/// STM's graph of RRK's <paramref name="node"/>, with null for every empty list and for the options of an owner
	/// that has none, and each other options dictionary a <see cref="ReadOnlyDictionary{TKey, TValue}"/> when
	/// <paramref name="readOnlyOptions"/> is set.
	/// </summary>
	private static Stm.ElkNode ToStm(ElkNode node, bool readOnlyOptions = false) => new()
	{
		Id = node.Id,
		Width = node.Width,
		Height = node.Height,
		LayoutOptions = Options(node.LayoutOptions, readOnlyOptions),
		Labels = node.Labels.Count == 0 ? null : [.. node.Labels.Select(l => ToStm(l, readOnlyOptions))],
		Children = node.Children.Count == 0 ? null : [.. node.Children.Select(c => ToStm(c, readOnlyOptions))],
		Edges = node.Edges.Count == 0 ? null : [.. node.Edges.Select(e => new Stm.ElkEdge
		{
			Id = e.Id,
			Sources = [.. e.Sources],
			Targets = [.. e.Targets],
			LayoutOptions = Options(e.LayoutOptions, readOnlyOptions),
			Labels = e.Labels.Count == 0 ? null : [.. e.Labels.Select(l => ToStm(l, readOnlyOptions))],
		})],
	};

	private static Stm.ElkLabel ToStm(ElkLabel label, bool readOnlyOptions) => new()
	{
		Id = label.Id,
		Text = label.Text,
		Width = label.Width,
		Height = label.Height,
		LayoutOptions = Options(label.LayoutOptions, readOnlyOptions),
	};

	private static IReadOnlyDictionary<string, string>? Options(Dictionary<string, string> options, bool readOnly) =>
		options.Count == 0 ? null : readOnly ? new ReadOnlyDictionary<string, string>(options) : options;

	/// <summary>Whether the layout wrote nothing: no node has a position and no edge a container or a section.</summary>
	private static bool Untouched(Stm.ElkNode graph) =>
		Preorder(graph).All(n => n.X is null && n.Y is null) && (graph.Edges ?? []).All(e => e.Container is null && e.Sections is null);

	private static IEnumerable<Stm.ElkNode> Preorder(Stm.ElkNode root)
	{
		var pending = new Stack<Stm.ElkNode>([root]);
		while (pending.TryPop(out var node))
		{
			yield return node;
			for (var i = (node.Children?.Count ?? 0) - 1; i >= 0; i--)
				pending.Push(node.Children![i]);
		}
	}

	/// <summary>The numbers of STM's graph as <see cref="ElkTestGraphs.Dump"/> writes RRK's.</summary>
	private static string Dump(Stm.ElkNode root)
	{
		var text = new System.Text.StringBuilder();
		foreach (var node in Preorder(root))
		{
			text.Append(CultureInfo.InvariantCulture, $"{node.Id} {node.X!.Value:R} {node.Y!.Value:R} {node.Width!.Value:R} {node.Height!.Value:R}");
			foreach (var label in node.Labels ?? [])
				text.Append(CultureInfo.InvariantCulture, $" [{label.X!.Value:R} {label.Y!.Value:R} {label.Width!.Value:R} {label.Height!.Value:R}]");
			text.Append('\n');
		}

		foreach (var edge in root.Edges ?? [])
		{
			text.Append(CultureInfo.InvariantCulture, $"{edge.Id} {edge.Container}");
			foreach (var section in edge.Sections ?? [])
			{
				text.Append(CultureInfo.InvariantCulture, $" {section.Id} {section.StartPoint.X:R},{section.StartPoint.Y:R}");
				foreach (var bend in section.BendPoints ?? [])
					text.Append(CultureInfo.InvariantCulture, $" {bend.X:R},{bend.Y:R}");
				text.Append(CultureInfo.InvariantCulture, $" {section.EndPoint.X:R},{section.EndPoint.Y:R}");
			}

			foreach (var label in edge.Labels ?? [])
				text.Append(CultureInfo.InvariantCulture, $" [{label.X!.Value:R} {label.Y!.Value:R} {label.Width!.Value:R} {label.Height!.Value:R}]");
			text.Append('\n');
		}

		return text.ToString();
	}
}
