// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace ReindeerRenderingKernel;

/// <summary>A graph RRK refuses to lay out, with what it refuses in the message.</summary>
public class RrkException : Exception
{
	public RrkException()
	{
	}

	public RrkException(string message)
		: base(message)
	{
	}

	public RrkException(string message, Exception inner)
		: base(message, inner)
	{
	}
}

/// <summary>An option key or value RRK does not support, or an option it needs and the graph leaves out.</summary>
public sealed class RrkOptionException : RrkException
{
	public RrkOptionException()
	{
	}

	public RrkOptionException(string message)
		: base(message)
	{
	}

	public RrkOptionException(string message, Exception inner)
		: base(message, inner)
	{
	}

	public RrkOptionException(string key, string? value, string message)
		: base(message)
	{
		Key = key;
		Value = value;
	}

	/// <summary>The key as the graph gives it, or as <c>docs/api.md</c> names it when the graph leaves it out.</summary>
	public string Key { get; } = "";

	/// <summary>The value the graph gives the key, or null when it leaves the key out.</summary>
	public string? Value { get; }
}
