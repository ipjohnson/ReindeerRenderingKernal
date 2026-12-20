using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace ReindeerRenderingKernel.Tests.Transpile;

/// <summary>
/// elkjs's graphs as the JSON the TypeScript and Dart entries take: the inputs of recorded calls of <c>corpus</c>, and
/// graphs that RRK lays out or refuses for an option or a shape. C#'s <see cref="RrkLayout"/> gives the result each
/// target's entry must give, every number of it, or the exception with its key and message.
/// </summary>
internal static class ElkJsonGraphs
{
	/// <summary>
	/// The calls of <paramref name="count"/> recordings spread over <c>corpus/**/*.elk.txt</c> in path order, each as
	/// its name and its input graph.
	/// </summary>
	public static List<(string Name, string Json)> Recordings(string corpus, int count)
	{
		var files = Directory.EnumerateFiles(corpus, "*.elk.txt", SearchOption.AllDirectories)
			.Select(path => Path.GetRelativePath(corpus, path).Replace('\\', '/'))
			.Order(StringComparer.Ordinal)
			.ToList();
		var graphs = new List<(string, string)>();
		for (var i = 0; i < count; i++)
		{
			var file = files[i * files.Count / count];
			var calls = Calls(File.ReadAllLines(Path.Combine(corpus, file)));
			for (var call = 0; call < calls.Count; call++)
				graphs.Add(($"{file}#{call + 1}", calls[call].ToJsonString()));
		}

		return graphs;
	}

	/// <summary>
	/// Graphs that take each option in another of the forms <c>docs/api.md</c> allows, and graphs with cycles that set
	/// or leave cycle breaking at <c>GREEDY</c>, that RRK lays out.
	/// </summary>
	public static List<(string Name, string Json)> Accepted() =>
	[
		("option forms", """
			{"id":"root","layoutOptions":{"org.eclipse.elk.direction":"UP","cycleBreaking.strategy":"DEPTH_FIRST","hierarchyHandling":"INCLUDE_CHILDREN",
			 "elk.spacing.nodeNode":30,"elk.layered.unnecessaryBendpoints":true,"elk.spacing.edgeEdge":"+1.5e1","elk.layered.layering.coffmanGraham.layerBound":" +4 ",
			 "elk.padding":"top=10, left=.5 ,bottom=2.,right=7","elk.layered.mergeEdges":"FALSE","elk.layered.nodePlacement.bk.fixedAlignment":"LEFTDOWN",
			 "elk.layered.edgeRouting.selfLoopDistribution":"NORTH_SOUTH","elk.unknown":null},
			 "children":[
			  {"id":"a","width":40,"height":30},
			  {"id":"g","layoutOptions":{"elk.layered.cycleBreaking.strategy":"DEPTH_FIRST","elk.direction":"UNDEFINED","nodeSize.constraints":"[NODE_LABELS,MINIMUM_SIZE]",
			    "nodeSize.minimum":"120.5, 39","nodeLabels.placement":"[INSIDE, V_TOP H_CENTER]","elk.portAlignment.default":"CENTER"},
			   "labels":[{"text":"Group","width":45.25,"height":19}],
			   "children":[{"id":"b","width":50,"height":20,"layoutOptions":{"elk.layered.layering.layerConstraint":"FIRST"}},{"id":"c","width":50,"height":20}]},
			  {"id":"box","layoutOptions":{"elk.algorithm":"box","elk.aspectRatio":"1.6","elk.expandNodes":"true","elk.contentAlignment":"V_TOP H_CENTER"},
			   "children":[{"id":"x","width":20,"height":10},{"id":"y","width":30,"height":15},{"id":"z","width":10,"height":40}]}],
			 "edges":[
			  {"id":"e1","sources":["a"],"targets":["b"],"labels":[{"text":"head","width":30,"height":12,"layoutOptions":{"edgeLabels.placement":"HEAD","elk.edgeLabels.inline":"false"}}]},
			  {"id":"e2","sources":["b"],"targets":["c"],"labels":[{"text":"mid","width":24,"height":12,"layoutOptions":{"elk.edgeLabels.placement":"CENTER","edgeLabels.inline":"True"}},{"text":"","width":5,"height":5}]},
			  {"id":"e3","sources":["c"],"targets":["a"],"labels":[{"text":"tail","width":26,"height":12,"layoutOptions":{"elk.edgeLabels.placement":"TAIL"}}]},
			  {"id":"e4","sources":["a"],"targets":["box"]},
			  {"id":"e5","sources":["c"],"targets":["c"]}]}
			"""),
		("greedy cycle breaking", """
			{"id":"root","layoutOptions":{"elk.layered.cycleBreaking.strategy":"GREEDY"},
			 "children":[{"id":"a","width":10,"height":10},{"id":"b","width":20,"height":10},{"id":"c","width":10,"height":30},{"id":"d","width":15,"height":15}],
			 "edges":[{"id":"e1","sources":["a"],"targets":["b"]},{"id":"e2","sources":["b"],"targets":["c"]},{"id":"e3","sources":["c"],"targets":["a"]},
			  {"id":"e4","sources":["c"],"targets":["d"]},{"id":"e5","sources":["d"],"targets":["b"]},{"id":"e6","sources":["d"],"targets":["d"]}]}
			"""),
		("no cycle breaking", """
			{"id":"root","layoutOptions":{"elk.hierarchyHandling":"INCLUDE_CHILDREN"},
			 "children":[{"id":"a","width":10,"height":10},
			  {"id":"g","children":[{"id":"b","width":20,"height":10},{"id":"c","width":10,"height":30},{"id":"d","width":15,"height":15}]}],
			 "edges":[{"id":"e1","sources":["a"],"targets":["b"]},{"id":"e2","sources":["b"],"targets":["c"]},{"id":"e3","sources":["c"],"targets":["d"]},
			  {"id":"e4","sources":["d"],"targets":["b"]},{"id":"e5","sources":["c"],"targets":["b"]}]}
			"""),
	];

