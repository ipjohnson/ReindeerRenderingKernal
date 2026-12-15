// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Stm = global::SplashTheMusical.Layout.Elk;

namespace ReindeerRenderingKernel;

/// <summary>Registers RRK as SplashTheMusical's ELK engine in a service collection.</summary>
public static class RrkServices
{
	/// <summary>
	/// Registers <see cref="RrkElkEngine.Default"/> as the <see cref="Stm.IElkLayoutEngine"/> that the <c>Mermaid</c> of
	/// SplashTheMusical's <c>AddSplashTheMusical</c> takes from the container, so the layouts <c>elk</c> and
	/// <c>elk.box</c> are laid out with RRK. It may be called before or after <c>AddSplashTheMusical</c>, and a second
	/// call adds nothing.
	/// </summary>
	public static IServiceCollection AddReindeerRenderingKernel(this IServiceCollection collection)
	{
		ArgumentNullException.ThrowIfNull(collection);
		collection.TryAddEnumerable(ServiceDescriptor.Singleton<Stm.IElkLayoutEngine, RrkElkEngine>(static _ => RrkElkEngine.Default));
		return collection;
	}
}
