using SplashTheMusical.Transpile;

if (args.Length < 2)
{
	Console.Error.WriteLine("usage: SplashTheMusical.Transpile <output folder> <folder of C# sources>...");
	return 2;
}

var result = Transpiler.Run([.. args.Skip(1).SelectMany(Transpiler.Sources)]);
foreach (var problem in result.Problems)
	Console.Error.WriteLine(problem);
if (result.Problems.Count > 0)
	return 1;
Transpiler.Write(result, args[0]);
foreach (var path in result.Files.Keys.Order(StringComparer.Ordinal))
	Console.WriteLine(Path.Combine(args[0], path));
return 0;
