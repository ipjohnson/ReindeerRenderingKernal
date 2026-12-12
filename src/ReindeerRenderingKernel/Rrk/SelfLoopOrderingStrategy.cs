// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>ELK's <c>SelfLoopOrderingStrategy</c>, in its order: how <see cref="PortRestorer"/> orders the ports of self loops on one side.</summary>
internal enum SelfLoopOrderingStrategy
{
	Stacked,
	ReverseStacked,
	Sequenced,
}
