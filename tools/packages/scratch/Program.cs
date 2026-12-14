// SPDX-License-Identifier: MIT
// pack.sh's scratch project of the NuGet package: the layout of each graph of graphs.jsonl, one JSON line each.
using System.Text.Json;
using ReindeerRenderingKernel;

foreach (var line in File.ReadLines("graphs.jsonl"))
{
	if (line.Length == 0)
		continue;
	var graph = JsonSerializer.Deserialize<ElkNode>(line, JsonSerializerOptions.Web)!;
	Console.WriteLine(JsonSerializer.Serialize(RrkLayout.Layout(graph), JsonSerializerOptions.Web));
}
