// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// The arrays the new engine reuses between calls, so a call allocates none once they are long enough. An array grows
/// by doubling and never shrinks. A run resets its counts and keeps the arrays.
/// </summary>
internal sealed class RrkScratch
{
	private const int FirstLength = 16;

	/// <summary>The length an empty array first grows to.</summary>
	private const int FirstGrowth = 4;

	/// <summary>The array of no ints, which an array field holds until <see cref="GrowInts"/> first grows it.</summary>
	public static readonly int[] NoInts = [];

	/// <summary>The array of no doubles, which an array field holds until <see cref="GrowDoubles"/> first grows it.</summary>
	public static readonly double[] NoDoubles = [];

	/// <summary>The array of no bools, which an array field holds until <see cref="GrowBools"/> first grows it.</summary>
	public static readonly bool[] NoBools = [];

	private int[] _sort = new int[FirstLength];

	/// <summary>The graph model of a run, which the run resets and fills.</summary>
	public readonly RrkModel Model = new RrkModel();

	/// <summary>The graph mermaid gives ELK, which the runs import from and write their results to.</summary>
	public readonly RrkGraph Graph = new RrkGraph();

	public readonly ElkGraphImporter Importer = new ElkGraphImporter();

	public readonly ElkGraphLayoutTransferrer Transferrer = new ElkGraphLayoutTransferrer();

	/// <summary>The drivers that run each graph's processors, which <see cref="LayeredLayoutProvider"/> calls.</summary>
	public readonly ElkLayered Layered;

	/// <summary>The layout of a node whose algorithm is <c>elk.box</c>.</summary>
	public readonly BoxLayoutProvider Box;

	public RrkScratch()
	{
		Layered = new ElkLayered(this);
		Box = new BoxLayoutProvider(this);
	}

	/// <summary>The length of the array <see cref="Sort"/> works in, which a test reads to see that it grew.</summary>
	public int SortLength => _sort.Length;

	/// <summary>Sorts ids with the engine's one sort, <see cref="StableSort"/>, in this scratch's array.</summary>
	public void Sort(Span<int> items, IntComparison compare)
	{
		_sort = GrowInts(_sort, items.Length);
		StableSort.Sort(items, _sort, compare);
	}

	/// <summary>Sorts a list of <see cref="RrkModel.Lists"/> in place with <see cref="Sort"/>, as <c>Collections.sort</c> sorts a list.</summary>
	public void SortList(RrkLists lists, int list, IntComparison compare)
	{
		var start = lists.Start(list);
		var count = lists.Count(list);
		Sort(lists.Items.AsSpan(start, count), compare);
	}

	/// <summary>The array itself when it holds <paramref name="length"/>, or a copy of it doubled until it does.</summary>
	public static int[] GrowInts(int[] array, int length)
	{
		if (array.Length >= length)
			return array;
		var grown = new int[GrownLength(array.Length, length)];
		Array.Copy(array, grown, array.Length);
		return grown;
	}

	/// <summary>The array itself when it holds <paramref name="length"/>, or a copy of it doubled until it does.</summary>
	public static double[] GrowDoubles(double[] array, int length)
	{
		if (array.Length >= length)
			return array;
		var grown = new double[GrownLength(array.Length, length)];
		Array.Copy(array, grown, array.Length);
		return grown;
	}

	/// <summary>The array itself when it holds <paramref name="length"/>, or a copy of it doubled until it does.</summary>
	public static bool[] GrowBools(bool[] array, int length)
	{
		if (array.Length >= length)
			return array;
		var grown = new bool[GrownLength(array.Length, length)];
		Array.Copy(array, grown, array.Length);
		return grown;
	}

	private static int GrownLength(int current, int length)
	{
		var grown = current < FirstGrowth ? FirstGrowth : current;
		while (grown < length)
			grown *= 2;
		return grown;
	}
}
