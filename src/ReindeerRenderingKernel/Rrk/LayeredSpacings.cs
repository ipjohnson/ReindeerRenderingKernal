// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>LayeredSpacings.withBaseValue(base).apply(lgraph)</c>, which <c>ElkGraphImporter</c> calls on each graph
/// that sets <c>spacing.baseValue</c>, and the defaults of <c>Core.melk</c> and <c>Layered.melk</c> it scales.
/// </summary>
internal static class LayeredSpacings
{
	private const double BaseDefault = 20.0;

	/// <summary><c>AbstractSpacingsBuilder.DOUBLE_EQ_EPSILON</c>.</summary>
	private const double Epsilon = 10e-5;

	/// <summary>ELK's default of each <see cref="SpacingOption"/>, in its order.</summary>
	public static readonly double[] Defaults = [20.0, 20.0, 10.0, 2.0, 10.0, 0.0, 5.0, 1.0, 1.0, 10.0, 10.0, 10.0, 10.0, 20.0];

	/// <summary>
	/// Sets each option the graph does not set to its factor times <paramref name="baseValue"/>: 1 for
	/// <c>spacing.nodeNode</c>, and the option's default over <c>spacing.nodeNode</c>'s for the others. A base within
	/// <see cref="Epsilon"/> of the default 20 sets nothing.
	/// </summary>
	public static void ApplyBaseValue(RrkModel model, int graph, double baseValue)
	{
		if (JavaMath.Abs(baseValue - BaseDefault) <= Epsilon || baseValue == BaseDefault)
			return;
		for (var option = 0; option < RrkModel.SpacingOptions; option++)
		{
			if (model.HasSpacing(graph, (SpacingOption)option))
				continue;
			var factor = option == (int)SpacingOption.NodeNode ? 1.0 : Defaults[option] / BaseDefault;
			model.SetSpacing(graph, (SpacingOption)option, factor * baseValue);
		}
	}
}
