// SPDX-License-Identifier: MIT
// run.sh's harness of the NuGet package, built for JIT and for native AOT.
//
//   Bench <graphs.jsonl> <warm-up passes> <measured passes>
//
// Each pass lays out every graph of graphs.jsonl once, in order. A graph is read from its JSON line before each layout,
// because the layout writes into it, and only RrkLayout.Layout is timed. It writes one line per graph: its index and
// the nanoseconds of each measured pass, or its index, "refused" and the message.
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using ReindeerRenderingKernel;

if (args.Length != 3)
{
	Console.Error.WriteLine("usage: Bench <graphs.jsonl> <warm-up passes> <measured passes>");
	return 2;
}

var lines = File.ReadAllLines(args[0]).Where(line => line.Length > 0).ToArray();
var warmup = int.Parse(args[1]);
var passes = int.Parse(args[2]);
var times = new long[lines.Length, passes];
var refused = new string?[lines.Length];
for (var pass = 0; pass < warmup + passes; pass++)
{
	for (var i = 0; i < lines.Length; i++)
	{
		if (refused[i] is not null)
			continue;
		var graph = JsonSerializer.Deserialize(lines[i], BenchJson.Default.ElkNode)!;
		var start = Stopwatch.GetTimestamp();
		try
		{
			RrkLayout.Layout(graph);
		}
		catch (RrkException e)
		{
			refused[i] = e.Message;
			continue;
		}

		var elapsed = Stopwatch.GetTimestamp() - start;
		if (pass >= warmup)
			times[i, pass - warmup] = (long)(elapsed * (1e9 / Stopwatch.Frequency));
	}
}

using var output = new StreamWriter(Console.OpenStandardOutput());
for (var i = 0; i < lines.Length; i++)
{
	if (refused[i] is { } message)
	{
		output.WriteLine($"{i}\trefused\t{message.ReplaceLineEndings(" ")}");
		continue;
	}

	output.Write(i);
	for (var pass = 0; pass < passes; pass++)
		output.Write($"\t{times[i, pass]}");
	output.WriteLine();
}

return 0;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ElkNode))]
internal sealed partial class BenchJson : JsonSerializerContext;
