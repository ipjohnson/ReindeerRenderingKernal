using ReindeerRenderingKernel.Tests.Transpile.Samples;

namespace ReindeerRenderingKernel.Tests.Transpile.Probe;

/// <summary>
/// What the transpiler's tests run in .NET and in each target: every probe gives one <c>int</c>, and a target passes
/// when it gives .NET's. It is the top unit of the tests' three, over the samples and the unit rrk of the engine and
/// Common.
/// </summary>
internal static class TranspileProbe
{
	public const int Count = 43;

	public static int Run(int index) => index switch
	{
		0 => RandomInts(1),
		1 => RandomInts(-7),
		2 => RandomBounded(42),
		3 => RandomDoubles(2026),
		4 => Words(),
		5 => Numbers(5),
		6 => Sorted(9),
		7 => Arrays(3),
		8 => Kinds(),
		9 => Lists(),
		10 => Ports(),
		11 => Delegates(),
		12 => NonFinite(),
		13 => Tables(),
		14 => Bulk(),
		15 => Sorts(),
		16 => JavaMaths(),
		17 => RandomLongs(),
		18 => Model(),
		19 => ImportAndExport(),
		20 => Layering(),
		21 => Driver(),
		22 => PreOrder(),
		23 => Sizes(),
		24 => Cycles(),
		25 => Counters(),
		26 => Alignments(),
		27 => Tracks(),
		28 => Barycenter(),
		29 => Routes(),
		30 => Sweep(),
		31 => LabelsProbe.Run(23),
		32 => EndLabels(),
		33 => SelfLoops(),
		34 => SelfLoopRoutes(),
		35 => Box(),
		36 => Components(),
		37 => HierarchicalPorts(),
		38 => HierarchicalRoutes(),
		39 => NestedSweep(),
		40 => GreedySwitch(),
		41 => BoolAssignments(),
		_ => GreedyCycles(),
	};

	private static int Mix(int sum, int value) => unchecked(sum * 31 + value);

	private static int RandomInts(int seed)
	{
		var random = new JavaRandom(seed);
		var sum = 0;
		for (var i = 0; i < 1000; i++)
			sum = Mix(sum, random.NextInt());
		return sum;
	}

	private static int RandomBounded(int seed)
	{
		var random = new JavaRandom(seed);
		var sum = 0;
		for (var i = 0; i < 1000; i++)
		{
			sum = Mix(sum, random.NextIntBounded(10));
			sum = Mix(sum, random.NextIntBounded(16));
			sum = Mix(sum, random.NextIntBounded(1 + (i * 7919) % 100000));
			sum = Mix(sum, random.NextBoolean() ? 1 : 0);
		}
		return sum;
	}

	private static int RandomDoubles(int seed)
	{
		var random = new JavaRandom(seed);
		var sum = 0;
		for (var i = 0; i < 1000; i++)
		{
			var scaled = random.NextDouble() * 67108864.0;
			var top = Math.Floor(scaled);
			sum = Mix(sum, (int)top);
			sum = Mix(sum, (int)((scaled - top) * 134217728.0));
			sum = Mix(sum, (int)(random.NextFloat() * 16777216.0));
		}
		return sum;
	}

	private static int Words()
	{
		ReadOnlySpan<char> source = "  flowchart TD;  A_1 --> B2 : the label of 42  ";
		var trimmed = SpanText.Trim(source);
		var label = SpanText.After(trimmed, ':');
		ReadOnlySpan<char> expected = "the label of 42";
		var sum = SpanText.SequenceEqual(label, expected) ? 1 : 0;
		var missing = SpanText.After(trimmed, '#');
		sum = Mix(sum, missing.Length);
		sum = Mix(sum, SpanText.IndexOf(trimmed, ';'));
		var reader = new WordReader(trimmed);
		while (reader.MoveNext())
		{
			var word = reader.Current;
			sum = Mix(sum, word.Length);
			sum = Mix(sum, SpanText.Hash(word));
		}
		return sum;
	}

	private static int Numbers(int seed)
	{
		var random = new JavaRandom(seed);
		Span<char> buffer = stackalloc char[11];
		var sum = 0;
		for (var i = 0; i < 500; i++)
		{
			var value = random.NextInt();
			if (i == 0)
				value = -2147483648;
			if (i == 1)
				value = 0;
			var written = SpanText.FormatInt(value, buffer);
			var digits = buffer.Slice(0, written);
			sum = Mix(sum, SpanText.Hash(digits));
			sum = Mix(sum, SpanText.ParseInt(digits) == value ? written : -1);
		}
		return sum;
	}

	private static int Sorted(int seed)
	{
		var random = new JavaRandom(seed);
		Span<int> items = stackalloc int[64];
		Span<int> scratch = stackalloc int[64];
		for (var i = 0; i < items.Length; i++)
			items[i] = i * 37 % 1000;
		SampleSort.Shuffle(items, random);
		SampleSort.Sort(items, scratch, SampleSort.CompareByLastDigit);
		var sum = 0;
		for (var i = 0; i < items.Length; i++)
			sum = Mix(sum, items[i]);
		return sum;
	}

	private static int Arrays(int seed)
	{
		var random = new JavaRandom(seed);
		var values = new double[32];
		for (var i = 0; i < values.Length; i++)
			values[i] = random.NextDouble();
		ReadOnlySpan<double> all = values;
		var total = SpanText.Sum(all);
		var tail = SpanText.Sum(all.Slice(16));
		var root = Math.Sqrt(total - tail);
		return Mix((int)(total * 1000000.0), (int)(root * 1000000.0));
	}

	private static int Kinds()
	{
		var sum = 0;
		for (var i = 0; i < 9; i++)
		{
			var kind = (NodeKind)i;
			sum = Mix(sum, Switches.Weight(kind));
			sum = Mix(sum, (int)Switches.Next(kind));
			sum = Mix(sum, (int)(Switches.Scale(i) * 10.0));
		}

		foreach (var kind in Switches.Kinds)
			sum = Mix(sum, (int)kind + (kind == NodeKind.ExternalPort ? 100 : 0));
		ReadOnlySpan<char> text = "a-e-x;";
		foreach (var c in text)
			sum = Mix(sum, Switches.Classify(c));
		var values = new int[12];
		for (var i = 0; i < values.Length; i++)
			values[i] = i * 7 - 20;
		return Mix(sum, Switches.Tally(values));
	}

	private static int Lists()
	{
		var empty = new IntList();
		var sized = new IntList(0);
		var seed = new int[5];
		for (var i = 0; i < seed.Length; i++)
			seed[i] = i * i;
		var copied = new IntList(seed, 0);
		var counted = new IntList(seed, 3);
		var sum = Mix(empty.Count, sized.Count);
		sum = Mix(sum, copied.Count);
		sum = Mix(sum, counted.Count);
		for (var i = 0; i < 9; i++)
		{
			sized.Add(i * 5 - 3);
			copied.Add(i);
		}

		seed[4] = 99;
		sum = Mix(sum, sized.Sum());
		sum = Mix(sum, copied.Sum());
		sum = Mix(sum, copied.Get(4));
		return Mix(sum, sized.Get(8));
	}

	private static int Ports()
	{
		var table = new PortTable(5, 16, false, 40);
		var sum = Mix(0, table.First is null ? 1 : 0);
		table.Add("north", 12);
		table.Add("south", 7);
		table.Add("east", 22);
		table.Add("west", 31);
		table.Add("north", 3);
		sum = Mix(sum, table.RankOf("north"));
		sum = Mix(sum, table.RankOf("up"));
		sum = Mix(sum, table.CountOther("north"));
		sum = Mix(sum, table.EmptyBuckets());
		var first = table.First;
		sum = Mix(sum, first is not null ? first.Rank : -1);
		sum = Mix(sum, PortTable.SameLabel("a", "a") ? 1 : 0);
		sum = Mix(sum, PortTable.SameLabel(null, "a") ? 1 : 0);
		sum = Mix(sum, PortTable.SameLabel(null, null) ? 1 : 0);
		sum = Mix(sum, PortTable.SameLabel("north", "No" + "rth") ? 1 : 0);
		table.Clear();
		sum = Mix(sum, table.EmptyBuckets());
		return Mix(sum, table.First == null ? 1 : 0);
	}

	private static int Delegates()
	{
		var table = new PortTable(4, 4, true, 50);
		var sum = SortedBy(table.ByRank(), 1);
		sum = Mix(sum, SortedBy(table.Nearest(), 2));
		sum = Mix(sum, SortedBy(table.ByBucket(), 3));
		sum = Mix(sum, SortedBy(table.Remembered(), 4));
		IntComparison byRank = table.CompareRanks;
		return Mix(sum, byRank(3, 8));
	}

	private static int SortedBy(IntComparison comparison, int seed)
	{
		var random = new JavaRandom(seed);
		Span<int> items = stackalloc int[24];
		Span<int> scratch = stackalloc int[24];
		for (var i = 0; i < items.Length; i++)
			items[i] = random.NextIntBounded(100);
		SampleSort.Sort(items, scratch, comparison);
		var sum = 0;
		for (var i = 0; i < items.Length; i++)
			sum = Mix(sum, items[i]);
		return sum;
	}

	private static int NonFinite()
	{
		var values = new double[4];
		values[0] = -2.5;
		values[1] = 7.25;
		values[2] = 0.0;
		values[3] = 3.0;
		ReadOnlySpan<double> all = values;
		var sum = Mix(0, Extremes.Describe(Extremes.Smallest(all)));
		sum = Mix(sum, Extremes.Describe(Extremes.Largest(all)));
		sum = Mix(sum, Extremes.Describe(Extremes.Smallest(all.Slice(0, 0))));
		sum = Mix(sum, Extremes.Describe(Extremes.Largest(all.Slice(4))));
		sum = Mix(sum, Extremes.Describe(Extremes.Missing()));
		sum = Mix(sum, Extremes.Describe(-Extremes.Unbounded));
		sum = Mix(sum, Extremes.Missing() == Extremes.Missing() ? 1 : 0);
		for (var i = 0; i < values.Length; i++)
			sum = Mix(sum, Extremes.Describe(values[i]));
		for (var i = 0; i < 16; i++)
			sum = Mix(sum, Extremes.Stepped(i));
		return Mix(sum, (int)Math.Ceiling(-0.5) + Math.Sign(-0.0));
	}

	private static int Tables()
	{
		var sum = 0;
		for (var i = 0; i < 10; i++)
			sum = Mix(sum, Extremes.PrimeAt(i));
		ReadOnlySpan<char> text = "a;b,c|d";
		foreach (var c in text)
			sum = Mix(sum, Extremes.SeparatorAt(c));
		return sum;
	}

	private static int Bulk()
	{
		var list = new IntList(3);
		for (var i = 0; i < 10; i++)
			list.Add(i * 3 + 1);
		var sum = Mix(list.Count, list.Sum());
		list.ShiftRight(2);
		sum = Mix(sum, list.Sum());
		list.FillRange(1, 3, -4);
		sum = Mix(sum, list.Sum());
		list.ClearFrom(7);
		sum = Mix(sum, list.Sum());
		Span<int> work = stackalloc int[16];
		work.Fill(7);
		work.Slice(3, 4).Clear();
		list.CopyInto(work.Slice(5));
		for (var i = 0; i < work.Length; i++)
			sum = Mix(sum, work[i]);
		list.FillAll(2);
		sum = Mix(sum, list.Sum());
		list.Reset();
		sum = Mix(sum, list.Count);
		ReadOnlySpan<char> word = "layered";
		Span<char> buffer = stackalloc char[10];
		buffer.Fill('*');
		word.CopyTo(buffer.Slice(2));
		buffer.Slice(0, 1).Clear();
		sum = Mix(sum, SpanText.Hash(buffer));
		var weights = new double[5];
		Array.Fill(weights, 0.25);
		weights.AsSpan(1, 2).Fill(1.5);
		var copy = new double[6];
		weights.CopyTo(copy, 1);
		Array.Clear(copy, 0, 2);
		ReadOnlySpan<double> all = copy;
		return Mix(sum, (int)(SpanText.Sum(all) * 100.0));
	}

	/// <summary>The comparisons StableSort asks through RrkScratch, and the orders it leaves, for a total and a cyclic order.</summary>
	private static int Sorts()
	{
		var scratch = new RrkScratch();
		var random = new JavaRandom(11);
		var sum = 0;
		for (var length = 0; length < 70; length += 3)
		{
			var keys = new int[length];
			for (var i = 0; i < length; i++)
				keys[i] = random.NextIntBounded(1 + length / 2);
			for (var cyclic = 0; cyclic < 2; cyclic++)
			{
				var asked = new AskedComparisons(keys);
				var ids = new int[length];
				for (var i = 0; i < length; i++)
					ids[i] = i;
				IntComparison compare = asked.ByKey;
				if (cyclic == 1)
					compare = asked.ByCycle;
				scratch.Sort(ids, compare);
				sum = Mix(sum, asked.Sum);
				for (var i = 0; i < length; i++)
					sum = Mix(sum, ids[i]);
			}
		}

		return Mix(sum, scratch.SortLength);
	}

