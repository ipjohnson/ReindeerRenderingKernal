using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace SplashTheMusical.Transpile;

/// <summary>A C# source the transpiler reads.</summary>
public sealed record SourceFile(string Path, string Text);

/// <summary>
/// What a run gives: the problems, and when there are none each written file by its path under the output folder,
/// such as <c>ts/stm.ts</c>.
/// </summary>
public sealed record TranspileResult(IReadOnlyList<Problem> Problems, IReadOnlyDictionary<string, string> Files);

/// <summary>
/// Turns C# of the subset of docs/transpile/subset.md into TypeScript, Dart and Java. The C# is the one source: what
/// it cannot lower it reports, and it writes nothing until every construct has a lowering.
/// </summary>
public static class Transpiler
{
	private const string Usings = "global using System;\nglobal using System.Collections.Generic;\n";

	public static TranspileResult Run(IReadOnlyList<SourceFile> sources)
	{
		var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest);
		var trees = sources.Select(source => CSharpSyntaxTree.ParseText(source.Text, options, source.Path)).ToList();
		trees.Add(CSharpSyntaxTree.ParseText(Usings, options, "usings"));
		var compilation = CSharpCompilation.Create(
			"Transpiled", trees, References(), new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
		var problems = new List<Problem>();
		foreach (var diagnostic in compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
		{
			var span = diagnostic.Location.GetLineSpan();
			problems.Add(new Problem(span.Path, span.StartLinePosition.Line + 1, "csharp", diagnostic.GetMessage()));
		}

		var files = new Dictionary<string, string>();
		if (problems.Count > 0)
			return new TranspileResult(problems, files);
		var module = new Lowerer(compilation, problems).Lower();
		if (problems.Count > 0)
			return new TranspileResult(problems, files);
		files["ts/stm.ts"] = new TypeScriptEmitter().Emit(module);
		files["dart/stm.dart"] = new DartEmitter().Emit(module);

		// Java wants each type in a file of its name.
		foreach (var declaration in module.Classes)
			files[$"java/stm/{declaration.Identifier}.java"] = new JavaEmitter().Emit(new Module([declaration], []));
		foreach (var declaration in module.Delegates)
			files[$"java/stm/{declaration.Identifier}.java"] = new JavaEmitter().Emit(new Module([], [declaration]));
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
