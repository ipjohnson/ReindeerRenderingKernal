using SplashTheMusical.Common;

namespace SplashTheMusical.Tests.Transpile.Samples;

/// <summary>A port of a graph model: a node of a linked list that ends in null.</summary>
internal sealed class Port
{
	public readonly string Name;
	public readonly int Rank;
	public Port? Next;

	public Port(string name, int rank)
	{
		Name = name;
		Rank = rank;
	}
}

/// <summary>
/// Ports in buckets: arrays of class instances, null, string equality, and instance methods and lambdas that capture
/// this as delegates.
/// </summary>
internal sealed class PortTable
{
	private readonly Port?[] _buckets;
	private readonly Port[] _ordered;
	private readonly int _sign;
	private readonly int _center;
	private int _count;
	private Port? _first;
	private IntComparison? _remembered;

	public PortTable(int buckets, int capacity, bool descending, int center)
	{
		_buckets = new Port?[buckets];
		_ordered = new Port[capacity];
		_sign = descending ? -1 : 1;
		_center = center;
	}

	public Port? First => _first;

	public static bool SameLabel(string? left, string? right) => left == right;

	public void Add(string name, int rank)
	{
		var port = new Port(name, rank);
		var bucket = rank % _buckets.Length;
		port.Next = _buckets[bucket];
		_buckets[bucket] = port;
		_ordered[_count++] = port;
		if (_first is null)
			_first = port;
	}

	public Port? Find(string name)
	{
		foreach (var head in _buckets)
		{
			for (var port = head; port is not null; port = port.Next)
			{
				if (port.Name == name)
					return port;
			}
		}

		return null;
	}

	public int RankOf(string name)
	{
		var port = Find(name);
		return port == null ? -1 : port.Rank;
	}

	public int CountOther(string name)
	{
		var count = 0;
		for (var i = 0; i < _count; i++)
		{
			if (_ordered[i].Name != name)
				count++;
		}

		return count;
	}

	public int EmptyBuckets()
	{
		var empty = 0;
		for (var i = 0; i < _buckets.Length; i++)
		{
			if (_buckets[i] == null)
				empty++;
		}

		return empty;
	}

	public void Clear()
	{
		Array.Clear(_buckets);
		_first = null;
	}

	public int CompareRanks(int left, int right) => _sign * (left - right);

	public IntComparison ByRank() => CompareRanks;

	public IntComparison Nearest() => (left, right) => Math.Abs(left - _center) - Math.Abs(right - _center);

	public IntComparison ByBucket() => (left, right) =>
	{
		var a = left % _buckets.Length;
		var b = right % _buckets.Length;
		if (a != b)
			return a - b;
		return CompareRanks(left, right);
	};

	public IntComparison Remembered()
	{
		if (_remembered is null)
			_remembered = Nearest();
		return _remembered;
	}
}
