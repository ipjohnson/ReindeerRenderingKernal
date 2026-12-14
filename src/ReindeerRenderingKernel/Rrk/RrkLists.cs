// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// The model's ordered lists of ids, such as a node's ports or a layer's nodes, which ELK holds as <c>ArrayList</c>s.
/// Each list is a run of <see cref="Items"/> with a count and room for more. A list that outgrows its room moves to the
/// end of the items with twice the room, unless it is the last run, which grows in place. <see cref="Reset"/> forgets
/// every list and keeps the arrays, so the same lists made again allocate nothing.
/// </summary>
internal sealed class RrkLists
{
	private const int FirstRoom = 4;

	/// <summary>
	/// The items of every list. A list's items start at <see cref="Start"/>. An add may replace the array, so a caller
	/// reads it again after one.
	/// </summary>
	public int[] Items = RrkScratch.NoInts;

	private int[] _start = RrkScratch.NoInts;
	private int[] _count = RrkScratch.NoInts;
	private int[] _room = RrkScratch.NoInts;
	private int _lists;
	private int _used;

	/// <summary>The number of lists made since the last <see cref="Reset"/>.</summary>
	public int ListCount => _lists;

	/// <summary>The length of <see cref="Items"/> the lists use, which grows by each list's moves.</summary>
	public int Used => _used;

	public void Reset()
	{
		_lists = 0;
		_used = 0;
	}

	/// <summary>A new empty list, by its id.</summary>
	public int Create()
	{
		if (_lists == _start.Length)
		{
			_start = RrkScratch.GrowInts(_start, _lists + 1);
			_count = RrkScratch.GrowInts(_count, _lists + 1);
			_room = RrkScratch.GrowInts(_room, _lists + 1);
		}

		_start[_lists] = _used;
		_count[_lists] = 0;
		_room[_lists] = 0;
		var list = _lists;
		_lists++;
		return list;
	}

	public int Count(int list) => _count[list];

	public int Start(int list) => _start[list];

	public int Get(int list, int index)
	{
		if (index < 0 || index >= _count[list])
			throw new ArgumentOutOfRangeException(nameof(index), "The index is outside the list.");
		return Items[_start[list] + index];
	}

	public void Set(int list, int index, int value)
	{
		if (index < 0 || index >= _count[list])
			throw new ArgumentOutOfRangeException(nameof(index), "The index is outside the list.");
		Items[_start[list] + index] = value;
	}

	/// <summary>The last item of a list that is not empty.</summary>
	public int Last(int list) => Get(list, _count[list] - 1);

	public void Add(int list, int value)
	{
		var count = _count[list];
		Ensure(list, count + 1);
		Items[_start[list] + count] = value;
		_count[list] = count + 1;
	}

	/// <summary>Inserts at <paramref name="index"/>, from 0 to the count, and moves the items after it on by one, as <c>List.add(int, E)</c> does.</summary>
	public void Insert(int list, int index, int value)
	{
		var count = _count[list];
		if (index < 0 || index > count)
			throw new ArgumentOutOfRangeException(nameof(index), "The index is outside the list.");
		Ensure(list, count + 1);
		var start = _start[list];
		Array.Copy(Items, start + index, Items, start + index + 1, count - index);
		Items[start + index] = value;
		_count[list] = count + 1;
	}

	public void RemoveAt(int list, int index)
	{
		var count = _count[list];
		if (index < 0 || index >= count)
			throw new ArgumentOutOfRangeException(nameof(index), "The index is outside the list.");
		var start = _start[list];
		Array.Copy(Items, start + index + 1, Items, start + index, count - index - 1);
		_count[list] = count - 1;
	}

	/// <summary>Removes the first item equal to <paramref name="value"/>, as <c>List.remove(Object)</c> does, and says whether there was one.</summary>
	public bool Remove(int list, int value)
	{
		var index = IndexOf(list, value);
		if (index < 0)
			return false;
		RemoveAt(list, index);
		return true;
	}

	/// <summary>The index of the first item equal to <paramref name="value"/>, or -1.</summary>
	public int IndexOf(int list, int value)
	{
		var start = _start[list];
		var count = _count[list];
		for (var i = 0; i < count; i++)
		{
			if (Items[start + i] == value)
				return i;
		}

		return -1;
	}

	public void Clear(int list) => _count[list] = 0;

	private void Ensure(int list, int length)
	{
		var room = _room[list];
		if (length <= room)
			return;
		var grown = room < FirstRoom ? FirstRoom : room * 2;
		while (grown < length)
			grown *= 2;
		var start = _start[list];
		if (start + room == _used)
		{
			Items = RrkScratch.GrowInts(Items, start + grown);
			_used = start + grown;
		}
		else
		{
			Items = RrkScratch.GrowInts(Items, _used + grown);
			Array.Copy(Items, start, Items, _used, _count[list]);
			_start[list] = _used;
			_used += grown;
		}

		_room[list] = grown;
	}
}
