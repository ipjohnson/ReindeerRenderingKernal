// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>The methods of ELK's <c>PortSide</c> that the self loop router calls.</summary>
internal static class PortSides
{
	/// <summary>The next side clockwise, or <see cref="PortSide.Undefined"/>, as <c>right</c>.</summary>
	public static PortSide Right(PortSide side) => side switch
	{
		PortSide.North => PortSide.East,
		PortSide.East => PortSide.South,
		PortSide.South => PortSide.West,
		PortSide.West => PortSide.North,
		_ => PortSide.Undefined,
	};

	/// <summary>The next side counter-clockwise, or <see cref="PortSide.Undefined"/>, as <c>left</c>.</summary>
	public static PortSide Left(PortSide side) => side switch
	{
		PortSide.North => PortSide.West,
		PortSide.East => PortSide.North,
		PortSide.South => PortSide.East,
		PortSide.West => PortSide.South,
		_ => PortSide.Undefined,
	};
}
