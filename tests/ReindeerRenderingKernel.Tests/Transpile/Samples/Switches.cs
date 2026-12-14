namespace ReindeerRenderingKernel.Tests.Transpile.Samples;

/// <summary>The kinds of ELK's LNode that mermaid's options make. The engine's arrays hold them as ints.</summary>
internal enum NodeKind
{
	Normal,
	LongEdge,
	Label,
	ExternalPort = 7,
}

/// <summary>Switch statements and switch expressions over an enum, an int and a char, which every target writes as if chains.</summary>
internal static class Switches
{
	public static readonly NodeKind[] Kinds = [NodeKind.Normal, NodeKind.LongEdge, NodeKind.Label, NodeKind.ExternalPort];

	public static int Weight(NodeKind kind) => kind switch
	{
		NodeKind.Normal => 1,
		NodeKind.LongEdge or NodeKind.Label => 2 + (int)kind,
		_ => -1,
	};

	public static double Scale(int level) => level switch
	{
		0 => 0.5,
		1 or 2 => 1,
		_ => level * 1.5,
	};

	public static int Classify(char c)
	{
		switch (c)
		{
			case 'a':
			case 'e':
				return 1;
			case '-':
				return 2;
			default:
				return 0;
		}
	}

	public static int Tally(int[] values)
	{
		var sum = 0;
		foreach (var value in values)
		{
			switch (value % 4)
			{
				case 0:
					sum += 10;
					break;
				case 1 or 2:
					{
						var doubled = value * 2;
						sum += doubled;
						break;
					}
				case -1:
					continue;
				default:
					sum -= 1;
					break;
			}

			sum += 1000;
		}

		return sum;
	}

	public static NodeKind Next(NodeKind kind)
	{
		var next = NodeKind.Normal;
		switch (kind)
		{
			case NodeKind.Normal:
				next = NodeKind.LongEdge;
				break;
			case NodeKind.LongEdge:
				next = NodeKind.Label;
				break;
			case NodeKind.Label:
				next = NodeKind.ExternalPort;
				break;
		}

		return next;
	}
}
