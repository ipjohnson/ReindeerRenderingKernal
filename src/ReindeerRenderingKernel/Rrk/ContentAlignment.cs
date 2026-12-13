// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>ContentAlignment</c>, in its order. A node holds a set of them as the bits <c>1 &lt;&lt; alignment</c> of
/// <see cref="RrkGraph.ContentAlignmentBits"/>. Mermaid sets <see cref="HCenter"/> with <see cref="VTop"/> on a
/// container with an algorithm of its own.
/// </summary>
internal enum ContentAlignment
{
	VTop,
	VCenter,
	VBottom,
	HLeft,
	HCenter,
	HRight,
}
