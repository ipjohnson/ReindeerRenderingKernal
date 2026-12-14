// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// The spacing options of ELK's layered algorithm that <see cref="LayeredSpacings"/> derives from
/// <c>spacing.baseValue</c>: <c>spacing.nodeNode</c>, the base option, then the dependent options in the order
/// <c>LayeredSpacingsBuilder</c> lists them. A graph's value of each is in <see cref="RrkModel.GraphSpacing"/>.
/// </summary>
internal enum SpacingOption
{
	NodeNode,
	ComponentComponent,
	EdgeEdge,
	EdgeLabel,
	EdgeNode,
	LabelLabel,
	LabelNode,
	LabelPortHorizontal,
	LabelPortVertical,
	NodeSelfLoop,
	PortPort,
	EdgeEdgeBetweenLayers,
	EdgeNodeBetweenLayers,
	NodeNodeBetweenLayers,
}
