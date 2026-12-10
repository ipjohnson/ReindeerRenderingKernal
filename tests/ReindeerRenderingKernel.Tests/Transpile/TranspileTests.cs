using System.Diagnostics;
using SplashTheMusical.Common;
using SplashTheMusical.Tests.Transpile.Probe;
using SplashTheMusical.Transpile;

namespace SplashTheMusical.Tests.Transpile;

/// <summary>
/// Holds the transpiler of docs/transpile/subset.md: the subset's sources lower without a problem, a construct outside
/// the subset is refused with its line and rule, and the TypeScript, Dart and Java it writes give .NET's results. The
/// sources are three units, one over the other, as STM's are.
/// </summary>
public sealed class TranspileTests
{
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

	// The last line holds the transpiled JavaRandom to the JDK's own java.util.Random.
	private const string JavaMain = """
		package stm;

		import stm.layout.JavaRandom;
		import stm.probe.TranspileProbe;

		public final class Main {
			public static void main(String[] args) {
				for (int i = 0; i < TranspileProbe.Count; i++) {
					System.out.println(i + " " + TranspileProbe.run(i));
				}
				System.out.println("java.util.Random " + agrees());
			}

			private static boolean agrees() {
				int[] seeds = {1, 2, 42, -7, 2026, Integer.MAX_VALUE, Integer.MIN_VALUE};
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
				}
				return true;
			}
		}

		""";

	[Test]
	public void TheSubsetSourcesLowerWithoutAProblem()
	{
		var result = Subset();

		result.Problems.Should().BeEmpty($"{string.Join('\n', result.Problems)}");
		foreach (var unit in new[] { "layout", "samples", "probe" })
		{
			result.Files.Keys.Should().Contain($"ts/{unit}.ts");
			result.Files.Keys.Should().Contain($"dart/{unit}.dart");
		}

		result.Files.Keys.Should().Contain("java/stm/layout/JavaRandom.java");
		result.Files.Keys.Should().Contain("java/stm/samples/SpanText.java");
		result.Files.Keys.Should().Contain("java/stm/probe/TranspileProbe.java");
	}

	[Test]
	public void AUnitTakesTypesOnlyFromTheUnitsItUses()
	{
		var below = new SourceFile("Below.cs", "internal static class Below\n{\n\tpublic static int One() => 1;\n}\n");
		var above = new SourceFile("Above.cs", "internal static class Above\n{\n\tpublic static int Two() => Below.One() + 1;\n}\n");

		var refused = Transpiler.Run([new Unit("below", [], [below]), new Unit("above", [], [above])]);
		var allowed = Transpiler.Run([new Unit("below", [], [below]), new Unit("above", ["below"], [above])]);
		var circular = Transpiler.Run([new Unit("below", ["above"], [below]), new Unit("above", ["below"], [above])]);

		Single(refused.Problems).Should().Be(new Problem("Above.cs", 3, "unit", "Below is in the unit below, which the unit above does not use."));
		allowed.Problems.Should().BeEmpty($"{string.Join('\n', allowed.Problems)}");
		allowed.Files["ts/above.ts"].Should().Contain("import { Below } from './below.ts';");
		allowed.Files["dart/above.dart"].Should().Contain("import 'below.dart';");
		allowed.Files["java/stm/above/Above.java"].Should().Contain("import stm.below.Below;");
		circular.Problems.Select(problem => problem.Rule).Should().Equal(["unit", "unit"]);
		circular.Files.Should().BeEmpty();
	}

	[Test]
	public void ATypeNameIsItsOwnInAllTheUnits()
	{
		var first = new SourceFile("First.cs", "namespace One;\n\ninternal static class Twice\n{\n}\n");
		var second = new SourceFile("Second.cs", "namespace Two;\n\ninternal static class Twice\n{\n}\n");

		var result = Transpiler.Run([new Unit("first", [], [first]), new Unit("second", [], [second])]);

		Single(result.Problems).Rule.Should().Be("type");
		result.Files.Should().BeEmpty();
	}

