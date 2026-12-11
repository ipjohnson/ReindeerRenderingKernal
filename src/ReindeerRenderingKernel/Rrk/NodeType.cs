// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>LNode.NodeType</c>, in its order, which <see cref="Spacings"/> indexes by. mermaid's options make the first
/// three and <see cref="Label"/>.
/// </summary>
internal enum NodeType
{
	Normal,
	LongEdge,
	ExternalPort,
	NorthSouthPort,
	Label,
	BreakingPoint,
	Placeholder,
	NonshiftingPlaceholder,
}
