// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using System.Globalization;

namespace ReindeerRenderingKernel;

/// <summary>The options RRK reads, which <c>docs/api.md</c> lists with their values.</summary>
internal enum RrkOption
{
	Algorithm,
	Direction,
	HierarchyHandling,
	SpacingBaseValue,
	SpacingNodeNode,
	SpacingEdgeEdge,
	SpacingEdgeNodeBetweenLayers,
	Padding,
	PortsSurrounding,
	NodeSizeMinimum,
	NodeSizeConstraints,
	NodeLabelsPlacement,
	LayerConstraint,
	PortAlignmentDefault,
	ConsiderModelOrderStrategy,
	UnnecessaryBendpoints,
	FixedAlignment,
	ForceNodeModelOrder,
	CycleBreakingStrategy,
	LayeringStrategy,
	NodePlacementStrategy,
	MergeEdges,
	MergeHierarchyEdges,
	SelfLoopDistribution,
	CoffmanGrahamLayerBound,
	NodeFlexibility,
	ImproveCuts,
	ImproveWrappedEdges,
	AspectRatio,
	ExpandNodes,
	ContentAlignment,
	EdgeLabelsPlacement,
	EdgeLabelsInline,
}

/// <summary>
/// Matches an option key to <see cref="RrkOption"/> as ELK does, by its full id or by any part of the id after a dot,
/// and reads the option's values. Each method throws <see cref="RrkOptionException"/> with the key named.
/// </summary>
internal static class ElkOptions
{
	public const string CycleBreakingKey = "elk.layered.cycleBreaking.strategy";

	public const string NodeLabelsPlacementKey = "elk.nodeLabels.placement";

	private static readonly (string Id, RrkOption Option)[] NodeOptions =
	[
		("org.eclipse.elk.algorithm", RrkOption.Algorithm),
		("org.eclipse.elk.direction", RrkOption.Direction),
		("org.eclipse.elk.hierarchyHandling", RrkOption.HierarchyHandling),
		("org.eclipse.elk.layered.spacing.baseValue", RrkOption.SpacingBaseValue),
		("org.eclipse.elk.spacing.nodeNode", RrkOption.SpacingNodeNode),
		("org.eclipse.elk.spacing.edgeEdge", RrkOption.SpacingEdgeEdge),
		("org.eclipse.elk.layered.spacing.edgeNodeBetweenLayers", RrkOption.SpacingEdgeNodeBetweenLayers),
		("org.eclipse.elk.padding", RrkOption.Padding),
		("org.eclipse.elk.spacing.portsSurrounding", RrkOption.PortsSurrounding),
		("org.eclipse.elk.nodeSize.minimum", RrkOption.NodeSizeMinimum),
		("org.eclipse.elk.nodeSize.constraints", RrkOption.NodeSizeConstraints),
		("org.eclipse.elk.nodeLabels.placement", RrkOption.NodeLabelsPlacement),
		("org.eclipse.elk.layered.layering.layerConstraint", RrkOption.LayerConstraint),
		("org.eclipse.elk.portAlignment.default", RrkOption.PortAlignmentDefault),
		("org.eclipse.elk.layered.considerModelOrder.strategy", RrkOption.ConsiderModelOrderStrategy),
		("org.eclipse.elk.layered.unnecessaryBendpoints", RrkOption.UnnecessaryBendpoints),
		("org.eclipse.elk.layered.nodePlacement.bk.fixedAlignment", RrkOption.FixedAlignment),
		("org.eclipse.elk.layered.crossingMinimization.forceNodeModelOrder", RrkOption.ForceNodeModelOrder),
		("org.eclipse.elk.layered.cycleBreaking.strategy", RrkOption.CycleBreakingStrategy),
		("org.eclipse.elk.layered.layering.strategy", RrkOption.LayeringStrategy),
		("org.eclipse.elk.layered.nodePlacement.strategy", RrkOption.NodePlacementStrategy),
		("org.eclipse.elk.layered.mergeEdges", RrkOption.MergeEdges),
		("org.eclipse.elk.layered.mergeHierarchyEdges", RrkOption.MergeHierarchyEdges),
		("org.eclipse.elk.layered.edgeRouting.selfLoopDistribution", RrkOption.SelfLoopDistribution),
		("org.eclipse.elk.layered.layering.coffmanGraham.layerBound", RrkOption.CoffmanGrahamLayerBound),
		("org.eclipse.elk.layered.nodePlacement.networkSimplex.nodeFlexibility", RrkOption.NodeFlexibility),
		("org.eclipse.elk.layered.wrapping.multiEdge.improveCuts", RrkOption.ImproveCuts),
		("org.eclipse.elk.layered.wrapping.multiEdge.improveWrappedEdges", RrkOption.ImproveWrappedEdges),
		("org.eclipse.elk.aspectRatio", RrkOption.AspectRatio),
		("org.eclipse.elk.expandNodes", RrkOption.ExpandNodes),
		("org.eclipse.elk.contentAlignment", RrkOption.ContentAlignment),
	];

	private static readonly (string Id, RrkOption Option)[] EdgeLabelOptions =
	[
		("org.eclipse.elk.edgeLabels.placement", RrkOption.EdgeLabelsPlacement),
		("org.eclipse.elk.edgeLabels.inline", RrkOption.EdgeLabelsInline),
	];

