using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using ReindeerRenderingKernel.Tests.Transpile.Probe;

namespace ReindeerRenderingKernel.Tests.Transpile;

/// <summary>
/// Holds the TypeScript, Dart and Java that InauguralSwim's swim build writes from swim.json to .NET's results. The
/// sources are three units, one over the other: rrk, the engine and its helpers, and the tests' samples and probe. The
/// build of this project runs swim build into .artifacts/transpile-tests/swim, and each test runs a copy of one target.
/// The TypeScript and Dart entries of docs/api.md, which the native folders of src/ReindeerRenderingKernel hold, give
/// C#'s layout of elkjs's graph through the entry module of each package, which packages/npm and packages/dart hold.
/// </summary>
public sealed class TranspileTests
{
	/// <summary>The recordings of <c>corpus</c> the entries lay out, spread over its files in path order.</summary>
	private const int RecordingCount = 60;

	// Each graph of graphs.jsonl in turn, the sync layout and the async one by turns, and its line: the graph the entry
	// wrote into, or the exception.
	private const string TypeScriptElkMain = """
		import { readFileSync } from 'node:fs';
		import { layout, layoutAsync } from './src/index.ts';

		async function main(): Promise<void> {
			const lines = readFileSync('graphs.jsonl', 'utf8').split('\n').filter((line) => line.length > 0);
			for (let i = 0; i < lines.length; i++) {
				const graph = JSON.parse(lines[i]);
				try {
					const result = i % 2 === 0 ? layout(graph) : await layoutAsync(graph);
					console.log(result === graph ? JSON.stringify(graph) : 'not the graph it was given');
				} catch (e: any) {
					console.log(JSON.stringify({ error: e.name, key: e.key ?? null, message: e.message }));
				}
			}
		}

		await main();

		""";

	private const string DartElkMain = """
		import 'dart:convert';
		import 'dart:io';

		import 'package:rrk_transpile_tests/reindeer_rendering_kernel.dart';

		Future<void> main() async {
		  final lines = File('graphs.jsonl').readAsLinesSync().where((line) => line.isNotEmpty).toList();
		  for (var i = 0; i < lines.length; i++) {
		    final graph = jsonDecode(lines[i]) as Map<String, dynamic>;
		    try {
		      final result = i.isEven ? layout(graph) : await layoutAsync(graph);
		      print(identical(result, graph) ? jsonEncode(graph) : 'not the graph it was given');
		    } on RrkOptionException catch (e) {
		      print(jsonEncode({'error': 'RrkOptionException', 'key': e.key, 'message': e.message}));
		    } on RrkException catch (e) {
		      print(jsonEncode({'error': 'RrkException', 'key': null, 'message': e.message}));
		    }
		  }
		}

		""";

	private const string TypeScriptMain = """
		import { TranspileProbe } from './src/probe.ts';

		for (let i = 0; i < TranspileProbe.Count; i++) {
			console.log(`${i} ${TranspileProbe.run(i)}`);
		}

		""";

	private const string DartMain = """
		import 'package:rrk_transpile_tests/probe.dart';

		void main() {
		  for (var i = 0; i < TranspileProbe.Count; i++) {
		    print('$i ${TranspileProbe.run(i)}');
		  }
		}

		""";