	private static int JavaMaths()
	{
		var values = new double[15];
		values[0] = -2.5;
		values[1] = -1.5;
		values[2] = -0.5;
		values[3] = -0.2;
		values[4] = 0.0;
		values[5] = 0.49999999999999994;
		values[6] = 0.5;
		values[7] = 1.5;
		values[8] = 2.5;
		values[9] = 3.7;
		values[10] = -3.7;
		values[11] = -values[4];
		values[12] = double.NaN;
		values[13] = double.PositiveInfinity;
		values[14] = double.NegativeInfinity;
		var sum = 0;
		for (var i = 0; i < values.Length; i++)
		{
			var value = values[i];
			if (i < 12)
				sum = Mix(sum, Code(JavaMath.Round(value)));
			sum = Mix(sum, Code(JavaMath.Signum(value)));
			sum = Mix(sum, Code(JavaMath.Abs(value)));
			sum = Mix(sum, Code(JavaMath.Floor(value)));
			sum = Mix(sum, Code(JavaMath.Ceil(value)));
			sum = Mix(sum, Code(JavaMath.Sqrt(value)));
			for (var j = 0; j < values.Length; j++)
			{
				sum = Mix(sum, JavaMath.Compare(value, values[j]));
				sum = Mix(sum, Code(JavaMath.Max(value, values[j])));
				sum = Mix(sum, Code(JavaMath.Min(value, values[j])));
			}
		}

		sum = Mix(sum, JavaMath.MaxInt(-3, 2) + JavaMath.MinInt(-3, 2) * 10 + JavaMath.AbsInt(-7) * 100);
		return Mix(sum, JavaMath.CompareInt(-2147483648, 2147483647) + JavaMath.CompareInt(4, 4) * 3);
	}

	/// <summary>A double as an int that tells the zeros, NaN and the infinities apart.</summary>
	private static int Code(double value)
	{
		if (double.IsNaN(value))
			return 7777777;
		if (value == double.PositiveInfinity)
			return 8888888;
		if (value == double.NegativeInfinity)
			return -8888888;
		if (value == 0.0)
			return 1.0 / value > 0.0 ? 0 : -9999999;
		return (int)Math.Floor(value * 1024.0);
	}

	private static int Sizes() => SizesProbe.Run(17);

	private static int Alignments() => AlignmentsProbe.Run(19);

	/// <summary>ELK's use of the generator: nextLong from the root graph's Random, then setSeed of it before each try.</summary>
	private static int RandomLongs()
	{
		var sum = 0;
		for (var seed = 1; seed < 10; seed++)
		{
			var random = new JavaRandom(seed);
			for (var i = 0; i < 100; i++)
			{
				var value = random.NextLong();
				sum = Mix(sum, value.High);
				sum = Mix(sum, value.Low);
				if (i % 3 == 0)
					random.SetSeedLong(value);
				sum = Mix(sum, random.NextBoolean() ? 1 : 0);
				sum = Mix(sum, random.NextIntBounded(1000));
			}
		}

		var fixedSeed = new JavaRandom(1);
		fixedSeed.SetSeedLong(new JavaLong(-2147483648, 0));
		sum = Mix(sum, fixedSeed.NextInt());
		fixedSeed.SetSeedLong(new JavaLong(-1, -1));
		sum = Mix(sum, fixedSeed.NextInt());
		fixedSeed.SetSeedLong(new JavaLong(305419896, -1698898192));
		return Mix(sum, fixedSeed.NextInt());
	}

	/// <summary>
	/// The engine's graph model twice on one scratch: nested graphs, ports and edges moved between lists that grow and
	/// move, nodes put into a layer at an index, anchors, and ELK's spacings by node type.
	/// </summary>
	private static int Model()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var sum = 0;
		for (var round = 0; round < 2; round++)
		{
			model.Reset();
			var root = model.AddGraph(-1);
			LayeredSpacings.ApplyBaseValue(model, root, 40);
			var container = model.AddNode(root);
			var nested = model.AddGraph(container);
			model.SetSpacing(nested, SpacingOption.NodeNode, 50);
			LayeredSpacings.ApplyBaseValue(model, nested, 24);
			model.NodeTypeSpacings.Prepare(nested);
			var layer = model.AddLayer(nested);
			model.Lists.Add(model.Layers(nested), layer);
			for (var i = 0; i < 30; i++)
			{
				var node = model.AddNode(i % 2 == 0 ? root : nested);
				model.SetType(node, (NodeType)(i % 5));
				var at = (i * 7) % (model.Lists.Count(model.LayerNodes(layer)) + 1);
				if (i % 2 == 1)
					model.SetLayerAt(node, at, layer);
				for (var p = 0; p < 3; p++)
				{
					var port = model.AddPort();
					model.PortWidth[port] = i;
					model.PortHeight[port] = p;
					model.SetNode(port, p == 2 ? container : node);
					model.SetSide(port, (PortSide)(1 + (i + p) % 4));
					sum = Mix(sum, (int)(model.PortAnchorX[port] * 2 + model.PortAnchorY[port] * 2));
				}

				var edge = model.AddEdge();
				var target = model.Lists.Get(model.Ports(container), 0);
				var index = i % 3 == 0 ? 0 : model.Lists.Count(model.Incoming(target));
				model.SetSource(edge, model.Lists.Get(model.Ports(node), 0));
				model.SetTargetAndInsertAtIndex(edge, target, index);
				if (i % 4 == 0)
					model.SetNode(model.Lists.Get(model.Ports(node), 1), container);
			}

			for (var node = 0; node < model.NodeCount; node++)
			{
				sum = Mix(sum, model.NodeIndex(node));
				sum = Mix(sum, model.NodeGraph(node));
				sum = Mix(sum, (int)Math.Floor(model.NodeTypeSpacings.VerticalSpacing(node, model.NodeCount - 1 - node) * 1024.0));
				for (var p = 0; p < model.Lists.Count(model.Ports(node)); p++)
					sum = Mix(sum, model.Lists.Get(model.Ports(node), p));
			}

			var incoming = model.Incoming(model.Lists.Get(model.Ports(container), 0));
			for (var e = 0; e < model.Lists.Count(incoming); e++)
				sum = Mix(sum, model.Lists.Get(incoming, e));
			for (var option = 0; option < RrkModel.SpacingOptions; option++)
				sum = Mix(sum, (int)Math.Floor(model.Spacing(nested, (SpacingOption)option) * 1024.0));
			sum = Mix(sum, model.Lists.Used);
		}

