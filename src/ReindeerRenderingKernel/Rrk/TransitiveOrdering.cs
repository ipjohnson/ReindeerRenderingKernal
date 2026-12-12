// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// The decisions <see cref="ModelOrderNodeComparator"/> and <see cref="ModelOrderPortComparator"/> remember, ELK's
/// <c>biggerThan</c> and <c>smallerThan</c>: for each element compared since <see cref="Clear"/>, the elements it is
/// bigger and smaller than. Each element compared gets a slot, and each relation is a row of flags over the slots.
/// </summary>
/// <remarks>
/// ELK iterates the sets of a <c>HashSet</c> when it updates them. The result of an update is a union of rows, which
/// is the same in any order, so the rows are walked by slot.
/// </remarks>
internal sealed class TransitiveOrdering
{
	private const int FirstRoom = 16;

	private int[] _slotOf = new int[FirstRoom];
	private int[] _idOf = new int[FirstRoom];
	private int _count;
	private int _room = FirstRoom;
	private bool[] _bigger = new bool[FirstRoom * FirstRoom];
	private bool[] _smaller = new bool[FirstRoom * FirstRoom];

	/// <summary>The number of elements compared since <see cref="Clear"/>.</summary>
	public int Count => _count;

	/// <summary>Makes room for elements with ids below <paramref name="ids"/>.</summary>
	public void Ensure(int ids) => _slotOf = RrkScratch.GrowInts(_slotOf, ids);

	/// <summary>Forgets every decision, as <c>clearTransitiveOrdering</c> does.</summary>
	public void Clear()
	{
		for (var slot = 0; slot < _count; slot++)
		{
			_slotOf[_idOf[slot]] = 0;
			Array.Fill(_bigger, false, slot * _room, _count);
			Array.Fill(_smaller, false, slot * _room, _count);
		}

		_count = 0;
	}

	/// <summary>The element's slot, given it the first time it is compared, as ELK puts its empty sets.</summary>
	public int Slot(int id)
	{
		var known = _slotOf[id];
		if (known > 0)
			return known - 1;
		if (_count == _room)
			Grow();
		var slot = _count;
		_idOf[slot] = id;
		_slotOf[id] = slot + 1;
		_count = slot + 1;
		return slot;
	}

	/// <summary>Whether <paramref name="id"/>'s set of smaller elements holds <paramref name="other"/>.</summary>
	public bool IsBigger(int id, int other)
	{
		// Either slot may grow the rows, so both are taken before the rows are read.
		var slot = Slot(id);
		var otherSlot = Slot(other);
		return _bigger[slot * _room + otherSlot];
	}

	/// <summary>Whether <paramref name="id"/>'s set of bigger elements holds <paramref name="other"/>.</summary>
	public bool IsSmaller(int id, int other)
	{
		var slot = Slot(id);
		var otherSlot = Slot(other);
		return _smaller[slot * _room + otherSlot];
	}

	/// <summary>
	/// Records that <paramref name="bigger"/> is bigger than <paramref name="smaller"/>, with what follows from the
	/// elements each was already compared with, as <c>updateBiggerAndSmallerAssociations</c> does.
	/// </summary>
	public void Update(int bigger, int smaller)
	{
		var big = Slot(bigger);
		var small = Slot(smaller);
		var room = _room;
		_bigger[big * room + small] = true;
		_smaller[small * room + big] = true;
		for (var verySmall = 0; verySmall < _count; verySmall++)
		{
			if (!_bigger[small * room + verySmall])
				continue;
			_bigger[big * room + verySmall] = true;
			_smaller[verySmall * room + big] = true;
			OrRow(_smaller, verySmall, big);
		}

		for (var veryBig = 0; veryBig < _count; veryBig++)
		{
			if (!_smaller[big * room + veryBig])
				continue;
			_smaller[small * room + veryBig] = true;
			_bigger[veryBig * room + small] = true;
			OrRow(_bigger, veryBig, small);
		}
	}

	/// <summary>Adds row <paramref name="from"/> of <paramref name="rows"/> to row <paramref name="into"/>.</summary>
	private void OrRow(bool[] rows, int into, int from)
	{
		var room = _room;
		for (var slot = 0; slot < _count; slot++)
		{
			if (rows[from * room + slot])
				rows[into * room + slot] = true;
		}
	}

	private void Grow()
	{
		var room = _room * 2;
		var bigger = new bool[room * room];
		var smaller = new bool[room * room];
		for (var slot = 0; slot < _count; slot++)
		{
			Array.Copy(_bigger, slot * _room, bigger, slot * room, _count);
			Array.Copy(_smaller, slot * _room, smaller, slot * room, _count);
		}

		_bigger = bigger;
		_smaller = smaller;
		_idOf = RrkScratch.GrowInts(_idOf, room);
		_room = room;
	}
}
