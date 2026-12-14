// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>ELK's <c>HierarchyHandling</c>, in its order: whether a node's children are laid out in its parent's run.</summary>
internal enum HierarchyHandling
{
	Inherit,
	IncludeChildren,
	SeparateChildren,
}
