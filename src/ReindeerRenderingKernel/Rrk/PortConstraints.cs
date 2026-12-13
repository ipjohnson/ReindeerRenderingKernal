// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>PortConstraints</c>, in its order. Mermaid sets none, so <see cref="ElkGraphImporter"/> makes every node
/// <see cref="Free"/>, and the processors fix a node's sides, order or positions as ELK does.
/// </summary>
internal enum PortConstraints
{
	Undefined,
	Free,
	FixedSide,
	FixedOrder,
	FixedRatio,
	FixedPos,
}

/// <summary>The predicates of ELK's <c>PortConstraints</c>.</summary>
internal static class PortConstraintsPredicates
{
	/// <summary><c>isPosFixed</c>.</summary>
	public static bool IsPosFixed(PortConstraints constraints) => constraints == PortConstraints.FixedPos;

	/// <summary><c>isRatioFixed</c>.</summary>
	public static bool IsRatioFixed(PortConstraints constraints) => constraints == PortConstraints.FixedRatio;

	/// <summary><c>isOrderFixed</c>.</summary>
	public static bool IsOrderFixed(PortConstraints constraints) =>
		constraints == PortConstraints.FixedOrder || constraints == PortConstraints.FixedRatio || constraints == PortConstraints.FixedPos;

	/// <summary><c>isSideFixed</c>.</summary>
	public static bool IsSideFixed(PortConstraints constraints) =>
		constraints != PortConstraints.Free && constraints != PortConstraints.Undefined;
}