	/// <summary>Graphs RRK refuses, one refusal of <c>docs/api.md</c> each.</summary>
	public static List<(string Name, string Json)> Refused() =>
	[
		("unread key", Flat("\"elk.foo\":\"1\"")),
		("unsupported value", Flat("\"elk.direction\":\"SIDEWAYS\"")),
		("hexadecimal number", Flat("\"elk.spacing.nodeNode\":\"0x10\"")),
		("empty number", Flat("\"elk.spacing.nodeNode\":\"\"")),
		("side twice", Flat("\"elk.padding\":\"[top=1,top=2,bottom=3,right=4]\"")),
		("side missing", Flat("\"elk.padding\":\"[top=1,left=2,bottom=3]\"")),
		("ports surrounding unequal", Flat("\"elk.spacing.portsSurrounding\":\"[top=12,left=12,bottom=12,right=10]\"")),
		("vector of one number", Flat("\"elk.nodeSize.minimum\":\"(48)\"")),
		("key of two options", Flat("\"strategy\":\"DEPTH_FIRST\"")),
		("integer with a fraction", Flat("\"elk.layered.layering.coffmanGraham.layerBound\":\"4.5\"")),
		("boolean word", Flat("\"elk.layered.unnecessaryBendpoints\":\"yes\"")),
		("size constraint alone", Flat("\"elk.nodeSize.constraints\":\"[MINIMUM_SIZE]\"")),
		("merged edges", Flat("\"elk.layered.mergeEdges\":\"true\"")),
		("hierarchy edges not merged", Flat("\"elk.layered.mergeHierarchyEdges\":\"false\"")),
		("box option on a layered node", Flat("\"elk.aspectRatio\":\"1.6\"")),
		("rectpacking", Flat("\"elk.algorithm\":\"elk.rectpacking\"")),
		("content alignment twice horizontal", """
			{"id":"root","layoutOptions":{"elk.algorithm":"elk.box","elk.contentAlignment":"H_CENTER H_LEFT"},"children":[{"id":"a","width":10,"height":10}]}
			"""),
		("self loop distribution of a child", """
			{"id":"root","layoutOptions":{"elk.layered.cycleBreaking.strategy":"DEPTH_FIRST"},"children":[{"id":"a","width":10,"height":10,"layoutOptions":{"elk.layered.edgeRouting.selfLoopDistribution":"EQUALLY"}}]}
			"""),
		("edge option", Flat("", "\"layoutOptions\":{\"elk.edgeLabels.inline\":\"true\"}")),
		("node label option", """
			{"id":"root","layoutOptions":{"elk.layered.cycleBreaking.strategy":"DEPTH_FIRST"},"children":[{"id":"a","width":10,"height":10,
			 "layoutOptions":{"nodeLabels.placement":"[H_CENTER V_TOP, INSIDE]"},"labels":[{"text":"A","width":5,"height":5,"layoutOptions":{"elk.foo":"1"}}]}]}
			"""),
		("label without placement", """
			{"id":"root","layoutOptions":{"elk.layered.cycleBreaking.strategy":"DEPTH_FIRST"},"children":[{"id":"a","width":10,"height":10,"labels":[{"text":"A","width":5,"height":5}]}]}
			"""),
		("edge label option", Flat("", "\"labels\":[{\"text\":\"l\",\"width\":5,\"height\":5,\"layoutOptions\":{\"elk.edgeLabels.placement\":\"MIDDLE\"}}]")),
		("two labels of a node", """
			{"id":"root","layoutOptions":{"elk.layered.cycleBreaking.strategy":"DEPTH_FIRST"},"children":[{"id":"a","width":10,"height":10,
			 "layoutOptions":{"nodeLabels.placement":"[H_CENTER V_TOP, INSIDE]"},"labels":[{"text":"A","width":5,"height":5},{"text":"B","width":5,"height":5}]}]}
			"""),
		("negative width", """{"id":"root","layoutOptions":{"elk.layered.cycleBreaking.strategy":"DEPTH_FIRST"},"children":[{"id":"a","width":-1,"height":10}]}"""),
		("negative label height", Flat("", "\"labels\":[{\"text\":\"l\",\"width\":5,\"height\":-2}]")),
		("two nodes of one id", """{"id":"root","layoutOptions":{"elk.layered.cycleBreaking.strategy":"DEPTH_FIRST"},"children":[{"id":"a"},{"id":"a"}]}"""),
		("two edges of one id", """
			{"id":"root","layoutOptions":{"elk.layered.cycleBreaking.strategy":"DEPTH_FIRST"},"children":[{"id":"a"},{"id":"b"}],
			 "edges":[{"id":"e","sources":["a"],"targets":["b"]},{"id":"e","sources":["b"],"targets":["a"]}]}
			"""),
		("edge of two sources", """
			{"id":"root","layoutOptions":{"elk.layered.cycleBreaking.strategy":"DEPTH_FIRST"},"children":[{"id":"a"},{"id":"b"}],"edges":[{"id":"e","sources":["a","b"],"targets":["b"]}]}
			"""),
		("edge to a missing node", """
			{"id":"root","layoutOptions":{"elk.layered.cycleBreaking.strategy":"DEPTH_FIRST"},"children":[{"id":"a"}],"edges":[{"id":"e","sources":["a"],"targets":["z"]}]}
			"""),
		("edge to the root", """
			{"id":"root","layoutOptions":{"elk.layered.cycleBreaking.strategy":"DEPTH_FIRST"},"children":[{"id":"a"}],"edges":[{"id":"e","sources":["a"],"targets":["root"]}]}
			"""),
		("edges of a child", """
			{"id":"root","layoutOptions":{"elk.layered.cycleBreaking.strategy":"DEPTH_FIRST"},"children":[{"id":"g","layoutOptions":{"elk.layered.cycleBreaking.strategy":"DEPTH_FIRST"},
			 "children":[{"id":"a"},{"id":"b"}],"edges":[{"id":"e","sources":["a"],"targets":["b"]}]}]}
			"""),
	];

