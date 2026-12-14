
namespace ReindeerRenderingKernel.Conformance;

/// <summary>
/// One recorded ELK call for the new engine: its graph as mermaid.js gave it to elkjs, filled into
/// <see cref="RrkGraph"/> by the reader of <see cref="RrkLayout"/>, its recorded layout, and its runs.
/// </summary>
internal sealed class RrkCall
{
	public readonly ElkRecord Record;

	/// <summary>
	/// The call's graph. A node whose algorithm RRK does not have, <c>elk.rectpacking</c>, has its algorithm's options
	/// left out, so that the reader takes it, and <see cref="Fill"/> marks it as laid out by another algorithm.
	/// </summary>
	public readonly ElkNode Root;

	public readonly LayeredLayout Recorded;
	public readonly RrkBuffers Buffers = new();
	private readonly HashSet<string> _otherAlgorithm;

	/// <summary>The root's <c>randomSeed</c>, as <c>elk-probe.mjs --option randomSeed=N</c> sets it.</summary>
	public int RandomSeed = RrkGraph.DefaultRandomSeed;

	/// <param name="recorded">The layout to hold the call to in place of its recording, for a test that moves a recorded number.</param>
	public RrkCall(ElkRecord record, LayeredLayout? recorded = null)
	{
		Record = record;
		Root = ElkGraphs.From(record.Input);
		Recorded = recorded ?? ElkDrawing.Result(record);
		_otherAlgorithm = [.. record.Input.Options
			.Where(o => o.OwnerKind == "node" && !o.IsProperty && o.Key == "elk.algorithm" && o.Value is not "elk.layered" and not "elk.box")
			.Select(o => o.Owner)];
		var pending = new Stack<ElkNode>([Root]);
		while (pending.TryPop(out var node))
		{
			if (_otherAlgorithm.Contains(node.Id))
			{
				foreach (var key in node.LayoutOptions.Keys.Where(IsOtherAlgorithmKey).ToList())
					node.LayoutOptions.Remove(key);
			}

			foreach (var child in node.Children)
				pending.Push(child);
		}
	}

	public RrkScratch Scratch => Buffers.Scratch;

	/// <summary>The graph's nodes at their ids in <see cref="RrkGraph"/>, once <see cref="Fill"/> has run.</summary>
	public List<ElkNode> Nodes => Buffers.Nodes;

	/// <summary>The graph's edges, every one of the root's, at their ids in <see cref="RrkGraph"/>.</summary>
	public List<ElkEdge> Edges => Root.Edges;

	/// <summary>Whether every run of the call is ELK Layered's or <c>elk.box</c>, which the new engine lays out without the recording.</summary>
	public bool NeedsNoRecording => _otherAlgorithm.Count == 0;

	/// <summary>Every recorded call a layered layout can take, third-party cases included, with its case.</summary>
	public static IEnumerable<(string Name, ElkRecord Record)> Records()
	{
		foreach (var file in ElkRecords.Files(CorpusCheck.CorpusRoot, thirdParty: true))
		{
			var name = file[..^".elk.txt".Length];
			foreach (var record in ElkRecords.ReadLayered(Path.Combine(CorpusCheck.CorpusRoot, file)))
				yield return (name, record);
		}
	}

	/// <summary>Fills the graph from the input, with the nodes that ask for another algorithm than ELK Layered marked so.</summary>
	public RrkGraph Fill()
	{
		ElkGraphReader.Fill(Buffers.Builder, Root, Buffers);
		var graph = Scratch.Graph;
		graph.SetRandomSeed(0, RandomSeed);
		for (var node = 0; node < Nodes.Count; node++)
		{
			if (_otherAlgorithm.Contains(Nodes[node].Id))
				graph.SetLayered(node, false);
		}

		return graph;
	}

