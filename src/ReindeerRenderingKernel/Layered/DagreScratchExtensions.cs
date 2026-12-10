// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

using SplashTheMusical.Layout.Dagre;

namespace SplashTheMusical.Layout.Layered;

internal static class DagreScratchExtensions
{
	extension(DagreScratch scratch)
	{
		/// <summary>The layered engine's collections, made when a layout first asks, or null for an instance that keeps nothing.</summary>
		public LayeredScratch? Layered => scratch.Engine(static () => new LayeredScratch());
	}
}
