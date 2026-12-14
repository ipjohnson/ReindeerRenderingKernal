
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// The new engine's nested runs on every recorded ELK call with a container and no separate run: the driver of
/// <see cref="ElkLayered"/> cuts each edge across a border with <see cref="CompoundGraphPreprocessor"/> and lays out
/// every graph bottom-up. Every node must be in ELK's layer of its graph, and each container must have ELK's size around
/// its children wherever their boxes are ELK's.
/// </summary>
/// <remarks>
/// The root's layers after <see cref="LayerConstraintPostprocessor"/> are held to ELK's log after
/// <c>SortByInputModelProcessor</c>, as for a flat call. ELK logs no layers of a nested graph, so a nested graph's layers
/// after <see cref="BKNodePlacer"/>, when <see cref="LabelDummySwitcher"/> has moved its label dummies, are held to the
/// recording: its children and centre labels fall into layers by where their boxes lie along the graph's direction, as
/// ELK's layers do not overlap. A layer that holds only
/// dummies, as the layers of external port dummies do, has no box in the recording, so the comparison is of the layers
/// that hold a child or a label, in order. A container whose children are not where ELK puts them is not scored. A
/// call whose container's size differs may be listed in <c>rrk-exact.txt</c> under #725, and none is.
/// </remarks>
public sealed class RrkNestedTests
{
	private const int MaxReported = 20;
	private const double Epsilon = 0.01;

	/// <summary>The cases the test cannot hold exactly, under the issue of their cause.</summary>
	private const string ExactFile = "Fixtures/rrk-exact.txt";

	/// <summary>The issue line of <see cref="ExactFile"/> whose cases the container test reads.</summary>
	private const string IssueLine = "bug #725, RrkNestedTests: ";

	[VerifyTest]
	public void EveryNodeOfEveryNestedCallIsInElksLayer()
	{
		var logs = ElkLogs.All().ToDictionary(l => (l.Case, l.Number));
		var problems = new List<string>();
		var calls = 0;
		var nestedGraphs = 0;
		var labelled = 0;
		var crossing = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!IsNestedWithoutSeparateRuns(call))
				continue;
			calls++;
			if (!logs.TryGetValue((name, record.Number), out var log) || RootLayers(log) is not { } expected)
			{
				problems.Add($"{name} layout {record.Number}: no layers of the root in the log");
				continue;
			}

