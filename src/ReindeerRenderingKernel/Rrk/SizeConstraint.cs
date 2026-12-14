// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>SizeConstraint</c>, in its order. A node holds a set of them as the bits <c>1 &lt;&lt; constraint</c> of
/// <see cref="RrkModel.SizeConstraintBits"/>, and no bit is <c>SizeConstraint.fixed()</c>. Mermaid sets the empty set or
/// <see cref="NodeLabels"/> with <see cref="MinimumSize"/>.
/// </summary>
internal enum SizeConstraint
{
	Ports,
	PortLabels,
	NodeLabels,
	MinimumSize,
}
