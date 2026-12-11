using SplashTheMusical.Common;
using SplashTheMusical.Tests.Transpile.Samples;

namespace SplashTheMusical.Tests.Transpile.Probe;

/// <summary>
/// What the transpiler's tests run in .NET and in each target: every probe gives one <c>int</c>, and a target passes
/// when it gives .NET's. It is the top unit of the tests' three, over the samples and over Common, as the core is over
/// the engine and the layout project.
/// </summary>
internal static class TranspileProbe
{
	public const int Count = 15;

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
		_ => Bulk(),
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
}