			var layers = new Layers(call);
			string? found = null;
			call.Drive(LayoutProcessor.LayerConstraintPostprocessor, (_, top) => found = layers.RootDifference(call.Scratch.Model, top, expected));
			call.Drive(LayoutProcessor.BKNodePlacer, (_, _) =>
			{
				var model = call.Scratch.Model;
				for (var graph = 0; graph < model.GraphCount && found is null; graph++)
				{
					if (model.ParentNode(graph) < 0)
						continue;
					nestedGraphs++;
					found = layers.NestedDifference(model, graph);
				}

				labelled += Enumerable.Range(0, model.NodeCount).Any(n => model.TypeOf(n) == NodeType.Label && model.ParentNode(model.NodeGraph(n)) >= 0) ? 1 : 0;
				crossing += Enumerable.Range(0, model.NodeCount).Any(n => model.TypeOf(n) == NodeType.ExternalPort) ? 1 : 0;
			});
			if (found is not null)
				problems.Add($"{name} layout {record.Number}: {found}");
		}

		calls.Should().BeGreaterThan(0);
		nestedGraphs.Should().BeGreaterThan(0);
		labelled.Should().BeGreaterThan(0, "a recorded nested call has a centre label in a nested graph");
		crossing.Should().BeGreaterThan(0, "a recorded nested call has an edge across a border");
		problems.Should().BeEmpty($"{string.Join('\n', problems.Take(MaxReported))}\n{problems.Count} of {calls} nested calls differ");
	}

	[VerifyTest]
	public void EveryContainerHasElksSizeAroundElksChildBoxes()
	{
		var problems = new List<string>();
		var differing = new HashSet<string>(StringComparer.Ordinal);
		var calls = 0;
		var scored = 0;
		var withExternalPorts = 0;
		var raisedToMinimum = 0;
		foreach (var (name, record) in RrkCall.Records())
		{
			var call = new RrkCall(record);
			if (!IsNestedWithoutSeparateRuns(call))
				continue;
			calls++;
			var minimum = new Dictionary<string, (double Width, double Height)>(StringComparer.Ordinal);
			call.Drive(null, (_, _) =>
			{
				var model = call.Scratch.Model;
				for (var graph = 0; graph < model.GraphCount; graph++)
				{
					if (model.ParentNode(graph) >= 0)
						minimum[call.Nodes[model.GraphOrigin(graph)].Id] = (model.GraphMinimumWidth[graph], model.GraphMinimumHeight[graph]);
				}
			});
			var layout = call.Export();
			foreach (var container in Containers(call.Input.Root))
			{
				if (!container.Children.All(c => SameBox(layout.Nodes[c.Id], call.Recorded.Nodes[c.Id])))
					continue;
				scored++;
				var own = layout.Nodes[container.Id];
				var elk = call.Recorded.Nodes[container.Id];
				withExternalPorts += call.Input.Edges.Any(e => Crosses(container, e)) ? 1 : 0;
				var (minimumWidth, minimumHeight) = minimum[container.Id];
				raisedToMinimum += elk.Width == minimumWidth || elk.Height == minimumHeight || elk.Width == minimumHeight || elk.Height == minimumWidth ? 1 : 0;
				if (own.Width != elk.Width || own.Height != elk.Height)
				{
					differing.Add(name);
					problems.Add($"{name} layout {record.Number}: container {container.Id} is {own.Width} x {own.Height}, ELK's is {elk.Width} x {elk.Height}");
				}
			}
		}

		var listed = ListedCases();
		var unlisted = problems.Where(p => !listed.Contains(p[..p.IndexOf(' ', StringComparison.Ordinal)])).ToList();
		unlisted.AddRange(listed.Except(differing).Order(StringComparer.Ordinal).Select(c => $"{c} is listed in {ExactFile} and has ELK's container sizes: remove it"));

		calls.Should().BeGreaterThan(0);
		scored.Should().BeGreaterThan(0);
		withExternalPorts.Should().BeGreaterThan(0, "a scored container has an edge across its border");
		raisedToMinimum.Should().BeGreaterThan(0, "a scored container takes its minimum size");
		unlisted.Should().BeEmpty($"{string.Join('\n', unlisted.Take(MaxReported))}\n{problems.Count} of {scored} containers with ELK's child boxes, in {calls} nested calls, differ");
	}

	[VerifyTest]
	public void ALayerOffElksIsReported()
	{
		var (name, record) = RrkCall.Records().First(r => r.Name == "flowchart/e2e-flowchart-pr-check-3-layout-elk-subgraphs");
		var call = new RrkCall(record);
		IsNestedWithoutSeparateRuns(call).Should().BeTrue(name);
		var layers = new Layers(call);
		string? found = null;
		call.Drive(LayoutProcessor.BKNodePlacer, (_, _) =>
		{
			var model = call.Scratch.Model;
			var lists = model.Lists;
			var graph = Enumerable.Range(0, model.GraphCount).First(g => model.ParentNode(g) >= 0 && RealLayers(model, g).Count > 1);
			var real = RealLayers(model, graph);
			var moved = Enumerable.Range(0, lists.Count(model.LayerNodes(real[0]))).Select(i => lists.Get(model.LayerNodes(real[0]), i)).First(n => model.NodeOrigin(n) >= 0);
			model.SetLayer(moved, real[^1]);
			found = layers.NestedDifference(model, graph);
		});
		NotNull(found);
		found.Should().StartWith("graph of ");
	}

	/// <summary>The cases of <see cref="ExactFile"/> under <see cref="IssueLine"/>: each line without a leading '#' and without a space.</summary>
	private static HashSet<string> ListedCases()
	{
		var cases = new HashSet<string>(StringComparer.Ordinal);
		var under = false;
		foreach (var line in File.ReadLines(Path.Combine(CorpusCheck.RepositoryRoot, "tests", "ReindeerRenderingKernel.Conformance", ExactFile)))
		{
			if (line.Length == 0 || line[0] == '#')
				continue;
			if (line.Contains(' ', StringComparison.Ordinal))
				under = line.StartsWith(IssueLine, StringComparison.Ordinal);
			else if (under)
				cases.Add(line);
		}

		return cases;
	}

	/// <summary>The graph's layers that hold a node of the input.</summary>
	private static List<int> RealLayers(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var layers = model.Layers(graph);
		var real = new List<int>();
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var layer = lists.Get(layers, l);
			var nodes = model.LayerNodes(layer);
			if (Enumerable.Range(0, lists.Count(nodes)).Any(i => model.NodeOrigin(lists.Get(nodes, i)) >= 0))
				real.Add(layer);
		}

		return real;
	}

	/// <summary>Whether the call has a container, every container is laid out in the root's run, and the root by ELK Layered.</summary>
	internal static bool IsNestedWithoutSeparateRuns(RrkCall call)
	{
		if (!call.Input.Root.Children.Any(n => n.Children.Count > 0))
			return false;
		var graph = call.Fill();
		return graph.IsLayered(0) && graph.LayoutRuns() == 1;
	}

	private static IEnumerable<LayeredNode> Containers(LayeredNode node)
	{
		foreach (var child in node.Children)
		{
			if (child.Children.Count == 0)
				continue;
			yield return child;
			foreach (var nested in Containers(child))
				yield return nested;
		}
	}

	private static bool Crosses(LayeredNode container, LayeredEdge edge)
	{
		var inside = Descendants(container).Select(n => n.Id).ToHashSet(StringComparer.Ordinal);
		return inside.Contains(edge.Source) != inside.Contains(edge.Target);
	}

	private static IEnumerable<LayeredNode> Descendants(LayeredNode node) =>
		node.Children.SelectMany(c => Descendants(c).Prepend(c));

	private static bool SameBox(LayeredBox own, LayeredBox elk) =>
		own.X == elk.X && own.Y == elk.Y && own.Width == elk.Width && own.Height == elk.Height;

	/// <summary>The root's layers after <c>SortByInputModelProcessor</c> in the log, or null when it logged none.</summary>
	private static List<IReadOnlyList<ElkLogNode>>? RootLayers(ElkLog log) =>
		log.Tasks.FirstOrDefault(t => t.Sorted is { Graph: "root" })?.Sorted is { } sorted ? [.. sorted.Layers] : null;

	/// <summary>The layers of one call's graphs as the driver leaves them, compared with ELK's.</summary>
	private sealed class Layers
	{
		private readonly RrkCall _call;
		private readonly Dictionary<string, (double X, double Y)> _absolute = new(StringComparer.Ordinal);

		public Layers(RrkCall call)
		{
			_call = call;
			AddAbsolute(call.Input.Root, 0, 0);
		}

		private void AddAbsolute(LayeredNode node, double x, double y)
		{
			var box = _call.Recorded.Nodes[node.Id];
			var (ax, ay) = node == _call.Input.Root ? (0.0, 0.0) : (x + box.X, y + box.Y);
			_absolute[node.Id] = (ax, ay);
			foreach (var child in node.Children)
				AddAbsolute(child, ax, ay);
		}

		/// <summary>The first layer of the root whose nodes or number of label dummies differ from the log's, or null.</summary>
		public string? RootDifference(RrkModel model, int top, IReadOnlyList<IReadOnlyList<ElkLogNode>> expected)
		{
			var lists = model.Lists;
			var layers = model.Layers(top);
			var count = Math.Max(lists.Count(layers), expected.Count);
			for (var l = 0; l < count; l++)
			{
				var own = new List<string>();
				var ownLabels = 0;
				if (l < lists.Count(layers))
				{
					foreach (var node in Nodes(model, lists.Get(layers, l)))
					{
						if (model.TypeOf(node) == NodeType.Label)
							ownLabels++;
						else if (model.NodeOrigin(node) >= 0)
							own.Add(_call.Nodes[model.NodeOrigin(node)].Id);
					}
				}

				var logged = l < expected.Count ? expected[l] : [];
				var elk = logged.Where(n => n.Id is not null).Select(n => n.Id!).ToList();
				var elkLabels = logged.Count(n => n.DummyType == "label");
				own.Sort(StringComparer.Ordinal);
				elk.Sort(StringComparer.Ordinal);
				if (!own.SequenceEqual(elk) || ownLabels != elkLabels)
					return $"layer {l} of the root holds {string.Join(' ', own)} and {ownLabels} label dummies, not {string.Join(' ', elk)} and {elkLabels}";
			}

			return null;
		}

		/// <summary>
		/// The first difference between the nested graph's layers that hold a child or a centre label and the layers the
		/// recorded boxes of those give, or null.
		/// </summary>
		public string? NestedDifference(RrkModel model, int graph)
		{
			var lists = model.Lists;
			var layers = model.Layers(graph);
			var own = new List<List<string>>();
			var direction = _call.Input.Root.Graph?.Direction ?? LayeredDirection.Down;
			for (var l = 0; l < lists.Count(layers); l++)
			{
				var items = new List<string>();
				foreach (var node in Nodes(model, lists.Get(layers, l)))
				{
					if (Item(model, node) is { } item)
						items.Add(item.Id);
				}

				if (items.Count > 0)
				{
					items.Sort(StringComparer.Ordinal);
					own.Add(items);
				}
			}

			var boxes = new Dictionary<string, (double Start, double End)>(StringComparer.Ordinal);
			for (var node = 0; node < model.NodeCount; node++)
			{
				if (model.NodeGraph(node) == graph && Item(model, node) is { } item)
					boxes[item.Id] = Along(item.Box, direction);
			}

			var elk = new List<List<string>>();
			var end = double.NegativeInfinity;
			foreach (var (id, along) in boxes.OrderBy(b => b.Value.Start).ThenBy(b => b.Value.End))
			{
				if (elk.Count == 0 || along.Start > end + Epsilon)
				{
					elk.Add([]);
					end = along.End;
				}

				elk[^1].Add(id);
				end = Math.Max(end, along.End);
			}

			foreach (var layer in elk)
				layer.Sort(StringComparer.Ordinal);
			var container = _call.Nodes[model.GraphOrigin(graph)].Id;
			for (var l = 0; l < Math.Max(own.Count, elk.Count); l++)
			{
				var mine = l < own.Count ? own[l] : [];
				var theirs = l < elk.Count ? elk[l] : [];
				if (!mine.SequenceEqual(theirs))
					return $"graph of {container}: its layer {l} of nodes and labels holds {string.Join(' ', mine)}, ELK's holds {string.Join(' ', theirs)}";
			}

			return null;
		}

		/// <summary>The id and absolute recorded box of a child of the input, or of the first label a label dummy stands for, or null.</summary>
		private (string Id, LayeredBox Box)? Item(RrkModel model, int node)
		{
			var origin = model.NodeOrigin(node);
			if (origin >= 0)
			{
				var id = _call.Nodes[origin].Id;
				var box = _call.Recorded.Nodes[id];
				var (x, y) = _absolute[id];
				return (id, box with { X = x, Y = y });
			}

			if (model.TypeOf(node) != NodeType.Label)
				return null;
			var label = model.Lists.Get(model.RepresentedLabels(node), 0);
			var elkEdge = model.EdgeOrigin(model.NodeOriginEdge(node));
			var edge = _call.Input.Edges[elkEdge];
			var route = _call.Recorded.Edges[edge.Id];
			var index = model.LabelOrigin(label) - _call.Scratch.Graph.EdgeFirstLabel(elkEdge);
			var labelBox = route.Labels[index];
			var (cx, cy) = route.Container.Length == 0 ? (0.0, 0.0) : _absolute[route.Container];
			return ($"label {index} of {edge.Id}", labelBox with { X = cx + labelBox.X, Y = cy + labelBox.Y });
		}

		private static IEnumerable<int> Nodes(RrkModel model, int layer)
		{
			var nodes = model.LayerNodes(layer);
			for (var n = 0; n < model.Lists.Count(nodes); n++)
				yield return model.Lists.Get(nodes, n);
		}

		private static (double Start, double End) Along(LayeredBox box, LayeredDirection direction) => direction switch
		{
			LayeredDirection.Up => (-(box.Y + box.Height), -box.Y),
			LayeredDirection.Right => (box.X, box.X + box.Width),
			LayeredDirection.Left => (-(box.X + box.Width), -box.X),
			_ => (box.Y, box.Y + box.Height),
		};
	}
}