	// The last line holds the transpiled JavaRandom to the JDK's own java.util.Random, nextLong and setSeed of a long
	// included.
	private const string JavaMain = """
		package main;

		import swim.probe.TranspileProbe;
		import swim.rrk.JavaLong;
		import swim.rrk.JavaRandom;

		public final class Main {
			public static void main(String[] args) {
				for (int i = 0; i < TranspileProbe.Count; i++) {
					System.out.println(i + " " + TranspileProbe.run(i));
				}
				System.out.println("java.util.Random " + agrees());
			}

			private static boolean agrees() {
				int[] seeds = {1, 2, 3, 4, 5, 6, 7, 8, 9, 42, -7, 2026, Integer.MAX_VALUE, Integer.MIN_VALUE};
				long[] longs = {Long.MIN_VALUE, Long.MAX_VALUE, -1L, 0L, 1L << 47, (1L << 48) | 5L, 0x123456789ABCDEF0L, -0x123456789ABCDEF0L};
				for (int seed : seeds) {
					java.util.Random expected = new java.util.Random(seed);
					JavaRandom actual = new JavaRandom(seed);
					for (int i = 0; i < 2000; i++) {
						int bound = 1 + (i * 7919) % 100000;
						if (expected.nextInt() != actual.nextInt()
							|| expected.nextInt(bound) != actual.nextIntBounded(bound)
							|| expected.nextInt(16) != actual.nextIntBounded(16)
							|| expected.nextInt(1073741825) != actual.nextIntBounded(1073741825)
							|| expected.nextBoolean() != actual.nextBoolean()
							|| expected.nextDouble() != actual.nextDouble()
							|| (double) expected.nextFloat() != actual.nextFloat()) {
							return false;
						}
					}

					for (int i = 0; i < 2000; i++) {
						long value = expected.nextLong();
						JavaLong halves = actual.nextLong();
						if ((((long) halves.High << 32) | (halves.Low & 0xFFFFFFFFL)) != value) {
							return false;
						}
						if (i % 3 == 0) {
							expected.setSeed(value);
							actual.setSeedLong(halves);
						}
						if (expected.nextInt() != actual.nextInt()) {
							return false;
						}
					}

					for (long value : longs) {
						expected.setSeed(value);
						actual.setSeedLong(new JavaLong((int) (value >> 32), (int) value));
						for (int i = 0; i < 10; i++) {
							if (expected.nextInt() != actual.nextInt()) {
								return false;
							}
						}
					}
				}
				return true;
			}
		}

		""";

	/// <summary>
	/// swim build wrote each unit in each target, the runtime features they use, and the entries of the native folders
	/// beside the unit rrk.
	/// </summary>
	[VerifyTest]
	public void SwimBuildWroteEachUnitAndTheEntries()
	{
		var swim = SwimOutput();
		string[] files =
		[
			"ts/package.json", "ts/src/rrk.ts", "ts/src/samples.ts", "ts/src/probe.ts", "ts/src/rrk/RrkScratch.ts", "ts/src/rrk/ElkLayout.ts",
			"ts/src/runtime/stack_arena.ts",
			"dart/pubspec.yaml", "dart/lib/rrk.dart", "dart/lib/samples.dart", "dart/lib/probe.dart", "dart/lib/src/rrk/rrk_scratch.dart",
			"dart/lib/src/rrk/elk_layout.dart", "dart/lib/src/runtime/stack_arena.dart",
			"java/swim/rrk/JavaRandom.java", "java/swim/rrk/StableSort.java", "java/swim/rrk/RrkScratch.java", "java/swim/samples/SpanText.java",
			"java/swim/probe/TranspileProbe.java",
		];

		files.Where(file => !File.Exists(Path.Combine(swim, file))).Should().BeEmpty($"swim build wrote no such files under {swim}");
	}

	/// <summary>
	/// The graphs the entries are held to are worth holding them to: C# lays out at least 50 of the recordings and every
	/// graph of <see cref="ElkJsonGraphs.Accepted"/>, and refuses every graph of <see cref="ElkJsonGraphs.Refused"/>.
	/// </summary>
	[VerifyTest]
	public void CSharpLaysOutFiftyRecordingsAndTheAcceptedGraphsAndRefusesTheRefusedOnes()
	{
		var recordings = ElkJsonGraphs.Recordings(Path.Combine(Repository(), "corpus"), RecordingCount);

		recordings.Select(graph => graph.Name.Split('#')[0]).Distinct().Count().Should().Be(RecordingCount);
		recordings.Count(graph => LaysOut(graph.Json)).Should().BeGreaterThanOrEqualTo(50);
		ElkJsonGraphs.Accepted().Where(graph => !LaysOut(graph.Json)).Select(graph => graph.Name).Should().BeEmpty();
		ElkJsonGraphs.Refused().Where(graph => LaysOut(graph.Json)).Select(graph => graph.Name).Should().BeEmpty();
	}