	/// <summary>C#'s graph of the JSON, with each option value as its JSON text when it is not a string.</summary>
	public static ElkNode Node(JsonObject json)
	{
		var node = new ElkNode { Id = Text(json["id"]), Width = Number(json["width"]), Height = Number(json["height"]) };
		Options(json, node.LayoutOptions);
		foreach (var label in Items(json, "labels"))
			node.Labels.Add(Label(label));
		foreach (var child in Items(json, "children"))
			node.Children.Add(Node(child));
		foreach (var item in Items(json, "edges"))
		{
			var edge = new ElkEdge { Id = Text(item["id"]) };
			edge.Sources.AddRange(Ids(item["sources"]));
			edge.Targets.AddRange(Ids(item["targets"]));
			Options(item, edge.LayoutOptions);
			foreach (var label in Items(item, "labels"))
				edge.Labels.Add(Label(label));
			node.Edges.Add(edge);
		}

		return node;
	}

	/// <summary>
	/// Each difference between what C# gives for the graph, a layout or an exception, and a target's line for it: the laid-out graph,
	/// or <c>{"error", "key", "message"}</c>.
	/// </summary>
	public static List<string> Differences(string name, string json, string line)
	{
		var differences = new List<string>();
		var graph = Node(JsonNode.Parse(json)!.AsObject());
		RrkException? refused = null;
		try
		{
			RrkLayout.Layout(graph);
		}
		catch (RrkException e)
		{
			refused = e;
		}

		JsonObject actual;
		try
		{
			actual = JsonNode.Parse(line)!.AsObject();
		}
		catch (System.Text.Json.JsonException)
		{
			return [$"{name}: the target wrote {line}"];
		}

		if (refused is not null)
		{
			var expected = new JsonObject
			{
				["error"] = refused.GetType().Name,
				["key"] = (refused as RrkOptionException)?.Key,
				["message"] = refused.Message,
			};
			if (expected.ToJsonString() != actual.ToJsonString())
				differences.Add($"{name}: C# refuses it with {expected.ToJsonString()}, and the target gives {Short(line)}");
			return differences;
		}

		if (actual["error"] is not null)
			return [$"{name}: C# lays it out, and the target gives {line}"];
		Compare($"{name}: node '{graph.Id}'", graph, actual, differences);
		return differences;
	}

