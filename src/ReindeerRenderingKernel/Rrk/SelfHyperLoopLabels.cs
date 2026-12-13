// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.loops.SelfHyperLoopLabels</c>, the labels of a self hyper loop placed as one box, as arrays
/// indexed by the id of each one, its place in the order it was made. Its labels are a list of
/// <see cref="RrkModel.Lists"/>. <see cref="Reset"/> forgets every one and keeps the arrays.
/// </summary>
/// <remarks>
/// The box's size grows as each label is added, stacked down in a horizontal layout and across in any other, with the
/// graph's direction and label spacing read when the box is made, as ELK reads them in the constructor.
/// <see cref="LabelPlacer"/> gives the box its side, alignment and position across the side, and
/// <see cref="OrthogonalSelfLoopRouter"/> its position away from the node.
/// </remarks>
internal sealed class SelfHyperLoopLabels
{
	private const int FirstLength = 16;

	private readonly RrkModel _model;
	private int _count;
	private int[] _labels = new int[FirstLength];
	private int[] _id = new int[FirstLength];
	private int[] _direction = new int[FirstLength];
	private double[] _labelLabelSpacing = new double[FirstLength];
	private int[] _side = new int[FirstLength];
	private int[] _alignment = new int[FirstLength];
	private int[] _alignmentReference = new int[FirstLength];

	/// <summary>The width of the box each one needs for its labels.</summary>
	public double[] SizeX = new double[FirstLength];

	public double[] SizeY = new double[FirstLength];

	/// <summary>The box's top left corner relative to the node, which the placer and the router set.</summary>
	public double[] PositionX = new double[FirstLength];

	public double[] PositionY = new double[FirstLength];

	public SelfHyperLoopLabels(RrkModel model)
	{
		_model = model;
	}

	public int Count => _count;

	public void Reset() => _count = 0;

	/// <summary>A new one without labels for a hyper loop of the holder's node, as the constructor.</summary>
	public int Create(int slHolder)
	{
		var slLabels = _count;
		if (slLabels == _labels.Length)
		{
			_labels = RrkScratch.GrowInts(_labels, slLabels + 1);
			_id = RrkScratch.GrowInts(_id, slLabels + 1);
			_direction = RrkScratch.GrowInts(_direction, slLabels + 1);
			_labelLabelSpacing = RrkScratch.GrowDoubles(_labelLabelSpacing, slLabels + 1);
			_side = RrkScratch.GrowInts(_side, slLabels + 1);
			_alignment = RrkScratch.GrowInts(_alignment, slLabels + 1);
			_alignmentReference = RrkScratch.GrowInts(_alignmentReference, slLabels + 1);
			SizeX = RrkScratch.GrowDoubles(SizeX, slLabels + 1);
			SizeY = RrkScratch.GrowDoubles(SizeY, slLabels + 1);
			PositionX = RrkScratch.GrowDoubles(PositionX, slLabels + 1);
			PositionY = RrkScratch.GrowDoubles(PositionY, slLabels + 1);
		}

		var model = _model;
		var graph = model.NodeGraph(model.SelfLoopHolders.LNode(slHolder));
		_labels[slLabels] = model.Lists.Create();
		_id[slLabels] = 0;
		_direction[slLabels] = (int)model.GraphDirection(graph);
		_labelLabelSpacing[slLabels] = model.Spacing(graph, SpacingOption.LabelLabel);
		_side[slLabels] = (int)PortSide.Undefined;
		_alignment[slLabels] = (int)SelfHyperLoopLabelsAlignment.Center;
		_alignmentReference[slLabels] = -1;
		SizeX[slLabels] = 0.0;
		SizeY[slLabels] = 0.0;
		PositionX[slLabels] = 0.0;
		PositionY[slLabels] = 0.0;
		_count = slLabels + 1;
		return slLabels;
	}

	/// <summary>The list of the labels, in the order they were added.</summary>
	public int LLabels(int slLabels) => _labels[slLabels];

	/// <summary>A number a step sets for its own use, as ELK's public field <c>id</c>.</summary>
	public int Id(int slLabels) => _id[slLabels];

	public void SetId(int slLabels, int id) => _id[slLabels] = id;

	/// <summary>The side the labels are placed on, <see cref="PortSide.Undefined"/> until <see cref="LabelPlacer"/> sets it.</summary>
	public PortSide Side(int slLabels) => (PortSide)_side[slLabels];

	public void SetSide(int slLabels, PortSide side) => _side[slLabels] = (int)side;

	public SelfHyperLoopLabelsAlignment Alignment(int slLabels) => (SelfHyperLoopLabelsAlignment)_alignment[slLabels];

