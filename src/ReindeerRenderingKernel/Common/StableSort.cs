// SPDX-License-Identifier: MIT
namespace ReindeerRenderingKernel;

/// <summary>A comparer of two ids, as <c>java.util.Comparator</c>'s <c>compare</c>.</summary>
internal delegate int IntComparison(int left, int right);

/// <summary>
/// The merge sort of GWT's emulation of <c>java.util.Arrays.sort(Object[], Comparator)</c>, which elkjs runs for
/// <c>Arrays.sort</c>, <c>Collections.sort</c> and <c>List.sort</c>. It sorts runs under 7 by insertion and skips a
/// merge whose halves are in order, so it asks a comparer the same comparisons in the same order as GWT does. That
/// matters for a comparer that is not a total order.
/// </summary>
internal static class StableSort
{
	private const int InsertionLimit = 7;

	/// <summary>Sorts <paramref name="items"/> stably. <paramref name="temp"/> is at least as long and is overwritten.</summary>
	public static void Sort(Span<int> items, Span<int> temp, IntComparison compare)
	{
		if (temp.Length < items.Length)
			throw new ArgumentException("The temp span is shorter than the items.");
		items.CopyTo(temp);
		MergeSort(temp, items, 0, items.Length, compare);
	}

	/// <summary>Sorts <paramref name="array"/> from low to high, where <paramref name="temp"/> holds the same elements.</summary>
	private static void MergeSort(Span<int> temp, Span<int> array, int low, int high, IntComparison compare)
	{
		var length = high - low;
		if (length < InsertionLimit)
		{
			InsertionSort(array, low, high, compare);
			return;
		}

		var middle = low + ((high - low) >> 1);
		MergeSort(array, temp, low, middle, compare);
		MergeSort(array, temp, middle, high, compare);
		if (compare(temp[middle - 1], temp[middle]) <= 0)
		{
			temp.Slice(low, length).CopyTo(array.Slice(low));
			return;
		}

		var top = middle;
		var from = low;
		for (var to = low; to < high; to++)
		{
			if (top >= high || (from < middle && compare(temp[from], temp[top]) <= 0))
				array[to] = temp[from++];
			else
				array[to] = temp[top++];
		}
	}

	private static void InsertionSort(Span<int> array, int low, int high, IntComparison compare)
	{
		for (var i = low + 1; i < high; i++)
		{
			for (var j = i; j > low && compare(array[j - 1], array[j]) > 0; j--)
			{
				var held = array[j];
				array[j] = array[j - 1];
				array[j - 1] = held;
			}
		}
	}
}
