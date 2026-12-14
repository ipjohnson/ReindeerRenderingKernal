namespace ReindeerRenderingKernel.Tests.Transpile.Samples;

/// <summary>
/// A list of ints that grows by doubling, as the engine's scratch does. Its parts are two files, and it has several
/// constructors.
/// </summary>
internal sealed partial class IntList
{
	private int[] _items;
	private int _count;

	public IntList()
	{
		_items = new int[4];
	}

	public IntList(int capacity)
	{
		_items = new int[capacity < 1 ? 1 : capacity];
	}

	public IntList(int[] items, int count)
	{
		_items = new int[items.Length];
		items.CopyTo(_items, 0);
		_count = count;
		if (count > 0)
			return;
		_count = items.Length;
	}

	public int Count => _count;

	public int Get(int index) => _items[index];

	public void Add(int value)
	{
		if (_count == _items.Length)
			Grow();
		_items[_count++] = value;
	}
}
