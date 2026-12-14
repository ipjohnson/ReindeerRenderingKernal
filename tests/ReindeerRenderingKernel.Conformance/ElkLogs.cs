using System.Globalization;

namespace ReindeerRenderingKernel.Conformance;

/// <summary>ELK's progress log on one recorded ELK call, as SplashTheMusical's <c>mise run elk-logs</c> writes it.</summary>
/// <param name="Case">The corpus case, such as <c>flowchart/docs-flowchart-007</c>.</param>
/// <param name="Number">The call's number in the case's <c>.elk.txt</c> file.</param>
/// <param name="Tasks">Every task of the log in ELK's order, depth first.</param>
/// <param name="Fixed">The size of each layout BKNodePlacer computes alone on the root graph, in ELK's order.</param>
internal sealed record ElkLog(string Case, int Number, IReadOnlyList<ElkLogTask> Tasks, IReadOnlyList<ElkLogSize> Fixed);

/// <param name="Depth">0 for <c>Recursive Graph Layout</c>, and one more for each task under it.</param>
/// <param name="Modules">The classes a separate run logs, by slot.</param>
/// <param name="Sorted">The graph's layers after <c>SortByInputModelProcessor</c>, for its task.</param>
/// <param name="Placement">What <c>BKNodePlacer</c> logs, for its task.</param>
internal sealed record ElkLogTask(int Depth, string Name, IReadOnlyList<string> Modules, ElkLogSorted? Sorted, ElkLogPlacement? Placement);

/// <summary>A node of ELK's log: a node of the input by its id, or a dummy by its type and its index in its layer.</summary>
/// <param name="DummyType">The dummy's type as ELK writes it, such as <c>long_edge</c>, or null for a node of the input.</param>
internal sealed record ElkLogNode(string? Id, string? DummyType, int Index)
{
	public override string ToString() => Id ?? $"({DummyType}){Index}";
}

/// <summary>A port of a node's port list, with the port at the other end of its one edge.</summary>
/// <param name="Port">The port's index in the list when ELK logged it, or its id.</param>
/// <param name="Arrow"><c>&gt;&gt;</c> for an outgoing edge, <c>&lt;&lt;</c> for an incoming one, or null for a port without exactly one edge.</param>
internal sealed record ElkLogPort(string Port, string? Arrow, string? OtherPort, ElkLogNode? OtherNode);

internal sealed record ElkLogPorts(ElkLogNode Node, IReadOnlyList<ElkLogPort> Ports);

/// <param name="Graph">The id of the node whose children the graph holds.</param>
/// <param name="Ports">Each node's port list, logged as each layer is sorted, so a dummy of a later layer has its index before the sort.</param>
internal sealed record ElkLogSorted(string Graph, IReadOnlyList<IReadOnlyList<ElkLogNode>> Layers, IReadOnlyList<ElkLogPorts> Ports);

internal sealed record ElkLogSize(string Alignment, double Size);

/// <param name="Sizes">The size of each of the four layouts ELK computes, in its order: RIGHTDOWN, RIGHTUP, LEFTDOWN, LEFTUP.</param>
/// <param name="Feasible">Each layout whose order ELK checked, and whether it kept the order.</param>
/// <param name="Order">
/// The nodes BKNodePlacer places when it chooses the balanced layout, by layer when <paramref name="IsSplit"/>, and
/// otherwise as one list in layer order. A graph that <c>SortByInputModelProcessor</c> does not sort has no layer of
/// its nodes in the log.
/// </param>
/// <param name="Blocks">The blocks of the chosen layout when it is not the balanced one, each with its root, in ELK's order.</param>
internal sealed record ElkLogPlacement(
	string Graph,
	IReadOnlyList<ElkLogSize> Sizes,
	IReadOnlyList<(string Alignment, bool Feasible)> Feasible,
	string Chosen,
	IReadOnlyList<IReadOnlyList<ElkLogNode>> Order,
	bool IsSplit,
	IReadOnlyList<(ElkLogNode Root, IReadOnlyList<ElkLogNode> Nodes)> Blocks);

/// <summary>Reads the files of <c>Fixtures/elk-logs</c>. <c>Fixtures/README.md</c> describes the format.</summary>
internal static class ElkLogs
{
	public static string Folder => Path.Combine(CorpusCheck.RepositoryRoot, "tests", "ReindeerRenderingKernel.Conformance", "Fixtures", "elk-logs");

	/// <summary>The logs of every type's file, in file order.</summary>
	public static IEnumerable<ElkLog> All() =>
		Directory.EnumerateFiles(Folder, "*.txt").Order(StringComparer.Ordinal).SelectMany(Read);

	public static List<ElkLog> Read(string path) => Parse(File.ReadLines(path), path);

	/// <summary>The logs of a file's lines. <paramref name="name"/> names the file in a <see cref="FormatException"/>.</summary>
	public static List<ElkLog> Parse(IEnumerable<string> lines, string name)
	{
		var logs = new List<ElkLog>();
		string? currentCase = null;
		Builder? call = null;
		foreach (var line in lines)
		{
			if (line.Length == 0 || line[0] == '#')
			{
				continue;
			}

			var fields = line.Split('\t');
			switch (fields[0])
			{
				case "case":
					Close();
					currentCase = RecordFields.Field(fields, 1);
					break;
				case "layout":
					Close();
					call = new Builder(
						currentCase ?? throw new FormatException($"{name}: a layout line comes before the first case line."),
						Integer(fields, 1));
					break;
				default:
					if (call is null)
					{
						throw new FormatException($"{name}: a '{fields[0]}' line comes before the first layout line.");
					}

					call.Add(fields, name);
					break;
			}
		}

		Close();
		return logs;

		void Close()
		{
			if (call is not null)
			{
				logs.Add(call.Build());
				call = null;
			}
		}
	}