	/// <summary>A target's line that leaves out an edge, or an edge's label, of C#'s layout differs from it.</summary>
	[VerifyTest]
	public void ALayoutWithoutAnEdgeOrAnEdgeLabelDiffersFromCSharps()
	{
		const string json = """
			{"id":"root","layoutOptions":{"elk.layered.cycleBreaking.strategy":"DEPTH_FIRST"},
			 "children":[{"id":"a","width":10,"height":10},{"id":"b","width":10,"height":10}],
			 "edges":[{"id":"e","sources":["a"],"targets":["b"],"labels":[{"text":"l","width":20,"height":8}]}]}
			""";
		var layout = JsonSerializer.Serialize(RrkLayout.Layout(ElkJsonGraphs.Node(JsonNode.Parse(json)!.AsObject())), JsonSerializerOptions.Web);
		var withoutEdge = JsonNode.Parse(layout)!.AsObject();
		withoutEdge["edges"]!.AsArray().RemoveAt(0);
		var withoutLabel = JsonNode.Parse(layout)!.AsObject();
		withoutLabel["edges"]![0]!["labels"]!.AsArray().RemoveAt(0);

		ElkJsonGraphs.Differences("whole", json, layout).Should().BeEmpty();
		ElkJsonGraphs.Differences("no edge", json, withoutEdge.ToJsonString()).Should().Equal(["no edge: node 'root': 1 edges in C# and 0"]);
		ElkJsonGraphs.Differences("no label", json, withoutLabel.ToJsonString()).Should().Equal(["no label: node 'root' edge 'e': 1 labels in C# and 0"]);
	}

	/// <summary>
	/// The draws, nextLong and setSeed of a long as ELK calls them: nextLong from the root graph's Random, then setSeed
	/// of that value before each graph's tries, for the seeds 1 to 9 a graph sets.
	/// </summary>
	[VerifyTest]
	[Row(1)]
	[Row(2)]
	[Row(3)]
	[Row(4)]
	[Row(5)]
	[Row(6)]
	[Row(7)]
	[Row(8)]
	[Row(9)]
	[Row(int.MinValue)]
	public void JavaRandomsLongsAreWhatTheDocumentedAlgorithmGives(int seed)
	{
		var expected = new DocumentedRandom(seed);
		var actual = new JavaRandom(seed);

		for (var i = 0; i < 1000; i++)
		{
			var value = expected.NextLong();
			var halves = actual.NextLong();
			(((long)halves.High << 32) | (uint)halves.Low).Should().Be(value);
			if (i % 3 == 0)
			{
				expected.SetSeed(value);
				actual.SetSeedLong(halves);
			}

			actual.NextBoolean().Should().Be(expected.Next(1) != 0);
			actual.NextDouble().Should().Be((((long)expected.Next(26) << 27) + expected.Next(27)) * (1.0 / (1L << 53)));
			actual.NextFloat().Should().Be(expected.Next(24) / (float)(1 << 24));
			actual.NextIntBounded(1000).Should().Be(expected.NextInt(1000));
		}

		foreach (var value in new[] { long.MinValue, long.MaxValue, -1L, 0L, 1L << 47, (1L << 48) | 5L, 0x123456789ABCDEF0L, -0x123456789ABCDEF0L })
		{
			expected.SetSeed(value);
			actual.SetSeedLong(new JavaLong((int)(value >> 32), unchecked((int)value)));
			for (var i = 0; i < 10; i++)
				actual.NextInt().Should().Be(expected.Next(32));
		}
	}

	/// <summary>The algorithm of java.util.Random's documentation, written with the 64-bit integer the subset has none of.</summary>
	[VerifyTest]
	[Row(1)]
	[Row(42)]
	[Row(-7)]
	[Row(2026)]
	[Row(int.MaxValue)]
	[Row(int.MinValue)]
	public void JavaRandomDrawsWhatTheDocumentedAlgorithmDraws(int seed)
	{
		var expected = new DocumentedRandom(seed);
		var actual = new JavaRandom(seed);

		for (var i = 0; i < 2000; i++)
		{
			var bound = 1 + i * 7919 % 100000;
			actual.NextInt().Should().Be(expected.Next(32));
			actual.NextIntBounded(bound).Should().Be(expected.NextInt(bound));
			actual.NextIntBounded(16).Should().Be(expected.NextInt(16));
			actual.NextIntBounded(1073741825).Should().Be(expected.NextInt(1073741825));
			actual.NextBoolean().Should().Be(expected.Next(1) != 0);
			actual.NextDouble().Should().Be((((long)expected.Next(26) << 27) + expected.Next(27)) * (1.0 / (1L << 53)));
			actual.NextFloat().Should().Be(expected.Next(24) / (float)(1 << 24));
		}
	}