	[Test]
	[Arguments("public static long Twice(long value) => value * 2;", "type", 3)]
	[Arguments("public static int Sum(int[] values) => System.Linq.Enumerable.Sum(values);", "call", 3)]
	[Arguments("public static double Sine(double value) => Math.Sin(value);", "call", 3)]
	[Arguments("public static void Split(int value, out int high) { high = value >> 16; }", "member", 3)]
	[Arguments("private static int _calls;", "static-state", 3)]
	[Arguments("public static int Twice(int value) => value * 2;\n\tpublic static double Twice(double value) => value * 2.0;", "overload", 3)]
	[Arguments("public static string Join(string left, string right) => left + right;", "expression", 3)]
	[Arguments("public static int Next(int value) => unchecked(value++);", "expression", 3)]
	[Arguments("public static int Pick(int value)\n\t{\n\t\tswitch (value)\n\t\t{\n\t\t\tdefault:\n\t\t\t\treturn 0;\n\t\t}\n\t}", "statement", 5)]
	[Arguments("public static int Count(ReadOnlySpan<char> text) => text.Length;\n\tpublic static int Use() => Count(\"abc\");", "span", 4)]
	[Arguments("public static int Skip(ReadOnlySpan<char> text, int at)\n\t{\n\t\tvar rest = text.Slice(at++);\n\t\treturn rest.Length;\n\t}", "span", 5)]
	[Arguments("public static int Sum(ReadOnlySpan<long> values) => values.Length;", "span", 3)]
	[Arguments("public static ReadOnlySpan<char> Pick(ReadOnlySpan<char> left, ReadOnlySpan<char> right, bool first)\n\t{\n\t\tif (first)\n\t\t\treturn left;\n\t\treturn right;\n\t}", "span-return", 3)]
	[Arguments("public static ReadOnlySpan<char> Rest(ReadOnlySpan<char> text) => text.Slice(1);\n\tpublic static int Use(ReadOnlySpan<char> text) => Rest(text).Length;", "span-return", 4)]
	public void AConstructOutsideTheSubsetIsRefusedWithItsLineAndRule(string member, string rule, int line)
	{
		var source = "internal static class Sample\n{\n\t" + member + "\n}\n";

		var result = Transpiler.Run([new SourceFile("Sample.cs", source)]);

		result.Files.Should().BeEmpty();
		result.Problems.Where(problem => problem.Rule == rule && problem.Line == line && problem.File == "Sample.cs")
			.Should().NotBeEmpty($"{string.Join('\n', result.Problems)}");
	}

	[Test]
	public void AStructThatIsNotARefStructIsRefused()
	{
		var result = Transpiler.Run([new SourceFile("Point.cs", "internal struct Point\n{\n\tpublic int X;\n}\n")]);

		Single(result.Problems).Rule.Should().Be("type");
	}

	/// <summary>The algorithm of java.util.Random's documentation, written with the 64-bit integer the subset has none of.</summary>
	[Test]
	[Arguments(1)]
	[Arguments(42)]
	[Arguments(-7)]
	[Arguments(2026)]
	[Arguments(int.MaxValue)]
	[Arguments(int.MinValue)]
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

	[Test]
	public void TypeScriptGivesDotNetsResults()
	{
		Skip.Unless(Runs("node", "--experimental-strip-types", "-e", "0"), "This needs a node that strips types, 22.6 or later.");
		var folder = Emit("ts", "main.ts", TypeScriptMain);

		var lines = Run(folder, "node", "--experimental-strip-types", "--no-warnings", "main.ts");

		lines.Should().Equal(Expected());
	}

	[Test]
	public void DartGivesDotNetsResults()
	{
		Skip.Unless(Runs("dart", "--version"), "This needs the Dart SDK on the path.");
		var folder = Emit("dart", "main.dart", DartMain);

		var lines = Run(folder, "dart", "run", "main.dart");

		lines.Should().Equal(Expected());
	}

	[Test]
	public void JavaGivesDotNetsResultsAndTheJdksRandom()
	{
		var javac = JavaTool("javac");
		var java = JavaTool("java");
		Skip.Unless(Runs(javac, "-version") && Runs(java, "-version"), "This needs a JDK on the path or in JAVA_HOME.");
		var folder = Emit("java", Path.Combine("stm", "Main.java"), JavaMain);
		var sources = Directory.GetFiles(Path.Combine(folder, "stm"), "*.java", SearchOption.AllDirectories);

		Run(folder, javac, ["-Xlint:all", "-Werror", "-d", "classes", .. sources]);
		var lines = Run(folder, java, "-cp", "classes", "stm.Main");

		lines.Should().Equal([.. Expected(), "java.util.Random true"]);
	}

	private static TranspileResult Subset()
	{
		var repository = Repository();
		var tests = Path.Combine(repository, "tests", "SplashTheMusical.Tests", "Transpile");
		return Transpiler.Run(
		[
			new Unit("layout", [], Transpiler.Sources(Path.Combine(repository, "src", "SplashTheMusical.Common"))),
			new Unit("samples", ["layout"], Transpiler.Sources(Path.Combine(tests, "Samples"))),
			new Unit("probe", ["layout", "samples"], Transpiler.Sources(Path.Combine(tests, "Probe"))),
		]);
	}

	private static string[] Expected() => [.. Enumerable.Range(0, TranspileProbe.Count).Select(index => $"{index} {TranspileProbe.Run(index)}")];

	/// <summary>Writes one target's files and its main to a folder of its own under .artifacts, and gives the folder.</summary>
	private static string Emit(string target, string mainPath, string main)
	{
		var result = Subset();
		result.Problems.Should().BeEmpty($"{string.Join('\n', result.Problems)}");
		var root = Path.Combine(Repository(), ".artifacts", "transpile-tests", target);
		if (Directory.Exists(root))
			Directory.Delete(root, recursive: true);
		Transpiler.Write(result, root);
		var folder = Path.Combine(root, target);
		File.WriteAllText(Path.Combine(folder, mainPath), main);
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
			if (File.Exists(Path.Combine(folder, "SplashTheMusical.slnx")))
				return folder;
		}

		throw new InvalidOperationException("SplashTheMusical.slnx not found above " + AppContext.BaseDirectory);
	}

	private sealed class DocumentedRandom(int seed)
	{
		private const long Mask = (1L << 48) - 1;
		private long _seed = (seed ^ 0x5DEECE66DL) & Mask;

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
