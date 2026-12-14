// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>BinaryIndexedTree</c>: a Fenwick tree that counts entries at the indices 0 to <c>maxNum - 1</c> and sums the
/// entries before an index. <see cref="Reset"/> makes it a new tree of another size and keeps its arrays.
/// </summary>
internal sealed class BinaryIndexedTree
{
	private const int FirstLength = 16;

	private int[] _binarySums = RrkScratch.NoInts;
	private int[] _numsPerIndex = RrkScratch.NoInts;
	private int _size;
	private int _maxNum;

	public BinaryIndexedTree(int maxNum)
	{
		Reset(maxNum);
	}

	/// <summary>Empties the tree for <paramref name="maxNum"/> indices, as <c>new BinaryIndexedTree(maxNum)</c>.</summary>
	public void Reset(int maxNum)
	{
		_maxNum = maxNum;
		_binarySums = RrkScratch.GrowInts(_binarySums, maxNum + 1);
		_numsPerIndex = RrkScratch.GrowInts(_numsPerIndex, maxNum);
		Array.Clear(_binarySums, 0, maxNum + 1);
		Array.Clear(_numsPerIndex, 0, maxNum);
		_size = 0;
	}

	public void Add(int index)
	{
		_size++;
		_numsPerIndex[index]++;
		var binarySums = _binarySums;
		var length = _maxNum + 1;
		var i = index + 1;
		while (i < length)
		{
			binarySums[i]++;
			i += i & -i;
		}
	}

	/// <summary>The number of entries before <paramref name="index"/>.</summary>
	public int Rank(int index)
	{
		var binarySums = _binarySums;
		var i = index;
		var sum = 0;
		while (i > 0)
		{
			sum += binarySums[i];
			i -= i & -i;
		}

		return sum;
	}

	public int Size => _size;

	/// <summary>Removes every entry at <paramref name="index"/>.</summary>
	public void RemoveAll(int index)
	{
		var numEntries = _numsPerIndex[index];
		if (numEntries == 0)
			return;
		_numsPerIndex[index] = 0;
		_size -= numEntries;
		var binarySums = _binarySums;
		var length = _maxNum + 1;
		var i = index + 1;
		while (i < length)
		{
			binarySums[i] -= numEntries;
			i += i & -i;
		}
	}

	/// <summary>Removes every entry and keeps the size, as <c>clear</c>.</summary>
	public void Clear() => Reset(_maxNum);

	public bool IsEmpty => _size == 0;
}
