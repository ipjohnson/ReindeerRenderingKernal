// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>GraphProperties</c>, in its order: what the import and the processors find in a graph, which decides the
/// processors <c>GraphConfigurator</c> adds. A graph holds them as the bits <c>1 &lt;&lt; property</c> of
/// <see cref="RrkModel.GraphPropertyBits"/>.
/// </summary>
internal enum GraphProperties
{
	Comments,
	ExternalPorts,
	Hyperedges,
	Hypernodes,
	NonFreePorts,
	NorthSouthPorts,
	SelfLoops,
	CenterLabels,
	EndLabels,
	Partitions,
}
