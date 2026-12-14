// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>LayerTotalPortDistributor</c>: a node's ports take the ranks after those of the nodes above it, one per
/// port, so a node with many ports takes a wider range than one with few.
/// </summary>
internal static class LayerTotalPortDistributor
{
	/// <summary>A distributor with these ranks for a graph of <paramref name="numLayers"/> layers, as <c>new LayerTotalPortDistributor(numLayers)</c>.</summary>
	public static AbstractBarycenterPortDistributor Create(RrkScratch scratch, int numLayers) =>
		new AbstractBarycenterPortDistributor(scratch, numLayers, false);

	/// <summary>
	/// Gives the node's input or output ports their ranks from <paramref name="rankSum"/> on, by their
	/// <see cref="RrkModel.PortId"/>, and returns the rank the node consumes, its number of such ports.
	/// </summary>
	public static double CalculatePortRanks(RrkModel model, double[] portRanks, int node, double rankSum, PortType type)
	{
		var lists = model.Lists;
		var ports = model.Ports(node);
		var nodePortsStart = lists.Start(ports);
		var nodePortsCount = lists.Count(ports);
		var nodePorts = lists.Items.AsSpan(nodePortsStart, nodePortsCount);
		var portIds = model.PortId;
		switch (type)
		{
			case PortType.Input:
				{
					var inputCount = 0;
					var northInputCount = 0;
					for (var p = 0; p < nodePorts.Length; p++)
					{
						var port = nodePorts[p];
						if (lists.Count(model.Incoming(port)) > 0)
						{
							inputCount++;
							if (model.Side(port) == PortSide.North)
								northInputCount++;
						}
					}

					var northPos = rankSum + northInputCount;
					var restPos = rankSum + inputCount;
					for (var p = 0; p < nodePorts.Length; p++)
					{
						var port = nodePorts[p];
						if (lists.Count(model.Incoming(port)) == 0)
							continue;
						if (model.Side(port) == PortSide.North)
						{
							portRanks[portIds[port]] = northPos;
							northPos--;
						}
						else
						{
							portRanks[portIds[port]] = restPos;
							restPos--;
						}
					}

					return inputCount;
				}

			case PortType.Output:
				{
					var pos = 0;
					for (var p = 0; p < nodePorts.Length; p++)
					{
						var port = nodePorts[p];
						if (lists.Count(model.Outgoing(port)) == 0)
							continue;
						pos++;
						portRanks[portIds[port]] = rankSum + pos;
					}

					return pos;
				}

			default:
				throw new ArgumentException("Port type is undefined");
		}
	}
}