		return Mix(sum, model.Lists.Items.Length);
	}

	/// <summary>
	/// ELK's import and export twice on one scratch: a root with a leaf, a separate container and an including container
	/// with a nested one, edges between levels with labels, the runs in ELK's order, and each export's numbers.
	/// </summary>
	private static int ImportAndExport()
	{
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		var model = scratch.Model;
		var sum = 0;
		for (var round = 0; round < 2; round++)
		{
			graph.Reset();
			var root = graph.AddNode(-1, 0, 0);
			graph.SetDirection(root, Direction.Down);
			graph.SetConsiderModelOrder(root, true);
			graph.SetSpacingBase(root, 40);
			var leaf = graph.AddNode(root, 10.5, 20);
			var separate = graph.AddNode(root, 60, 40);
			graph.SetHierarchy(separate, HierarchyHandling.SeparateChildren);
			graph.SetMinimumSize(separate, 100, 0);
			graph.SetNodeLabel(separate, 30, 19);
			var inner = graph.AddNode(separate, 50, 30);
			var container = graph.AddNode(root, 0, 0);
			graph.SetNodeLabel(container, 9.34375, 19);
			graph.SetSpacingBase(container, 24);
			var child = graph.AddNode(container, 20, 10);
			var nested = graph.AddNode(container, 0, 0);
			var deep = graph.AddNode(nested, 30, 10);
			graph.AddEdge(leaf, child);
			graph.AddEdgeLabel(5, 5, EdgeLabelPlacement.Center, true, true);
			graph.AddEdge(child, deep);
			graph.AddEdge(deep, container);
			graph.AddEdge(container, child);
			graph.AddEdgeLabel(0, 0, EdgeLabelPlacement.Center, true, false);
			graph.AddEdge(deep, deep);
			graph.AddEdge(inner, inner);

			var runs = graph.LayoutRuns();
			for (var r = 0; r < runs; r++)
			{
				model.Reset();
				var top = scratch.Importer.ImportGraph(graph, model, graph.Run(r));
				model.GraphWidth[top] = 100.0 / 3;
				model.GraphHeight[top] = 200;
				model.GraphOffsetX[top] = 0.1;
				for (var node = 0; node < model.NodeCount; node++)
				{
					model.NodeX[node] = node / 3.0;
					model.NodeY[node] = node * 7.25;
					model.NodeWidth[node] = 40 + node;
					sum = Mix(sum, model.NodeModelOrder(node) * 100 + model.NodeOrigin(node));
				}

				for (var edge = 0; edge < model.EdgeCount; edge++)
				{
					model.Lists.Add(model.BendPoints(edge), model.AddPoint(edge * 0.3, 1.0 / (edge + 1)));
					model.PortAnchorX[model.Source(edge)] = 0.7;
					sum = Mix(sum, model.EdgeModelOrder(edge) * 100 + model.CoordinateSystemOrigin(edge));
					sum = Mix(sum, model.Lists.Count(model.Ports(model.PortNode(model.Source(edge)))));
				}

				for (var g = 0; g < model.GraphCount; g++)
				{
					sum = Mix(sum, model.GraphPropertyBits(g));
					sum = Mix(sum, Code(model.GraphPadding[g * 4]));
				}

				scratch.Transferrer.ApplyLayout(model, graph, top);
			}

			for (var node = 0; node < graph.NodeCount; node++)
			{
				sum = Mix(sum, Code(graph.X[node]));
				sum = Mix(sum, Code(graph.Y[node]));
				sum = Mix(sum, Code(graph.Width[node]));
				sum = Mix(sum, Code(graph.Height[node]));
			}

			for (var edge = 0; edge < graph.EdgeCount; edge++)
			{
				sum = Mix(sum, graph.Container(edge));
				for (var p = 0; p < graph.SectionPointCount(edge); p++)
				{
					sum = Mix(sum, Code(graph.PointX[graph.SectionStart(edge) + p]));
					sum = Mix(sum, Code(graph.PointY[graph.SectionStart(edge) + p]));
				}
			}

			for (var label = 0; label < graph.LabelCount; label++)
				sum = Mix(sum, Code(graph.LabelX[label]) + Code(graph.LabelY[label]));
		}

		return sum;
	}

	/// <summary>
	/// The network simplex on a chain long enough to lose its subtrees and on a graph whose feasible tree it improves,
	/// then the label dummies and the layers of a graph of two components, twice on one model.
	/// </summary>
	private static int Layering()
	{
		var sum = 0;
		var simplex = new NetworkSimplex();
		simplex.Reset();
		for (var i = 0; i < 45; i++)
			simplex.AddNode(i);
		for (var i = 0; i + 1 < 45; i++)
			simplex.AddEdge(1, 1, i, i + 1);
		simplex.AddEdge(1, 2, 3, 30);
		simplex.WithBalancing(true);
		simplex.Execute();
		for (var i = 0; i < simplex.NodeCount; i++)
		{
			sum = Mix(sum, simplex.NodeAt(i));
			sum = Mix(sum, simplex.Layer(simplex.NodeAt(i)));
		}

		simplex.Reset();
		for (var i = 0; i < 6; i++)
			simplex.AddNode(i);
		simplex.AddEdge(1, 1, 0, 1);
		simplex.AddEdge(1, 1, 0, 2);
		simplex.AddEdge(1, 1, 1, 4);
		simplex.AddEdge(1, 1, 1, 5);
		simplex.AddEdge(1, 1, 2, 3);
		simplex.AddEdge(1, 1, 3, 4);
		simplex.AddEdge(1, 1, 3, 5);
		simplex.AddEdge(1, 1, 4, 5);
		simplex.Execute();
		for (var i = 0; i < 6; i++)
			sum = Mix(sum, simplex.Layer(i));

		var model = new RrkModel();
		var inserter = new LabelDummyInserter();
		var layerer = new NetworkSimplexLayerer();
		for (var round = 0; round < 2; round++)
		{
			model.Reset();
			var graph = model.AddGraph(-1);
			model.SetGraphDirection(graph, round == 0 ? Direction.Right : Direction.Down);
			var nodes = new int[7];
			for (var i = 0; i < 7; i++)
			{
				nodes[i] = model.AddNode(graph);
				model.Lists.Add(model.LayerlessNodes(graph), nodes[i]);
			}

			ProbeEdge(model, nodes[0], nodes[1], 30.5, 12);
			ProbeEdge(model, nodes[1], nodes[2], 0, 0);
			ProbeEdge(model, nodes[0], nodes[2], 8, 4.25);
			ProbeEdge(model, nodes[2], nodes[3], 0, 0);
			ProbeEdge(model, nodes[3], nodes[3], 5, 5);
			ProbeEdge(model, nodes[4], nodes[5], 0, 0);
			ProbeEdge(model, nodes[5], nodes[6], 0, 0);
			inserter.Process(model, graph);
			layerer.Process(model, graph);
			var layers = model.Layers(graph);
			for (var l = 0; l < model.Lists.Count(layers); l++)
			{
				var members = model.LayerNodes(model.Lists.Get(layers, l));
				for (var i = 0; i < model.Lists.Count(members); i++)
				{
					var node = model.Lists.Get(members, i);
					sum = Mix(sum, node * 100 + l);
					sum = Mix(sum, Code(model.NodeWidth[node]) + Code(model.NodeHeight[node]));
				}
			}
		}

		return sum;
	}

	private static void ProbeEdge(RrkModel model, int source, int target, double labelWidth, double labelHeight)
	{
		var edge = model.AddEdge();
		var from = model.AddPort();
		model.SetNode(from, source);
		var to = model.AddPort();
		model.SetNode(to, target);
		model.SetSource(edge, from);
		model.SetTarget(edge, to);
		if (labelWidth > 0)
		{
			var label = model.AddLabel();
			model.LabelWidth[label] = labelWidth;
			model.LabelHeight[label] = labelHeight;
			model.Lists.Add(model.EdgeLabels(edge), label);
		}
	}

	/// <summary>
	/// The processors round P1 and P2 on one graph: a FIRST node with an incoming edge, a cycle with a labelled edge, a
	/// FIRST_SEPARATE and a LAST_SEPARATE dummy, each processor in ELK's order, then the restorer.
	/// </summary>
	private static int Cycles()
	{
		var model = new RrkModel();
		var reverser = new EdgeAndLayerConstraintEdgeReverser();
		var breaker = new DepthFirstCycleBreaker();
		var inserter = new LabelDummyInserter();
		var preprocessor = new LayerConstraintPreprocessor();
		var layerer = new NetworkSimplexLayerer();
		var postprocessor = new LayerConstraintPostprocessor();
		var restorer = new ReversedEdgeRestorer();
		var sum = 0;
		for (var round = 0; round < 2; round++)
		{
			model.Reset();
			var graph = model.AddGraph(-1);
			model.SetGraphDirection(graph, Direction.Right);
			var nodes = new int[7];
			for (var i = 0; i < 7; i++)
			{
				nodes[i] = model.AddNode(graph);
				model.Lists.Add(model.LayerlessNodes(graph), nodes[i]);
			}

			model.SetLayerConstraint(nodes[0], LayerConstraint.First);
			model.SetType(nodes[5], NodeType.ExternalPort);
			model.SetLayerConstraint(nodes[5], LayerConstraint.FirstSeparate);
			model.SetType(nodes[6], NodeType.ExternalPort);
			model.SetLayerConstraint(nodes[6], LayerConstraint.LastSeparate);
			ProbeEdge(model, nodes[1], nodes[0], 0, 0);
			ProbeEdge(model, nodes[1], nodes[2], 0, 0);
			ProbeEdge(model, nodes[2], nodes[3], 7, 3);
			ProbeEdge(model, nodes[3], nodes[1], 0, 0);
			ProbeEdge(model, nodes[3], nodes[4], 0, 0);
			ProbeEdge(model, nodes[5], nodes[4], 0, 0);
			ProbeEdge(model, nodes[4], nodes[6], 0, 0);
			reverser.Process(model, graph);
			breaker.Process(model, graph);
			inserter.Process(model, graph);
			preprocessor.Process(model, graph);
			layerer.Process(model, graph);
			postprocessor.Process(model, graph);
			for (var edge = 0; edge < model.EdgeCount; edge++)
				sum = Mix(sum, model.IsReversed(edge) ? 1 : 0);
			var layers = model.Layers(graph);
			for (var l = 0; l < model.Lists.Count(layers); l++)
			{
				var members = model.LayerNodes(model.Lists.Get(layers, l));
				for (var i = 0; i < model.Lists.Count(members); i++)
					sum = Mix(sum, model.Lists.Get(members, i) * 100 + l);
			}

			restorer.Process(model, graph);
			for (var edge = 0; edge < model.EdgeCount; edge++)
			{
				sum = Mix(sum, model.IsReversed(edge) ? 1 : 0);
				sum = Mix(sum, model.Source(edge));
				sum = Mix(sum, model.Target(edge));
			}
		}

		return sum;
	}

	/// <summary>
	/// <see cref="GreedyCycleBreaker"/> on random graphs with cycles, self loops, parallel edges and isolated nodes, each
	/// with a random source of its own seed: every edge's ends and whether it turned, then the source's next draw.
	/// </summary>
	private static int GreedyCycles()
	{
		var model = new RrkModel();
		var breaker = new GreedyCycleBreaker();
		var shapes = new JavaRandom(24);
		var sum = 0;
		for (var round = 0; round < 40; round++)
		{
			model.Reset();
			var graph = model.AddGraph(-1);
			model.NewGraphRandom(graph, round);
			var nodeCount = 1 + shapes.NextIntBounded(9);
			var nodes = new int[nodeCount];
			for (var i = 0; i < nodeCount; i++)
			{
				nodes[i] = model.AddNode(graph);
				model.Lists.Add(model.LayerlessNodes(graph), nodes[i]);
			}

			var edgeCount = shapes.NextIntBounded(3 * nodeCount);
			for (var i = 0; i < edgeCount; i++)
				ProbeEdge(model, nodes[shapes.NextIntBounded(nodeCount)], nodes[shapes.NextIntBounded(nodeCount)], 0, 0);

			breaker.Process(model, graph);
			for (var edge = 0; edge < model.EdgeCount; edge++)
			{
				sum = Mix(sum, model.IsReversed(edge) ? 1 : 0);
				sum = Mix(sum, model.Source(edge));
				sum = Mix(sum, model.Target(edge));
			}

			sum = Mix(sum, model.GraphRandom(graph).NextInt());
		}

		return sum;
	}

	private static int Driver()
	{
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		var layered = scratch.Layered;
		var sum = 0;
		for (var round = 0; round < 4; round++)
		{
			graph.Reset();
			var root = graph.AddNode(-1, 0, 0);
			graph.SetDirection(root, (Direction)(1 + round));
			graph.SetConsiderModelOrder(root, true);
			var leaf = graph.AddNode(root, 10.5, 20);
			graph.X[leaf] = 3.25;
			graph.Y[leaf] = 7;
			var separate = graph.AddNode(root, 60, 40);
			graph.SetHierarchy(separate, HierarchyHandling.SeparateChildren);
			graph.SetDirection(separate, (Direction)(1 + (round + 1) % 4));
			var first = graph.AddNode(separate, 50, 30);
			var second = graph.AddNode(separate, 20, 30);
			graph.AddNode(separate, 5, 5);
			var container = graph.AddNode(root, 0, 0);
			graph.SetNodeLabel(container, 9.34375, 19);
			graph.SetMinimumSize(container, 30 + 40 * round, 0);
			var child = graph.AddNode(container, 20, 10);
			graph.X[child] = 1.5;
			var nested = graph.AddNode(container, 0, 0);
			var deep = graph.AddNode(nested, 30, 10);
			graph.AddEdge(leaf, deep);
			graph.AddEdgeLabel(5, 5, EdgeLabelPlacement.Center, true, true);
			graph.AddEdge(deep, leaf);
			graph.AddEdgeLabel(3, 4, EdgeLabelPlacement.Head, false, true);
			graph.AddEdge(child, deep);
			graph.AddEdge(deep, container);
			graph.AddEdge(first, second);
			graph.AddEdge(leaf, leaf);

			var runs = graph.LayoutRuns();
			for (var r = 0; r < runs; r++)
			{
				layered.StartTrace();
				var top = LayeredLayoutProvider.Layout(scratch, graph.Run(r));
				layered.StopTrace();
				sum = Mix(sum, top);
				for (var t = 0; t < layered.TraceCount; t++)
				{
					sum = Mix(sum, layered.TraceGraph(t));
					sum = Mix(sum, (int)layered.TraceProcessor(t));
					sum = Mix(sum, (int)layered.TraceSideSelection(t));
				}

				var model = scratch.Model;
				for (var g = 0; g < model.GraphCount; g++)
				{
					sum = Mix(sum, model.GraphPropertyBits(g));
					sum = Mix(sum, model.Lists.Count(model.Processors(g)));
				}

				for (var node = 0; node < model.NodeCount; node++)
				{
					sum = Mix(sum, Code(model.NodeX[node]));
					sum = Mix(sum, Code(model.NodeY[node]));
					sum = Mix(sum, model.NodeLabelPlacementBits(node));
				}
			}

			for (var node = 0; node < graph.NodeCount; node++)
			{
				sum = Mix(sum, Code(graph.X[node]));
				sum = Mix(sum, Code(graph.Y[node]));
				sum = Mix(sum, Code(graph.Width[node]) + Code(graph.Height[node]));
			}
		}

		return sum;
	}

	/// <summary>
	/// The two graph placers of a separate run: components with every set of external port sides grouped by
	/// <see cref="ComponentGroupGraphPlacer"/>, and components of several sizes in rows by <see cref="SimpleRowGraphPlacer"/>.
	/// </summary>
	private static int Components()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var lists = model.Lists;
		var sum = 0;
		for (var round = 0; round < 2; round++)
		{
			model.Reset();
			var target = model.AddGraph(-1);
			var components = lists.Create();
			var sides = new int[40];
			for (var i = 0; i < 20; i++)
			{
				var component = model.AddGraph(-1);
				model.GraphWidth[component] = 10.5 + 7 * (i % 5);
				model.GraphHeight[component] = 4 + 3.25 * (i % 7);
				model.GraphOffsetX[component] = i % 3;
				var node = model.AddNode(component);
				model.NodeX[node] = 1.5;
				lists.Add(model.LayerlessNodes(component), node);
				lists.Add(components, component);
				sides[component] = (i * 7 % 16) << 1;
			}

			if (round == 0)
			{
				var placer = new ComponentGroupGraphPlacer();
				placer.Combine(model, components, target, sides);
				sum = Mix(sum, placer.GroupCount);
			}
			else
			{
				new SimpleRowGraphPlacer(scratch).Combine(model, components, target);
			}

			sum = Mix(sum, Code(model.GraphWidth[target]) + Code(model.GraphHeight[target]));
			for (var node = 0; node < model.NodeCount; node++)
			{
				sum = Mix(sum, Code(model.NodeX[node]));
				sum = Mix(sum, Code(model.NodeY[node]));
				sum = Mix(sum, model.NodeGraph(node));
			}
		}

		return sum;
	}

	/// <summary>
	/// The processors before crossing minimisation on a small graph and one of more than 40 nodes, with reversed edges,
	/// label dummies and long edges, from the layers to the join.
	/// </summary>
	private static int PreOrder()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var lists = model.Lists;
		var layerer = new NetworkSimplexLayerer();
		var labelDummies = new LabelDummyInserter();
		var portSorter = new PortListSorter(scratch);
		var sorter = scratch.Layered.SortByInputModel;
		var inLayer = new InLayerConstraintProcessor();
		var sum = 0;
		for (var round = 0; round < 2; round++)
		{
			model.Reset();
			var graph = model.AddGraph(-1);
			model.SetGraphDirection(graph, round == 0 ? Direction.Down : Direction.Right);
			model.SetUnnecessaryBendpoints(graph, round == 0);
			var count = 9 + round * 40;
			var layerOfReal = new int[count];
			for (var i = 0; i < count; i++)
			{
				var node = model.AddNode(graph);
				model.SetNodeModelOrder(node, i);
				model.SetPortConstraints(node, PortConstraints.Free);
				lists.Add(model.LayerlessNodes(graph), node);
				layerOfReal[i] = (i * 3) % 7;
			}

			var order = 0;
			for (var i = 0; i < count; i++)
			{
				for (var step = 1; step <= 3; step += 2)
				{
					var j = i + step;
					if (j >= count || layerOfReal[i] == layerOfReal[j])
						continue;
					var source = model.AddPort();
					model.SetNode(source, i);
					var target = model.AddPort();
					model.SetNode(target, j);
					var edge = model.AddEdge();
					model.SetEdgeModelOrder(edge, order);
					order++;
					model.SetSource(edge, source);
					model.SetTarget(edge, target);
					var span = layerOfReal[j] - layerOfReal[i];
					if (span < 0)
					{
						model.Reverse(edge);
						span = -span;
					}

					if (span >= 2 && i % 2 == 0)
					{
						var label = model.AddLabel();
						model.LabelWidth[label] = 10 + i;
						model.LabelHeight[label] = 5;
						lists.Add(model.EdgeLabels(edge), label);
					}
				}
			}

			labelDummies.Process(model, graph);
			layerer.Process(model, graph);
			LongEdgeSplitter.Process(model, graph);
			PortSideProcessor.Process(model, graph);
			portSorter.Process(graph);
			sorter.StartTrace();
			sorter.Process(graph);
			sorter.StopTrace();
			for (var t = 0; t < sorter.TraceNodeCount; t++)
			{
				sum = Mix(sum, sorter.TraceNode(t));
				for (var p = sorter.TraceFirstPort(t); p < sorter.TraceFirstPort(t) + sorter.TracePortCount(t); p++)
				{
					sum = Mix(sum, sorter.TraceOtherPort(p));
					sum = Mix(sum, sorter.TraceOtherPortIndex(p));
					sum = Mix(sum, sorter.TraceOtherNodeIndex(p));
				}
			}

			for (var node = count; node < model.NodeCount; node++)
			{
				if (node % 3 == 0)
					model.SetInLayerConstraint(node, InLayerConstraint.Top);
				else if (node % 3 == 1)
					model.SetInLayerConstraint(node, InLayerConstraint.Bottom);
			}

			inLayer.Process(model, graph);
			var layers = model.Layers(graph);
			for (var l = 0; l < lists.Count(layers); l++)
			{
				var nodes = model.LayerNodes(lists.Get(layers, l));
				for (var n = 0; n < lists.Count(nodes); n++)
				{
					var node = lists.Get(nodes, n);
					sum = Mix(sum, node);
					sum = Mix(sum, Code(model.NodeWidth[node]) + Code(model.NodeHeight[node]));
					var ports = model.Ports(node);
					for (var p = 0; p < lists.Count(ports); p++)
					{
						var port = lists.Get(ports, p);
						sum = Mix(sum, port);
						sum = Mix(sum, (int)model.Side(port));
						sum = Mix(sum, model.LongEdgeTargetNode(port));
						model.NodeX[node] = l * 20;
						model.PortY[port] += p;
					}
				}
			}

			LongEdgeJoiner.Process(model, graph);
			for (var edge = 0; edge < model.EdgeCount; edge++)
			{
				sum = Mix(sum, model.Source(edge));
				sum = Mix(sum, model.Target(edge));
				var points = model.BendPoints(edge);
				for (var b = 0; b < lists.Count(points); b++)
					sum = Mix(sum, Code(model.PointX[lists.Get(points, b)]) + Code(model.PointY[lists.Get(points, b)]));
			}
		}

		return sum;
	}

	/// <summary>
	/// The crossing counters and both port distributors on a graph of four layers with in-layer edges, swept forwards and
	/// backwards, with the counts in both orders of two ports and two nodes.
	/// </summary>
	private static int Counters()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var lists = model.Lists;
		var sum = 0;
		for (var round = 0; round < 2; round++)
		{
			model.Reset();
			var graph = model.AddGraph(-1);
			var layerCount = 4;
			for (var l = 0; l < layerCount; l++)
			{
				var layer = model.AddLayer(graph);
				lists.Add(model.Layers(graph), layer);
				var nodes = 3 + (l + round) % 3;
				for (var n = 0; n < nodes; n++)
				{
					var node = model.AddNode(graph);
					model.SetPortConstraints(node, PortConstraints.FixedSide);
					model.SetLayer(node, layer);
					var east = (n + l) % 3 + 1;
					var west = (n * 2 + l + round) % 3 + 1;
					for (var p = 0; p < east + west; p++)
					{
						var port = model.AddPort();
						model.SetSide(port, p < east ? PortSide.East : PortSide.West);
						model.SetNode(port, node);
					}
				}
			}

			var layers = model.Layers(graph);
			var arcLayer = model.LayerNodes(lists.Get(layers, 1 + round));
			var arc = model.AddEdge();
			model.SetSource(arc, lists.Get(model.Ports(lists.Get(arcLayer, 0)), 0));
			model.SetTarget(arc, lists.Get(model.Ports(lists.Get(arcLayer, lists.Count(arcLayer) - 1)), 0));
			for (var l = 0; l + 1 < layerCount; l++)
			{
				var right = model.LayerNodes(lists.Get(layers, l + 1));
				var left = model.LayerNodes(lists.Get(layers, l));
				var k = 0;
				for (var n = 0; n < lists.Count(left); n++)
				{
					var ports = model.Ports(lists.Get(left, n));
					for (var p = 0; p < lists.Count(ports); p++)
					{
						var source = lists.Get(ports, p);
						if (model.Side(source) != PortSide.East || model.Degree(source) > 0)
							continue;
						k++;
						var targetNode = lists.Get(right, (k * 7 + round) % lists.Count(right));
						var target = lists.Get(model.Ports(targetNode), lists.Count(model.Ports(targetNode)) - 1 - (k % 2));
						if (model.Side(target) != PortSide.West || model.Degree(target) > 0 || k % 5 == 0)
							continue;
						var edge = model.AddEdge();
						model.SetSource(edge, source);
						model.SetTarget(edge, target);
					}
				}
			}

			var order = model.ToNodeArray(graph);
			var counter = new AllCrossingsCounter(scratch, order);
			var distributor = round == 0 ? NodeRelativePortDistributor.Create(scratch, layerCount) : LayerTotalPortDistributor.Create(scratch, layerCount);
			InitializeCounting(model, order, counter, distributor);
			sum = Mix(sum, counter.CountAllCrossings(order));
			for (var i = 1; i < layerCount; i++)
			{
				distributor.DistributePortsWhileSweeping(order, i, true);
				sum = Mix(sum, counter.CountAllCrossings(order));
			}

			for (var i = layerCount - 2; i >= 0; i--)
			{
				distributor.DistributePortsWhileSweeping(order, i, false);
				sum = Mix(sum, counter.CountAllCrossings(order));
			}

			for (var port = 0; port < model.PortCount; port++)
			{
				sum = Mix(sum, Code(distributor.PortRanks[model.PortId[port]]));
				sum = Mix(sum, model.PortIndex(port));
			}

			var pair = new CrossingsCounter(scratch, new int[model.PortCount]);
			var first = lists.Get(order, 0);
			pair.InitForCountingBetween(first, lists.Get(order, 1));
			var upper = lists.Get(model.Ports(lists.Get(first, 0)), 0);
			var lower = lists.Get(model.Ports(lists.Get(first, 1)), 0);
			pair.CountCrossingsBetweenPortsInBothOrders(upper, lower);
			sum = Mix(sum, pair.UpperLowerCrossings * 100 + pair.LowerUpperCrossings);
			var middle = lists.Get(order, 1 + round);
			pair.InitPortPositionsForInLayerCrossings(middle, PortSide.East);
			pair.CountInLayerCrossingsBetweenNodesInBothOrders(lists.Get(middle, 0), lists.Get(middle, 1), PortSide.East);
			sum = Mix(sum, pair.UpperLowerCrossings * 100 + pair.LowerUpperCrossings);
			sum = Mix(sum, pair.CountInLayerCrossingsOnSide(middle, PortSide.East));
			sum = Mix(sum, pair.CountCrossingsBetweenLayers(lists.Get(order, 2), lists.Get(order, 3)));
		}

		return sum;
	}

	/// <summary>
	/// The barycenter heuristic and the constraint resolver on a graph of three layers of four nodes, with an in-layer
	/// edge, a self loop, nodes without edges and two successor constraints: a randomised first layer, a first sweep
	/// forwards and a later one backwards, with the order, each barycenter and each draw the log records.
	/// </summary>
	private static int Barycenter()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var lists = model.Lists;
		var log = new JavaRandomLog();
		var random = new JavaRandom(3);
		random.RecordIn(log, 0);
		var graph = model.AddGraph(-1);
		var layerCount = 3;
		for (var l = 0; l < layerCount; l++)
		{
			var layer = model.AddLayer(graph);
			lists.Add(model.Layers(graph), layer);
			for (var n = 0; n < 4; n++)
			{
				var node = model.AddNode(graph);
				model.SetPortConstraints(node, PortConstraints.FixedSide);
				model.SetLayer(node, layer);
			}
		}

		var layers = model.Layers(graph);
		for (var l = 0; l + 1 < layerCount; l++)
		{
			var left = model.LayerNodes(lists.Get(layers, l));
			var right = model.LayerNodes(lists.Get(layers, l + 1));
			for (var n = 0; n < 3; n++)
			{
				BarycenterEdge(model, lists.Get(left, n), lists.Get(right, (n * 3 + l + 1) % 3));
				if (n != l)
					BarycenterEdge(model, lists.Get(left, n), lists.Get(right, (n + 2) % 3));
			}
		}

		var middle = model.LayerNodes(lists.Get(layers, 1));
		var last = model.LayerNodes(lists.Get(layers, 2));
		BarycenterEdge(model, lists.Get(middle, 0), lists.Get(middle, 2));
		BarycenterEdge(model, lists.Get(last, 1), lists.Get(last, 1));
		model.AddInLayerSuccessor(lists.Get(middle, 3), lists.Get(middle, 0));
		model.AddInLayerSuccessor(lists.Get(last, 2), lists.Get(last, 0));

		var order = model.ToNodeArray(graph);
		var distributor = NodeRelativePortDistributor.Create(scratch, layerCount);
		var resolver = new ForsterConstraintResolver(model, layerCount);
		var heuristic = new BarycenterHeuristic(scratch, resolver, random, distributor);
		InitializeBarycenter(model, order, distributor, resolver, heuristic);
		var sum = 0;
		heuristic.SetFirstLayerOrder(order, true);
		for (var i = 1; i < layerCount; i++)
		{
			heuristic.MinimizeCrossings(order, i, true, true);
			distributor.DistributePortsWhileSweeping(order, i, true);
		}

		for (var i = layerCount - 2; i >= 0; i--)
		{
			heuristic.MinimizeCrossings(order, i, false, false);
			distributor.DistributePortsWhileSweeping(order, i, false);
		}

		for (var l = 0; l < layerCount; l++)
		{
			var layer = lists.Get(order, l);
			for (var n = 0; n < lists.Count(layer); n++)
			{
				var node = lists.Get(layer, n);
				sum = Mix(sum, node);
				sum = Mix(sum, Code(resolver.Barycenter[resolver.StateOf(node)] * 1024.0));
			}
		}

		sum = Mix(sum, log.Count);
		for (var i = 0; i < log.Count; i++)
			sum = Mix(sum, (int)log.Draw(i) + log.Source(i) * 10);
		return sum;
	}

	/// <summary>
	/// The layer sweep on a graph of three layers with an in-layer edge and a self loop, which the self-loop
	/// preprocessor hides first: without model order and seed 5, then with model order and seed 2, on one scratch.
	/// </summary>
	private static int Sweep()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var log = new JavaRandomLog();
		model.RandomLog = log;
		var sum = 0;
		for (var run = 0; run < 2; run++)
		{
			model.Reset();
			log.Clear();
			var lists = model.Lists;
			var graph = model.AddGraph(-1);
			model.SetGraphHierarchy(graph, HierarchyHandling.IncludeChildren);
			model.SetConsidersModelOrder(graph, run == 1);
			model.SetThoroughness(graph, 5 + run);
			for (var l = 0; l < 3; l++)
			{
				var layer = model.AddLayer(graph);
				lists.Add(model.Layers(graph), layer);
				for (var n = 0; n < 4; n++)
				{
					var node = model.AddNode(graph);
					model.SetPortConstraints(node, PortConstraints.Free);
					lists.Add(model.LayerlessNodes(graph), node);
					model.SetLayer(node, layer);
				}
			}

			var layers = model.Layers(graph);
			for (var l = 0; l < 2; l++)
			{
				var left = model.LayerNodes(lists.Get(layers, l));
				var right = model.LayerNodes(lists.Get(layers, l + 1));
				for (var n = 0; n < 4; n++)
				{
					BarycenterEdge(model, lists.Get(left, n), lists.Get(right, (n * 3 + l + 1) % 4));
					BarycenterEdge(model, lists.Get(left, n), lists.Get(right, (n + 2 + l) % 4));
				}
			}

			var middle = model.LayerNodes(lists.Get(layers, 1));
			BarycenterEdge(model, lists.Get(middle, 0), lists.Get(middle, 3));
			BarycenterEdge(model, lists.Get(middle, 1), lists.Get(middle, 1));
			new SelfLoopPreProcessor().Process(model, graph);
			model.NewGraphRandom(graph, run == 0 ? 5 : 2);
			new LayerSweepCrossingMinimizer(scratch, CrossMinType.Barycenter).Process(graph);

			for (var l = 0; l < 3; l++)
			{
				var nodes = model.LayerNodes(lists.Get(layers, l));
				for (var n = 0; n < lists.Count(nodes); n++)
				{
					var node = lists.Get(nodes, n);
					sum = Mix(sum, node);
					sum = Mix(sum, model.NodeId[node]);
					sum = Mix(sum, (int)model.NodePortConstraints(node));
					var ports = model.Ports(node);
					for (var p = 0; p < lists.Count(ports); p++)
						sum = Mix(sum, lists.Get(ports, p));
				}
			}

			sum = Mix(sum, log.Count);
			for (var i = 0; i < log.Count; i++)
				sum = Mix(sum, (int)log.Draw(i));
		}

		return sum;
	}

	private static void BarycenterEdge(RrkModel model, int source, int target)
	{
		var sourcePort = model.AddPort();
		model.SetSide(sourcePort, PortSide.East);
		model.SetNode(sourcePort, source);
		var targetPort = model.AddPort();
		model.SetSide(targetPort, PortSide.West);
		model.SetNode(targetPort, target);
		var edge = model.AddEdge();
		model.SetSource(edge, sourcePort);
		model.SetTarget(edge, targetPort);
	}

	/// <summary>Walks the node order as ELK's <c>IInitializable.init</c> does for the distributor, the resolver and the heuristic.</summary>
	private static void InitializeBarycenter(RrkModel model, int order, AbstractBarycenterPortDistributor distributor, ForsterConstraintResolver resolver, BarycenterHeuristic heuristic)
	{
		var lists = model.Lists;
		for (var l = 0; l < lists.Count(order); l++)
		{
			var layer = lists.Get(order, l);
			distributor.InitAtLayerLevel(l, order);
			resolver.InitAtLayerLevel(l, order);
			heuristic.InitAtLayerLevel(l, order);
			for (var n = 0; n < lists.Count(layer); n++)
			{
				distributor.InitAtNodeLevel(l, n, order);
				resolver.InitAtNodeLevel(l, n, order);
				var ports = model.Ports(lists.Get(layer, n));
				for (var p = 0; p < lists.Count(ports); p++)
					distributor.InitAtPortLevel(l, n, p, order);
			}
		}

		distributor.InitAfterTraversal();
		heuristic.InitAfterTraversal();
	}

	/// <summary>Walks the node order as ELK's <c>IInitializable.init</c> does for the counter and then the distributor.</summary>
	private static void InitializeCounting(RrkModel model, int order, AllCrossingsCounter counter, AbstractBarycenterPortDistributor distributor)
	{
		var lists = model.Lists;
		for (var l = 0; l < lists.Count(order); l++)
		{
			var layer = lists.Get(order, l);
			model.LayerId[model.Layer(lists.Get(layer, 0))] = l;
			distributor.InitAtLayerLevel(l, order);
			for (var n = 0; n < lists.Count(layer); n++)
			{
				counter.InitAtNodeLevel(l, n, order);
				distributor.InitAtNodeLevel(l, n, order);
				var ports = model.Ports(lists.Get(layer, n));
				for (var p = 0; p < lists.Count(ports); p++)
				{
					counter.InitAtPortLevel(l, n, p, order);
					distributor.InitAtPortLevel(l, n, p, order);
					var port = lists.Get(ports, p);
					for (var e = 0; e < model.Degree(port); e++)
						counter.InitAtEdgeLevel(l, n, p, e, model.ConnectedEdge(port, e), order);
				}
			}
		}

		counter.InitAfterTraversal();
		distributor.InitAfterTraversal();
	}

	/// <summary>
	/// Routes one layer gap twice on one generator: a straight edge, a crossing that a dependency avoids, a critical
	/// cycle that the random source decides and a split breaks, and a segment of west ports alone.
	/// </summary>
	private static int Tracks()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var generator = new OrthogonalRoutingGenerator(scratch);
		generator.Configure(RoutingDirection.WestToEast, 20);
		var sum = 0;
		for (var round = 0; round < 2; round++)
		{
			model.Reset();
			var graph = model.AddGraph(-1);
			var left = model.AddLayer(graph);
			model.Lists.Add(model.Layers(graph), left);
			var right = model.AddLayer(graph);
			model.Lists.Add(model.Layers(graph), right);
			var e = TrackNode(model, graph, left, 0);
			var f = TrackNode(model, graph, left, 100);
			var a = TrackNode(model, graph, left, 200);
			var g = TrackNode(model, graph, right, 0);
			var h = TrackNode(model, graph, right, 100);
			var b = TrackNode(model, graph, right, 200);
			var r = TrackNode(model, graph, right, 300);
			TrackEdge(model, TrackPort(model, e, PortSide.East, 0), TrackPort(model, h, PortSide.West, 0));
			TrackEdge(model, TrackPort(model, f, PortSide.East, 0), TrackPort(model, g, PortSide.West, 0));
			TrackEdge(model, TrackPort(model, a, PortSide.East, 0), TrackPort(model, b, PortSide.West, 40));
			TrackEdge(model, TrackPort(model, a, PortSide.East, 10), TrackPort(model, b, PortSide.West, 50));
			TrackEdge(model, TrackPort(model, a, PortSide.East, 30), TrackPort(model, b, PortSide.West, 30));
			TrackEdge(model, TrackPort(model, r, PortSide.West, 5), TrackPort(model, b, PortSide.West, 70));
			sum = Mix(sum, generator.RouteEdges(model, left, right, new JavaRandom(round == 0 ? 1 : 12345), 10));
			sum = Mix(sum, generator.CycleDetector.Choices);
			sum = Mix(sum, generator.Segments.SegmentCount);
			for (var edge = 0; edge < model.EdgeCount; edge++)
			{
				var points = model.BendPoints(edge);
				for (var p = 0; p < model.Lists.Count(points); p++)
					sum = Mix(sum, Code(model.PointX[model.Lists.Get(points, p)]) + Code(model.PointY[model.Lists.Get(points, p)]));
			}
		}

		return sum;
	}

	/// <summary>
	/// Places and routes a graph of three layers with <c>OrthogonalEdgeRouter</c>: a straight edge, two edges that take
	/// two slots and a layer of external port dummies. Then routes one gap of two edges north to south and south to
	/// north.
	/// </summary>
	private static int Routes()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var router = new OrthogonalEdgeRouter(scratch);
		var sum = 0;
		for (var round = 0; round < 2; round++)
		{
			model.Reset();
			var graph = model.AddGraph(-1);
			model.GraphSpacing[graph * RrkModel.SpacingOptions + (int)SpacingOption.NodeNodeBetweenLayers] = 20 + round * 5;
			var layers = new int[4];
			for (var l = 0; l < 4; l++)
			{
				layers[l] = model.AddLayer(graph);
				model.Lists.Add(model.Layers(graph), layers[l]);
			}

			var external = TrackNode(model, graph, layers[0], 0);
			model.SetType(external, NodeType.ExternalPort);
			model.SetExtPortSide(external, PortSide.West);
			var a = RouteNode(model, graph, layers[1], 30, 0);
			var b = RouteNode(model, graph, layers[2], 40.5, 0);
			var c = RouteNode(model, graph, layers[3], 50, 0);
			var d = RouteNode(model, graph, layers[3], 50, 100);
			TrackEdge(model, TrackPort(model, external, PortSide.East, 10), TrackPort(model, a, PortSide.West, 10));
			TrackEdge(model, RoutePort(model, a, PortSide.East, 30, 10), TrackPort(model, b, PortSide.West, 10));
			TrackEdge(model, RoutePort(model, b, PortSide.East, 40.5, 10), TrackPort(model, c, PortSide.West, 50));
			TrackEdge(model, RoutePort(model, b, PortSide.East, 40.5, 20), TrackPort(model, d, PortSide.West, 10));
			router.Process(model, graph, new JavaRandom(1));
			sum = Mix(sum, Code(model.GraphWidth[graph]));
			for (var node = 0; node < model.NodeCount; node++)
				sum = Mix(sum, Code(model.NodeX[node]));
			sum = MixBends(model, sum);
		}

		for (var direction = 1; direction <= 2; direction++)
		{
			model.Reset();
			var graph = model.AddGraph(-1);
			var upper = model.AddLayer(graph);
			var lower = model.AddLayer(graph);
			var a = TrackNode(model, graph, upper, 0);
			var b = TrackNode(model, graph, lower, 0);
			var sourceSide = direction == 1 ? PortSide.South : PortSide.North;
			var targetSide = direction == 1 ? PortSide.North : PortSide.South;
			TrackEdge(model, RoutePort(model, a, sourceSide, 0, 0), RoutePort(model, b, targetSide, 40, 0));
			TrackEdge(model, RoutePort(model, a, sourceSide, 10, 0), RoutePort(model, b, targetSide, 50, 0));
			var generator = router.RoutingGenerator;
			generator.Configure(direction == 1 ? RoutingDirection.NorthToSouth : RoutingDirection.SouthToNorth, 20);
			sum = Mix(sum, generator.RouteEdges(model, upper, lower, new JavaRandom(1), 10));
			sum = MixBends(model, sum);
		}

		return sum;
	}

	/// <summary>
	/// The self loop ports of a node with a hyper loop of three ports, six loops of two and an east and a west port, each
	/// loop hidden and restored under <c>EQUALLY</c>, <c>NORTH</c> with <c>SEQUENCED</c>, and <c>NORTH_SOUTH</c> with
	/// <c>REVERSE_STACKED</c>, on one scratch.
	/// </summary>
	private static int SelfLoops()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var preProcessor = new SelfLoopPreProcessor();
		var restorer = new SelfLoopPortRestorer(scratch);
		var sum = 0;
		for (var run = 0; run < 3; run++)
		{
			model.Reset();
			var lists = model.Lists;
			var graph = model.AddGraph(-1);
			var node = model.AddNode(graph);
			var other = model.AddNode(graph);
			lists.Add(model.LayerlessNodes(graph), node);
			lists.Add(model.LayerlessNodes(graph), other);
			model.SetPortConstraints(node, PortConstraints.Free);
			model.SetOriginalPortConstraints(node, PortConstraints.Free);
			model.SetNodeSelfLoopDistribution(node, run == 0 ? SelfLoopDistributionStrategy.Equally : run == 1 ? SelfLoopDistributionStrategy.North : SelfLoopDistributionStrategy.NorthSouth);
			model.SetNodeSelfLoopOrdering(node, run == 1 ? SelfLoopOrderingStrategy.Sequenced : run == 2 ? SelfLoopOrderingStrategy.ReverseStacked : SelfLoopOrderingStrategy.Stacked);
			var first = model.PortCount;
			for (var i = 0; i < 15; i++)
				SelfLoopPort(model, node, PortSide.Undefined);
			for (var i = 0; i < 6; i++)
				SelfLoopEdge(model, first + 2 * i, first + 2 * i + 1);
			SelfLoopEdge(model, first + 12, first + 13);
			SelfLoopEdge(model, first + 13, first + 14);
			SelfLoopEdge(model, SelfLoopPort(model, node, PortSide.East), SelfLoopPort(model, other, PortSide.West));
			SelfLoopEdge(model, SelfLoopPort(model, other, PortSide.East), SelfLoopPort(model, node, PortSide.West));

			preProcessor.Process(model, graph);
			var layer = model.AddLayer(graph);
			lists.Add(model.Layers(graph), layer);
			model.SetLayer(node, layer);
			model.SetLayer(other, layer);
			restorer.Process(graph);

			var ports = model.Ports(node);
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var port = lists.Get(ports, p);
				sum = Mix(sum, port);
				sum = Mix(sum, (int)model.Side(port));
			}

			var loops = model.SelfLoopHolders.SLHyperLoops(model.NodeSelfLoopHolder(node));
			for (var l = 0; l < lists.Count(loops); l++)
				sum = Mix(sum, (int)model.SelfHyperLoops.SelfLoopTypeOf(lists.Get(loops, l)));
		}

		return sum;
	}

	/// <summary>
	/// The routes and labels of the self loops of <see cref="SelfLoops"/>'s node in each of its three runs, three of the
	/// loops with labels and the last run in a vertical layout: the loops routed round the node, put back with the node
	/// placed, and the node's margins, on one scratch.
	/// </summary>
	private static int SelfLoopRoutes()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var preProcessor = new SelfLoopPreProcessor();
		var restorer = new SelfLoopPortRestorer(scratch);
		var router = new SelfLoopRouter(scratch);
		var sum = 0;
		for (var run = 0; run < 3; run++)
		{
			model.Reset();
			var lists = model.Lists;
			var graph = model.AddGraph(-1);
			model.SetGraphDirection(graph, run == 2 ? Direction.Down : Direction.Right);
			model.NewGraphRandom(graph, 1);
			var node = model.AddNode(graph);
			var other = model.AddNode(graph);
			lists.Add(model.LayerlessNodes(graph), node);
			lists.Add(model.LayerlessNodes(graph), other);
			model.SetPortConstraints(node, PortConstraints.Free);
			model.SetOriginalPortConstraints(node, PortConstraints.Free);
			model.SetNodeSelfLoopDistribution(node, run == 0 ? SelfLoopDistributionStrategy.Equally : run == 1 ? SelfLoopDistributionStrategy.North : SelfLoopDistributionStrategy.NorthSouth);
			model.SetNodeSelfLoopOrdering(node, run == 1 ? SelfLoopOrderingStrategy.Sequenced : run == 2 ? SelfLoopOrderingStrategy.ReverseStacked : SelfLoopOrderingStrategy.Stacked);
			var first = model.PortCount;
			for (var i = 0; i < 15; i++)
				SelfLoopPort(model, node, PortSide.Undefined);
			for (var i = 0; i < 6; i++)
				SelfLoopEdge(model, first + 2 * i, first + 2 * i + 1);
			SelfLoopEdge(model, first + 12, first + 13);
			SelfLoopEdge(model, first + 13, first + 14);
			SelfLoopEdge(model, SelfLoopPort(model, node, PortSide.East), SelfLoopPort(model, other, PortSide.West));
			SelfLoopEdge(model, SelfLoopPort(model, other, PortSide.East), SelfLoopPort(model, node, PortSide.West));
			SelfLoopLabel(model, 0, 30, 12);
			SelfLoopLabel(model, 3, 18.5, 9);
			SelfLoopLabel(model, 3, 7, 4);
			SelfLoopLabel(model, 6, 44, 10);

			preProcessor.Process(model, graph);
			var layer = model.AddLayer(graph);
			lists.Add(model.Layers(graph), layer);
			model.SetLayer(node, layer);
			model.SetLayer(other, layer);
			restorer.Process(graph);

			model.NodeWidth[node] = 120;
			model.NodeHeight[node] = 60;
			var ports = model.Ports(node);
			for (var p = 0; p < lists.Count(ports); p++)
			{
				var port = lists.Get(ports, p);
				var side = model.Side(port);
				model.PortX[port] = side == PortSide.East ? 120 : side == PortSide.West ? 0 : 7.5 * p;
				model.PortY[port] = side == PortSide.South ? 60 : side == PortSide.North ? 0 : 3.25 * p;
			}

			router.Process(graph);
			for (var m = 0; m < 4; m++)
				sum = Mix(sum, Code(model.NodeMargin[node * 4 + m]));
			model.NodeX[node] = 11.5;
			model.NodeY[node] = -4;
			SelfLoopPostProcessor.Process(model, graph);
			sum = MixBends(model, sum);
			for (var label = 0; label < model.LabelCount; label++)
				sum = Mix(sum, Code(model.LabelX[label]) + Code(model.LabelY[label]));
		}

		return sum;
	}

	private static void SelfLoopLabel(RrkModel model, int edge, double width, double height)
	{
		var label = model.AddLabel();
		model.LabelWidth[label] = width;
		model.LabelHeight[label] = height;
		model.Lists.Add(model.EdgeLabels(edge), label);
	}

	private static int SelfLoopPort(RrkModel model, int node, PortSide side)
	{
		var port = model.AddPort();
		model.SetSide(port, side);
		model.SetNode(port, node);
		return port;
	}

	private static void SelfLoopEdge(RrkModel model, int source, int target)
	{
		var edge = model.AddEdge();
		model.SetSource(edge, source);
		model.SetTarget(edge, target);
	}

	/// <summary>
	/// The end labels of two graphs on one scratch, each twice: a vertical one whose east cells move apart, one of them
	/// ending where another ends, and a horizontal one where the head labels of two edges meet at one port and are sorted.
	/// </summary>
	private static int EndLabels()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var preprocessor = new EndLabelPreprocessor();
		var sorter = new EndLabelSorter(scratch);
		var postprocessor = new EndLabelPostprocessor(scratch);
		var sum = 0;
		for (var round = 0; round < 4; round++)
		{
			model.Reset();
			var graph = model.AddGraph(-1);
			model.SetGraphDirection(graph, round % 2 == 0 ? Direction.Down : Direction.Right);
			model.GraphSpacing[graph * RrkModel.SpacingOptions + (int)SpacingOption.EdgeLabel] = 2 + round;
			model.GraphSpacing[graph * RrkModel.SpacingOptions + (int)SpacingOption.LabelLabel] = 1;
			var first = model.AddLayer(graph);
			var second = model.AddLayer(graph);
			model.Lists.Add(model.Layers(graph), first);
			model.Lists.Add(model.Layers(graph), second);
			var a = RouteNode(model, graph, first, 40, 0);
			model.NodeHeight[a] = 30;
			var b = RouteNode(model, graph, second, 40, 10.5);
			model.NodeHeight[b] = 30;
			if (round % 2 == 0)
			{
				for (var i = 0; i < 3; i++)
					EndLabelEdge(model, RoutePort(model, a, PortSide.East, 40, i), RoutePort(model, b, PortSide.West, 0, i), EdgeLabelPlacement.Tail, 10, 5 - i * 2);
			}
			else
			{
				var c = RouteNode(model, graph, first, 40, 50);
				var target = RoutePort(model, b, PortSide.West, 0, 15);
				EndLabelEdge(model, RoutePort(model, c, PortSide.East, 40, 10), target, EdgeLabelPlacement.Head, 8, 6);
				EndLabelEdge(model, RoutePort(model, a, PortSide.East, 40, 10), target, EdgeLabelPlacement.Head, 12.25, 4);
			}

			preprocessor.Process(scratch, graph);
			for (var node = 0; node < model.NodeCount; node++)
			{
				for (var side = 0; side < 4; side++)
					sum = Mix(sum, Code(model.NodeMargin[node * 4 + side]));
			}

			model.NodeX[b] = 100;
			sorter.Process(graph);
			postprocessor.Process(graph);
			for (var label = 0; label < model.LabelCount; label++)
				sum = Mix(sum, Code(model.LabelX[label]) + Code(model.LabelY[label]));
		}

		return sum;
	}

	/// <summary>
	/// The box layout of four boxes on one scratch, four times: in rows of the default aspect ratio, and expanded under
	/// a set padding, spacing, aspect ratio and minimum size, with the content of a box that grows moved by its alignment.
	/// </summary>
	private static int Box()
	{
		var scratch = new RrkScratch();
		var graph = scratch.Graph;
		var sum = 0;
		for (var round = 0; round < 4; round++)
		{
			graph.Reset();
			var root = graph.AddNode(-1, 0, 0);
			graph.SetBox(root);
			graph.AddNode(root, 100, 20.5);
			var b = graph.AddNode(root, 30, 30);
			graph.AddNode(root, 50, 10);
			graph.AddNode(root, 30, 30);
			graph.AddNode(b, 10, 10);
			if (round % 2 == 1)
			{
				graph.SetExpandNodes(root, true);
				graph.SetPadding(root, 34, 15, 15, 10);
				graph.SetSpacing(root, SpacingOption.NodeNode, 50);
				graph.SetMinimumSize(root, 70.484375, 0);
				graph.SetAspectRatio(root, 2);
				graph.SetContentAlignmentBits(b, (1 << (int)ContentAlignment.HCenter) | (1 << (int)ContentAlignment.VBottom));
			}

			scratch.Box.Layout(root);
			for (var node = 0; node < graph.NodeCount; node++)
			{
				sum = Mix(sum, Code(graph.X[node]) + Code(graph.Y[node]));
				sum = Mix(sum, Code(graph.Width[node]) + Code(graph.Height[node]));
			}
		}

		return sum;
	}

	/// <summary>
	/// The hierarchical port processors, the inverted ports and the hyperedge merger on one scratch, twice: a node with
	/// fixed sides and an edge into its east port and one out of its west port, west dummies chained by their positions
	/// under a fixed order, a north dummy replaced in the layers next to its nodes under fixed sides and its replacement
	/// widened, west dummies moved to their positions, and two long edge dummies of one hyperedge merged.
	/// </summary>
	private static int HierarchicalPorts()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var constraints = new HierarchicalPortConstraintProcessor(scratch);
		var inverted = new InvertedPortProcessor();
		var sizes = new HierarchicalPortDummySizeProcessor();
		var merger = new HyperedgeDummyMerger();
		var sum = 0;
		for (var round = 0; round < 2; round++)
		{
			model.Reset();
			var graph = model.AddGraph(-1);
			var l0 = PortsLayer(model, graph);
			var l1 = PortsLayer(model, graph);
			var l2 = PortsLayer(model, graph);
			model.SetSpacing(graph, SpacingOption.EdgeEdgeBetweenLayers, 10 + round);
			model.SetGraphPortConstraints(graph, PortConstraints.FixedPos);
			model.GraphPadding[graph * 4 + RrkModel.Top] = 5;
			model.GraphOffsetY[graph] = 3;

			var a = PortsNode(model, graph, l0, NodeType.Normal);
			var c = PortsNode(model, graph, l1, NodeType.Normal);
			model.SetPortConstraints(c, PortConstraints.FixedSide);
			var b = PortsNode(model, graph, l2, NodeType.Normal);
			var cWest = PortOf(model, c, PortSide.West);
			PortsEdge(model, PortOf(model, a, PortSide.East), PortOf(model, c, PortSide.East));
			PortsEdge(model, cWest, PortOf(model, b, PortSide.West));

			var origin = model.AddPort();
			var north = PortsNode(model, graph, l1, NodeType.ExternalPort);
			model.SetExtPortSide(north, PortSide.North);
			model.SetOriginPort(north, origin);
			PortsEdge(model, PortOf(model, a, PortSide.East), PortOf(model, north, PortSide.West));
			PortsEdge(model, PortOf(model, north, PortSide.East), PortOf(model, b, PortSide.West));
			for (var i = 0; i < 3; i++)
			{
				var west = PortsNode(model, graph, l0, NodeType.ExternalPort);
				model.SetExtPortSide(west, PortSide.West);
				model.NodePortRatioOrPosition[west] = (i * 7 + round) % 3 * 10.5;
				model.NodePortAnchorY[west] = i;
			}

			var source = PortOf(model, a, PortSide.East);
			for (var i = 0; i < 2; i++)
			{
				var dummy = PortsNode(model, graph, l1, NodeType.LongEdge);
				var input = PortOf(model, dummy, PortSide.West);
				var output = PortOf(model, dummy, PortSide.East);
				PortsEdge(model, source, input);
				PortsEdge(model, output, PortOf(model, b, PortSide.West));
				model.SetLongEdgeSource(dummy, source);
			}

			inverted.Process(model, graph);
			constraints.Process(graph);
			merger.Process(model, graph);
			sizes.Process(model, graph);
			HierarchicalPortPositionProcessor.Process(model, graph);

			var layers = model.Layers(graph);
			for (var l = 0; l < model.Lists.Count(layers); l++)
			{
				var nodes = model.LayerNodes(model.Lists.Get(layers, l));
				sum = Mix(sum, model.Lists.Count(nodes));
				for (var n = 0; n < model.Lists.Count(nodes); n++)
				{
					var node = model.Lists.Get(nodes, n);
					sum = Mix(sum, node);
					sum = Mix(sum, (int)model.TypeOf(node));
					sum = Mix(sum, Code(model.NodeY[node]) + Code(model.NodeWidth[node]));
					sum = Mix(sum, model.InLayerSuccessors(node) < 0 ? -1 : model.Lists.Count(model.InLayerSuccessors(node)));
					sum = Mix(sum, model.LongEdgeSource(node) + model.LongEdgeTarget(node));
				}
			}

			sum = Mix(sum, model.Lists.Count(model.ExtPortReplacedDummies(graph)));
		}

		return sum;
	}

	/// <summary>
	/// The hierarchical port router on one scratch, twice: under fixed sides and then fixed positions, a north and a south
	/// dummy replaced next to their nodes, put back on the graph's border with their edges routed above and below it, and
	/// a west and an east dummy moved to the border with their slanted segments straightened.
	/// </summary>
	private static int HierarchicalRoutes()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var constraints = new HierarchicalPortConstraintProcessor(scratch);
		var router = new HierarchicalPortOrthogonalEdgeRouter(scratch);
		var sum = 0;
		for (var round = 0; round < 2; round++)
		{
			model.Reset();
			var graph = model.AddGraph(-1);
			var l0 = PortsLayer(model, graph);
			var l1 = PortsLayer(model, graph);
			var l2 = PortsLayer(model, graph);
			model.SetGraphPortConstraints(graph, round == 0 ? PortConstraints.FixedSide : PortConstraints.FixedPos);
			model.SetSpacing(graph, SpacingOption.NodeNode, 20);
			model.SetSpacing(graph, SpacingOption.EdgeEdge, 10 + round);
			model.SetSpacing(graph, SpacingOption.PortPort, 10);
			model.GraphWidth[graph] = 100;
			model.GraphHeight[graph] = 60;
			model.GraphPadding[graph * 4 + RrkModel.Top] = 5;
			model.GraphPadding[graph * 4 + RrkModel.Right] = 4;
			model.GraphOffsetX[graph] = 2;

			var west = PortsNode(model, graph, l0, NodeType.ExternalPort);
			model.SetExtPortSide(west, PortSide.West);
			model.NodeY[west] = 20;
			var a = PortsNode(model, graph, l1, NodeType.Normal);
			model.NodeX[a] = 30;
			var b = PortsNode(model, graph, l2, NodeType.Normal);
			model.NodeX[b] = 70;
			model.NodeY[b] = 40;
			var east = PortsNode(model, graph, l2, NodeType.ExternalPort);
			model.SetExtPortSide(east, PortSide.East);
			model.NodeY[east] = 30;
			model.NodePortRatioOrPosition[east] = 50 + round;
			model.NodePortAnchorY[east] = 1;
			model.NodeExtPortHeight[east] = 8;

			var toA = model.AddEdge();
			model.SetSource(toA, PortOf(model, west, PortSide.East));
			model.SetTarget(toA, PortOf(model, a, PortSide.West));
			model.Lists.Add(model.BendPoints(toA), model.AddPoint(15, 25));
			var toEast = model.AddEdge();
			model.SetSource(toEast, PortOf(model, b, PortSide.East));
			model.SetTarget(toEast, PortOf(model, east, PortSide.West));
			model.Lists.Add(model.BendPoints(toEast), model.AddPoint(85, 33));

			var north = PortsNode(model, graph, l2, NodeType.ExternalPort);
			model.SetExtPortSide(north, PortSide.North);
			model.SetOriginPort(north, model.AddPort());
			model.NodePortAnchorX[north] = 3;
			model.NodePortRatioOrPosition[north] = 40;
			PortsEdge(model, PortOf(model, a, PortSide.East), PortOf(model, north, PortSide.South));
			var south = PortsNode(model, graph, l0, NodeType.ExternalPort);
			model.SetExtPortSide(south, PortSide.South);
			model.SetOriginPort(south, model.AddPort());
			model.NodePortAnchorX[south] = 1;
			model.NodePortRatioOrPosition[south] = 20;
			PortsEdge(model, PortOf(model, south, PortSide.North), PortOf(model, a, PortSide.West));

			constraints.Process(graph);
			for (var node = 0; node < model.NodeCount; node++)
			{
				if (model.ExtPortReplacedDummy(node) < 0)
					continue;
				model.NodeX[node] = 50 + node;
				model.NodeY[node] = 10 + node;
			}

			router.Process(graph, new JavaRandom(round + 1));

			var layers = model.Layers(graph);
			for (var l = 0; l < model.Lists.Count(layers); l++)
			{
				var nodes = model.LayerNodes(model.Lists.Get(layers, l));
				sum = Mix(sum, model.Lists.Count(nodes));
				for (var n = 0; n < model.Lists.Count(nodes); n++)
				{
					var node = model.Lists.Get(nodes, n);
					sum = Mix(sum, node);
					sum = Mix(sum, Code(model.NodeX[node]) + Code(model.NodeY[node]));
				}
			}

			sum = Mix(sum, Code(model.GraphWidth[graph]) + Code(model.GraphHeight[graph]) + Code(model.GraphOffsetY[graph]));
			for (var edge = 0; edge < model.EdgeCount; edge++)
				sum = Mix(sum, model.Source(edge) * 7 + model.Target(edge));
			sum = MixBends(model, sum);
		}

		return sum;
	}

	private static int PortsLayer(RrkModel model, int graph)
	{
		var layer = model.AddLayer(graph);
		model.Lists.Add(model.Layers(graph), layer);
		return layer;
	}

	private static int PortsNode(RrkModel model, int graph, int layer, NodeType type)
	{
		var node = model.AddNode(graph);
		model.SetType(node, type);
		model.SetPortConstraints(node, PortConstraints.Free);
		model.SetLayer(node, layer);
		return node;
	}

	private static int PortOf(RrkModel model, int node, PortSide side)
	{
		var port = model.AddPort();
		model.SetNode(port, node);
		model.SetSide(port, side);
		return port;
	}

	private static void PortsEdge(RrkModel model, int source, int target)
	{
		var edge = model.AddEdge();
		model.SetSource(edge, source);
		model.SetTarget(edge, target);
	}

	private static void EndLabelEdge(RrkModel model, int source, int target, EdgeLabelPlacement placement, double width, double height)
	{
		var edge = model.AddEdge();
		model.SetSource(edge, source);
		model.SetTarget(edge, target);
		var label = model.AddLabel();
		model.SetLabelPlacement(label, placement);
		model.LabelWidth[label] = width;
		model.LabelHeight[label] = height;
		model.Lists.Add(model.EdgeLabels(edge), label);
	}

	private static int MixBends(RrkModel model, int sum)
	{
		for (var edge = 0; edge < model.EdgeCount; edge++)
		{
			var points = model.BendPoints(edge);
			for (var p = 0; p < model.Lists.Count(points); p++)
				sum = Mix(sum, Code(model.PointX[model.Lists.Get(points, p)]) + Code(model.PointY[model.Lists.Get(points, p)]));
		}

		return sum;
	}

	private static int RouteNode(RrkModel model, int graph, int layer, double width, double y)
	{
		var node = TrackNode(model, graph, layer, y);
		model.NodeWidth[node] = width;
		model.LayerWidth[layer] = JavaMath.Max(model.LayerWidth[layer], width);
		return node;
	}

	private static int RoutePort(RrkModel model, int node, PortSide side, double x, double y)
	{
		var port = TrackPort(model, node, side, y);
		model.PortX[port] = x;
		return port;
	}

	private static int TrackNode(RrkModel model, int graph, int layer, double y)
	{
		var node = model.AddNode(graph);
		model.NodeY[node] = y;
		model.SetLayer(node, layer);
		return node;
	}

	private static int TrackPort(RrkModel model, int node, PortSide side, double y)
	{
		var port = model.AddPort();
		model.SetNode(port, node);
		model.SetSide(port, side);
		model.PortY[port] = y;
		return port;
	}

	private static void TrackEdge(RrkModel model, int source, int target)
	{
		var edge = model.AddEdge();
		model.SetSource(edge, source);
		model.SetTarget(edge, target);
	}

	/// <summary>
	/// The layer sweep into a nested graph, twice on one scratch: a node with two ports on each of its east and west sides
	/// whose nested graph has a dummy for each port and two nodes between them, swept from the top-level graph's sweep,
	/// and in the second round a second nested graph of a node with a fixed port order swept on its own, whose dummies
	/// give the node its east ports' order.
	/// </summary>
	private static int NestedSweep()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var log = new JavaRandomLog();
		model.RandomLog = log;
		var sum = 0;
		for (var round = 0; round < 2; round++)
		{
			model.Reset();
			log.Clear();
			var lists = model.Lists;
			var root = SweepGraph(model, -1, 1);
			var rootLayer = lists.Get(model.Layers(root), 0);
			var parent = SweepNode(model, root, rootLayer);
			var nested = SweepGraph(model, parent, 3);
			var nestedLayers = model.Layers(nested);
			for (var i = 0; i < 4; i++)
			{
				var east = i < 2;
				var port = SweepPort(model, parent, east ? PortSide.East : PortSide.West);
				SweepDummy(model, nested, lists.Get(nestedLayers, east ? 2 : 0), port, east ? PortSide.East : PortSide.West);
			}

			var middle = lists.Get(nestedLayers, 1);
			var x = SweepNode(model, nested, middle);
			var y = SweepNode(model, nested, middle);
			var first = model.LayerNodes(lists.Get(nestedLayers, 0));
			var last = model.LayerNodes(lists.Get(nestedLayers, 2));
			SweepEdge(model, lists.Get(first, 0), x);
			SweepEdge(model, lists.Get(first, 1), y);
			SweepEdge(model, x, lists.Get(last, round));
			SweepEdge(model, y, lists.Get(last, 1 - round));

			if (round == 1)
			{
				var fixedNode = SweepNode(model, root, rootLayer);
				model.SetPortConstraints(fixedNode, PortConstraints.FixedOrder);
				var child = SweepGraph(model, fixedNode, 2);
				model.AddGraphProperty(child, GraphProperties.ExternalPorts);
				var childLayers = model.Layers(child);
				var a = SweepNode(model, child, lists.Get(childLayers, 0));
				var b = SweepNode(model, child, lists.Get(childLayers, 0));
				var p0 = SweepPort(model, fixedNode, PortSide.East);
				var p1 = SweepPort(model, fixedNode, PortSide.East);
				var d0 = SweepDummy(model, child, lists.Get(childLayers, 1), p0, PortSide.East);
				var d1 = SweepDummy(model, child, lists.Get(childLayers, 1), p1, PortSide.East);
				SweepEdge(model, a, d1);
				SweepEdge(model, b, d0);
			}

			new LayerSweepCrossingMinimizer(scratch, CrossMinType.Barycenter).Process(root);

			for (var g = 0; g < model.GraphCount; g++)
			{
				var layers = model.Layers(g);
				for (var l = 0; l < lists.Count(layers); l++)
				{
					var nodes = model.LayerNodes(lists.Get(layers, l));
					for (var n = 0; n < lists.Count(nodes); n++)
					{
						var node = lists.Get(nodes, n);
						sum = Mix(sum, node);
						sum = Mix(sum, (int)model.NodePortConstraints(node));
						var ports = model.Ports(node);
						for (var p = 0; p < lists.Count(ports); p++)
							sum = Mix(sum, lists.Get(ports, p));
					}
				}
			}

			sum = Mix(sum, log.Count);
			for (var i = 0; i < log.Count; i++)
				sum = Mix(sum, (int)log.Draw(i) + log.Source(i) * 10);
		}

		return sum;
	}

	private static int SweepGraph(RrkModel model, int parentNode, int layerCount)
	{
		var graph = model.AddGraph(parentNode);
		model.SetGraphHierarchy(graph, HierarchyHandling.IncludeChildren);
		for (var l = 0; l < layerCount; l++)
			model.Lists.Add(model.Layers(graph), model.AddLayer(graph));
		model.NewGraphRandom(graph, 1);
		return graph;
	}

	private static int SweepNode(RrkModel model, int graph, int layer)
	{
		var node = model.AddNode(graph);
		model.SetPortConstraints(node, PortConstraints.Free);
		model.SetLayer(node, layer);
		return node;
	}

	private static int SweepPort(RrkModel model, int node, PortSide side)
	{
		var port = model.AddPort();
		model.SetSide(port, side);
		model.SetNode(port, node);
		return port;
	}

	private static int SweepDummy(RrkModel model, int graph, int layer, int port, PortSide side)
	{
		var dummy = SweepNode(model, graph, layer);
		model.SetType(dummy, NodeType.ExternalPort);
		model.SetExtPortSide(dummy, side);
		model.SetOriginPort(dummy, port);
		model.SetPortDummy(port, dummy);
		model.SetInsideConnections(port, true);
		return dummy;
	}

	/// <summary>
	/// The two-sided greedy switch on a graph of three layers of four nodes laid out on its own, twice on one scratch at
	/// two seeds: crossing edges, an in-layer edge, a successor constraint, a node kept by a north edge, a long-edge dummy
	/// and a node with two free ports on one side.
	/// </summary>
	private static int GreedySwitch()
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var log = new JavaRandomLog();
		model.RandomLog = log;
		var sum = 0;
		for (var run = 0; run < 2; run++)
		{
			model.Reset();
			log.Clear();
			var lists = model.Lists;
			var graph = model.AddGraph(-1);
			model.SetGraphHierarchy(graph, HierarchyHandling.SeparateChildren);
			for (var l = 0; l < 3; l++)
			{
				var layer = model.AddLayer(graph);
				lists.Add(model.Layers(graph), layer);
				for (var n = 0; n < 4; n++)
				{
					var node = model.AddNode(graph);
					model.SetPortConstraints(node, PortConstraints.Free);
					lists.Add(model.LayerlessNodes(graph), node);
					model.SetLayer(node, layer);
				}
			}

			var layers = model.Layers(graph);
			var first = model.LayerNodes(lists.Get(layers, 0));
			var middle = model.LayerNodes(lists.Get(layers, 1));
			var last = model.LayerNodes(lists.Get(layers, 2));
			var north = model.AddPort();
			model.SetSide(north, PortSide.North);
			model.SetNode(north, lists.Get(middle, 2));
			model.SetPortDummy(north, lists.Get(middle, 3));
			model.SetType(lists.Get(last, 1), NodeType.LongEdge);
			for (var l = 0; l < 2; l++)
			{
				var left = model.LayerNodes(lists.Get(layers, l));
				var right = model.LayerNodes(lists.Get(layers, l + 1));
				for (var n = 0; n < 4; n++)
					BarycenterEdge(model, lists.Get(left, n), lists.Get(right, (n * 3 + l + 1) % 4));
			}

			BarycenterEdge(model, lists.Get(first, 0), lists.Get(middle, 0));
			var inLayerSource = model.AddPort();
			model.SetSide(inLayerSource, PortSide.East);
			model.SetNode(inLayerSource, lists.Get(first, 1));
			var inLayerTarget = model.AddPort();
			model.SetSide(inLayerTarget, PortSide.East);
			model.SetNode(inLayerTarget, lists.Get(first, 3));
			var inLayer = model.AddEdge();
			model.SetSource(inLayer, inLayerSource);
			model.SetTarget(inLayer, inLayerTarget);
			model.AddInLayerSuccessor(lists.Get(last, 2), lists.Get(last, 3));
			model.NewGraphRandom(graph, run == 0 ? 1 : 4);
			new LayerSweepCrossingMinimizer(scratch, CrossMinType.TwoSidedGreedySwitch).Process(graph);

			for (var l = 0; l < 3; l++)
			{
				var nodes = model.LayerNodes(lists.Get(layers, l));
				for (var n = 0; n < lists.Count(nodes); n++)
				{
					var node = lists.Get(nodes, n);
					sum = Mix(sum, node);
					sum = Mix(sum, (int)model.NodePortConstraints(node));
					var ports = model.Ports(node);
					for (var p = 0; p < lists.Count(ports); p++)
						sum = Mix(sum, lists.Get(ports, p));
				}
			}

			sum = Mix(sum, log.Count);
			for (var i = 0; i < log.Count; i++)
				sum = Mix(sum, (int)log.Draw(i));
		}

		return sum;
	}

	private static void SweepEdge(RrkModel model, int source, int target)
	{
		var edge = model.AddEdge();
		model.SetSource(edge, SweepPort(model, source, PortSide.East));
		model.SetTarget(edge, SweepPort(model, target, PortSide.West));
	}

	/// <summary>
	/// <c>|=</c>, <c>&amp;=</c> and <c>^=</c> on bools, whose right side runs whatever the left is, and whose result is a
	/// bool that <c>==</c> compares with <c>true</c>.
	/// </summary>
	private static int BoolAssignments()
	{
		var calls = new int[1];
		var sum = 0;
		for (var i = 0; i < 8; i++)
		{
			var any = (i & 1) != 0;
			var all = (i & 2) != 0;
			var odd = (i & 4) != 0;
			any |= Counted(calls, i > 4);
			all &= Counted(calls, i != 6);
			odd ^= Counted(calls, i % 3 == 0);
			sum = Mix(sum, any == true ? 1 : 0);
			sum = Mix(sum, all == true ? 1 : 0);
			sum = Mix(sum, odd == true ? 1 : 0);
		}

		return Mix(sum, calls[0]);
	}

	private static bool Counted(int[] calls, bool value)
	{
		calls[0]++;
		return value;
	}
}

