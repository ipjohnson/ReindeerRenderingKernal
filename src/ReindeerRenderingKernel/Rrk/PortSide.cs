// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>ELK's <c>PortSide</c>, in its order. A port's side is <see cref="Undefined"/> until a processor sets it.</summary>
internal enum PortSide
{
	Undefined,
	North,
	East,
	South,
	West,
}

/// <summary>The methods of ELK's <c>PortSide</c>.</summary>
internal static class PortSides
{
	/// <summary><c>PortSide.fromDirection</c>: the side a graph's direction points to.</summary>
	public static PortSide FromDirection(Direction direction) => direction switch
	{
		Direction.Up => PortSide.North,
		Direction.Right => PortSide.East,
		Direction.Down => PortSide.South,
		Direction.Left => PortSide.West,
		_ => PortSide.Undefined,
	};

	/// <summary><c>PortSide.opposed</c>.</summary>
	public static PortSide Opposed(PortSide side) => side switch
	{
		PortSide.North => PortSide.South,
		PortSide.East => PortSide.West,
		PortSide.South => PortSide.North,
		PortSide.West => PortSide.East,
		_ => PortSide.Undefined,
	};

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
