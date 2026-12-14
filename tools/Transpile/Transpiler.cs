// SPDX-License-Identifier: MIT
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ReindeerRenderingKernel.Transpile;

/// <summary>A C# source the transpiler reads.</summary>
public sealed record SourceFile(string Path, string Text);

/// <summary>
/// A unit: the sources each target writes as one module, library or package, and the units it may take types from.
/// docs/transpile/subset.md names this repository's. The units are the same in every language.
/// </summary>
public sealed record Unit(string Name, IReadOnlyList<string> Uses, IReadOnlyList<SourceFile> Sources);

/// <summary>
/// What a run gives: the problems, and when there are none each written file by its path under the output folder,
/// such as <c>ts/rrk/JavaRandom.ts</c>.
/// </summary>
public sealed record TranspileResult(IReadOnlyList<Problem> Problems, IReadOnlyDictionary<string, string> Files);

/// <summary>
/// Turns C# of the subset of docs/transpile/subset.md into TypeScript, Dart and Java. The C# is the one source: what
/// it cannot lower it reports, and it writes nothing until every construct has a lowering.
/// </summary>
public static class Transpiler
{
	private const string Usings = "global using System;\nglobal using System.Collections.Generic;\n";

	/// <summary>Sources as the one unit <c>rrk</c>.</summary>
	public static TranspileResult Run(IReadOnlyList<SourceFile> sources) => Run([new Unit("rrk", [], sources)]);

	public static TranspileResult Run(IReadOnlyList<Unit> units)
	{
		var problems = new List<Problem>();
		foreach (var unit in units)
		{
			if (unit.Name.Length == 0 || !unit.Name.All(c => c is >= 'a' and <= 'z') || unit.Name == "runtime")
				problems.Add(new Problem(unit.Name, 0, "unit", "A unit's name is lower case letters, which every target takes as a file and a package name."));
			foreach (var used in unit.Uses.Where(used => units.All(other => other.Name != used) || used == unit.Name))
				problems.Add(new Problem(unit.Name, 0, "unit", $"The unit {unit.Name} uses {used}, which is not another unit."));
		}

		// Units lie one over the other, as projects do: what is left when no unit can be taken off the bottom is a cycle.
		var above = units.ToList();
		while (above.RemoveAll(unit => unit.Uses.All(used => above.All(other => other.Name != used))) > 0)
		{
		}

		foreach (var unit in above)
			problems.Add(new Problem(unit.Name, 0, "unit", $"The unit {unit.Name} uses a unit that uses it."));

		var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest);
		var trees = units.SelectMany(unit => unit.Sources).Select(source => CSharpSyntaxTree.ParseText(source.Text, options, source.Path)).ToList();
		trees.Add(CSharpSyntaxTree.ParseText(Usings, options, "usings"));
		var compilation = CSharpCompilation.Create(
			"Transpiled", trees, References(), new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
		foreach (var diagnostic in compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
		{
			var span = diagnostic.Location.GetLineSpan();
			problems.Add(new Problem(span.Path, span.StartLinePosition.Line + 1, "csharp", diagnostic.GetMessage()));
		}

		var files = new Dictionary<string, string>();
		if (problems.Count > 0)
			return new TranspileResult(problems, files);
		var lowered = new Lowerer(compilation, units, problems).Lower();

		// The output has no namespaces, so a type's name is its own in all the units.
		foreach (var repeated in lowered.SelectMany(module => module.Classes.Select(declaration => declaration.Identifier).Concat(module.Delegates.Select(declaration => declaration.Identifier)))
			.GroupBy(name => name).Where(group => group.Count() > 1))
			problems.Add(new Problem(repeated.Key, 0, "type", $"The type {repeated.Key} is declared {repeated.Count()} times. The output has no namespaces."));
		if (problems.Count > 0)
			return new TranspileResult(problems, files);

		// Each type is a file of its own in every target, beside a file per unit that TypeScript and Dart import.
		foreach (var unit in lowered)
		{
			files[$"ts/{unit.Unit}.ts"] = TypeScriptEmitter.Index(unit);
			files[$"dart/{unit.Unit}.dart"] = DartEmitter.Library(unit);
			foreach (var file in unit.Files())
			{
				files[$"ts/{unit.Unit}/{file.Identifier}.ts"] = new TypeScriptEmitter().Emit(file);
				files[$"dart/{unit.Unit}/{DartEmitter.FileName(file.Identifier)}"] = new DartEmitter().Emit(file);
				files[$"java/{unit.Unit}/{file.Identifier}.java"] = new JavaEmitter().Emit(file);
			}
		}

		return new TranspileResult(problems, files);
	}

	/// <summary>Writes a result's files under <paramref name="folder"/>, with each target's hand-written runtime beside them.</summary>
	public static void Write(TranspileResult result, string folder)
	{
		foreach (var (path, text) in result.Files)
			WriteFile(Path.Combine(folder, path), text);
		var runtime = Path.Combine(AppContext.BaseDirectory, "Runtime");
		foreach (var file in Directory.EnumerateFiles(runtime, "*", SearchOption.AllDirectories))
			WriteFile(Path.Combine(folder, Path.GetRelativePath(runtime, file)), File.ReadAllText(file));
	}

	/// <summary>The C# files of a folder, without build output and without a Platform folder, which is written by hand per target.</summary>
	public static IReadOnlyList<SourceFile> Sources(string folder) =>
	[
		.. Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
			.Where(path => !Path.GetRelativePath(folder, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj" or "Platform"))
			.Order(StringComparer.Ordinal)
			.Select(path => new SourceFile(path, File.ReadAllText(path))),
	];

	private static void WriteFile(string path, string text)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, text);
	}

	private static List<MetadataReference> References() =>
	[
		.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
			.Where(path => Path.GetFileName(path).StartsWith("System.", StringComparison.Ordinal))
			.Select(path => MetadataReference.CreateFromFile(path)),
	];
}
