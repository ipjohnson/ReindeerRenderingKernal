// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>PortSideProcessor</c>: gives each port of a node whose sides are free a side by its edges, and fixes the
/// node's sides. A node whose sides are fixed keeps them, and only its ports without a side get one.
/// </summary>
internal static class PortSideProcessor
{
	public static void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var layerless = model.LayerlessNodes(graph);
		for (var n = 0; n < lists.Count(layerless); n++)
			ProcessNode(model, lists.Get(layerless, n));

		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
				ProcessNode(model, lists.Get(nodes, n));
		}
	}

	private static void ProcessNode(RrkModel model, int node)
	{
		var lists = model.Lists;
		var ports = model.Ports(node);
		if (PortConstraintsPredicates.IsSideFixed(model.NodePortConstraints(node)))
		{
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var port = lists.Get(ports, p);
				if (model.Side(port) == PortSide.Undefined)
					SetPortSide(model, port);
			}
		}
		else
		{
			for (var p = 0; p < lists.Count(ports); p++)
				SetPortSide(model, lists.Get(ports, p));
			model.SetPortConstraints(node, PortConstraints.FixedSide);
		}
	}

	/// <summary>
	/// The side of the external port its dummy stands for, east for a port with more outgoing than incoming edges, and
	/// west otherwise.
	/// </summary>
	public static void SetPortSide(RrkModel model, int port)
	{
		var portDummy = model.PortDummy(port);
		if (portDummy >= 0)
			model.SetSide(port, model.ExtPortSide(portDummy));
		else if (model.NetFlow(port) < 0)
			model.SetSide(port, PortSide.East);
		else
			model.SetSide(port, PortSide.West);
	}
}
