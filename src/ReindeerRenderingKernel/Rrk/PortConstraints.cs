// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>PortConstraints</c>, in its order. Mermaid sets none, so <see cref="ElkGraphImporter"/> makes every node
/// <see cref="Free"/>, and the processors fix a node's sides, order or positions as ELK does.
/// </summary>
internal enum PortConstraints
{
	Undefined,
	Free,
	FixedSide,
	FixedOrder,
	FixedRatio,
	FixedPos,
}
