// SPDX-License-Identifier: MIT
namespace ReindeerRenderingKernel;

/// <summary>
/// The functions of Java's <c>Math</c>, <c>Double</c> and <c>Integer</c> that ELK's layered algorithm calls, with the
/// results elkjs gives. A Java method of <c>int</c> and one of <c>double</c> with the same name are two names here,
/// because the subset has no overloads.
/// </summary>
internal static class JavaMath
{
	public static double Max(double left, double right) => Math.Max(left, right);

	public static double Min(double left, double right) => Math.Min(left, right);

	public static int MaxInt(int left, int right) => Math.Max(left, right);

	public static int MinInt(int left, int right) => Math.Min(left, right);

	public static double Abs(double value) => Math.Abs(value);

	/// <summary>Java's <c>Math.abs(int)</c> of a value above <c>int.MinValue</c>, which Java gives back and .NET refuses.</summary>
	public static int AbsInt(int value) => Math.Abs(value);

	public static double Floor(double value) => Math.Floor(value);

	public static double Ceil(double value) => Math.Ceiling(value);

	public static double Sqrt(double value) => Math.Sqrt(value);

	/// <summary>
	/// Java's <c>Math.round(double)</c> as a double: the nearest integer, with a tie rounded up, and 0 for NaN and
	/// negative zero. .NET's <c>Math.Round</c> rounds a tie to even. elkjs calls JavaScript's <c>Math.round</c>, which
	/// gives the same. The value is in the range of a <c>long</c>.
	/// </summary>
	public static double Round(double value)
	{
		if (double.IsNaN(value))
			return 0.0;
		var floor = Math.Floor(value);
		var rounded = value - floor >= 0.5 ? floor + 1.0 : floor;
		return rounded == 0.0 ? 0.0 : rounded;
	}

	/// <summary>Java's <c>Math.signum(double)</c>: 1 or -1, or the value itself when it is a zero or NaN.</summary>
	public static double Signum(double value) => value > 0.0 ? 1.0 : value < 0.0 ? -1.0 : value;

	/// <summary>
	/// Java's <c>Double.compare</c>, as GWT writes it: -0.0 is below 0.0, and NaN is above every other value and equal
	/// to itself. .NET's <c>double.CompareTo</c> puts NaN first and takes the zeros as equal.
	/// </summary>
	public static int Compare(double left, double right)
	{
		if (left < right)
			return -1;
		if (left > right)
			return 1;
		if (left == right)
			return left == 0.0 ? Compare(1.0 / left, 1.0 / right) : 0;
		if (double.IsNaN(left))
			return double.IsNaN(right) ? 0 : 1;
		return -1;
	}

	/// <summary>Java's <c>Integer.compare</c>.</summary>
	public static int CompareInt(int left, int right) => left < right ? -1 : left > right ? 1 : 0;
}
