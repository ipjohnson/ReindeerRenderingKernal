// SPDX-License-Identifier: MIT
// pack.sh's scratch project of the NuGet package as SplashTheMusical's ELK engine: the layout of each graph of
// graphs.jsonl through the IElkLayoutEngine that AddReindeerRenderingKernel registers, one JSON line each.
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ReindeerRenderingKernel;
using SplashTheMusical.Layout.Elk;

using var provider = new ServiceCollection().AddReindeerRenderingKernel().BuildServiceProvider();
var engine = provider.GetRequiredService<IElkLayoutEngine>();
foreach (var line in File.ReadLines("graphs.jsonl"))
{
	if (line.Length == 0)
		continue;
	var graph = JsonSerializer.Deserialize<SplashTheMusical.Layout.Elk.ElkNode>(line, JsonSerializerOptions.Web)!;
	engine.Layout(graph);
	Console.WriteLine(JsonSerializer.Serialize(graph, JsonSerializerOptions.Web));
}
