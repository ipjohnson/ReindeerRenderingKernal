// SPDX-License-Identifier: MIT
namespace ReindeerRenderingKernel;

/// <summary>
/// The generator of <c>java.util.Random</c>, from the algorithm its documentation gives. The seed's 48 bits are two
/// halves of 24 bits held in doubles, because TypeScript and Dart on the web have no 64-bit integer.
/// </summary>
internal sealed class JavaRandom
{
	private const double Half = 16777216.0;
	private const int MultiplierHigh = 0x5DE;
	private const int MultiplierLow = 0xECE66D;
	private double _high;
	private double _low;
	private JavaRandomLog? _log;
	private int _logSource;

	public JavaRandom(int seed)
	{
		SetSeed(seed);
	}

	/// <summary>Records each later seed and draw in <paramref name="log"/> under <paramref name="source"/>.</summary>
	public void RecordIn(JavaRandomLog log, int source)
	{
		_log = log;
		_logSource = source;
	}

	/// <summary>Records nothing more, as before <see cref="RecordIn"/>.</summary>
	public void StopRecording() => _log = null;

	/// <summary>Java's <c>setSeed</c> of an <c>int</c>, which Java widens to a <c>long</c>.</summary>
	public void SetSeed(int seed)
	{
		Record(JavaRandomDraw.SetSeed);
		var low = seed & 0xFFFFFF;
		var high = (seed >> 24) & 0xFF;
		if (seed < 0)
			high |= 0xFFFF00;
		_high = high ^ MultiplierHigh;
		_low = low ^ MultiplierLow;
	}

	/// <summary>Java's <c>setSeed</c> of a <c>long</c>, of which the generator keeps the low 48 bits.</summary>
	public void SetSeedLong(JavaLong seed)
	{
		Record(JavaRandomDraw.SetSeed);
		_high = (((seed.High & 0xFFFF) << 8) | ((seed.Low >> 24) & 0xFF)) ^ MultiplierHigh;
		_low = (seed.Low & 0xFFFFFF) ^ MultiplierLow;
	}

	/// <summary>
	/// Java's <c>nextLong</c>, which adds the second draw of 32 bits, as a signed <c>int</c>, to the first shifted
	/// left by 32. A negative second draw takes one from the high half.
	/// </summary>
	public JavaLong NextLong()
	{
		Record(JavaRandomDraw.NextLong);
		var high = Next(32);
		var low = Next(32);
		return new JavaLong(low < 0 ? unchecked(high - 1) : high, low);
	}

	/// <summary>Java's <c>next(bits)</c>, for 1 to 32 bits.</summary>
	public int NextBits(int bits)
	{
		Record(JavaRandomDraw.NextBits);
		return Next(bits);
	}

	public int NextInt()
	{
		Record(JavaRandomDraw.NextInt);
		return Next(32);
	}

	/// <summary>Java's <c>nextInt(bound)</c>.</summary>
	public int NextIntBounded(int bound)
	{
		Record(JavaRandomDraw.NextIntBounded);
		if (bound <= 0)
			throw new ArgumentOutOfRangeException(nameof(bound));
		var r = Next(31);
		var m = bound - 1;
		if ((bound & m) == 0)
			return (int)Math.Floor(bound * (double)r / 2147483648.0);
		var u = r;
		r = u % bound;
		while (unchecked(u - r + m) < 0)
		{
			u = Next(31);
			r = u % bound;
		}
		return r;
	}

	public bool NextBoolean()
	{
		Record(JavaRandomDraw.NextBoolean);
		return Next(1) != 0;
	}

	public double NextDouble()
	{
		Record(JavaRandomDraw.NextDouble);
		var high = Next(26);
		var low = Next(27);
		return (high * 134217728.0 + low) / 9007199254740992.0;
	}

	/// <summary>Java's <c>nextFloat</c>, whose 24 bits a double holds exactly.</summary>
	public double NextFloat()
	{
		Record(JavaRandomDraw.NextFloat);
		return Next(24) / Half;
	}

	private void Record(JavaRandomDraw draw)
	{
		if (_log != null)
			_log.Add(_logSource, draw);
	}

	private int Next(int bits)
	{
		var product = _low * MultiplierLow + 11.0;
		var carry = Math.Floor(product / Half);
		var middle = _high * MultiplierLow + _low * MultiplierHigh + carry;
		_low = product - carry * Half;
		_high = middle - Math.Floor(middle / Half) * Half;
		if (bits <= 24)
			return (int)Math.Floor(_high / PowerOfTwo(24 - bits));
		var value = _high * PowerOfTwo(bits - 24) + Math.Floor(_low / PowerOfTwo(48 - bits));
		if (value >= 2147483648.0)
			value -= 4294967296.0;
		return (int)value;
	}

	private static double PowerOfTwo(int exponent)
	{
		var result = 1.0;
		for (var i = 0; i < exponent; i++)
			result *= 2.0;
		return result;
	}
}
