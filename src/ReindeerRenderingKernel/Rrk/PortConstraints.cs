// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>ELK's <c>PortConstraints</c>, in its order: how far a node's ports may move.</summary>
internal enum PortConstraints
{
	Undefined,
	Free,
	FixedSide,
	FixedOrder,
	FixedRatio,
	FixedPos,
}
