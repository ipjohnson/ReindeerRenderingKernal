// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>EdgeLabelSideSelection</c>, in its order: how <c>LabelSideSelector</c> picks the side of its edge a label
/// goes on. A graph's is <see cref="SmartDown"/>, ELK's default, which mermaid does not change.
/// </summary>
internal enum EdgeLabelSideSelection
{
	AlwaysUp,
	AlwaysDown,
	DirectionUp,
	DirectionDown,
	SmartUp,
	SmartDown,
}
