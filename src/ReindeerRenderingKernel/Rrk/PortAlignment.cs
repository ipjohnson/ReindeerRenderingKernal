// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>PortAlignment</c>, in its order: how free ports are spread along a side of their node. A node's
/// <c>portAlignment.default</c> is <see cref="Distributed"/>, or <see cref="Center"/> where mermaid sets it.
/// </summary>
internal enum PortAlignment
{
	Distributed,
	Justified,
	Begin,
	Center,
	End,
}
