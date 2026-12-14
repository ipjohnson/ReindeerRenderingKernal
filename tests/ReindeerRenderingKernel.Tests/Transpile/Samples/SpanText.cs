namespace ReindeerRenderingKernel.Tests.Transpile.Samples;

/// <summary>Span idioms of STM's parsers and writers, as a sample the transpiler's tests run in every target.</summary>
internal static class SpanText
{
	public static int IndexOf(ReadOnlySpan<char> text, char value)
	{
		for (var i = 0; i < text.Length; i++)
		{
			if (text[i] == value)
				return i;
		}
		return -1;
	}

	public static bool IsSpace(char c) => c == ' ' || c == '\t' || c == '\n' || c == '\r';

	public static ReadOnlySpan<char> Trim(ReadOnlySpan<char> text)
	{
		var start = 0;
		var end = text.Length;
		while (start < end && IsSpace(text[start]))
			start++;
		while (end > start && IsSpace(text[end - 1]))
			end--;
		return text.Slice(start, end - start);
	}

	public static ReadOnlySpan<char> After(ReadOnlySpan<char> text, char separator)
	{
		var at = IndexOf(text, separator);
		if (at < 0)
			return default;
		return Trim(text[(at + 1)..]);
	}

	public static bool SequenceEqual(ReadOnlySpan<char> left, ReadOnlySpan<char> right)
	{
		if (left.Length != right.Length)
			return false;
		for (var i = 0; i < left.Length; i++)
		{
			if (left[i] != right[i])
				return false;
		}
		return true;
	}

	public static int Hash(ReadOnlySpan<char> text)
	{
		var hash = unchecked((int)2166136261);
		foreach (var c in text)
			hash = unchecked((hash ^ c) * 16777619);
		return hash;
	}

	public static int ParseInt(ReadOnlySpan<char> digits)
	{
		var negative = digits.Length > 0 && digits[0] == '-';
		var value = 0;
		for (var i = negative ? 1 : 0; i < digits.Length; i++)
			value = unchecked(value * 10 - (digits[i] - '0'));
		return negative ? value : unchecked(-value);
	}

	/// <summary>Writes the decimal digits of <paramref name="value"/> and returns how many characters it wrote.</summary>
	public static int FormatInt(int value, Span<char> destination)
	{
		Span<char> reversed = stackalloc char[10];
		var count = 0;
		var rest = value;
		do
		{
			var digit = rest % 10;
			if (digit < 0)
				digit = -digit;
			reversed[count++] = (char)('0' + digit);
			rest /= 10;
		}
		while (rest != 0);
		var written = 0;
		if (value < 0)
			destination[written++] = '-';
		while (count > 0)
			destination[written++] = reversed[--count];
		return written;
	}

	public static double Sum(ReadOnlySpan<double> values)
	{
		var sum = 0.0;
		for (var i = 0; i < values.Length; i++)
			sum += values[i];
		return sum;
	}
}