	/// <summary>
	/// Fills the graph and lays out its runs in ELK's order: each run of ELK Layered is imported and exported, with
	/// every node, route and label set from the recording when <paramref name="setFromRecording"/>, a run of
	/// <c>elk.box</c> is laid out by <see cref="BoxLayoutProvider"/>, and a run of another algorithm takes its result from
	/// the recording. <paramref name="imported"/> sees each run's root and
	/// top-level graph after the import, and <paramref name="laidOut"/> after the model is set. Returns the bytes the
	/// imports and exports allocated.
	/// </summary>
	public long Run(bool setFromRecording, Action<int, int>? imported = null, Action<int, int>? laidOut = null)
	{
		var graph = Fill();
		var allocated = 0L;
		var runs = graph.LayoutRuns();
		for (var i = 0; i < runs; i++)
		{
			var run = graph.Run(i);
			if (!graph.IsLayered(run))
			{
				LayOutOther(run);
				continue;
			}

			var model = Scratch.Model;
			var before = GC.GetAllocatedBytesForCurrentThread();
			model.Reset();
			var top = Scratch.Importer.ImportGraph(graph, model, run);
			allocated += GC.GetAllocatedBytesForCurrentThread() - before;
			imported?.Invoke(run, top);
			if (setFromRecording)
				SetFromRecording(model);
			laidOut?.Invoke(run, top);
			before = GC.GetAllocatedBytesForCurrentThread();
			Scratch.Transferrer.ApplyLayout(model, graph, top);
			allocated += GC.GetAllocatedBytesForCurrentThread() - before;
		}

		return allocated;
	}

	/// <summary>
	/// Fills the graph and lays out each run of ELK Layered with the new engine's driver, each graph's processors stopped
	/// after <paramref name="stopAfter"/> when it is given, a run of <c>elk.box</c> by <see cref="BoxLayoutProvider"/>, and
	/// a run of another algorithm from the recording.
	/// <paramref name="laidOut"/> sees each layered run's root and top-level graph after it. Returns the bytes the
	/// layouts allocated.
	/// </summary>
	public long Drive(LayoutProcessor? stopAfter, Action<int, int> laidOut)
	{
		var graph = Fill();
		var layered = Scratch.Layered;
		var allocated = 0L;
		var runs = graph.LayoutRuns();
		for (var i = 0; i < runs; i++)
		{
			var run = graph.Run(i);
			if (!graph.IsLayered(run))
			{
				LayOutOther(run);
				continue;
			}

			if (stopAfter is { } processor)
				layered.StopAfter(processor);
			try
			{
				var before = GC.GetAllocatedBytesForCurrentThread();
				var top = LayeredLayoutProvider.Layout(Scratch, run);
				allocated += GC.GetAllocatedBytesForCurrentThread() - before;
				laidOut(run, top);
			}
			finally
			{
				layered.RunToTheEnd();
			}
		}

		return allocated;
	}

	/// <summary>
	/// ELK's result in <see cref="RrkGraph"/>: every node's box relative to its parent, and every edge's container,
	/// section points and label boxes. It leaves <see cref="Root"/> as it is, so that the call fills alike again.
	/// </summary>
	public LayeredLayout Export()
	{
		var graph = Scratch.Graph;
		var boxes = new Dictionary<string, LayeredBox>(Nodes.Count, StringComparer.Ordinal);
		for (var node = 0; node < Nodes.Count; node++)
			boxes.TryAdd(Nodes[node].Id, new LayeredBox(graph.X[node], graph.Y[node], graph.Width[node], graph.Height[node]));

		var routes = new Dictionary<string, LayeredRoute>(Edges.Count, StringComparer.Ordinal);
		for (var edge = 0; edge < Edges.Count; edge++)
		{
			var points = new LayeredPoint[Math.Max(graph.SectionPointCount(edge), 0)];
			for (var i = 0; i < points.Length; i++)
				points[i] = new LayeredPoint(graph.PointX[graph.SectionStart(edge) + i], graph.PointY[graph.SectionStart(edge) + i]);
			var labels = new LayeredBox[graph.EdgeLabelCount(edge)];
			for (var i = 0; i < labels.Length; i++)
			{
				var label = graph.EdgeFirstLabel(edge) + i;
				labels[i] = new LayeredBox(graph.LabelX[label], graph.LabelY[label], graph.LabelWidth[label], graph.LabelHeight[label]);
			}

			var container = graph.Container(edge);
			routes.Add(Edges[edge].Id, new LayeredRoute(container < 0 ? "" : Nodes[container].Id, points, labels));
		}

		return new LayeredLayout(boxes, routes);
	}

