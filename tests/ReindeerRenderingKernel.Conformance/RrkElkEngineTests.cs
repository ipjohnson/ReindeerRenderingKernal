using Microsoft.Extensions.DependencyInjection;
using SplashTheMusical;
using Stm = SplashTheMusical.Layout.Elk;

namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// RRK as SplashTheMusical's ELK engine. Every recorded layered call, laid out through the
/// <see cref="Stm.IElkLayoutEngine"/> that <see cref="RrkServices.AddReindeerRenderingKernel"/> registers, gives the
/// numbers <see cref="RrkLayout"/> gives or the refusal it throws, and the cases with ELK's numbers through it are
/// counted. A host of STM 0.3.0-alpha that calls <see cref="RrkServices.AddReindeerRenderingKernel"/> renders
/// <c>elk</c> with RRK.
/// </summary>
public class RrkElkEngineTests
{
	/// <summary>The number of cases that must have ELK's numbers on every call through the interface.</summary>
	private const int Cases = 50;

	private const string Flowchart = """
		flowchart TD
		  A[Start] --> B{Is it?}
		  B -->|Yes| C[OK]
		  B -->|No| D[End]
		  subgraph S
		    C --> E[Done]
		  end
		""";

	private static readonly Lazy<List<CaseRun>> Runs = new(Run);

	[VerifyTest]
	public void EveryCallHasRrkLayoutsNumbersThroughTheInterface()
	{
		var runs = Runs.Value;
		var differences = runs.SelectMany(c => c.Differences).ToList();

		runs.Sum(c => c.Calls).Should().BeGreaterThan(0);
		differences.Should().BeEmpty($"{differences.Count} calls differ:\n{string.Join('\n', differences.Take(40))}");
	}

	[VerifyTest]
	public void AtLeastFiftyCasesHaveElksNumbersThroughTheInterface()
	{
		var runs = Runs.Value;
		var exact = runs.Count(c => c.SameAsElk);

		exact.Should().BeGreaterThanOrEqualTo(Cases, $"{exact} of {runs.Count} cases have ELK's numbers on every call");
	}

	[VerifyTest]
	public void AHostThatCallsAddReindeerRenderingKernelRendersElkWithRrk()
	{
		var withRrk = new Mermaid(elkEngine: RrkElkEngine.Default).RenderSvg(Flowchart);
		var withDagre = new Mermaid().RenderSvg(Flowchart);

		withRrk.Should().NotBe(withDagre);
		Render(services => services.AddReindeerRenderingKernel().AddSplashTheMusical()).Should().Be(withRrk);
		Render(services => services.AddSplashTheMusical()).Should().Be(withDagre);
	}

	[VerifyTest]
	public void AddReindeerRenderingKernelAfterAddSplashTheMusicalRendersElkWithRrk()
	{
		Render(services =>
		{
			services.AddSplashTheMusical();
			services.AddReindeerRenderingKernel();
		}).Should().Be(new Mermaid(elkEngine: RrkElkEngine.Default).RenderSvg(Flowchart));
	}

	private static string Render(Action<IServiceCollection> register)
	{
		var services = new ServiceCollection();
		register(services);
		using var provider = services.BuildServiceProvider();
		return ((Mermaid)provider.GetRequiredService<IMermaid>()).RenderSvg(Flowchart);
	}

	private static List<CaseRun> Run()
	{
		using var provider = new ServiceCollection().AddReindeerRenderingKernel().BuildServiceProvider();
		var engine = provider.GetRequiredService<Stm.IElkLayoutEngine>();
		var runs = new List<CaseRun>();
		foreach (var file in ElkRecords.Files(CorpusCheck.CorpusRoot))
		{
			if (ElkRecords.ReadLayered(Path.Combine(CorpusCheck.CorpusRoot, file)) is not { Count: > 0 } records)
				continue;
			var differences = new List<string>();
			var sameAsElk = true;
			for (var call = 0; call < records.Count; call++)
			{
				var record = records[call];
				if (record.Input.Ports.Count > 0)
				{
					sameAsElk = false;
					continue;
				}

				var at = $"{file} call {call + 1}";
				var (direct, directRefusal) = Lay(() => ElkGraphs.Run(record.Input));
				var (through, refusal) = Lay(() =>
				{
					var graph = From(record.Input);
					engine.Layout(graph);
					return Layout(graph);
				});
				if (refusal != directRefusal)
					differences.Add($"{at}: RrkLayout {directRefusal ?? "lays it out"}, and the interface {refusal ?? "lays it out"}");
				else if (through is not null && direct is not null && ElkLayoutComparer.Exact(through, direct) is { } difference)
					differences.Add($"{at}: {difference}");
				sameAsElk &= through is not null && ElkLayoutComparer.Exact(through, ElkDrawing.Result(record)) is null;
			}

			runs.Add(new CaseRun(records.Count, differences, sameAsElk));
		}

		return runs;
	}

