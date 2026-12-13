// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.loops.SelfLoopEdge</c>, one self loop with the <see cref="SelfLoopPort"/>s at its ends, as
/// arrays indexed by the id of each one, its place in the order it was made. <see cref="Reset"/> forgets every one and
/// keeps the arrays.
/// </summary>
internal sealed class SelfLoopEdge
{
	private const int FirstLength = 16;

	private readonly RrkModel _model;
	private int _count;
	private int[] _lEdge = new int[FirstLength];
	private int[] _hyperLoop = new int[FirstLength];
	private int[] _source = new int[FirstLength];
	private int[] _target = new int[FirstLength];

	public SelfLoopEdge(RrkModel model)
	{
		_model = model;
	}

	public int Count => _count;

	public void Reset() => _count = 0;

	/// <summary>
	/// A new one for the edge, in no hyper loop yet, added to the outgoing self loops of its source and the incoming ones
	/// of its target, as the constructor.
	/// </summary>
	public int Create(int lEdge, int slSource, int slTarget)
	{
		var slEdge = _count;
		if (slEdge == _lEdge.Length)
		{
			_lEdge = RrkScratch.GrowInts(_lEdge, slEdge + 1);
			_hyperLoop = RrkScratch.GrowInts(_hyperLoop, slEdge + 1);
			_source = RrkScratch.GrowInts(_source, slEdge + 1);
			_target = RrkScratch.GrowInts(_target, slEdge + 1);
		}

		_lEdge[slEdge] = lEdge;
		_hyperLoop[slEdge] = -1;
		_source[slEdge] = slSource;
		_target[slEdge] = slTarget;
		_count = slEdge + 1;
		var model = _model;
		model.Lists.Add(model.SelfLoopPorts.OutgoingSLEdges(slSource), slEdge);
		model.Lists.Add(model.SelfLoopPorts.IncomingSLEdges(slTarget), slEdge);
		return slEdge;
	}

	public int LEdge(int slEdge) => _lEdge[slEdge];

	/// <summary>The <see cref="SelfHyperLoop"/> the edge belongs to, or -1 until <see cref="SelfLoopHolder"/> gathers it into one.</summary>
	public int SLHyperLoop(int slEdge) => _hyperLoop[slEdge];

	public void SetSLHyperLoop(int slEdge, int slLoop) => _hyperLoop[slEdge] = slLoop;

	public int SLSource(int slEdge) => _source[slEdge];

	public int SLTarget(int slEdge) => _target[slEdge];

	/// <summary>Whether a label of the edge is inline, as <c>isInline</c>.</summary>
	public bool IsInline(int slEdge)
	{
		var model = _model;
		var labels = model.EdgeLabels(_lEdge[slEdge]);
		for (var i = 0; i < model.Lists.Count(labels); i++)
		{
			if (model.IsInline(model.Lists.Get(labels, i)))
				return true;
		}

		return false;
	}

	/// <summary>The side the labels of the edge's hyper loop are placed on, as <c>getLabelSide</c>.</summary>
	public PortSide LabelSide(int slEdge) => _model.SelfLoopLabels.Side(_model.SelfHyperLoops.SLLabels(_hyperLoop[slEdge]));
}
