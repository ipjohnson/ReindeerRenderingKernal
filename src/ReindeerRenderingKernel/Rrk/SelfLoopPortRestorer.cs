// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>SelfLoopPortRestorer</c>: for each normal node of the layers with a <see cref="SelfLoopHolder"/>, gives its
/// hidden self loop ports a side with <see cref="PortSideAssigner"/> when its ports were free, puts them back with
/// <see cref="PortRestorer"/>, and computes the type of each of its hyper loops. The self loops stay off their ports
/// until <see cref="SelfLoopPostProcessor"/>.
/// </summary>
internal sealed class SelfLoopPortRestorer
{
	private readonly RrkModel _model;
	private readonly PortSideAssigner _portSideAssigner;
	private readonly PortRestorer _portRestorer;

	public SelfLoopPortRestorer(RrkScratch scratch)
	{
		_model = scratch.Model;
		_portSideAssigner = new PortSideAssigner(scratch);
		_portRestorer = new PortRestorer(scratch);
	}

	public void Process(int graph)
	{
		var model = _model;
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var node = lists.Get(nodes, n);
				var holder = model.NodeSelfLoopHolder(node);
				if (model.TypeOf(node) == NodeType.Normal && holder >= 0)
					ProcessNode(holder);
			}
		}
	}

	/// <summary>
	/// Restores the holder's hidden ports, first giving them sides when the node's original port constraints were free,
	/// as <c>processNode</c>. The loops' types are computed before the ports go back.
	/// </summary>
	private void ProcessNode(int holder)
	{
		var model = _model;
		var holders = model.SelfLoopHolders;
		if (!holders.ArePortsHidden(holder))
		{
			ComputeSelfLoopTypes(holder);
			return;
		}

		switch (model.OriginalPortConstraints(holders.LNode(holder)))
		{
			case PortConstraints.Undefined or PortConstraints.Free:
				_portSideAssigner.AssignPortSides(holder);
				ComputeSelfLoopTypes(holder);
				_portRestorer.RestorePorts(holder);
				break;
			case PortConstraints.FixedSide:
				ComputeSelfLoopTypes(holder);
				_portRestorer.RestorePorts(holder);
				break;
		}
	}

	private void ComputeSelfLoopTypes(int holder)
	{
		var model = _model;
		var lists = model.Lists;
		var loops = model.SelfLoopHolders.SLHyperLoops(holder);
		for (var l = 0; l < lists.Count(loops); l++)
			model.SelfHyperLoops.ComputePortsPerSide(lists.Get(loops, l));
	}
}