/// <summary>The probes of the node sizes, ports and margins of the new engine.</summary>
internal static class SizesProbe
{
	/// <summary>
	/// Sizes the nodes of a layer twice on one model: a node sized by an inside label and its minimum, nodes with
	/// distributed, centred and crammed ports on each side, and a long-edge dummy; then their margins, the layer's size
	/// and the graph's height, and their places in the layer.
	/// </summary>
	public static int Run(int sum)
	{
		var model = new RrkModel();
		var calculator = new LabelAndNodeSizeProcessor();
		var margins = new InnermostNodeMarginCalculator();
		for (var round = 0; round < 2; round++)
		{
			model.Reset();
			var graph = model.AddGraph(-1);
			model.SetGraphDirection(graph, round == 0 ? Direction.Right : Direction.Down);
			model.GraphPortsSurrounding[graph] = 12;
			var layer = model.AddLayer(graph);
			model.Lists.Add(model.Layers(graph), layer);

			var labelled = AddNode(model, graph, layer, 0, 0);
			model.SetSizeConstraintBits(labelled, (1 << (int)SizeConstraint.NodeLabels) | (1 << (int)SizeConstraint.MinimumSize));
			model.NodeMinimumWidth[labelled] = 43.25;
			model.SetNodeLabelPlacementBits(labelled, (1 << (int)NodeLabelPlacement.HCenter) | (1 << (int)NodeLabelPlacement.VTop) | (1 << (int)NodeLabelPlacement.Inside));
			var label = model.AddLabel();
			model.LabelWidth[label] = 27.25;
			model.LabelHeight[label] = 19;
			model.Lists.Add(model.NodeLabels(labelled), label);
			AddPort(model, labelled, PortSide.West);

			var distributed = AddNode(model, graph, layer, 144.140625, 159);
			for (var i = 0; i < 3; i++)
				AddPort(model, distributed, PortSide.East);
			AddPort(model, distributed, PortSide.West);
			AddPort(model, distributed, PortSide.North);
			AddPort(model, distributed, PortSide.South);
			var centred = AddNode(model, graph, layer, 30, 41.90625);
			model.SetPortAlignment(centred, PortAlignment.Center);
			AddPort(model, centred, PortSide.West);
			AddPort(model, centred, PortSide.West);
			var crammed = AddNode(model, graph, layer, 2, 2);
			AddPort(model, crammed, PortSide.East);
			AddPort(model, crammed, PortSide.East);
			AddPort(model, crammed, PortSide.North);
			var dummy = AddNode(model, graph, layer, 0, 1);
			model.SetType(dummy, NodeType.LongEdge);

			calculator.Process(model, graph);
			margins.Process(model, graph);
			LayerSizeAndGraphHeightCalculator.Process(model, graph);
			LGraphUtil.PlaceNodesHorizontally(model, layer, 3.5);

			for (var node = 0; node < model.NodeCount; node++)
			{
				sum = Mix(sum, Code(model.NodeX[node]));
				sum = Mix(sum, Code(model.NodeWidth[node]));
				sum = Mix(sum, Code(model.NodeHeight[node]));
				for (var side = 0; side < 4; side++)
					sum = Mix(sum, Code(model.NodeMargin[node * 4 + side]));
			}

			for (var port = 0; port < model.PortCount; port++)
			{
				sum = Mix(sum, Code(model.PortX[port]));
				sum = Mix(sum, Code(model.PortY[port]));
			}

			sum = Mix(sum, Code(model.LabelX[label]));
			sum = Mix(sum, Code(model.LabelY[label]));
			sum = Mix(sum, Code(model.LayerWidth[layer]));
			sum = Mix(sum, Code(model.LayerHeight[layer]));
			sum = Mix(sum, Code(model.GraphHeight[graph]));
			sum = Mix(sum, Code(model.GraphOffsetY[graph]));
		}

		return sum;
	}

