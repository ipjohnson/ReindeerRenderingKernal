// SPDX-License-Identifier: MIT
namespace ReindeerRenderingKernel;

/// <summary>
/// A Java <c>long</c> as its two halves of 32 bits, because TypeScript and Dart on the web have no 64-bit integer. Its
/// value is <c>High</c> times 2^32 plus <c>Low</c> read as unsigned.
/// </summary>
internal sealed class JavaLong
{
	public readonly int High;
	public readonly int Low;

	public JavaLong(int high, int low)
	{
		High = high;
		Low = low;
	}
}