	private static void Compare(string at, ElkNode expected, JsonObject actual, List<string> differences)
	{
		Box(at, expected.X, expected.Y, expected.Width, expected.Height, actual, differences);
		var labels = Items(actual, "labels").ToList();
		if (labels.Count != expected.Labels.Count)
			differences.Add($"{at}: {expected.Labels.Count} labels in C# and {labels.Count}");
		for (var i = 0; i < Math.Min(labels.Count, expected.Labels.Count); i++)
		{
			var label = expected.Labels[i];
			Box($"{at} label {i}", label.X, label.Y, label.Width, label.Height, labels[i], differences);
		}

		var children = Items(actual, "children").ToList();
		if (children.Count != expected.Children.Count)
			differences.Add($"{at}: {expected.Children.Count} children in C# and {children.Count}");
		for (var i = 0; i < Math.Min(children.Count, expected.Children.Count); i++)
			Compare($"{at} > '{expected.Children[i].Id}'", expected.Children[i], children[i], differences);

		var edges = Items(actual, "edges").ToList();
		if (edges.Count != expected.Edges.Count)
			differences.Add($"{at}: {expected.Edges.Count} edges in C# and {edges.Count}");
		for (var i = 0; i < Math.Min(edges.Count, expected.Edges.Count); i++)
			CompareEdge($"{at} edge '{expected.Edges[i].Id}'", expected.Edges[i], edges[i], differences);
	}