	private static int AddNode(RrkModel model, int graph, int layer, double width, double height)
	{
		var node = model.AddNode(graph);
		model.NodeWidth[node] = width;
		model.NodeHeight[node] = height;
		model.NodeY[node] = 2.5 * node;
		model.SetPortConstraints(node, PortConstraints.FixedOrder);
		model.SetLayer(node, layer);
		return node;
	}

	private static void AddPort(RrkModel model, int node, PortSide side)
	{
		var port = model.AddPort();
		model.SetNode(port, node);
		model.SetSide(port, side);
	}

	private static int Mix(int sum, int value) => unchecked(sum * 31 + value);

	/// <summary>A double as an int with a sixteenth's precision, the zeros, NaN and the infinities told apart.</summary>
	private static int Code(double value)
	{
		if (double.IsNaN(value))
			return 7777777;
		if (value == double.PositiveInfinity)
			return 8888888;
		if (value == double.NegativeInfinity)
			return -8888888;
		if (value == 0.0)
			return 1.0 / value > 0.0 ? 0 : -9999999;
		return (int)Math.Floor(value * 1048576.0);
	}
}

/// <summary>The probes of the Brandes and Köpf layouts of the new engine.</summary>
internal static class AlignmentsProbe
{
	/// <summary>
	/// Builds the four layouts of a graph of four layers twice on one scratch, then each fixed alignment alone: a long
	/// edge of dummies crossed by a short edge, which is marked, two classes, an inline label dummy, and a node whose
	/// two edges to one neighbour leave in port order. The second round turns edge straightening off. Each round then
	/// places the nodes under each fixed alignment, with <c>favorStraightEdges</c> in the first round and without it in
	/// the second.
	/// </summary>
	public static int Run(int sum)
	{
		var scratch = new RrkScratch();
		var model = scratch.Model;
		var placer = scratch.Layered.NodePlacer;
		for (var round = 0; round < 2; round++)
		{
			model.Reset();
			var graph = model.AddGraph(-1);
			model.SetGraphDirection(graph, Direction.Right);
			model.SetSpacing(graph, SpacingOption.EdgeLabel, 2);
			if (round == 1)
				model.SetEdgeStraightening(graph, EdgeStraighteningStrategy.None);
			var layers = new int[4];
			for (var l = 0; l < 4; l++)
			{
				layers[l] = model.AddLayer(graph);
				model.Lists.Add(model.Layers(graph), layers[l]);
			}

			var a = AddNode(model, graph, layers[0], 30, NodeType.Normal);
			var b = AddNode(model, graph, layers[0], 12.5, NodeType.Normal);
			var d1 = AddNode(model, graph, layers[1], 1, NodeType.LongEdge);
			var c = AddNode(model, graph, layers[1], 41.25, NodeType.Normal);
			var label = AddNode(model, graph, layers[1], 22.5, NodeType.Label);
			var x = AddNode(model, graph, layers[2], 17, NodeType.Normal);
			var d2 = AddNode(model, graph, layers[2], 1, NodeType.LongEdge);
			var y = AddNode(model, graph, layers[2], 60, NodeType.Normal);
			var z = AddNode(model, graph, layers[3], 25, NodeType.Normal);
			var w = AddNode(model, graph, layers[3], 8, NodeType.Normal);
			model.NodeMargin[c * 4 + RrkModel.Top] = 4.4;
			model.NodeMargin[y * 4 + RrkModel.Bottom] = 2.75;

			Connect(model, a, 5, d1, 0);
			Connect(model, d1, 0, d2, 0);
			Connect(model, d2, 0, z, 12);
			Connect(model, c, 20, x, 8);
			Connect(model, a, 25, c, 3);
			Connect(model, a, 28, c, 38);
			var labelled = Connect(model, b, 6, label, 0);
			Connect(model, label, 0, y, 50);
			Connect(model, y, 10, w, 4);
			Connect(model, x, 9, w, 6);

			var labels = model.Lists.Create();
			model.SetRepresentedLabels(label, labels);
			var text = model.AddLabel();
			model.SetInline(text, true);
			model.Lists.Add(labels, text);
			model.SetNodeOriginEdge(label, labelled);
			model.EdgeThickness[labelled] = 1;
			LabelSideSelector.ApplyLabelSide(model, label, LabelSide.Below);

			for (var alignment = 0; alignment < 6; alignment++)
			{
				placer.PlaceLayouts(model, graph, (FixedAlignment)alignment);
				for (var i = 0; i < placer.LayoutCount; i++)
				{
					var bal = placer.Layout(i);
					sum = Mix(sum, Code(bal.LayoutSize()));
					for (var node = 0; node < model.NodeCount; node++)
					{
						var id = model.NodeId[node];
						sum = Mix(sum, Code(bal.Y[id]));
						sum = Mix(sum, Code(bal.InnerShift[id]));
						sum = Mix(sum, model.NodeId[bal.Root[id]]);
						sum = Mix(sum, bal.Su[id] ? 1 : 0);
					}
				}

				for (var edge = 0; edge < model.EdgeCount; edge++)
					sum = Mix(sum, placer.IsMarked(edge) ? edge + 1 : 0);
			}

			sum = Mix(sum, BKNodePlacer.GetEdge(model, a, c));

			for (var alignment = 0; alignment < 6; alignment++)
			{
				model.SetGraphFixedAlignment(graph, (FixedAlignment)alignment);
				model.SetFavorStraightEdges(graph, round == 0);
				placer.Process(model, graph);
				sum = Mix(sum, placer.Chosen == placer.Balanced ? 1 : 0);
				for (var node = 0; node < model.NodeCount; node++)
					sum = Mix(sum, Code(model.NodeY[node]));
			}
		}

		return sum;
	}

