// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.ReversedEdgeRestorer</c>: turns every reversed edge back, walking the layers, their nodes, each
/// node's ports and a copy of each port's outgoing edges in order.
/// </summary>
internal sealed class ReversedEdgeRestorer
{
	private int[] _edges = RrkScratch.NoInts;

	public void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var ports = model.Ports(lists.Get(nodes, n));
				for (var p = 0; p < lists.Count(ports); p++)
				{
					var outgoing = model.Outgoing(lists.Get(ports, p));
					var count = lists.Count(outgoing);
					_edges = RrkScratch.GrowInts(_edges, count);
					for (var e = 0; e < count; e++)
						_edges[e] = lists.Get(outgoing, e);
					for (var e = 0; e < count; e++)
					{
						if (model.IsReversed(_edges[e]))
							model.Reverse(_edges[e]);
					}
				}
			}
		}
	}
}
