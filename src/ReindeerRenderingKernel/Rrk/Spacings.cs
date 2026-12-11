// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>Spacings</c>: which spacing option separates two nodes by their <see cref="NodeType"/>s, horizontally across
/// a layer and vertically within one. ELK makes one per graph with the same tables, so the model holds one and each
/// call names the graph. mermaid sets no <c>spacing.individual</c>, so a node's value is its graph's.
/// </summary>
internal sealed class Spacings
{
	private const int Types = 8;

	private readonly RrkModel _model;
	private readonly int[] _horizontal = new int[Types * Types];
	private readonly int[] _vertical = new int[Types * Types];

	public Spacings(RrkModel model)
	{
		_model = model;
		Array.Fill(_horizontal, -1);
		Array.Fill(_vertical, -1);
		PrecalculateNodeTypeSpacings();
	}

	/// <summary>
	/// What <c>GraphConfigurator.configureGraphProperties</c> does to a graph's spacings before it makes the graph's
	/// <c>Spacings</c>: it raises <c>spacing.edgeEdge</c> to 2.
	/// </summary>
	public void Prepare(int graph)
	{
		if (_model.Spacing(graph, SpacingOption.EdgeEdge) < 2.0)
			_model.SetSpacing(graph, SpacingOption.EdgeEdge, 2.0);
	}

	/// <summary>The spacing between two nodes of adjacent layers, the larger of their graphs' values.</summary>
	public double HorizontalSpacing(int node1, int node2) => LocalSpacing(node1, node2, _horizontal);

	public double HorizontalSpacingOfTypes(int graph, NodeType type1, NodeType type2) =>
		_model.Spacing(graph, Option(type1, type2, _horizontal));

	/// <summary>The spacing between two nodes of one layer, the larger of their graphs' values.</summary>
	public double VerticalSpacing(int node1, int node2) => LocalSpacing(node1, node2, _vertical);

	public double VerticalSpacingOfTypes(int graph, NodeType type1, NodeType type2) =>
		_model.Spacing(graph, Option(type1, type2, _vertical));

	private double LocalSpacing(int node1, int node2, int[] options)
	{
		var option = Option(_model.TypeOf(node1), _model.TypeOf(node2), options);
		var spacing1 = _model.Spacing(_model.NodeGraph(node1), option);
		var spacing2 = _model.Spacing(_model.NodeGraph(node2), option);
		return JavaMath.Max(spacing1, spacing2);
	}

	private static SpacingOption Option(NodeType type1, NodeType type2, int[] options)
	{
		var option = options[(int)type1 * Types + (int)type2];
		if (option < 0)
			throw new InvalidOperationException("ELK has no spacing option between these node types.");
		return (SpacingOption)option;
	}

	private void PrecalculateNodeTypeSpacings()
	{
		NodeTypeSpacingBoth(NodeType.Normal, SpacingOption.NodeNode, SpacingOption.NodeNodeBetweenLayers);
		PairSpacingBoth(NodeType.Normal, NodeType.LongEdge, SpacingOption.EdgeNode, SpacingOption.EdgeNodeBetweenLayers);
		PairSpacing(NodeType.Normal, NodeType.NorthSouthPort, SpacingOption.EdgeNode);
		PairSpacing(NodeType.Normal, NodeType.ExternalPort, SpacingOption.EdgeNode);
		PairSpacingBoth(NodeType.Normal, NodeType.Label, SpacingOption.NodeNode, SpacingOption.NodeNodeBetweenLayers);

		NodeTypeSpacingBoth(NodeType.LongEdge, SpacingOption.EdgeEdge, SpacingOption.EdgeEdgeBetweenLayers);
		PairSpacing(NodeType.LongEdge, NodeType.NorthSouthPort, SpacingOption.EdgeEdge);
		PairSpacing(NodeType.LongEdge, NodeType.ExternalPort, SpacingOption.EdgeEdge);
		PairSpacingBoth(NodeType.LongEdge, NodeType.Label, SpacingOption.EdgeNode, SpacingOption.EdgeNodeBetweenLayers);

		NodeTypeSpacing(NodeType.NorthSouthPort, SpacingOption.EdgeEdge);
		PairSpacing(NodeType.NorthSouthPort, NodeType.ExternalPort, SpacingOption.EdgeEdge);
		PairSpacing(NodeType.NorthSouthPort, NodeType.Label, SpacingOption.LabelNode);

		NodeTypeSpacing(NodeType.ExternalPort, SpacingOption.PortPort);
		PairSpacingBoth(NodeType.ExternalPort, NodeType.Label, SpacingOption.LabelPortVertical, SpacingOption.LabelPortHorizontal);

		NodeTypeSpacingBoth(NodeType.Label, SpacingOption.EdgeEdge, SpacingOption.EdgeEdge);

		NodeTypeSpacingBoth(NodeType.BreakingPoint, SpacingOption.EdgeEdge, SpacingOption.EdgeEdgeBetweenLayers);
		PairSpacingBoth(NodeType.BreakingPoint, NodeType.Normal, SpacingOption.EdgeNode, SpacingOption.EdgeNodeBetweenLayers);
		PairSpacingBoth(NodeType.BreakingPoint, NodeType.Label, SpacingOption.EdgeNode, SpacingOption.EdgeNodeBetweenLayers);
		PairSpacingBoth(NodeType.BreakingPoint, NodeType.LongEdge, SpacingOption.EdgeNode, SpacingOption.EdgeNodeBetweenLayers);
	}

	private void NodeTypeSpacing(NodeType type, SpacingOption vertical) =>
		_vertical[(int)type * Types + (int)type] = (int)vertical;

	private void NodeTypeSpacingBoth(NodeType type, SpacingOption vertical, SpacingOption horizontal)
	{
		_vertical[(int)type * Types + (int)type] = (int)vertical;
		_horizontal[(int)type * Types + (int)type] = (int)horizontal;
	}

	private void PairSpacing(NodeType type1, NodeType type2, SpacingOption vertical)
	{
		_vertical[(int)type1 * Types + (int)type2] = (int)vertical;
		_vertical[(int)type2 * Types + (int)type1] = (int)vertical;
	}

	private void PairSpacingBoth(NodeType type1, NodeType type2, SpacingOption vertical, SpacingOption horizontal)
	{
		_vertical[(int)type1 * Types + (int)type2] = (int)vertical;
		_vertical[(int)type2 * Types + (int)type1] = (int)vertical;
		_horizontal[(int)type1 * Types + (int)type2] = (int)horizontal;
		_horizontal[(int)type2 * Types + (int)type1] = (int)horizontal;
	}
}