	private static int AddNode(RrkModel model, int graph, int layer, double height, NodeType type)
	{
		var node = model.AddNode(graph);
		model.SetType(node, type);
		model.NodeWidth[node] = 10;
		model.NodeHeight[node] = height;
		model.SetLayer(node, layer);
		return node;
	}

	private static int Connect(RrkModel model, int source, double sourceY, int target, double targetY)
	{
		var sourcePort = model.AddPort();
		model.SetNode(sourcePort, source);
		model.SetSide(sourcePort, PortSide.East);
		model.PortY[sourcePort] = sourceY;
		var targetPort = model.AddPort();
		model.SetNode(targetPort, target);
		model.SetSide(targetPort, PortSide.West);
		model.PortY[targetPort] = targetY;
		var edge = model.AddEdge();
		model.SetSource(edge, sourcePort);
		model.SetTarget(edge, targetPort);
		return edge;
	}

	private static int Mix(int sum, int value) => unchecked(sum * 31 + value);

	/// <summary>A double as an int with a sixteenth's precision, the zeros, NaN and the infinities told apart.</summary>
	private static int Code(double value)
	{
		if (double.IsNaN(value))
			return 7777777;
		if (value == double.PositiveInfinity)
			return 8888888;
		if (value == double.NegativeInfinity)
			return -8888888;
		if (value == 0.0)
			return 1.0 / value > 0.0 ? 0 : -9999999;
		return (int)Math.Floor(value * 1048576.0);
	}
}

