using System.Diagnostics;
using System.Text.Json.Nodes;
using ReindeerRenderingKernel.Tests.Transpile.Probe;
using ReindeerRenderingKernel.Transpile;

namespace ReindeerRenderingKernel.Tests.Transpile;

/// <summary>
/// Holds the transpiler of docs/transpile/subset.md: the subset's sources lower without a problem, a construct outside
/// the subset is refused with its line and rule, and the TypeScript, Dart and Java it writes give .NET's results. The
/// sources are three units, one over the other: rrk, the engine and its helpers, and the tests' samples and probe. The
/// TypeScript and Dart entries of docs/api.md, which rrk's Platform folder holds, give C#'s layout of elkjs's graph.
/// </summary>
public sealed class TranspileTests
{
	/// <summary>The recordings of <c>corpus</c> the entries lay out, spread over its files in path order.</summary>
	private const int RecordingCount = 60;

	// Each graph of graphs.jsonl in turn, the sync layout and the async one by turns, and its line: the graph the entry
	// wrote into, or the exception.
	private const string TypeScriptElkMain = """
		import { readFileSync } from 'node:fs';
		import { layout, layoutAsync } from './rrk.ts';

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

		import 'rrk.dart';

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
		import { TranspileProbe } from './probe.ts';

		for (let i = 0; i < TranspileProbe.Count; i++) {
			console.log(`${i} ${TranspileProbe.run(i)}`);
		}

		""";

