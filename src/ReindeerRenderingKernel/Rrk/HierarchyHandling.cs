// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace ReindeerRenderingKernel;

/// <summary>ELK's <c>HierarchyHandling</c>, in its order: whether a node's children are laid out in its parent's run.</summary>
public enum HierarchyHandling
{
	Inherit,
	IncludeChildren,
	SeparateChildren,
}