/// <summary>Comparers that mix each comparison they are asked into a sum, so a probe sees the order of the comparisons.</summary>
internal sealed class AskedComparisons
{
	private readonly int[] _keys;
	private int _sum;

	public AskedComparisons(int[] keys)
	{
		_keys = keys;
	}

	public int Sum => _sum;

	public int ByKey(int left, int right)
	{
		_sum = unchecked(_sum * 31 + left * 1000 + right);
		return _keys[left] - _keys[right];
	}

	/// <summary>The keys modulo 3 as a cycle, 0 before 1 before 2 before 0, which is not a total order.</summary>
	public int ByCycle(int left, int right)
	{
		_sum = unchecked(_sum * 31 + left * 1000 + right);
		var a = _keys[left] % 3;
		var b = _keys[right] % 3;
		return a == b ? 0 : (a + 1) % 3 == b ? -1 : 1;
	}
}

/// <summary>The probe of the centre label processors of the new engine.</summary>
internal static class LabelsProbe
{
	/// <summary>
	/// Twice on one model and one set of processors, once left to right and once upwards: an edge over four layers with
	/// a label dummy of two labels in its first, which <c>LabelDummySwitcher</c> moves to the middle, a run of two label
	/// dummies, and end labels at two ports of one node; then the sides <c>LabelSideSelector</c> gives them, and the
	/// boxes <c>LabelDummyRemover</c> gives the labels.
	/// </summary>
	public static int Run(int sum)
	{
		var model = new RrkModel();
		var switcher = new LabelDummySwitcher();
		var selector = new LabelSideSelector();
		for (var round = 0; round < 2; round++)
		{
			model.Reset();
			var graph = model.AddGraph(-1);
			model.SetGraphDirection(graph, round == 0 ? Direction.Right : Direction.Up);
			model.SetSpacing(graph, SpacingOption.EdgeLabel, 2);
			model.SetSpacing(graph, SpacingOption.LabelLabel, 3 + round);
			var layers = new int[5];
			for (var l = 0; l < 5; l++)
			{
				layers[l] = model.AddLayer(graph);
				model.Lists.Add(model.Layers(graph), layers[l]);
			}

			var a = AddNode(model, graph, layers[0], NodeType.Normal);
			var b = AddNode(model, graph, layers[4], NodeType.Normal);
			var c = AddNode(model, graph, layers[2], NodeType.Normal);
			var edge = Connect(model, a, b);
			var first = AddLabel(model, 30 + round, 10, true, EdgeLabelPlacement.Center);
			var second = AddLabel(model, 20, 6 + round, true, EdgeLabelPlacement.Center);
			var labelDummy = AddNode(model, graph, layers[1], NodeType.Label);
			model.SetNodeOriginEdge(labelDummy, edge);
			model.SetRepresentedLabels(labelDummy, model.Lists.Create());
			model.Lists.Add(model.RepresentedLabels(labelDummy), first);
			model.Lists.Add(model.RepresentedLabels(labelDummy), second);
			var rest = LongEdgeSplitter.SplitEdge(model, edge, labelDummy);
			model.NodeHeight[labelDummy] = 19 + round;
			model.NodeWidth[labelDummy] = 30 + round;
			rest = LongEdgeSplitter.SplitEdge(model, rest, AddNode(model, graph, layers[2], NodeType.LongEdge));
			LongEdgeSplitter.SplitEdge(model, rest, AddNode(model, graph, layers[3], NodeType.LongEdge));

			var upper = Pair(model, graph, layers, a, c);
			var lower = Pair(model, graph, layers, a, c);
			var tail = AddLabel(model, 5, 5, false, EdgeLabelPlacement.Tail);
			model.Lists.Add(model.EdgeLabels(Connect(model, a, c)), tail);
			var otherTail = AddLabel(model, 5, 5, false, EdgeLabelPlacement.Tail);
			model.Lists.Add(model.EdgeLabels(Connect(model, a, c)), otherTail);

			switcher.Process(model, graph);
			selector.Process(model, graph);
			sum = Mix(sum, model.LayerIndex(model.Layer(labelDummy)));
			sum = Mix(sum, (int)model.NodeLabelSide(labelDummy));
			sum = Mix(sum, (int)model.NodeLabelSide(upper));
			sum = Mix(sum, (int)model.NodeLabelSide(lower));
			sum = Mix(sum, (int)model.LabelSideOf(tail));
			sum = Mix(sum, (int)model.LabelSideOf(otherTail));
			sum = Mix(sum, Code(model.NodeHeight[labelDummy]));
			sum = Mix(sum, Code(model.PortY[model.Lists.Get(model.Ports(labelDummy), 0)]));

			model.NodeX[labelDummy] = 100.25;
			model.NodeY[labelDummy] = 50.5;
			LabelDummyRemover.Process(model, graph);
			sum = Mix(sum, Code(model.LabelX[first]) + Code(model.LabelY[first]));
			sum = Mix(sum, Code(model.LabelX[second]) + Code(model.LabelY[second]));
			sum = Mix(sum, model.Lists.Count(model.EdgeLabels(edge)));
			sum = Mix(sum, model.Lists.Count(model.LayerNodes(model.Layer(labelDummy))));
		}

		return sum;
	}

