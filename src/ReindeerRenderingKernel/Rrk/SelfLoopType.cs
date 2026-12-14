// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>ELK's <c>intermediate.loops.SelfLoopType</c>, in its order: how many sides of its node a self hyper loop's ports are on.</summary>
internal enum SelfLoopType
{
	OneSide,
	TwoSidesCorner,
	TwoSidesOpposing,
	ThreeSides,
	FourSides,
}
