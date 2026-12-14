// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>NodeRelativePortDistributor</c>: the node at index <c>i</c> of a layer spreads its ports' ranks over
/// <c>[i, i + 1]</c>, so a node with many ports weighs as much as one with few.
/// </summary>
internal static class NodeRelativePortDistributor
{
	/// <summary>A distributor with these ranks for a graph of <paramref name="numLayers"/> layers, as <c>new NodeRelativePortDistributor(numLayers)</c>.</summary>
	public static AbstractBarycenterPortDistributor Create(RrkScratch scratch, int numLayers) =>
		new AbstractBarycenterPortDistributor(scratch, numLayers, true);

	/// <summary>
	/// Gives the node's input or output ports their ranks from <paramref name="rankSum"/> on, by their
	/// <see cref="RrkModel.PortId"/>, and returns the rank the node consumes, which is 1.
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

					var incr = 1.0 / (inputCount + 1);
					var northPos = rankSum + northInputCount * incr;
					var restPos = rankSum + 1 - incr;
					for (var p = 0; p < nodePorts.Length; p++)
					{
						var port = nodePorts[p];
						if (lists.Count(model.Incoming(port)) == 0)
							continue;
						if (model.Side(port) == PortSide.North)
						{
							portRanks[portIds[port]] = northPos;
							northPos -= incr;
						}
						else
						{
							portRanks[portIds[port]] = restPos;
							restPos -= incr;
						}
					}

					break;
				}

			case PortType.Output:
				{
					var outputCount = 0;
					for (var p = 0; p < nodePorts.Length; p++)
					{
						if (lists.Count(model.Outgoing(nodePorts[p])) > 0)
							outputCount++;
					}

					var incr = 1.0 / (outputCount + 1);
					var pos = rankSum + incr;
					for (var p = 0; p < nodePorts.Length; p++)
					{
						var port = nodePorts[p];
						if (lists.Count(model.Outgoing(port)) == 0)
							continue;
						portRanks[portIds[port]] = pos;
						pos += incr;
					}

					break;
				}

			default:
				throw new ArgumentException("Port type is undefined");
		}

		return 1;
	}
}
