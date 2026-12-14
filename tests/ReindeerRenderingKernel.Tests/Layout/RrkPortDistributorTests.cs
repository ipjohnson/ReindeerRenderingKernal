using System.Globalization;
using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// The new engine's port distributors, <see cref="AbstractBarycenterPortDistributor"/> with the ranks of
/// <see cref="NodeRelativePortDistributor"/> and <see cref="LayerTotalPortDistributor"/>: their ranks and port orders on
/// the probes of <c>Fixtures/Rrk/port-ranks.txt</c>, and the rules for ports with in-layer edges, nodes they leave
/// alone, and the inputs they refuse.
/// </summary>
public sealed class RrkPortDistributorTests
{
	/// <summary>One probe of the fixture: its layers, each node's port sides, its edges, and the lines to check on it.</summary>
	private sealed record Probe(string Name, List<string[]> Layers, Dictionary<string, string[]> Sides, List<(string Source, string Target)> Edges, List<string[]> Checks);

	/// <summary>A probe's graph, with each port by its fixture name.</summary>
	private sealed record Built(RrkScratch Scratch, int Order, int[] Layers, Dictionary<string, int> Nodes, Dictionary<string, int> Ports);

	private static IEnumerable<Probe> Probes()
	{
		var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Rrk", "port-ranks.txt");
		Probe? probe = null;
		foreach (var line in File.ReadLines(path))
		{
			if (line.Length == 0 || line.StartsWith('#'))
				continue;
			var fields = line.Split('\t');
			switch (fields[0])
			{
				case "probe":
					if (probe is not null)
						yield return probe;
					probe = new Probe($"{fields[1]} layout {fields[2]}", [], [], [], []);
					break;
				case "layer":
					probe!.Layers.Add(fields[1..]);
					break;
				case "ports":
					probe!.Sides[fields[1]] = fields[2..];
					break;
				case "edge":
					probe!.Edges.Add((fields[1], fields[2]));
					break;
				default:
					probe!.Checks.Add(fields);
					break;
			}
		}

		if (probe is not null)
			yield return probe;
	}

	private static Built Build(Probe probe)
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var graph = model.AddGraph(-1);
		var layers = new int[probe.Layers.Count];
		var nodes = new Dictionary<string, int>();
		var ports = new Dictionary<string, int>();
		for (var l = 0; l < layers.Length; l++)
		{
			layers[l] = model.AddLayer(graph);
			model.Lists.Add(model.Layers(graph), layers[l]);
			foreach (var name in probe.Layers[l])
			{
				var node = model.AddNode(graph);
				model.SetPortConstraints(node, PortConstraints.FixedSide);
				model.SetLayer(node, layers[l]);
				nodes[name] = node;
				var sides = probe.Sides[name];
				for (var p = 0; p < sides.Length; p++)
				{
					var port = model.AddPort();
					model.SetSide(port, sides[p] == "east" ? PortSide.East : PortSide.West);
					model.SetNode(port, node);
					ports[$"{name}{p}"] = port;
				}
			}
		}

		foreach (var (source, target) in probe.Edges)
		{
			var edge = model.AddEdge();
			model.SetSource(edge, ports[source]);
			model.SetTarget(edge, ports[target]);
		}

