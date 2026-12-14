namespace ReindeerRenderingKernel.Tests.Transpile.Samples;

/// <summary>Infinities, NaN, Math.Ceiling and Math.Sign, and tables that are static readonly arrays of constants.</summary>
internal static class Extremes
{
	public const double Unbounded = double.PositiveInfinity;

	private static readonly int[] Primes = [2, 3, 5, 7, 11, 13];
	private static readonly double[] Steps = { 0.5, 1, 2.25, -3.75 };
	private static readonly char[] Separators = new[] { ';', ',', '|' };
	private static readonly bool[] Odd = new bool[] { false, true, false, true };

	public static double Smallest(ReadOnlySpan<double> values)
	{
		var smallest = Unbounded;
		foreach (var value in values)
		{
			if (value < smallest)
				smallest = value;
		}

		return smallest;
	}

	public static double Largest(ReadOnlySpan<double> values)
	{
		var largest = double.NegativeInfinity;
		foreach (var value in values)
		{
			if (value > largest)
				largest = value;
		}

		return largest;
	}

	public static double Missing() => double.NaN;

	public static int Describe(double value)
	{
		if (double.IsNaN(value))
			return 0;
		if (value == double.PositiveInfinity)
			return 1;
		if (value == double.NegativeInfinity)
			return 2;
		return 4 + Math.Sign(value);
	}

	public static int Stepped(int i) => (int)Math.Ceiling(Steps[i % Steps.Length] * i) + Math.Sign(i - 3);

	public static int SeparatorAt(char c)
	{
		for (var i = 0; i < Separators.Length; i++)
		{
			if (Separators[i] == c)
				return i;
		}

		return -1;
	}

	public static int PrimeAt(int i) => Primes[i % Primes.Length] * (Odd[i % Odd.Length] ? -1 : 1);
}
