// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>ELK's <c>SelfLoopDistributionStrategy</c>, in its order: the sides <see cref="PortSideAssigner"/> gives the free ports of self loops.</summary>
internal enum SelfLoopDistributionStrategy
{
	Equally,
	North,
	NorthSouth,
}