		return new Built(scratch, model.ToNodeArray(graph), layers, nodes, ports);
	}

	private static AbstractBarycenterPortDistributor Distributor(Built built, string name)
	{
		var distributor = name == "node-relative"
			? NodeRelativePortDistributor.Create(built.Scratch, built.Layers.Length)
			: LayerTotalPortDistributor.Create(built.Scratch, built.Layers.Length);
		distributor.IsNodeRelative.Should().Be(name == "node-relative");
		RrkCrossingsTests.Initialize(built.Scratch.Model, built.Order, null, distributor);
		return distributor;
	}

	[VerifyTest]
	public void TheRanksAndPortOrdersOfBothDistributorsAreTheFixturesOnTheProbes()
	{
		var problems = new List<string>();
		var checks = 0;
		foreach (var probe in Probes())
		{
			foreach (var check in probe.Checks)
			{
				var built = Build(probe);
				var model = built.Scratch.Model;
				var lists = model.Lists;
				var distributor = Distributor(built, check[1]);
				var index = int.Parse(check[3], CultureInfo.InvariantCulture);
				var expected = check[4..].Select(pair => pair.Split('=')).ToDictionary(pair => pair[0], pair => pair[1]);
				checks++;
				if (check[0] == "ranks")
				{
					distributor.CalculatePortRanks(lists.Get(built.Order, index), check[2] == "input" ? PortType.Input : PortType.Output);
					foreach (var node in probe.Layers[index])
					{
						for (var p = 0; p < probe.Sides[node].Length; p++)
						{
							var name = $"{node}{p}";
							var rank = distributor.PortRanks[model.PortId[built.Ports[name]]];
							var want = expected.TryGetValue(name, out var text) ? double.Parse(text, CultureInfo.InvariantCulture) : 0.0;
							if (rank != want)
								problems.Add($"{probe.Name} {string.Join(' ', check[..4])}: {name} is {rank:R}, not {want:R}");
						}
					}
				}
				else
				{
					distributor.DistributePortsWhileSweeping(built.Order, index, check[2] == "forward").Should().BeFalse();
					foreach (var (node, want) in expected)
					{
						var names = built.Ports.Where(p => model.PortNode(p.Value) == built.Nodes[node]).ToDictionary(p => p.Value, p => p.Key);
						var own = string.Join(',', RrkCrossingsTests.Items(model, model.Ports(built.Nodes[node])).Select(port => names[port]));
						if (own != want)
							problems.Add($"{probe.Name} {string.Join(' ', check[..4])}: {node} has {own}, not {want}");
					}
				}
			}
		}

		checks.Should().BeGreaterThan(0);
		problems.Should().BeEmpty($"{string.Join('\n', problems)}");
	}

	/// <summary>
	/// Two layers: x, y and z, where y has east ports with an in-layer edge to z, an edge to w, an in-layer edge from x and
	/// none, and w and v, where w has a west port from y and one with an in-layer edge to v.
	/// </summary>
	private static (RrkScratch Scratch, int Order, int[] Y, int[] W, int Graph) InLayer()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var graph = model.AddGraph(-1);
		var first = model.AddLayer(graph);
		var second = model.AddLayer(graph);
		model.Lists.Add(model.Layers(graph), first);
		model.Lists.Add(model.Layers(graph), second);
		int Node(int layer)
		{
			var node = model.AddNode(graph);
			model.SetPortConstraints(node, PortConstraints.FixedSide);
			model.SetLayer(node, layer);
			return node;
		}

		int Port(int node, PortSide side)
		{
			var port = model.AddPort();
			model.SetSide(port, side);
			model.SetNode(port, node);
			return port;
		}

		void Edge(int source, int target)
		{
			var edge = model.AddEdge();
			model.SetSource(edge, source);
			model.SetTarget(edge, target);
		}

		var (x, y, z, w, v) = (Node(first), Node(first), Node(first), Node(second), Node(second));
		var xEast = Port(x, PortSide.East);
		int[] yPorts = [Port(y, PortSide.East), Port(y, PortSide.East), Port(y, PortSide.East), Port(y, PortSide.East)];
		var zEast = Port(z, PortSide.East);
		int[] wPorts = [Port(w, PortSide.West), Port(w, PortSide.West)];
		var vWest = Port(v, PortSide.West);
		Edge(yPorts[0], zEast);
		Edge(yPorts[1], wPorts[0]);
		Edge(xEast, yPorts[2]);
		Edge(wPorts[1], vWest);
		return (scratch, model.ToNodeArray(graph), yPorts, wPorts, graph);
	}

	[VerifyTest]
	public void APortWithAnInLayerEdgeGoesAboveOrBelowTheOthersByWhereItsNeighboursAre()
	{
		var (scratch, order, y, w, _) = InLayer();
		var model = scratch.Model;
		var distributor = NodeRelativePortDistributor.Create(scratch, 2);
		RrkCrossingsTests.Initialize(model, order, null, distributor);

		distributor.DistributePortsWhileSweeping(order, 0, false).Should().BeFalse();

		var yNode = model.PortNode(y[0]);
		RrkCrossingsTests.Items(model, model.Ports(yNode)).Should().Equal([y[3], y[2], y[1], y[0]]);
		RrkCrossingsTests.Items(model, model.Ports(model.PortNode(w[0]))).Should().Equal([w[1], w[0]]);
		distributor.PortRanks[model.PortId[y[1]]].Should().Be(1 + 1.0 / 3);
		distributor.PortRanks[model.PortId[y[0]]].Should().Be(1 + 1.0 / 3 + 1.0 / 3);
	}

	[VerifyTest]
	public void ANodeWithANestedGraphOrAFixedOrderKeepsItsPorts()
	{
		var (scratch, order, y, w, _) = InLayer();
		var model = scratch.Model;
		model.AddGraph(model.PortNode(w[0]));
		model.SetPortConstraints(model.PortNode(y[0]), PortConstraints.FixedOrder);
		var distributor = LayerTotalPortDistributor.Create(scratch, 2);
		RrkCrossingsTests.Initialize(model, order, null, distributor);

		distributor.DistributePortsWhileSweeping(order, 0, false);

		RrkCrossingsTests.Items(model, model.Ports(model.PortNode(y[0]))).Should().Equal(y);
		RrkCrossingsTests.Items(model, model.Ports(model.PortNode(w[0]))).Should().Equal(w);
	}

	[VerifyTest]
	public void TheFirstLayerOfASweepIsSortedBySideAndANorthPortWithoutADummyIsSkipped()
	{
		var (scratch, order, y, _, _) = InLayer();
		var model = scratch.Model;
		var yNode = model.PortNode(y[0]);
		var north = model.AddPort();
		model.SetSide(north, PortSide.North);
		model.SetNode(north, yNode);
		var west = model.AddPort();
		model.SetSide(west, PortSide.West);
		model.SetNode(west, yNode);
		model.Lists.Clear(model.Ports(yNode));
		foreach (var port in new[] { west, y[0], north, y[1], y[2], y[3] })
			model.Lists.Add(model.Ports(yNode), port);
		var distributor = NodeRelativePortDistributor.Create(scratch, 2);
		RrkCrossingsTests.Initialize(model, order, null, distributor);

		distributor.DistributePortsWhileSweeping(order, 0, true);

		RrkCrossingsTests.Items(model, model.Ports(yNode)).Should().Equal([north, y[0], y[1], y[2], y[3], west]);
		distributor.PortRanks.Take(model.PortCount).Where(rank => rank != 0).Should().BeEmpty();
	}

	[VerifyTest]
	public void ANorthPortWithAPortDummyAndAnUndefinedPortTypeAreRefused()
	{
		var (scratch, order, y, _, graph) = InLayer();
		var model = scratch.Model;
		var distributor = NodeRelativePortDistributor.Create(scratch, 2);
		RrkCrossingsTests.Initialize(model, order, null, distributor);
		var layer = model.Lists.Get(order, 0);
		Throws<ArgumentException>(() => distributor.CalculatePortRanks(layer, PortType.Undefined));
		var total = LayerTotalPortDistributor.Create(scratch, 2);
		RrkCrossingsTests.Initialize(model, order, null, total);
		Throws<ArgumentException>(() => total.CalculatePortRanks(layer, PortType.Undefined));

		var south = model.AddPort();
		model.SetSide(south, PortSide.South);
		model.SetNode(south, model.PortNode(y[0]));
		model.SetPortDummy(south, model.AddNode(graph));
		var again = NodeRelativePortDistributor.Create(scratch, 2);
		RrkCrossingsTests.Initialize(model, order, null, again);
		Throws<InvalidOperationException>(() => again.DistributePortsWhileSweeping(order, 0, true));
	}
}