	/// <summary>The nodes of a field: each an escaped id, or a dummy written <c>(type)index</c>.</summary>
	public static List<ElkLogNode> Nodes(string field) =>
		[.. field.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Node)];

	private static ElkLogNode Node(string text)
	{
		if (text[0] != '(')
		{
			return new ElkLogNode(RecordFields.Unescape(text), null, 0);
		}

		var close = text.IndexOf(')', StringComparison.Ordinal);
		return new ElkLogNode(null, text[1..close], int.Parse(text[(close + 1)..], CultureInfo.InvariantCulture));
	}

	private static ElkLogPort Port(string field)
	{
		var parts = field.Split(' ');
		return parts.Length switch
		{
			1 => new ElkLogPort(RecordFields.Unescape(parts[0]), null, null, null),
			4 => new ElkLogPort(RecordFields.Unescape(parts[0]), parts[1], RecordFields.Unescape(parts[2]), Node(parts[3])),
			_ => throw new FormatException($"'{field}' is not a port."),
		};
	}

	private static int Integer(string[] fields, int index) => int.Parse(RecordFields.Field(fields, index), CultureInfo.InvariantCulture);

	private static double Number(string[] fields, int index) =>
		RecordFields.Number(fields, index) ?? throw new FormatException($"Field {index} of a '{fields[0]}' line is empty.");

	private sealed class TaskBuilder(int depth, string name)
	{
		public List<string> Modules { get; } = [];

		public string? SortedGraph { get; set; }

		public List<IReadOnlyList<ElkLogNode>> SortedLayers { get; } = [];

		public List<ElkLogPorts> SortedPorts { get; } = [];

		public string? Graph { get; set; }

		public List<ElkLogSize> Sizes { get; } = [];

		public List<(string, bool)> Feasible { get; } = [];

		public string? Chosen { get; set; }

		public List<IReadOnlyList<ElkLogNode>> Order { get; } = [];

		public bool IsSplit { get; set; }

		public List<(ElkLogNode, IReadOnlyList<ElkLogNode>)> Blocks { get; } = [];

		public ElkLogTask Build() => new(
			depth,
			name,
			Modules,
			SortedGraph is null ? null : new ElkLogSorted(SortedGraph, SortedLayers, SortedPorts),
			Graph is null ? null : new ElkLogPlacement(Graph, Sizes, Feasible, Chosen ?? throw new FormatException($"'{name}' has no bk-chosen line."), Order, IsSplit, Blocks));
	}

	private sealed class Builder(string name, int number)
	{
		private readonly List<TaskBuilder> _tasks = [];
		private readonly List<ElkLogSize> _fixed = [];

		public void Add(string[] fields, string file)
		{
			if (fields[0] == "task")
			{
				_tasks.Add(new TaskBuilder(Integer(fields, 1), RecordFields.Field(fields, 2)));
				return;
			}

			if (fields[0] == "bk-fixed")
			{
				_fixed.Add(new ElkLogSize(RecordFields.Field(fields, 2), Number(fields, 3)));
				return;
			}

			var task = _tasks.Count > 0 ? _tasks[^1] : throw new FormatException($"{file}: a '{fields[0]}' line of {name} comes before its task line.");
			switch (fields[0])
			{
				case "module":
					if (Integer(fields, 1) != task.Modules.Count)
					{
						throw new FormatException($"{file}: module {fields[1]} of {name} is not the next slot.");
					}

					task.Modules.Add(RecordFields.Field(fields, 2));
					break;
				case "sorted-ports":
					task.SortedGraph = RecordFields.Field(fields, 1);
					task.SortedPorts.Add(new ElkLogPorts(Node(fields[2]), [.. fields.Skip(3).Select(Port)]));
					break;
				case "sorted":
					task.SortedGraph = RecordFields.Field(fields, 1);
					if (Integer(fields, 2) != task.SortedLayers.Count)
					{
						throw new FormatException($"{file}: sorted layer {fields[2]} of {name} is not the next layer.");
					}

					task.SortedLayers.Add(Nodes(fields.ElementAtOrDefault(3) ?? ""));
					break;
				case "bk-size":
					task.Graph = RecordFields.Field(fields, 1);
					task.Sizes.Add(new ElkLogSize(RecordFields.Field(fields, 2), Number(fields, 3)));
					break;
				case "bk-feasible":
					task.Feasible.Add((RecordFields.Field(fields, 2), RecordFields.Field(fields, 3) == "true"));
					break;
				case "bk-chosen":
					task.Chosen = RecordFields.Field(fields, 2);
					break;
				case "bk-order":
					task.Graph = RecordFields.Field(fields, 1);
					task.IsSplit = RecordFields.Text(fields, 2) is not null;
					if (task.IsSplit && Integer(fields, 2) != task.Order.Count)
					{
						throw new FormatException($"{file}: bk-order layer {fields[2]} of {name} is not the next layer.");
					}

					task.Order.Add(Nodes(fields.ElementAtOrDefault(3) ?? ""));
					break;
				case "bk-block":
					task.Graph = RecordFields.Field(fields, 1);
					task.Blocks.Add((Node(fields[2]), Nodes(fields.ElementAtOrDefault(3) ?? "")));
					break;
				default:
					throw new FormatException($"{file}: unknown line '{fields[0]}' in {name}.");
			}
		}

		public ElkLog Build() => new(name, number, [.. _tasks.Select(t => t.Build())], _fixed);
	}
}
