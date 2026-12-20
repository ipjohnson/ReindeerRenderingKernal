// SPDX-License-Identifier: MIT
// compare.sh's scratch project of the NuGet package, built for JIT and for native AOT: the layout of each graph of
// graphs.jsonl, or RRK's refusal of it as {"error", "key", "message"}, one JSON line each.
using System.Text.Json;
using System.Text.Json.Serialization;
using ReindeerRenderingKernel;

using var output = new StreamWriter(Console.OpenStandardOutput());
foreach (var line in File.ReadLines("graphs.jsonl"))
{
	if (line.Length == 0)
		continue;
	var graph = JsonSerializer.Deserialize(line, ScratchJson.Default.ElkNode)!;
	try
	{
		output.WriteLine(JsonSerializer.Serialize(RrkLayout.Layout(graph), ScratchJson.Default.ElkNode));
	}
	catch (RrkException e)
	{
		output.WriteLine(JsonSerializer.Serialize(new Refusal(e.GetType().Name, (e as RrkOptionException)?.Key, e.Message), ScratchJson.Default.Refusal));
	}
}

internal sealed record Refusal(string Error, string? Key, string Message);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ElkNode))]
[JsonSerializable(typeof(Refusal))]
internal sealed partial class ScratchJson : JsonSerializerContext;
