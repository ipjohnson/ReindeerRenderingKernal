using SplashTheMusical.Common;

namespace SplashTheMusical.Tests.Transpile.Samples;

internal delegate int IntComparison(int left, int right);

/// <summary>A stable merge sort over spans with a comparer, the shape the layered engine sorts with.</summary>
internal static class SampleSort
{
	public static void Sort(Span<int> items, Span<int> scratch, IntComparison compare)
	{
		if (items.Length < 2)
			return;
		var middle = items.Length / 2;
		Sort(items.Slice(0, middle), scratch, compare);
		Sort(items.Slice(middle), scratch, compare);
		Merge(items, middle, scratch, compare);
	}

	public static int CompareByLastDigit(int left, int right) => left % 10 - right % 10;

	/// <summary>Fisher and Yates' shuffle, drawn from a type of the unit below this one.</summary>
	public static void Shuffle(Span<int> items, JavaRandom random)
	{
		for (var i = items.Length - 1; i > 0; i--)
		{
			var other = random.NextIntBounded(i + 1);
			var held = items[i];
			items[i] = items[other];
			items[other] = held;
		}
	}

	private static void Merge(Span<int> items, int middle, Span<int> scratch, IntComparison compare)
	{
		var left = 0;
		var right = middle;
		var count = 0;
		while (left < middle && right < items.Length)
		{
			if (compare(items[right], items[left]) < 0)
				scratch[count++] = items[right++];
			else
				scratch[count++] = items[left++];
		}
		while (left < middle)
			scratch[count++] = items[left++];
		while (right < items.Length)
			scratch[count++] = items[right++];
		for (var i = 0; i < count; i++)
			items[i] = scratch[i];
	}
}