	private static void CompareEdge(string at, ElkEdge expected, JsonObject actual, List<string> differences)
	{
		var container = actual["container"]?.GetValue<string>();
		if (container != expected.Container)
			differences.Add($"{at}: container {expected.Container} in C# and {container}");
		var sections = Items(actual, "sections").ToList();
		if (sections.Count != expected.Sections.Count)
			differences.Add($"{at}: {expected.Sections.Count} sections in C# and {sections.Count}");
		for (var i = 0; i < Math.Min(sections.Count, expected.Sections.Count); i++)
		{
			var section = expected.Sections[i];
			var given = sections[i];
			foreach (var (field, value) in new[] { ("id", section.Id), ("incomingShape", section.IncomingShape), ("outgoingShape", section.OutgoingShape) })
			{
				if (given[field]?.GetValue<string>() != value)
					differences.Add($"{at}: section {field} {value} in C# and {given[field]?.ToJsonString()}");
			}

			Point($"{at} start", section.StartPoint, given["startPoint"], differences);
			Point($"{at} end", section.EndPoint, given["endPoint"], differences);
			var bends = given["bendPoints"]?.AsArray() ?? [];
			if (bends.Count != section.BendPoints.Count)
				differences.Add($"{at}: {section.BendPoints.Count} bend points in C# and {bends.Count}");
			for (var b = 0; b < Math.Min(bends.Count, section.BendPoints.Count); b++)
				Point($"{at} bend {b}", section.BendPoints[b], bends[b], differences);
		}

		var labels = Items(actual, "labels").ToList();
		if (labels.Count != expected.Labels.Count)
			differences.Add($"{at}: {expected.Labels.Count} labels in C# and {labels.Count}");
		for (var i = 0; i < Math.Min(labels.Count, expected.Labels.Count); i++)
		{
			var label = expected.Labels[i];
			Box($"{at} label {i}", label.X, label.Y, label.Width, label.Height, labels[i], differences);
		}
	}

	private static void Box(string at, double x, double y, double width, double height, JsonObject actual, List<string> differences)
	{
		Same($"{at} x", x, actual["x"], differences);
		Same($"{at} y", y, actual["y"], differences);
		Same($"{at} width", width, actual["width"], differences);
		Same($"{at} height", height, actual["height"], differences);
	}

	private static void Point(string at, ElkPoint expected, JsonNode? actual, List<string> differences)
	{
		Same($"{at} x", expected.X, actual?["x"], differences);
		Same($"{at} y", expected.Y, actual?["y"], differences);
	}

	private static void Same(string at, double expected, JsonNode? actual, List<string> differences)
	{
		if (actual is not JsonValue value || !value.TryGetValue<double>(out var number) || number != expected)
			differences.Add($"{at}: {expected.ToString("R", CultureInfo.InvariantCulture)} in C# and {actual?.ToJsonString() ?? "nothing"}");
	}

	/// <summary>A graph of two nodes and an edge between them, with more options on the root and more fields on the edge.</summary>
	private static string Flat(string options, string edge = "")
	{
		var rootOptions = "\"elk.layered.cycleBreaking.strategy\":\"DEPTH_FIRST\"" + (options.Length > 0 ? "," + options : "");
		var edgeFields = edge.Length > 0 ? "," + edge : "";
		return $$"""{"id":"root","layoutOptions":{{{rootOptions}}},"children":[{"id":"a","width":10,"height":10},{"id":"b","width":10,"height":10}],"edges":[{"id":"e","sources":["a"],"targets":["b"]{{edgeFields}}}]}""";
	}

	/// <summary>
	/// The input graph of each call of a recording, as <c>corpus/README.md</c> gives its lines: each node under its parent
	/// in line order, each edge in the <c>edges</c> of the node that holds it, each label in index order, and each
	/// owner's <c>layoutOptions</c>. A size the recording leaves out is left out.
	/// </summary>
	private static List<JsonObject> Calls(string[] lines)
	{
		var calls = new List<JsonObject>();
		var at = 0;
		while (at < lines.Length)
		{
			if (!lines[at].StartsWith("layout\t", StringComparison.Ordinal))
			{
				at++;
				continue;
			}

			var input = new List<string[]>();
			for (at++; at < lines.Length && lines[at] != "result"; at++)
				input.Add(lines[at].Split('\t'));
			calls.Add(Graph(input));
		}

		return calls;
	}

