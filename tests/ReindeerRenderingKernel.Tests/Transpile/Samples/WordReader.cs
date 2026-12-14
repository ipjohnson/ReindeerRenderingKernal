namespace ReindeerRenderingKernel.Tests.Transpile.Samples;

/// <summary>A lexer in the shape of STM's: a ref struct over the source that hands out each word as a slice.</summary>
internal ref struct WordReader
{
	private readonly ReadOnlySpan<char> _text;
	private int _position;
	private int _start;
	private int _length;

	public WordReader(ReadOnlySpan<char> text)
	{
		_text = text;
		_position = 0;
		_start = 0;
		_length = 0;
	}

	public ReadOnlySpan<char> Current => _text.Slice(_start, _length);

	public bool MoveNext()
	{
		var text = _text;
		var i = _position;
		while (i < text.Length && !IsWord(text[i]))
			i++;
		_start = i;
		while (i < text.Length && IsWord(text[i]))
			i++;
		_length = i - _start;
		_position = i;
		return _length > 0;
	}

	private static bool IsWord(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_';
}
