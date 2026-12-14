namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// One recorded ELK call with what the cycle breaking measure holds still: ELK's layers, read as
/// <see cref="ElkLayoutComparer"/> reads them, and ELK's orientation of each edge.
/// </summary>
internal sealed class ElkStageCase
{
	public ElkStageCase(ElkRecord record)
	{
		Record = record;
		Graph = new ElkInputGraph(record.Input);
		Elk = ElkLayoutComparer.ElkLayout(record, Graph);
		var layers = ElkLayoutComparer.Layers(Graph, Elk);
		var layerOf = new Dictionary<string, int>(StringComparer.Ordinal);
		for (var i = 0; i < layers.Count; i++)
		{
			foreach (var id in layers[i])
			{
				layerOf[id] = i;
			}
		}

		Edges = [.. Graph.Edges.Where(e => e.Source != e.Target && layerOf.ContainsKey(e.Source) && layerOf.ContainsKey(e.Target))];
		ElkReversed = ReadReversed(layerOf);
	}

	public ElkRecord Record { get; }

	public ElkInputGraph Graph { get; }

	/// <summary>ELK's result, with every box and route in the root's coordinates.</summary>
	public CandidateLayout Elk { get; }

	/// <summary>The edges between two leaves of ELK's layers that are not self loops, in input order.</summary>
	public IReadOnlyList<ElkInputEdge> Edges { get; }

	/// <summary>
	/// Whether ELK reversed each edge whose ends are in different layers: its target is in an earlier layer of the graph
	/// laid out on its own that holds both ends.
	/// </summary>
	public IReadOnlyDictionary<string, bool> ElkReversed { get; }

	/// <summary>
	/// Whether ELK reversed each edge of <see cref="Edges"/>, read along the direction of the innermost graph laid out on
	/// its own, the root or a <c>SEPARATE_CHILDREN</c> container, that holds both its ends. In the root's direction that
	/// is the layers of <see cref="Layers"/>. In a container laid out in another direction it is whether the target's box
	/// ends before the source's starts along that direction, so an edge of a container laid out <c>LEFT</c> in a root laid out <c>RIGHT</c> is not
	/// read as reversed.
	/// </summary>
	private Dictionary<string, bool> ReadReversed(Dictionary<string, int> layerOf)
	{
		var options = Record.Input.Options.Where(o => o.OwnerKind == "node" && !o.IsProperty).ToLookup(o => o.Owner, StringComparer.Ordinal);
		string? Option(string node, string key) => options[node].FirstOrDefault(o => o.Key == key)?.Value;
		List<string> Runs(string id)
		{
			var runs = new List<string>();
			while (Graph.Parents.TryGetValue(id, out var parent))
			{
				id = parent;
				if (id == Graph.Root || Option(id, "elk.hierarchyHandling") == "SEPARATE_CHILDREN")
				{
					runs.Add(id);
				}
			}

			return runs;
		}

		var reversed = new Dictionary<string, bool>(StringComparer.Ordinal);
		foreach (var edge in Edges)
		{
			var targetRuns = Runs(edge.Target);
			var run = Runs(edge.Source).First(targetRuns.Contains);
			var direction = run == Graph.Root ? Graph.Direction : Option(run, "elk.direction") ?? Graph.Direction;
			if (direction == Graph.Direction)
			{
				if (layerOf[edge.Source] != layerOf[edge.Target])
				{
					reversed[edge.Id] = layerOf[edge.Target] < layerOf[edge.Source];
				}

				continue;
			}

			(double Start, double End) Along(string id)
			{
				var box = Elk.Boxes[id];
				return direction switch
				{
					"UP" => (-(box.Y + box.Height), -box.Y),
					"RIGHT" => (box.X, box.X + box.Width),
					"LEFT" => (-(box.X + box.Width), -box.X),
					_ => (box.Y, box.Y + box.Height),
				};
			}

			var (source, target) = (Along(edge.Source), Along(edge.Target));
			if (source.End <= target.Start + 0.01)
			{
				reversed[edge.Id] = false;
			}
			else if (target.End <= source.Start + 0.01)
			{
				reversed[edge.Id] = true;
			}
		}

		return reversed;
	}
}

/// <summary>
/// The cycle breaking measure S1 of <c>docs/layered-layout/design.md</c>, section "How a stage is measured": it scores the
/// stage's output alone, with the leaves and the edges between them held at ELK's recorded result through
/// <see cref="ElkStageCase"/>.
/// </summary>
internal static class ElkStageComparer
{
	/// <summary>
	/// S1: whether <paramref name="reversed"/> holds exactly the edges ELK reversed, or null when neither ELK nor the
	/// stage reverses an edge.
	/// </summary>
	public static bool? CycleBreaking(ElkStageCase c, IReadOnlySet<string> reversed) =>
		c.ElkReversed.Values.Any(r => r) || reversed.Count > 0 ? c.ElkReversed.All(p => p.Value == reversed.Contains(p.Key)) : null;
}
