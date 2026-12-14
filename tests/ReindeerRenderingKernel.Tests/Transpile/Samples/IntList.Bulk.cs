namespace ReindeerRenderingKernel.Tests.Transpile.Samples;

/// <summary>The part of <see cref="IntList"/> that fills, clears and copies its array.</summary>
internal sealed partial class IntList
{
	public void FillAll(int value) => Array.Fill(_items, value);

	public void FillRange(int start, int count, int value) => Array.Fill(_items, value, start, count);

	public void ClearFrom(int start) => Array.Clear(_items, start, _count - start);

	public void Reset()
	{
		_items.AsSpan().Clear();
		_count = 0;
	}

	/// <summary>Moves the first items along by <paramref name="by"/> within the one array, which overlaps.</summary>
	public void ShiftRight(int by) => Array.Copy(_items, 0, _items, by, _count - by);

	public void CopyInto(Span<int> target) => _items.AsSpan(0, _count).CopyTo(target);

	public int Sum()
	{
		var sum = 0;
		for (var i = 0; i < _count; i++)
			sum = unchecked(sum * 31 + _items[i]);
		return sum;
	}

	private void Grow()
	{
		var larger = new int[_items.Length * 2];
		Array.Copy(_items, larger, _count);
		_items = larger;
	}
}