	private static readonly char[] SetSeparators = [' ', ',', '[', ']'];

	/// <summary>The node option <paramref name="key"/> names.</summary>
	/// <param name="owner">The owner as a message names it, such as <c>the node 'A'</c>.</param>
	public static RrkOption NodeOption(string key, string value, string owner) => Find(NodeOptions, key, value, owner);

	/// <summary>The edge label option <paramref name="key"/> names.</summary>
	public static RrkOption EdgeLabelOption(string key, string value, string owner) => Find(EdgeLabelOptions, key, value, owner);

	/// <summary>Throws for a key on an owner that takes no option.</summary>
	public static RrkOptionException NotRead(string key, string value, string owner) =>
		new(key, value, $"RRK does not read the option '{key}' of {owner}.");

	/// <summary>Throws for a value outside those <c>docs/api.md</c> lists for the key.</summary>
	public static RrkOptionException Unsupported(string key, string value, string owner, string accepted) =>
		new(key, value, $"{Capital(owner)} sets the option '{key}' to '{value}', which RRK does not support. RRK takes {accepted}.");

	/// <summary>The value when it is one of <paramref name="accepted"/>.</summary>
	public static string OneOf(string key, string value, string owner, params string[] accepted) =>
		Array.IndexOf(accepted, value) >= 0 ? value : throw Unsupported(key, value, owner, Join(accepted));

	public static bool Boolean(string key, string value, string owner) =>
		string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) ? true
		: string.Equals(value, "false", StringComparison.OrdinalIgnoreCase) ? false
		: throw Unsupported(key, value, owner, "true or false");

	/// <summary>A finite number in JavaScript's or Java's notation.</summary>
	public static double Number(string key, string value, string owner) =>
		TryNumber(value.Trim(), out var number) ? number : throw Unsupported(key, value, owner, "a finite number");

	public static int Integer(string key, string value, string owner) =>
		int.TryParse(value.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
			? number
			: throw Unsupported(key, value, owner, "an integer");

	/// <summary>The words of a set such as <c>[H_CENTER V_TOP, INSIDE]</c>, in their order.</summary>
	public static string[] Words(string value) => value.Split(SetSeparators, StringSplitOptions.RemoveEmptyEntries);

	/// <summary>Whether the set holds exactly <paramref name="words"/>, in any order.</summary>
	public static bool IsSet(string value, params string[] words)
	{
		var given = Words(value);
		return given.Length == words.Length && given.Distinct(StringComparer.Ordinal).Count() == given.Length && given.All(w => Array.IndexOf(words, w) >= 0);
	}

	/// <summary>
	/// ELK's <c>ElkPadding</c> or spacing of the form <c>[top=24,left=24,bottom=24,right=24]</c>, the brackets optional and
	/// every side given once, as top, left, bottom and right.
	/// </summary>
	public static (double Top, double Left, double Bottom, double Right) Sides(string key, string value, string owner)
	{
		var sides = new double[4];
		var seen = 0;
		foreach (var part in value.Trim().TrimStart('[').TrimEnd(']').Split(','))
		{
			var pair = part.Split('=');
			var side = pair.Length != 2 ? -1 : pair[0].Trim() switch
			{
				"top" => 0,
				"left" => 1,
				"bottom" => 2,
				"right" => 3,
				_ => -1,
			};
			if (side < 0 || (seen & (1 << side)) != 0 || !TryNumber(pair[1].Trim(), out sides[side]))
				throw Unsupported(key, value, owner, "[top=t,left=l,bottom=b,right=r] with each side once");
			seen |= 1 << side;
		}

		return seen == 15 ? (sides[0], sides[1], sides[2], sides[3]) : throw Unsupported(key, value, owner, "[top=t,left=l,bottom=b,right=r] with each side once");
	}

	/// <summary>ELK's <c>KVector</c> of the form <c>(48.6875, 39)</c>, the parentheses optional.</summary>
	public static (double X, double Y) Vector(string key, string value, string owner)
	{
		var parts = value.Trim().TrimStart('(').TrimEnd(')').Split(',');
		return parts.Length == 2 && TryNumber(parts[0].Trim(), out var x) && TryNumber(parts[1].Trim(), out var y)
			? (x, y)
			: throw Unsupported(key, value, owner, "a pair of finite numbers (x, y)");
	}

	private static RrkOption Find((string Id, RrkOption Option)[] table, string key, string value, string owner)
	{
		var found = -1;
		for (var i = 0; i < table.Length; i++)
		{
			var id = table[i].Id;
			if (id == key || (id.Length > key.Length && id.EndsWith(key, StringComparison.Ordinal) && id[id.Length - key.Length - 1] == '.'))
			{
				if (found >= 0)
					throw new RrkOptionException(key, value, $"The option '{key}' of {owner} names more than one option RRK reads. Give more of its id.");
				found = i;
			}
		}

		return found >= 0 ? table[found].Option : throw NotRead(key, value, owner);
	}

	private static bool TryNumber(string text, out double number) =>
		double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && double.IsFinite(number);

	private static string Join(string[] values) =>
		values.Length == 1 ? values[0] : string.Join(", ", values[..^1]) + " or " + values[^1];

	private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
}
