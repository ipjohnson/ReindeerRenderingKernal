namespace SplashTheMusical.Common;

/// <summary>A call of <see cref="JavaRandom"/> that <see cref="JavaRandomLog"/> records.</summary>
internal enum JavaRandomDraw
{
	SetSeed,
	NextBits,
	NextInt,
	NextIntBounded,
	NextLong,
	NextBoolean,
	NextDouble,
	NextFloat,
}
