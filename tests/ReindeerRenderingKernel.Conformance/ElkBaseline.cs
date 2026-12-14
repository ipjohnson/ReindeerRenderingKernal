namespace ReindeerRenderingKernel.Conformance;

/// <summary>An engine's score on one corpus case, over every ELK call the case records.</summary>
/// <param name="Case">The case's path in <c>corpus/</c>, without its extension.</param>
/// <param name="ElkLayers">The most layers of any of the case's calls in ELK's layout, read as the comparer reads them.</param>
/// <param name="Error">The message of the first exception the engine threw, or null.</param>
/// <param name="Calls">The case's ELK calls.</param>
/// <param name="SameNumbers">Its calls with "Same numbers", when the score is exact.</param>
internal sealed record CaseScore(string Case, string Type, ElkLayoutScore Score, int ElkLayers, string? Error = null, int Calls = 0, int SameNumbers = 0);

/// <summary>The layered engine's scores against ELK on the recorded calls of the corpus, by case.</summary>
internal static class ElkBaseline
{
	/// <summary>
	/// The layered engine's scores on every case of the corpus with an ELK file, its boxes and bends as "Same numbers",
	/// as <see cref="ElkLayoutComparer.ScoreExact"/> scores them.
	/// </summary>
	/// <param name="thirdParty">Whether the <c>gh-*</c> and <c>ms-*</c> cases count too.</param>
	public static List<CaseScore> RunEngine(string corpus, bool thirdParty) =>
		Run(corpus, thirdParty, (record, graph, elk) => ElkLayoutComparer.ScoreExact(graph, elk, ElkDrawing.Result(record), LayeredEngine.Run(ElkLayeredInput.From(graph.Input))));

	private static List<CaseScore> Run(string corpus, bool thirdParty, Func<ElkRecord, ElkInputGraph, CandidateLayout, ElkLayoutScore> score)
	{
		var scores = new List<CaseScore>();
		foreach (var file in ElkRecords.Files(corpus, thirdParty))
		{
			var name = file[..^".elk.txt".Length];
			var type = file[..file.IndexOf('/', StringComparison.Ordinal)];
			if (ElkRecords.ReadLayered(Path.Combine(corpus, file)) is { Count: > 0 } records)
			{
				scores.Add(Score(name, type, records, score));
			}
		}

		return scores;
	}

	/// <summary>The layered engine on the input <see cref="ElkLayeredInput"/> builds from the graph's recorded input.</summary>
	public static CandidateLayout Engine(ElkInputGraph graph) =>
		ElkLayeredInput.Candidate(graph.Input, LayeredEngine.Run(ElkLayeredInput.From(graph.Input)));

	private static CaseScore Score(string name, string type, IReadOnlyList<ElkRecord> records, Func<ElkRecord, ElkInputGraph, CandidateLayout, ElkLayoutScore> score)
	{
		var exact = false;
		var scores = new List<ElkLayoutScore>();
		var layers = 0;
		string? error = null;
		foreach (var record in records)
		{
			var graph = new ElkInputGraph(record.Input);
			var elk = ElkLayoutComparer.ElkLayout(record, graph);
			layers = Math.Max(layers, ElkLayoutComparer.Layers(graph, elk).Count);
			try
			{
				var one = score(record, graph, elk);
				exact |= one.Exact;
				scores.Add(one);
			}
			catch (Exception exception)
			{
				error ??= $"{exception.GetType().Name}: {exception.Message}";
				scores.Add(ElkLayoutScore.Failed(error));
			}
		}

		return new CaseScore(
			name,
			type,
			new ElkLayoutScore(
				scores.Select(s => s.LayerFailure).FirstOrDefault(f => f is not null),
				scores.Select(s => s.OrderFailure).FirstOrDefault(f => f is not null),
				scores.Select(s => s.BoxFailure).FirstOrDefault(f => f is not null),
				scores.Select(s => s.BendFailure).FirstOrDefault(f => f is not null),
				exact),
			layers,
			error,
			records.Count,
			scores.Count(s => s.SameNumbers));
	}
}