	private static JsonObject Graph(List<string[]> lines)
	{
		var nodes = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
		var edges = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
		JsonObject? root = null;
		foreach (var fields in lines.Where(fields => fields[0] == "node"))
		{
			var node = new JsonObject { ["id"] = Unescape(fields[1]) };
			if (Field(fields, 3) is { Length: > 0 } width)
				node["width"] = double.Parse(width, CultureInfo.InvariantCulture);
			if (Field(fields, 4) is { Length: > 0 } height)
				node["height"] = double.Parse(height, CultureInfo.InvariantCulture);
			if (Field(fields, 2) is { Length: > 0 } parent)
				ArrayOf(nodes[Unescape(parent)], "children").Add(node);
			else
				root = node;
			nodes[Unescape(fields[1])] = node;
		}

		foreach (var fields in lines.Where(fields => fields[0] == "edge"))
		{
			var edge = new JsonObject
			{
				["id"] = Unescape(fields[1]),
				["sources"] = new JsonArray([.. IdList(Field(fields, 3)).Select(id => (JsonNode)id!)]),
				["targets"] = new JsonArray([.. IdList(Field(fields, 4)).Select(id => (JsonNode)id!)]),
			};
			ArrayOf(nodes[Unescape(fields[2])], "edges").Add(edge);
			edges[Unescape(fields[1])] = edge;
		}

		foreach (var fields in lines.Where(fields => fields[0] == "label").OrderBy(fields => int.Parse(fields[3], CultureInfo.InvariantCulture)))
		{
			var label = new JsonObject { ["text"] = Unescape(Field(fields, 4)) };
			if (Field(fields, 5) is { Length: > 0 } width)
				label["width"] = double.Parse(width, CultureInfo.InvariantCulture);
			if (Field(fields, 6) is { Length: > 0 } height)
				label["height"] = double.Parse(height, CultureInfo.InvariantCulture);
			ArrayOf(fields[1] == "node" ? nodes[Unescape(fields[2])] : edges[Unescape(fields[2])], "labels").Add(label);
		}

		foreach (var fields in lines.Where(fields => fields[0] == "option"))
		{
			var owner = fields[1] is "node" or "node-label" ? nodes[Unescape(fields[2])] : edges[Unescape(fields[2])];
			if (fields[1].EndsWith("-label", StringComparison.Ordinal))
				owner = owner["labels"]![int.Parse(fields[3], CultureInfo.InvariantCulture)]!.AsObject();
			if (owner["layoutOptions"] is not JsonObject options)
				owner["layoutOptions"] = options = [];
			options[Unescape(fields[4])] = Unescape(Field(fields, 5));
		}

		return root ?? throw new FormatException("The call has no root node.");
	}

	private static string Field(string[] fields, int index) => index < fields.Length ? fields[index] : "";

	private static JsonArray ArrayOf(JsonObject owner, string name)
	{
		if (owner[name] is not JsonArray items)
			owner[name] = items = [];
		return items;
	}

	private static IEnumerable<string> IdList(string field) =>
		field.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(id => Unescape(id.Replace("\\s", " ", StringComparison.Ordinal)));

	private static string Unescape(string text)
	{
		if (!text.Contains('\\', StringComparison.Ordinal))
			return text;
		var unescaped = new StringBuilder(text.Length);
		for (var i = 0; i < text.Length; i++)
		{
			if (text[i] != '\\' || i + 1 == text.Length)
			{
				unescaped.Append(text[i]);
				continue;
			}

			i++;
			unescaped.Append(text[i] switch
			{
				't' => '\t',
				'n' => '\n',
				'r' => '\r',
				_ => text[i],
			});
		}

		return unescaped.ToString();
	}

	private static ElkLabel Label(JsonObject json)
	{
		var label = new ElkLabel { Text = json["text"] is { } text ? Text(text) : "", Width = Number(json["width"]), Height = Number(json["height"]) };
		Options(json, label.LayoutOptions);
		return label;
	}

	private static void Options(JsonObject json, Dictionary<string, string> into)
	{
		if (json["layoutOptions"] is not JsonObject options)
			return;
		foreach (var (key, value) in options)
		{
			if (value is not null)
				into[key] = Text(value);
		}
	}

	private static IEnumerable<JsonObject> Items(JsonObject json, string name) =>
		json[name] is JsonArray items ? items.Select(item => item!.AsObject()) : [];

	private static IEnumerable<string> Ids(JsonNode? ids) => ids is JsonArray items ? items.Select(Text) : [];

	private static string Text(JsonNode? value) =>
		value is JsonValue json && json.TryGetValue<string>(out var text) ? text : value?.ToJsonString() ?? "";

	private static double Number(JsonNode? value) => value is null ? 0 : value.GetValue<double>();

	private static string Short(string line) => line.Length > 300 ? line[..300] + "..." : line;
}