	private const string DartMain = """
		import 'probe.dart';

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

		import probe.TranspileProbe;
		import rrk.JavaLong;
		import rrk.JavaRandom;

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

	[VerifyTest]
	public void TheSubsetSourcesLowerWithoutAProblem()
	{
		var result = Subset();

		result.Problems.Should().BeEmpty($"{string.Join('\n', result.Problems)}");
		foreach (var unit in new[] { "rrk", "samples", "probe" })
		{
			result.Files.Keys.Should().Contain($"ts/{unit}.ts");
			result.Files.Keys.Should().Contain($"dart/{unit}.dart");
		}

		result.Files.Keys.Should().Contain("java/rrk/JavaRandom.java");
		result.Files.Keys.Should().Contain("java/rrk/StableSort.java");
		result.Files.Keys.Should().Contain("java/rrk/RrkScratch.java");
		result.Files.Keys.Should().Contain("java/samples/SpanText.java");
		result.Files.Keys.Should().Contain("java/probe/TranspileProbe.java");
		result.Files.Keys.Should().Contain("ts/rrk/RrkScratch.ts");
		result.Files.Keys.Should().Contain("dart/rrk/rrk_scratch.dart");
		result.Files.Keys.Should().Contain("ts/rrk/ElkLayout.ts");
		result.Files.Keys.Should().Contain("dart/rrk/elk_layout.dart");
	}

	[VerifyTest]
	public void AUnitsPlatformFilesAreWrittenInItsFolderAndNamedByItsModuleAndLibrary()
	{
		var source = new SourceFile("Sample.cs", "internal static class Sample\n{\n\tpublic static int One() => 1;\n}\n");
		PlatformFile[] platform =
		[
			new("Platform/ts/Entry.ts", "ts", "Entry.ts", "export const two = 2;\n"),
			new("Platform/dart/entry.dart", "dart", "entry.dart", "part of '../rrk.dart';\n"),
			new("Platform/java/Entry.java", "java", "Entry.java", "package rrk;\n"),
			new("Platform/ts/notes.txt", "ts", "notes.txt", "notes"),
		];

		var result = Transpiler.Run([new Unit("rrk", [], [source], platform)]);

		result.Problems.Should().BeEmpty($"{string.Join('\n', result.Problems)}");
		result.Files["ts/rrk/Entry.ts"].Should().Be("export const two = 2;\n");
		result.Files["ts/rrk.ts"].Should().Contain("export * from './rrk/Entry.ts';");
		result.Files["ts/rrk.ts"].Should().NotContain("notes.txt");
		result.Files["ts/rrk/notes.txt"].Should().Be("notes");
		result.Files["dart/rrk/entry.dart"].Should().Be("part of '../rrk.dart';\n");
		result.Files["dart/rrk.dart"].Should().Contain("part 'rrk/entry.dart';");
		result.Files["java/rrk/Entry.java"].Should().Be("package rrk;\n");
	}

	[VerifyTest]
	public void APlatformFileOutsideATargetsFolderOrInTheTranspilersPlaceIsRefused()
	{
		var source = new SourceFile("Sample.cs", "internal static class Sample\n{\n}\n");

		var outside = Transpiler.Run([new Unit("rrk", [], [source], [new PlatformFile("Platform/swift/Entry.swift", "swift", "Entry.swift", "")])]);
		var taken = Transpiler.Run([new Unit("rrk", [], [source], [new PlatformFile("Platform/ts/Sample.ts", "ts", "Sample.ts", "")])]);

		Single(outside.Problems).Should().Be(new Problem("Platform/swift/Entry.swift", 0, "platform", "A file of a Platform folder is in the folder of its target: ts, dart or java."));
		outside.Files.Should().BeEmpty();
		Single(taken.Problems).Should().Be(new Problem("Platform/ts/Sample.ts", 0, "platform", "The file ts/rrk/Sample.ts is written by the transpiler and by hand."));
		taken.Files.Should().BeEmpty();
	}

	[VerifyTest]
	public void ThePlatformFilesOfAFolderAreReadByTheirTargetWithoutBuildOutput()
	{
		var folder = Path.Combine(Path.GetTempPath(), "rrk-platform-" + Guid.NewGuid().ToString("N"));
		try
		{
			foreach (var (path, text) in new[] { ("Platform/ts/Entry.ts", "ts"), ("Deep/Platform/dart/sub/entry.dart", "dart"), ("Platform/loose.txt", "loose"), ("bin/Platform/ts/Built.ts", "built"), ("Other.cs", "cs") })
			{
				var file = Path.Combine(folder, path);
				Directory.CreateDirectory(Path.GetDirectoryName(file)!);
				File.WriteAllText(file, text);
			}

			var found = Transpiler.Platform(folder);

			found.Select(file => (file.Target, file.Name, file.Text)).Should().Equal([("dart", "sub/entry.dart", "dart"), ("", "loose.txt", "loose"), ("ts", "Entry.ts", "ts")]);
			Transpiler.Sources(folder).Select(file => Path.GetFileName(file.Path)).Should().Equal(["Other.cs"]);
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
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

	[VerifyTest]
	public void EachTypeIsAFileOfItsOwnWithTheImportsItUses()
	{
		var source = new SourceFile(
			"Sample.cs",
			"internal delegate int Step(int value);\n\ninternal static class Other\n{\n\tpublic static int One() => 1;\n}\n\ninternal static class Sample\n{\n\tpublic static int Two(Step step) => step(Other.One());\n}\n");

		var result = Transpiler.Run([source]);

		result.Problems.Should().BeEmpty($"{string.Join('\n', result.Problems)}");
		result.Files["ts/rrk.ts"].Should().Contain("export type { Step } from './rrk/Step.ts';");
		result.Files["ts/rrk.ts"].Should().Contain("export { Sample } from './rrk/Sample.ts';");
		result.Files["ts/rrk/Sample.ts"].Should().Contain("import { Other } from './Other.ts';");
		result.Files["ts/rrk/Sample.ts"].Should().Contain("import { type Step } from './Step.ts';");
		result.Files["ts/rrk/Other.ts"].Should().NotContain("import { Sample }");
		result.Files["dart/rrk.dart"].Should().Contain("part 'rrk/sample.dart';");
		result.Files["dart/rrk/sample.dart"].Should().Contain("part of '../rrk.dart';");
		result.Files["java/rrk/Sample.java"].Should().Contain("package rrk;");
		result.Files["java/rrk/Sample.java"].Should().NotContain("import rrk.");
	}

	/// <summary>
	/// The new engine is written in the subset in place: a file of its folder that the transpiler refuses fails here, with
	/// its path, line and rule, and nothing is written.
	/// </summary>
	[VerifyTest]
	public void AFileOfTheEngineOutsideTheSubsetIsRefusedWithItsFileLineAndRule()
	{
		var path = Path.Combine(EngineFolder(), "Wide.cs");
		var wide = new SourceFile(
			path,
			"// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later\nnamespace ReindeerRenderingKernel;\n\ninternal static class Wide\n{\n\tpublic static long Twice(long value) => value * 2;\n}\n");

		var result = Transpiler.Run(Units(wide));

		result.Files.Should().BeEmpty();
		result.Problems.Should().Contain(new Problem(path, 6, "type", "The type long has no lowering."));
		result.Problems.Where(problem => problem.File != path).Should().BeEmpty($"{string.Join('\n', result.Problems)}");
	}

	[VerifyTest]
	public void AUnitTakesTypesOnlyFromTheUnitsItUses()
	{
		var below = new SourceFile("Below.cs", "internal static class Below\n{\n\tpublic static int One() => 1;\n}\n");
		var above = new SourceFile("Above.cs", "internal static class Above\n{\n\tpublic static int Two() => Below.One() + 1;\n}\n");

		var refused = Transpiler.Run([new Unit("below", [], [below]), new Unit("above", [], [above])]);
		var allowed = Transpiler.Run([new Unit("below", [], [below]), new Unit("above", ["below"], [above])]);
		var circular = Transpiler.Run([new Unit("below", ["above"], [below]), new Unit("above", ["below"], [above])]);

		Single(refused.Problems).Should().Be(new Problem("Above.cs", 3, "unit", "Below is in the unit below, which the unit above does not use."));
		allowed.Problems.Should().BeEmpty($"{string.Join('\n', allowed.Problems)}");
		allowed.Files["ts/above/Above.ts"].Should().Contain("import { Below } from '../below/Below.ts';");
		allowed.Files["dart/above.dart"].Should().Contain("import 'below.dart';");
		allowed.Files["java/above/Above.java"].Should().Contain("import below.Below;");
		circular.Problems.Select(problem => problem.Rule).Should().Equal(["unit", "unit"]);
		circular.Files.Should().BeEmpty();
	}

	[VerifyTest]
	public void ATypeNameIsItsOwnInAllTheUnits()
	{
		var first = new SourceFile("First.cs", "namespace One;\n\ninternal static class Twice\n{\n}\n");
		var second = new SourceFile("Second.cs", "namespace Two;\n\ninternal static class Twice\n{\n}\n");

		var result = Transpiler.Run([new Unit("first", [], [first]), new Unit("second", [], [second])]);

		Single(result.Problems).Rule.Should().Be("type");
		result.Files.Should().BeEmpty();
	}

	[VerifyTest]
	[Row("public static long Twice(long value) => value * 2;", "type", 3)]
	[Row("public static int Sum(int[] values) => System.Linq.Enumerable.Sum(values);", "call", 3)]
	[Row("public static double Sine(double value) => Math.Sin(value);", "call", 3)]
	[Row("public static void Split(int value, out int high) { high = value >> 16; }", "member", 3)]
	[Row("private static int _calls;", "static-state", 3)]
	[Row("public static int Twice(int value) => value * 2;\n\tpublic static double Twice(double value) => value * 2.0;", "overload", 3)]
	[Row("public static string Join(string left, string right) => left + right;", "expression", 3)]
	[Row("public static int Next(int value) => unchecked(value++);", "expression", 3)]
	[Row("public static int Pick(int value)\n\t{\n\t\ttry\n\t\t{\n\t\t\treturn value;\n\t\t}\n\t\tfinally\n\t\t{\n\t\t}\n\t}", "statement", 5)]
	[Row("public static int Pick(string value)\n\t{\n\t\tswitch (value)\n\t\t{\n\t\t\tdefault:\n\t\t\t\treturn 0;\n\t\t}\n\t}", "switch", 5)]
	[Row("public static int Pick(int value)\n\t{\n\t\tvar result = 0;\n\t\tswitch (value)\n\t\t{\n\t\t\tcase 1:\n\t\t\t\tif (result == 0)\n\t\t\t\t\tbreak;\n\t\t\t\tresult = 2;\n\t\t\t\tbreak;\n\t\t}\n\t\treturn result;\n\t}", "switch", 10)]
	[Row("public static int Pick(int value)\n\t{\n\t\tswitch (value)\n\t\t{\n\t\t\tcase 1:\n\t\t\t\tvar held = 2;\n\t\t\t\treturn held;\n\t\t\tdefault:\n\t\t\t\theld = 3;\n\t\t\t\treturn held;\n\t\t}\n\t}", "switch", 11)]
	[Row("public static int Pick(int value) => value switch { 1 => 2, 2 => 3 };", "switch", 3)]
	[Row("public static int Pick(int value) => value switch { > 1 => 2, _ => 3 };", "switch", 3)]
	[Row("public static int Pick(int value) => value switch { 1 when value > 0 => 2, _ => 3 };", "switch", 3)]
	[Row("public static int Pick(int[] values, int at) => values[at++] switch { 1 => 2, _ => 3 };", "switch", 3)]
	[Row("public static int First() => new[] { 1, 2 }[0];", "expression", 3)]
	[Row("private static readonly int[] Table = [1, Environment.ProcessorCount];", "expression", 3)]
	[Row("public static bool Big(int value) => value is > 3;", "expression", 3)]
	[Row("public static int Count(int[]? values) => values?.Length ?? 0;", "expression", 3)]
	[Row("public static bool Infinite(double value) => double.IsInfinity(value);", "call", 3)]
	[Row("public static int Broken() => missing;", "csharp", 3)]
	[Row("public static int Count(ReadOnlySpan<char> text) => text.Length;\n\tpublic static int Use() => Count(\"abc\");", "span", 4)]
	[Row("public static int Skip(ReadOnlySpan<char> text, int at)\n\t{\n\t\tvar rest = text.Slice(at++);\n\t\treturn rest.Length;\n\t}", "span", 5)]
	[Row("public static int Sum(ReadOnlySpan<long> values) => values.Length;", "span", 3)]
	[Row("public static ReadOnlySpan<char> Pick(ReadOnlySpan<char> left, ReadOnlySpan<char> right, bool first)\n\t{\n\t\tif (first)\n\t\t\treturn left;\n\t\treturn right;\n\t}", "span-return", 3)]
	[Row("public static ReadOnlySpan<char> Rest(ReadOnlySpan<char> text) => text.Slice(1);\n\tpublic static int Use(ReadOnlySpan<char> text) => Rest(text).Length;", "span-return", 4)]
	public void AConstructOutsideTheSubsetIsRefusedWithItsLineAndRule(string member, string rule, int line)
	{
		var source = "internal static class Sample\n{\n\t" + member + "\n}\n";

		var result = Transpiler.Run([new SourceFile("Sample.cs", source)]);

		result.Files.Should().BeEmpty();
		result.Problems.Where(problem => problem.Rule == rule && problem.Line == line && problem.File == "Sample.cs")
			.Should().NotBeEmpty($"{string.Join('\n', result.Problems)}");
	}

	[VerifyTest]
	[Row("internal delegate int Step(int value);\n\ninternal static class Sample\n{\n\tpublic static Step Add(int by) => value => value + by;\n}\n", "lambda", 5)]
	[Row(
		"internal delegate int Step(int value);\n\ninternal sealed class Counter\n{\n\tpublic int Next(int value) => value + 1;\n\n\tpublic static Counter Make() => new Counter();\n\n\tpublic static Step Stepper() => Make().Next;\n}\n",
		"expression", 9)]
	[Row("internal enum Side\n{\n\tNorth,\n}\n\ninternal sealed class Sample\n{\n\tpublic Sample(int value)\n\t{\n\t}\n\n\tpublic Sample(Side side)\n\t{\n\t}\n}\n", "overload", 12)]
	[Row("internal sealed class Sample\n{\n\tpublic Sample()\n\t\t: this(1)\n\t{\n\t}\n\n\tpublic Sample(int value)\n\t{\n\t}\n}\n", "overload", 3)]
	[Row("internal sealed class Sample\n{\n\tpublic Sample()\n\t{\n\t}\n\n\tpublic Sample(int value)\n\t{\n\t}\n\n\tpublic int OfInt() => 1;\n}\n", "overload", 7)]
	[Row("internal enum Wide : long\n{\n\tOne,\n}\n", "type", 1)]
	[Row("internal sealed class Other\n{\n}\n\ninternal static class Sample\n{\n\tprivate static readonly Other Shared = new Other();\n}\n", "load", 7)]
	[Row("internal static partial class Sample\n{\n\tstatic partial void Hook();\n}\n", "member", 3)]
	[Row("internal ref struct Cursor\n{\n\tpublic int At;\n}\n\ninternal static class Sample\n{\n\tpublic static int Read(Cursor cursor) => cursor.At;\n}\n", "struct-copy", 8)]
	public void AConstructOutsideTheSubsetIsRefusedInItsFile(string source, string rule, int line)
	{
		var result = Transpiler.Run([new SourceFile("Sample.cs", source)]);

		result.Files.Should().BeEmpty();
		result.Problems.Where(problem => problem.Rule == rule && problem.Line == line && problem.File == "Sample.cs")
			.Should().NotBeEmpty($"{string.Join('\n', result.Problems)}");
	}

	[VerifyTest]
	public void APartialTypeIsMergedFromItsPartsInOneUnit()
	{
		var first = new SourceFile("First.cs", "internal static partial class Both\n{\n\tpublic static int One() => 1;\n}\n");
		var second = new SourceFile("Second.cs", "internal static partial class Both\n{\n\tpublic static int Two() => One() + 1;\n}\n");

		var merged = Transpiler.Run([first, second]);
		var split = Transpiler.Run([new Unit("below", [], [first]), new Unit("above", ["below"], [second])]);

		merged.Problems.Should().BeEmpty($"{string.Join('\n', merged.Problems)}");
		merged.Files["ts/rrk/Both.ts"].Split("export class Both").Length.Should().Be(2);
		merged.Files["dart/rrk/both.dart"].Should().Contain("static int two()");
		merged.Files["java/rrk/Both.java"].Should().Contain("public static int one()");
		split.Problems.Where(problem => problem.Rule == "unit").Should().NotBeEmpty($"{string.Join('\n', split.Problems)}");
		split.Files.Should().BeEmpty();
	}

	[VerifyTest]
	public void AStructThatIsNotARefStructIsRefused()
	{
		var result = Transpiler.Run([new SourceFile("Point.cs", "internal struct Point\n{\n\tpublic int X;\n}\n")]);

		Single(result.Problems).Rule.Should().Be("type");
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
		var folder = Emit("dart", "main.dart", DartMain);

		var lines = Run(folder, "dart", "run", "main.dart");

		lines.Should().Equal(Expected());
	}

	[VerifyTest]
	public void TypeScriptsEntryGivesCSharpsLayoutOfEachElkGraph()
	{
		Skip.Unless(Runs("node", "--experimental-strip-types", "-e", "0"), "This needs a node that strips types, 22.6 or later.");
		var graphs = ElkGraphs();
		var folder = Emit("ts", "elk.ts", TypeScriptElkMain, "ts-elk", graphs);

		var lines = Run(folder, "node", "--experimental-strip-types", "--no-warnings", "elk.ts");

		ShouldGiveCSharpsLayouts(graphs, lines);
	}

	[VerifyTest]
	public void DartsEntryGivesCSharpsLayoutOfEachElkGraph()
	{
		Skip.Unless(Runs("dart", "--version"), "This needs the Dart SDK on the path.");
		var graphs = ElkGraphs();
		var folder = Emit("dart", "elk.dart", DartElkMain, "dart-elk", graphs);

		var lines = Run(folder, "dart", "run", "elk.dart");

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

	private static TranspileResult Subset() => Transpiler.Run(Units());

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

	/// <summary>
	/// The unit rrk, the folders <c>Rrk</c> and <c>Common</c> with more sources in the engine's and the entries of
	/// <c>Rrk/Platform</c>, and the tests' units over it, each over the folders it lists in place.
	/// </summary>
	private static Unit[] Units(params SourceFile[] engine)
	{
		var repository = Repository();
		var tests = Path.Combine(repository, "tests", "ReindeerRenderingKernel.Tests", "Transpile");
		var common = Path.Combine(repository, "src", "ReindeerRenderingKernel", "Common");
		return
		[
			new Unit(
				"rrk",
				[],
				[.. Transpiler.Sources(EngineFolder()), .. Transpiler.Sources(common), .. engine],
				[.. Transpiler.Platform(EngineFolder()), .. Transpiler.Platform(common)]),
			new Unit("samples", ["rrk"], Transpiler.Sources(Path.Combine(tests, "Samples"))),
			new Unit("probe", ["rrk", "samples"], Transpiler.Sources(Path.Combine(tests, "Probe"))),
		];
	}

	/// <summary>
	/// The layered engine's folder, which with <c>Common</c> is the part of its project in the subset. <c>Elk</c>, the
	/// object model of elkjs's graph, uses lists, dictionaries and the parsing of strings, which the subset does not have
	/// yet, and <c>Rrk/Platform</c> is that part written by hand in TypeScript and Dart.
	/// </summary>
	private static string EngineFolder() => Path.Combine(Repository(), "src", "ReindeerRenderingKernel", "Rrk");

	private static string[] Expected() => [.. Enumerable.Range(0, TranspileProbe.Count).Select(index => $"{index} {TranspileProbe.Run(index)}")];

	/// <summary>
	/// Writes one target's files and its main to a folder of its own under .artifacts, named <paramref name="name"/> or
	/// the target, with <paramref name="graphs"/> one to a line in <c>graphs.jsonl</c>, and gives the folder.
	/// </summary>
	private static string Emit(string target, string mainPath, string main, string? name = null, List<(string Name, string Json)>? graphs = null)
	{
		var result = Subset();
		result.Problems.Should().BeEmpty($"{string.Join('\n', result.Problems)}");
		var root = Path.Combine(Repository(), ".artifacts", "transpile-tests", name ?? target);
		if (Directory.Exists(root))
			Directory.Delete(root, recursive: true);
		Transpiler.Write(result, root);
		var folder = Path.Combine(root, target);
		var mainFile = Path.Combine(folder, mainPath);
		Directory.CreateDirectory(Path.GetDirectoryName(mainFile)!);
		File.WriteAllText(mainFile, main);
		if (graphs is not null)
			File.WriteAllLines(Path.Combine(folder, "graphs.jsonl"), graphs.Select(graph => JsonNode.Parse(graph.Json)!.ToJsonString()));
		return folder;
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