	/// <summary>Whether the key is <c>elk.algorithm</c> or an option of an algorithm RRK does not have.</summary>
	private static bool IsOtherAlgorithmKey(string key) =>
		key is "elk.algorithm" or "elk.aspectRatio" or "elk.contentAlignment" or "elk.expandNodes" || key.StartsWith("elk.rectpacking.", StringComparison.Ordinal);

	/// <summary>A run of another algorithm than ELK Layered: <c>elk.box</c> with the new engine, and the others from the recording.</summary>
	public void LayOutOther(int run)
	{
		if (Scratch.Graph.IsBox(run))
			Scratch.Box.Layout(run);
		else
			CopyRun(run);
	}

	/// <summary>The result of a run of <c>elk.rectpacking</c>, which the new engine does not lay out, from the recording.</summary>
	private void CopyRun(int run)
	{
		var graph = Scratch.Graph;
		SetBox(run, Recorded.Nodes[Nodes[run].Id], position: false);
		for (var child = graph.FirstChild(run); child >= 0; child = graph.NextSibling(child))
			SetBox(child, Recorded.Nodes[Nodes[child].Id], position: true);
	}

	private void SetBox(int node, LayeredBox box, bool position)
	{
		var graph = Scratch.Graph;
		if (position)
		{
			graph.X[node] = box.X;
			graph.Y[node] = box.Y;
		}

		graph.Width[node] = box.Width;
		graph.Height[node] = box.Height;
	}

