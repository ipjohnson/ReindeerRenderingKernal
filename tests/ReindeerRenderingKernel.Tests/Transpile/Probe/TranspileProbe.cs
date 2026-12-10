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
	public const int Count = 8;

	public static int Run(int index)
	{
		if (index == 0)
			return RandomInts(1);
		if (index == 1)
			return RandomInts(-7);
		if (index == 2)
			return RandomBounded(42);
		if (index == 3)
			return RandomDoubles(2026);
		if (index == 4)
			return Words();
		if (index == 5)
			return Numbers(5);
		if (index == 6)
			return Sorted(9);
		return Arrays(3);
	}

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
}