	[VerifyTest]
	public void TypeScriptGivesDotNetsResults()
	{
		Skip.Unless(Runs("node", "--experimental-strip-types", "-e", "0"), "This needs a node that strips types, 22.6 or later.");
		var folder = Emit("ts", "main.ts", TypeScriptMain);

		var lines = Run(folder, "node", "--experimental-strip-types", "--no-warnings", "main.ts");

		lines.Should().Equal(Expected());
	}

	[VerifyTest]
	public void DartGivesDotNetsResults()
	{
		Skip.Unless(Runs("dart", "--version"), "This needs the Dart SDK on the path.");
		var folder = Emit("dart", Path.Combine("bin", "main.dart"), DartMain);

		var lines = RunDart(folder, "bin/main.dart");

		lines.Should().Equal(Expected());
	}

	[VerifyTest]
	public void TypeScriptsEntryGivesCSharpsLayoutOfEachElkGraph()
	{
		Skip.Unless(Runs("node", "--experimental-strip-types", "-e", "0"), "This needs a node that strips types, 22.6 or later.");
		var graphs = ElkGraphs();
		var folder = Emit("ts", "elk.ts", TypeScriptElkMain, "ts-elk", graphs);
		File.Copy(Path.Combine(Repository(), "packages", "npm", "src", "index.ts"), Path.Combine(folder, "src", "index.ts"));

		var lines = Run(folder, "node", "--experimental-strip-types", "--no-warnings", "elk.ts");

		ShouldGiveCSharpsLayouts(graphs, lines);
	}

	[VerifyTest]
	public void DartsEntryGivesCSharpsLayoutOfEachElkGraph()
	{
		Skip.Unless(Runs("dart", "--version"), "This needs the Dart SDK on the path.");
		var graphs = ElkGraphs();
		var folder = Emit("dart", Path.Combine("bin", "elk.dart"), DartElkMain, "dart-elk", graphs);
		File.Copy(Path.Combine(Repository(), "packages", "dart", "lib", "reindeer_rendering_kernel.dart"), Path.Combine(folder, "lib", "reindeer_rendering_kernel.dart"));

		var lines = RunDart(folder, "bin/elk.dart");

		ShouldGiveCSharpsLayouts(graphs, lines);
	}

	[VerifyTest]
	public void JavaGivesDotNetsResultsAndTheJdksRandom()
	{
		var javac = JavaTool("javac");
		var java = JavaTool("java");
		Skip.Unless(Runs(javac, "-version") && Runs(java, "-version"), "This needs a JDK on the path or in JAVA_HOME.");
		var folder = Emit("java", Path.Combine("main", "Main.java"), JavaMain);
		var sources = Directory.GetFiles(folder, "*.java", SearchOption.AllDirectories);

		Run(folder, javac, ["-Xlint:all", "-Werror", "-d", "classes", .. sources]);
		var lines = Run(folder, java, "-cp", "classes", "main.Main");

		lines.Should().Equal([.. Expected(), "java.util.Random true"]);
	}

	private static List<(string Name, string Json)> ElkGraphs() =>
		[.. ElkJsonGraphs.Recordings(Path.Combine(Repository(), "corpus"), RecordingCount), .. ElkJsonGraphs.Accepted(), .. ElkJsonGraphs.Refused()];

	private static bool LaysOut(string json)
	{
		try
		{
			RrkLayout.Layout(ElkJsonGraphs.Node(JsonNode.Parse(json)!.AsObject()));
			return true;
		}
		catch (RrkException)
		{
			return false;
		}
	}

	private static void ShouldGiveCSharpsLayouts(List<(string Name, string Json)> graphs, string[] lines)
	{
		lines.Length.Should().Be(graphs.Count, $"{string.Join('\n', lines.Take(5))}");
		var differences = graphs.Zip(lines).SelectMany(pair => ElkJsonGraphs.Differences(pair.First.Name, pair.First.Json, pair.Second)).ToList();
		differences.Should().BeEmpty($"{differences.Count} differences\n{string.Join('\n', differences.Take(40))}");
	}

	private static string[] Expected() => [.. Enumerable.Range(0, TranspileProbe.Count).Select(index => $"{index} {TranspileProbe.Run(index)}")];

	/// <summary>The folder swim build of swim.json writes the targets in, one folder each.</summary>
	private static string SwimOutput() => Path.Combine(Repository(), ".artifacts", "transpile-tests", "swim");

