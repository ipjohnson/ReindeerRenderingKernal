// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// The decisions <see cref="ModelOrderNodeComparator"/> and <see cref="ModelOrderPortComparator"/> remember, ELK's
/// <c>biggerThan</c> and <c>smallerThan</c>: for each element compared since <see cref="Clear"/>, the elements it is
/// bigger and smaller than. Each element compared gets a slot, and each relation is a row of bits over the slots, 32 to an
/// <c>int</c>.
/// </summary>
/// <remarks>
/// ELK iterates the sets of a <c>HashSet</c> when it updates them. The result of an update is a union of rows, which
/// is the same in any order, so the rows are walked by slot.
/// </remarks>
internal sealed class TransitiveOrdering
{
	private const int FirstRoom = 32;

	private int[] _slotOf = new int[FirstRoom];
	private int[] _idOf = new int[FirstRoom];
	private int _count;
	private int _room = FirstRoom;

	/// <summary>The words of a row, a 32nd of <see cref="_room"/>.</summary>
	private int _words = FirstRoom / 32;
	private int[] _bigger = new int[FirstRoom * FirstRoom / 32];
	private int[] _smaller = new int[FirstRoom * FirstRoom / 32];

	/// <summary>The number of elements compared since <see cref="Clear"/>.</summary>
	public int Count => _count;

	/// <summary>Makes room for elements with ids below <paramref name="ids"/>.</summary>
	public void Ensure(int ids) => _slotOf = RrkScratch.GrowInts(_slotOf, ids);

	/// <summary>Forgets every decision, as <c>clearTransitiveOrdering</c> does.</summary>
	public void Clear()
	{
		var used = UsedWords();
		for (var slot = 0; slot < _count; slot++)
		{
			_slotOf[_idOf[slot]] = 0;
			Array.Fill(_bigger, 0, slot * _words, used);
			Array.Fill(_smaller, 0, slot * _words, used);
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
		return Has(_bigger, slot, otherSlot);
	}

	/// <summary>Whether <paramref name="id"/>'s set of bigger elements holds <paramref name="other"/>.</summary>
	public bool IsSmaller(int id, int other)
	{
		var slot = Slot(id);
		var otherSlot = Slot(other);
		return Has(_smaller, slot, otherSlot);
	}

	/// <summary>
	/// Records that <paramref name="bigger"/> is bigger than <paramref name="smaller"/>, with what follows from the
	/// elements each was already compared with, as <c>updateBiggerAndSmallerAssociations</c> does.
	/// </summary>
	public void Update(int bigger, int smaller)
	{
		var big = Slot(bigger);
		var small = Slot(smaller);
		Set(_bigger, big, small);
		Set(_smaller, small, big);
		for (var verySmall = 0; verySmall < _count; verySmall++)
		{
			if (!Has(_bigger, small, verySmall))
				continue;
			Set(_bigger, big, verySmall);
			Set(_smaller, verySmall, big);
			OrRow(_smaller, verySmall, big);
		}

		for (var veryBig = 0; veryBig < _count; veryBig++)
		{
			if (!Has(_smaller, big, veryBig))
				continue;
			Set(_smaller, small, veryBig);
			Set(_bigger, veryBig, small);
			OrRow(_bigger, veryBig, small);
		}
	}

	private bool Has(int[] rows, int row, int slot) => (rows[row * _words + (slot >> 5)] & unchecked(1 << (slot & 31))) != 0;

	private void Set(int[] rows, int row, int slot) => rows[row * _words + (slot >> 5)] |= unchecked(1 << (slot & 31));

	/// <summary>Adds row <paramref name="from"/> of <paramref name="rows"/> to row <paramref name="into"/>.</summary>
	private void OrRow(int[] rows, int into, int from)
	{
		var words = _words;
		var used = UsedWords();
		for (var word = 0; word < used; word++)
			rows[into * words + word] |= rows[from * words + word];
	}

	/// <summary>The words of a row that hold the slots given out.</summary>
	private int UsedWords() => (_count + 31) >> 5;

	private void Grow()
	{
		var room = _room * 2;
		var words = room / 32;
		var bigger = new int[room * words];
		var smaller = new int[room * words];
		var used = UsedWords();
		for (var slot = 0; slot < _count; slot++)
		{
			Array.Copy(_bigger, slot * _words, bigger, slot * words, used);
			Array.Copy(_smaller, slot * _words, smaller, slot * words, used);
		}

		_bigger = bigger;
		_smaller = smaller;
		_idOf = RrkScratch.GrowInts(_idOf, room);
		_room = room;
		_words = words;
	}
}
