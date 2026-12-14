// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>ELK's <c>LayeredPhases</c>, in its order: the five phases a graph's processors are slotted around.</summary>
internal enum LayeredPhases
{
	P1CycleBreaking,
	P2Layering,
	P3NodeOrdering,
	P4NodePlacement,
	P5EdgeRouting,
}
