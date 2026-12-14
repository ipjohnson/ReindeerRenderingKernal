// SPDX-License-Identifier: MIT
using ReindeerRenderingKernel.Transpile;

if (args.Length < 2)
{
	Console.Error.WriteLine("usage: ReindeerRenderingKernel.Transpile <output folder> <unit>[:<used unit>,...]=<folder>[,<folder>...] ...");
	return 2;
}

var units = new List<Unit>();
foreach (var argument in args.Skip(1))
{
	if (argument.Split('=') is not [var head, var folders])
	{
		Console.Error.WriteLine($"{argument} is not <unit>[:<used unit>,...]=<folder>[,<folder>...].");
		return 2;
	}

	var names = head.Split(':');
	var paths = folders.Split(',');
	units.Add(new Unit(names[0], names.Length > 1 ? names[1].Split(',') : [], [.. paths.SelectMany(Transpiler.Sources)], [.. paths.SelectMany(Transpiler.Platform)]));
}

var result = Transpiler.Run(units);
foreach (var problem in result.Problems)
	Console.Error.WriteLine(problem);
if (result.Problems.Count > 0)
	return 1;
Transpiler.Write(result, args[0]);
foreach (var path in result.Files.Keys.Order(StringComparer.Ordinal))
	Console.WriteLine(Path.Combine(args[0], path));
return 0;
