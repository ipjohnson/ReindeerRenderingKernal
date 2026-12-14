
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The random draws of crossing minimisation on two recorded calls, recorded by <see cref="JavaRandomLog"/> through
/// <see cref="RrkModel.RandomLog"/> while <see cref="LayerSweepCrossingMinimizer"/> orders the layers. Each expected
/// sequence is the one elkjs 0.12.1 draws on the call, read from its <c>$nextInternal</c> and <c>$setSeed</c>.
/// </summary>
public sealed class RrkDrawsTests
{
	private const string Root = "root";

	/// <summary>
	/// A flat call whose first try sweeps forwards from the initial order over 9 nodes and back over 8 without fewer
	/// crossings, and whose second try randomises the 2 nodes of the last layer and sweeps back to no crossing.
	/// </summary>
	[VerifyTest]
	public void TheDrawsOnTheBlogSchemaComeInElksOrder()
	{
		var call = new RrkCall(Record("er/mermaider-compat-er-blog-schema"));
		var log = new JavaRandomLog();
		call.Scratch.Model.RandomLog = log;
		call.Drive(LayoutProcessor.LayerSweepCrossingMinimizer, (_, _) => { });

		LineAssert.Equal(Draws(log, [Root]), [
			"root NextLong",
			"root NextBoolean",
			"root SetSeed",
			"root NextBoolean",
			.. Repeat(17, "root NextFloat"),
			"root NextBoolean",
			"root NextDouble",
			"root NextDouble",
			.. Repeat(8, "root NextFloat"),
		]);
	}

	/// <summary>
	/// A nested call whose container's graph, two nodes with edges to two others, is swept on its own before the root
	/// with its own random source, and keeps one crossing on all 7 tries. The root keeps its order on its first try. The
	/// driver lays out both graphs up to the processor before P3, and the test runs P3 with the log recording.
	/// </summary>
	[VerifyTest]
	public void TheDrawsOnTheSubgraphCaseComeInElksOrder()
	{
		var call = new RrkCall(Record("flowchart/parser-subgraph-037"));
		var elkLog = ElkLogs.All().First(l => l.Case == "flowchart/parser-subgraph-037" && l.Number == 1);
		var rootLayers = elkLog.Tasks.First(t => t.Sorted is { Graph: "root" }).Sorted!.Layers.Select(l => l.Select(n => n.Id!).ToArray()).ToArray();
		var log = new JavaRandomLog();
		call.Scratch.Model.RandomLog = log;
		string[]? names = null;
		string[][]? ownRootLayers = null;
		string[][]? childLayers = null;
		call.Drive(LayoutProcessor.SortByInputOrderOfModel, (_, top) =>
		{
			var model = call.Scratch.Model;
			ownRootLayers = Layers(call, top);
			var container = Node(call, model, model.LayerNodes(model.Lists.Get(model.Layers(top), 0)), "myTitle");
			var child = model.NestedGraph(container);
			childLayers = Layers(call, child);
			names = new string[model.GraphCount];
			names[top] = Root;
			names[child] = "myTitle";
			call.Scratch.Layered.CrossingMinimizer.Process(top);
		});

		VerifyEquivalent(rootLayers, new[] { new[] { "myTitle", "A" }, ["B"] });
		VerifyEquivalent(NotNull(ownRootLayers), rootLayers);
		VerifyEquivalent(NotNull(childLayers), new[] { new[] { "a", "b" }, ["c", "e"] });
		LineAssert.Equal(Draws(log, NotNull(names)), [
			"root NextLong",
			"root NextBoolean",
			"myTitle NextBoolean",
			"root SetSeed",
			.. Repeat(7, ["root NextBoolean", "myTitle NextDouble", "myTitle NextDouble", .. Repeat(4, "myTitle NextFloat")]),
			"root SetSeed",
			"root NextBoolean",
		]);
	}

	private static ElkRecord Record(string name) =>
		ElkRecords.ReadLayered(Path.Combine(CorpusCheck.CorpusRoot, $"{name}.elk.txt"))[0];

	/// <summary>Each draw of the log as the name of its graph's source and the call.</summary>
	private static List<string> Draws(JavaRandomLog log, string[] names) =>
		[.. Enumerable.Range(0, log.Count).Select(i => $"{names[log.Source(i)]} {log.Draw(i)}")];

	private static string[] Repeat(int times, params string[] draws) => [.. Enumerable.Repeat(draws, times).SelectMany(d => d)];

	private static int Node(RrkCall call, RrkModel model, int list, string id)
	{
		var lists = model.Lists;
		for (var i = 0; i < lists.Count(list); i++)
		{
			var node = lists.Get(list, i);
			if (model.NodeOrigin(node) >= 0 && call.Nodes[model.NodeOrigin(node)].Id == id)
				return node;
		}

		throw new InvalidOperationException($"no node {id}");
	}

	/// <summary>The ids of the nodes of each of the graph's layers, in order.</summary>
	private static string[][] Layers(RrkCall call, int graph)
	{
		var model = call.Scratch.Model;
		var lists = model.Lists;
		var layers = model.Layers(graph);
		return [.. Enumerable.Range(0, lists.Count(layers)).Select(l =>
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			return Enumerable.Range(0, lists.Count(nodes)).Select(i => call.Nodes[model.NodeOrigin(lists.Get(nodes, i))].Id).ToArray();
		})];
	}
}