	/// <summary>A label dummy of a new edge from <paramref name="source"/> to <paramref name="target"/> in the layer between them, with one label that is not inline.</summary>
	private static int Pair(RrkModel model, int graph, int[] layers, int source, int target)
	{
		var edge = Connect(model, source, target);
		var dummy = AddNode(model, graph, layers[1], NodeType.Label);
		model.SetNodeOriginEdge(dummy, edge);
		model.SetRepresentedLabels(dummy, model.Lists.Create());
		model.Lists.Add(model.RepresentedLabels(dummy), AddLabel(model, 12, 8, false, EdgeLabelPlacement.Center));
		LongEdgeSplitter.SplitEdge(model, edge, dummy);
		model.NodeHeight[dummy] = 12;
		return dummy;
	}

	private static int AddNode(RrkModel model, int graph, int layer, NodeType type)
	{
		var node = model.AddNode(graph);
		model.SetType(node, type);
		model.SetLayer(node, layer);
		return node;
	}

	private static int Connect(RrkModel model, int source, int target)
	{
		var sourcePort = model.AddPort();
		model.SetSide(sourcePort, PortSide.East);
		model.SetNode(sourcePort, source);
		var targetPort = model.AddPort();
		model.SetSide(targetPort, PortSide.West);
		model.SetNode(targetPort, target);
		var edge = model.AddEdge();
		model.SetSource(edge, sourcePort);
		model.SetTarget(edge, targetPort);
		return edge;
	}

	private static int AddLabel(RrkModel model, double width, double height, bool inline, EdgeLabelPlacement placement)
	{
		var label = model.AddLabel();
		model.LabelWidth[label] = width;
		model.LabelHeight[label] = height;
		model.SetInline(label, inline);
		model.SetLabelPlacement(label, placement);
		return label;
	}

	private static int Mix(int sum, int value) => unchecked(sum * 31 + value);

	private static int Code(double value) => (int)Math.Floor(value * 1048576.0);
}