	/// <summary>
	/// Copies one target of swim build to a folder of its own under .artifacts, named <paramref name="name"/> or the
	/// target, writes its main and <paramref name="graphs"/> one to a line in <c>graphs.jsonl</c>, and gives the folder.
	/// </summary>
	private static string Emit(string target, string mainPath, string main, string? name = null, List<(string Name, string Json)>? graphs = null)
	{
		var built = Path.Combine(SwimOutput(), target);
		Directory.Exists(built).Should().BeTrue($"the build of this project runs swim build into {built}");
		var folder = Path.Combine(Repository(), ".artifacts", "transpile-tests", name ?? target);
		if (Directory.Exists(folder))
			Directory.Delete(folder, recursive: true);
		foreach (var file in Directory.EnumerateFiles(built, "*", SearchOption.AllDirectories))
		{
			var copy = Path.Combine(folder, Path.GetRelativePath(built, file));
			Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
			File.Copy(file, copy);
		}

		var mainFile = Path.Combine(folder, mainPath);
		Directory.CreateDirectory(Path.GetDirectoryName(mainFile)!);
		File.WriteAllText(mainFile, main);
		if (graphs is not null)
			File.WriteAllLines(Path.Combine(folder, "graphs.jsonl"), graphs.Select(graph => JsonNode.Parse(graph.Json)!.ToJsonString()));
		return folder;
	}

	/// <summary>Runs a Dart file of a package, after pub get, which the package's lack of dependencies lets run offline.</summary>
	private static string[] RunDart(string folder, string file)
	{
		Run(folder, "dart", "pub", "get", "--offline");
		return Run(folder, "dart", "run", file);
	}

	private static string JavaTool(string name) =>
		Environment.GetEnvironmentVariable("JAVA_HOME") is { Length: > 0 } home ? Path.Combine(home, "bin", name) : name;

	private static bool Runs(string tool, params string[] arguments)
	{
		try
		{
			using var process = Start(Path.GetTempPath(), tool, arguments);
			process.StandardOutput.ReadToEnd();
			process.StandardError.ReadToEnd();
			process.WaitForExit();
			return process.ExitCode == 0;
		}
		catch (System.ComponentModel.Win32Exception)
		{
			return false;
		}
	}

	private static string[] Run(string folder, string tool, params string[] arguments)
	{
		using var process = Start(folder, tool, arguments);
		var error = process.StandardError.ReadToEndAsync();
		var output = process.StandardOutput.ReadToEnd();
		process.WaitForExit();
		process.ExitCode.Should().Be(0, $"{tool} {string.Join(' ', arguments)}\n{output}\n{error.Result}");
		return output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
	}

	private static Process Start(string folder, string tool, string[] arguments)
	{
		var start = new ProcessStartInfo(tool) { WorkingDirectory = folder, RedirectStandardOutput = true, RedirectStandardError = true };
		foreach (var argument in arguments)
			start.ArgumentList.Add(argument);
		return Process.Start(start)!;
	}

	private static string Repository()
	{
		for (var folder = AppContext.BaseDirectory; folder is not null; folder = Path.GetDirectoryName(folder))
		{
			if (File.Exists(Path.Combine(folder, "ReindeerRenderingKernel.slnx")))
				return folder;
		}

		throw new InvalidOperationException("ReindeerRenderingKernel.slnx not found above " + AppContext.BaseDirectory);
	}

	private sealed class DocumentedRandom(int seed)
	{
		private const long Mask = (1L << 48) - 1;
		private long _seed = (seed ^ 0x5DEECE66DL) & Mask;

		public void SetSeed(long value) => _seed = (value ^ 0x5DEECE66DL) & Mask;

		public long NextLong() => unchecked(((long)Next(32) << 32) + Next(32));

		public int Next(int bits)
		{
			_seed = (_seed * 0x5DEECE66DL + 0xBL) & Mask;
			return unchecked((int)(_seed >>> (48 - bits)));
		}

		public int NextInt(int bound)
		{
			var r = Next(31);
			var m = bound - 1;
			if ((bound & m) == 0)
				return (int)((bound * (long)r) >> 31);
			for (var u = r; unchecked(u - (r = u % bound) + m) < 0; u = Next(31))
			{
			}

			return r;
		}
	}
}
