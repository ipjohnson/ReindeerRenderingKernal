// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>CrossingMatrixFiller</c>: for each pair of nodes of the free layer, the crossings between their edges and
/// the layers beside it with the one above the other, counted by
/// <see cref="BetweenLayerEdgeTwoNodeCrossingsCounter"/> the first time the pair is asked for and kept for the free layer.
/// </summary>
/// <remarks>
/// The matrix is indexed by the nodes' <see cref="RrkModel.NodeId"/>, which numbers the free layer's nodes from 0, and
/// is kept in one array of the layer's length squared. Mermaid's options choose <c>TWO_SIDED_GREEDY_SWITCH</c>, so both
/// sides are counted, and the one-sided counts are not ported.
/// </remarks>
internal sealed class CrossingMatrixFiller
{
	private const int FirstLength = 16;

	private readonly RrkModel _model;
	private readonly BetweenLayerEdgeTwoNodeCrossingsCounter _inBetweenLayerCrossingCounter;
	private bool[] _isCrossingMatrixFilled = new bool[FirstLength];
	private int[] _crossingMatrix = new int[FirstLength];
	private int _length;

	public CrossingMatrixFiller(RrkScratch scratch)
	{
		_model = scratch.Model;
		_inBetweenLayerCrossingCounter = new BetweenLayerEdgeTwoNodeCrossingsCounter(scratch);
	}

	/// <summary>Empties the matrix for the free layer of the order, as ELK's constructor makes it.</summary>
	public void Init(int currentNodeOrder, int freeLayerIndex)
	{
		var lists = _model.Lists;
		_length = lists.Count(lists.Get(currentNodeOrder, freeLayerIndex));
		var cells = _length * _length;
		_isCrossingMatrixFilled = RrkScratch.GrowBools(_isCrossingMatrixFilled, cells);
		_crossingMatrix = RrkScratch.GrowInts(_crossingMatrix, cells);
		Array.Clear(_isCrossingMatrixFilled, 0, cells);
		Array.Clear(_crossingMatrix, 0, cells);
		_inBetweenLayerCrossingCounter.Init(currentNodeOrder, freeLayerIndex);
	}

	/// <summary>The crossings between the edges of the two nodes with <paramref name="upperNode"/> above <paramref name="lowerNode"/>.</summary>
	public int GetCrossingMatrixEntry(int upperNode, int lowerNode)
	{
		var upper = _model.NodeId[upperNode];
		var lower = _model.NodeId[lowerNode];
		if (!_isCrossingMatrixFilled[upper * _length + lower])
		{
			FillCrossingMatrix(upperNode, lowerNode, upper, lower);
			_isCrossingMatrixFilled[upper * _length + lower] = true;
			_isCrossingMatrixFilled[lower * _length + upper] = true;
		}

		return _crossingMatrix[upper * _length + lower];
	}

	private void FillCrossingMatrix(int upperNode, int lowerNode, int upper, int lower)
	{
		var counter = _inBetweenLayerCrossingCounter;
		counter.CountBothSideCrossings(upperNode, lowerNode);
		_crossingMatrix[upper * _length + lower] = counter.UpperLowerCrossings;
		_crossingMatrix[lower * _length + upper] = counter.LowerUpperCrossings;
	}
}