	public void SetAlignment(int slLabels, SelfHyperLoopLabelsAlignment alignment) => _alignment[slLabels] = (int)alignment;

	/// <summary>The <see cref="SelfLoopPort"/> an alignment other than <see cref="SelfHyperLoopLabelsAlignment.Center"/> is relative to, or -1.</summary>
	public int AlignmentReferenceSLPort(int slLabels) => _alignmentReference[slLabels];

	public void SetAlignmentReferenceSLPort(int slLabels, int slPort) => _alignmentReference[slLabels] = slPort;

	/// <summary>Adds the edge's labels in their order and grows the box for each, as <c>addLLabels</c>.</summary>
	public void AddLLabels(int slLabels, int lLabels)
	{
		var lists = _model.Lists;
		for (var i = 0; i < lists.Count(lLabels); i++)
		{
			var lLabel = lists.Get(lLabels, i);
			lists.Add(_labels[slLabels], lLabel);
			UpdateSize(slLabels, lLabel);
		}
	}

	/// <summary>Grows the box for the label just added, as <c>updateSize</c>.</summary>
	private void UpdateSize(int slLabels, int lLabel)
	{
		var model = _model;
		var direction = (Direction)_direction[slLabels];
		var several = model.Lists.Count(_labels[slLabels]) > 1;
		if (direction == Direction.Left || direction == Direction.Right)
		{
			SizeX[slLabels] = JavaMath.Max(SizeX[slLabels], model.LabelWidth[lLabel]);
			SizeY[slLabels] += model.LabelHeight[lLabel];
			if (several)
				SizeY[slLabels] += _labelLabelSpacing[slLabels];
		}
		else
		{
			SizeX[slLabels] += model.LabelWidth[lLabel];
			SizeY[slLabels] = JavaMath.Max(SizeY[slLabels], model.LabelHeight[lLabel]);
			if (several)
				SizeX[slLabels] += _labelLabelSpacing[slLabels];
		}
	}

	/// <summary>Places each label from the box's position plus <paramref name="offsetX"/> and <paramref name="offsetY"/>, as <c>applyPlacement</c>.</summary>
	public void ApplyPlacement(int slLabels, double offsetX, double offsetY)
	{
		var direction = (Direction)_direction[slLabels];
		if (direction == Direction.Left || direction == Direction.Right)
			ApplyPlacementForHorizontalLayout(slLabels, offsetX, offsetY);
		else
			ApplyPlacementVerticalForVerticalLayout(slLabels, offsetX, offsetY);
	}

	private void ApplyPlacementForHorizontalLayout(int slLabels, double offsetX, double offsetY)
	{
		var model = _model;
		var lists = model.Lists;
		var x = PositionX[slLabels];
		var y = PositionY[slLabels];
		var alignment = Alignment(slLabels);
		var side = Side(slLabels);
		var labels = _labels[slLabels];
		for (var i = 0; i < lists.Count(labels); i++)
		{
			var lLabel = lists.Get(labels, i);
			if (alignment == SelfHyperLoopLabelsAlignment.Left || side == PortSide.East)
				model.LabelX[lLabel] = x;
			else if (alignment == SelfHyperLoopLabelsAlignment.Right || side == PortSide.West)
				model.LabelX[lLabel] = x + SizeX[slLabels] - model.LabelWidth[lLabel];
			else
				model.LabelX[lLabel] = x + (SizeX[slLabels] - model.LabelWidth[lLabel]) / 2;

			model.LabelY[lLabel] = y;
			model.LabelX[lLabel] += offsetX;
			model.LabelY[lLabel] += offsetY;
			y += model.LabelHeight[lLabel] + _labelLabelSpacing[slLabels];
		}
	}

	private void ApplyPlacementVerticalForVerticalLayout(int slLabels, double offsetX, double offsetY)
	{
		var model = _model;
		var lists = model.Lists;
		var x = PositionX[slLabels];
		var y = PositionY[slLabels];
		var side = Side(slLabels);
		var labels = _labels[slLabels];
		for (var i = 0; i < lists.Count(labels); i++)
		{
			var lLabel = lists.Get(labels, i);
			model.LabelX[lLabel] = x;
			if (side == PortSide.North)
				model.LabelY[lLabel] = y + SizeY[slLabels] - model.LabelHeight[lLabel];
			else
				model.LabelY[lLabel] = y;

			model.LabelX[lLabel] += offsetX;
			model.LabelY[lLabel] += offsetY;
			x += model.LabelWidth[lLabel] + _labelLabelSpacing[slLabels];
		}
	}
}