	/// <summary>The layout, or the message of RRK's refusal, as RrkLayout and the interface each throw it.</summary>
	private static (LayeredLayout? Layout, string? Refusal) Lay(Func<LayeredLayout> layout)
	{
		try
		{
			return (layout(), null);
		}
		catch (RrkException e)
		{
			return (null, e.Message);
		}
		catch (Stm.ElkLayoutException e) when (e.InnerException is RrkException)
		{
			return (null, e.Message);
		}
	}

	/// <summary>
	/// STM's graph of <paramref name="input"/>, as <see cref="ElkGraphs.From"/> builds RRK's: a list or a size the
	/// recording leaves out stays null.
	/// </summary>
	private static Stm.ElkNode From(ElkInput input)
	{
		var nodes = new Dictionary<string, Stm.ElkNode>(StringComparer.Ordinal);
		Stm.ElkNode? root = null;
		foreach (var node in input.Nodes)
		{
			var elk = new Stm.ElkNode { Id = node.Id, Width = node.Width, Height = node.Height };
			nodes.Add(node.Id, elk);
			if (node.Parent is null)
				root = elk;
			else
				(nodes[node.Parent].Children ??= []).Add(elk);
		}

		var edges = new Dictionary<string, Stm.ElkEdge>(StringComparer.Ordinal);
		foreach (var edge in input.Edges)
		{
			var elk = new Stm.ElkEdge { Id = edge.Id, Sources = [.. edge.Sources], Targets = [.. edge.Targets] };
			edges.Add(edge.Id, elk);
			(nodes[edge.Container].Edges ??= []).Add(elk);
		}

		foreach (var label in input.Labels.OrderBy(l => l.Index))
		{
			var labels = label.OwnerKind switch
			{
				"node" => nodes[label.Owner].Labels ??= [],
				"edge" => edges[label.Owner].Labels ??= [],
				_ => throw new FormatException($"A label of the {label.OwnerKind} '{label.Owner}', which ElkNode does not hold."),
			};
			labels.Add(new Stm.ElkLabel { Text = label.Text, Width = label.Width, Height = label.Height });
		}

		var options = new Dictionary<object, Dictionary<string, string>>(ReferenceEqualityComparer.Instance);
		foreach (var option in input.Options.Where(o => !o.IsProperty))
		{
			object owner = option.OwnerKind switch
			{
				"node" => nodes[option.Owner],
				"edge" => edges[option.Owner],
				"node-label" => nodes[option.Owner].Labels![option.LabelIndex ?? 0],
				"edge-label" => edges[option.Owner].Labels![option.LabelIndex ?? 0],
				_ => throw new FormatException($"An option of the {option.OwnerKind} '{option.Owner}', which ElkNode does not hold."),
			};
			if (!options.TryGetValue(owner, out var values))
			{
				values = new Dictionary<string, string>(StringComparer.Ordinal);
				options.Add(owner, values);
				switch (owner)
				{
					case Stm.ElkNode n:
						n.LayoutOptions = values;
						break;
					case Stm.ElkEdge e:
						e.LayoutOptions = values;
						break;
					case Stm.ElkLabel l:
						l.LayoutOptions = values;
						break;
				}
			}

			values[option.Key] = option.Value;
		}

		return root ?? throw new FormatException("The ELK input has no root node.");
	}

	/// <summary>STM's laid-out graph in the shape of <see cref="ElkGraphs.Layout"/>. A value the engine left null is NaN.</summary>
	private static LayeredLayout Layout(Stm.ElkNode graph)
	{
		var boxes = new Dictionary<string, LayeredBox>(StringComparer.Ordinal);
		var pending = new Stack<Stm.ElkNode>([graph]);
		while (pending.TryPop(out var node))
		{
			boxes.TryAdd(node.Id, new LayeredBox(node.X ?? double.NaN, node.Y ?? double.NaN, node.Width ?? double.NaN, node.Height ?? double.NaN));
			foreach (var child in node.Children ?? [])
				pending.Push(child);
		}

		var routes = new Dictionary<string, LayeredRoute>(StringComparer.Ordinal);
		foreach (var edge in graph.Edges ?? [])
		{
			var points = new List<LayeredPoint>();
			if (edge.Sections is { Count: > 0 } sections)
			{
				var section = sections[0];
				points.Add(new LayeredPoint(section.StartPoint.X, section.StartPoint.Y));
				points.AddRange((section.BendPoints ?? []).Select(p => new LayeredPoint(p.X, p.Y)));
				points.Add(new LayeredPoint(section.EndPoint.X, section.EndPoint.Y));
			}

			var labels = (edge.Labels ?? []).Select(l => new LayeredBox(l.X ?? double.NaN, l.Y ?? double.NaN, l.Width ?? double.NaN, l.Height ?? double.NaN));
			routes.Add(edge.Id, new LayeredRoute(edge.Container ?? "", points, [.. labels]));
		}

		return new LayeredLayout(boxes, routes);
	}

	private sealed record CaseRun(int Calls, List<string> Differences, bool SameAsElk);
}