	/// <summary>
	/// Sets the run's model to the recording: each graph's size from its node's box, each node's position and, where the
	/// export writes it, its size, each edge's bend points and its ports' positions, with anchors of 0 as ELK's ports of no
	/// size have, and each label's box, each solved so that the export's own arithmetic gives the recorded number.
	/// </summary>
	private void SetFromRecording(RrkModel model)
	{
		var graph = Scratch.Graph;
		var transferrer = Scratch.Transferrer;
		for (var g = 0; g < model.GraphCount; g++)
		{
			var box = Recorded.Nodes[Nodes[model.GraphOrigin(g)].Id];
			var (left, right) = (model.GraphPadding[g * 4 + RrkModel.Left], model.GraphPadding[g * 4 + RrkModel.Right]);
			var (top, bottom) = (model.GraphPadding[g * 4 + RrkModel.Top], model.GraphPadding[g * 4 + RrkModel.Bottom]);
			model.GraphWidth[g] = Solve(w => { model.GraphWidth[g] = w; return model.ActualWidth(g); }, box.Width, box.Width - left - right);
			model.GraphHeight[g] = Solve(h => { model.GraphHeight[g] = h; return model.ActualHeight(g); }, box.Height, box.Height - top - bottom);
		}

		for (var node = 0; node < model.NodeCount; node++)
		{
			var origin = model.NodeOrigin(node);
			if (origin < 0)
				continue;
			var box = Recorded.Nodes[Nodes[origin].Id];
			var g = model.NodeGraph(node);
			var (offsetX, offsetY) = (ElkGraphLayoutTransferrer.OffsetX(model, g), ElkGraphLayoutTransferrer.OffsetY(model, g));
			model.NodeX[node] = Solve(x => x + offsetX, box.X, box.X - offsetX);
			model.NodeY[node] = Solve(y => y + offsetY, box.Y, box.Y - offsetY);
			if (graph.HasSizeConstraints(origin) || model.NestedGraph(node) >= 0)
			{
				model.NodeWidth[node] = box.Width;
				model.NodeHeight[node] = box.Height;
			}
		}

		for (var edge = 0; edge < model.EdgeCount; edge++)
		{
			var origin = model.EdgeOrigin(edge);
			if (origin < 0 || !Recorded.Edges.TryGetValue(Edges[origin].Id, out var route) || route.Points.Count < 2)
				continue;
			var (edgeX, edgeY) = (transferrer.EdgeOffsetX(model, edge), transferrer.EdgeOffsetY(model, edge));
			var collecting = ElkGraphLayoutTransferrer.CollectingGraph(model, edge);
			var (offsetX, offsetY) = (ElkGraphLayoutTransferrer.OffsetX(model, collecting), ElkGraphLayoutTransferrer.OffsetY(model, collecting));
			var points = route.Points;
			for (var i = 1; i < points.Count - 1; i++)
			{
				var point = points[i];
				var bend = model.AddPoint(Solve(x => x + edgeX, point.X, point.X - edgeX), Solve(y => y + edgeY, point.Y, point.Y - edgeY));
				model.Lists.Add(model.BendPoints(edge), bend);
			}

			var (source, target) = (model.Source(edge), model.Target(edge));
			var (start, end) = (points[0], points[^1]);
			model.PortAnchorX[source] = 0;
			model.PortAnchorY[source] = 0;
			model.PortAnchorX[target] = 0;
			model.PortAnchorY[target] = 0;
			SolveEnd(model, source, p => { model.PortX[source] = p; return ElkGraphLayoutTransferrer.SourcePointX(model, edge, offsetX) + edgeX; },
				a => { model.PortAnchorX[source] = a; return ElkGraphLayoutTransferrer.SourcePointX(model, edge, offsetX) + edgeX; }, start.X);
			SolveEnd(model, source, p => { model.PortY[source] = p; return ElkGraphLayoutTransferrer.SourcePointY(model, edge, offsetY) + edgeY; },
				a => { model.PortAnchorY[source] = a; return ElkGraphLayoutTransferrer.SourcePointY(model, edge, offsetY) + edgeY; }, start.Y);
			SolveEnd(model, target, p => { model.PortX[target] = p; return ElkGraphLayoutTransferrer.TargetPointX(model, edge) + edgeX; },
				a => { model.PortAnchorX[target] = a; return ElkGraphLayoutTransferrer.TargetPointX(model, edge) + edgeX; }, end.X);
			SolveEnd(model, target, p => { model.PortY[target] = p; return ElkGraphLayoutTransferrer.TargetPointY(model, edge) + edgeY; },
				a => { model.PortAnchorY[target] = a; return ElkGraphLayoutTransferrer.TargetPointY(model, edge) + edgeY; }, end.Y);

			var labels = model.EdgeLabels(edge);
			for (var i = 0; i < model.Lists.Count(labels); i++)
			{
				var label = model.Lists.Get(labels, i);
				var box = route.Labels[model.LabelOrigin(label) - graph.EdgeFirstLabel(origin)];
				model.LabelX[label] = Solve(x => x + edgeX, box.X, box.X - edgeX);
				model.LabelY[label] = Solve(y => y + edgeY, box.Y, box.Y - edgeY);
				model.LabelWidth[label] = box.Width;
				model.LabelHeight[label] = box.Height;
			}
		}
	}

	/// <summary>
	/// Sets the port's coordinate so that <paramref name="atPort"/>, which rises with it, gives <paramref name="target"/>.
	/// Where no coordinate does, because the node's position is fixed and the sum skips the number, the anchor makes up the
	/// rest and is marked as supplied, so <see cref="RrkModel.SetSide"/> keeps it as ELK keeps such an anchor.
	/// </summary>
	private static void SolveEnd(RrkModel model, int port, Func<double, double> atPort, Func<double, double> atAnchor, double target)
	{
		var position = Solve(atPort, target, target - atPort(0));
		atPort(position);
		if (atAnchor(0) == target)
			return;
		var anchor = Solve(atAnchor, target, target - atAnchor(0));
		atAnchor(anchor);
		model.SetExplicitlySuppliedPortAnchor(port, true);
	}

	/// <summary>
	/// The double <c>x</c> near <paramref name="guess"/> for which <paramref name="f"/>, which does not decrease, gives
	/// <paramref name="target"/>, found a step of one unit in the last place at a time. When there is none, the guess,
	/// so that the export shows the difference.
	/// </summary>
	public static double Solve(Func<double, double> f, double target, double guess)
	{
		var x = guess;
		for (var step = 0; step < 64; step++)
		{
			var y = f(x);
			if (y == target)
				return x;
			x = y < target ? Math.BitIncrement(x) : Math.BitDecrement(x);
		}

		f(guess);
		return guess;
	}
}
