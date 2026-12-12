// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.loops.SelfLoopPort</c>, a port at an end of at least one self loop, as arrays indexed by the
/// id of each one, its place in the order it was made. Its lists of incoming and outgoing self loops are lists of
/// <see cref="RrkModel.Lists"/> of ids of <see cref="SelfLoopEdge"/>. <see cref="Reset"/> forgets every one and keeps
/// the arrays.
/// </summary>
internal sealed class SelfLoopPort
{
	private const int FirstLength = 16;

	private readonly RrkModel _model;
	private int _count;
	private int[] _lPort = new int[FirstLength];
	private bool[] _hadOnlySelfLoops = new bool[FirstLength];
	private bool[] _hidden = new bool[FirstLength];
	private int[] _incoming = new int[FirstLength];
	private int[] _outgoing = new int[FirstLength];

	public SelfLoopPort(RrkModel model)
	{
		_model = model;
	}

	public int Count => _count;

	public void Reset() => _count = 0;

	/// <summary>A new one for the port, not hidden, with whether every edge of the port is a self loop, as the constructor.</summary>
	public int Create(int lPort)
	{
		var slPort = _count;
		if (slPort == _lPort.Length)
		{
			_lPort = RrkScratch.GrowInts(_lPort, slPort + 1);
			_hadOnlySelfLoops = RrkScratch.GrowBools(_hadOnlySelfLoops, slPort + 1);
			_hidden = RrkScratch.GrowBools(_hidden, slPort + 1);
			_incoming = RrkScratch.GrowInts(_incoming, slPort + 1);
			_outgoing = RrkScratch.GrowInts(_outgoing, slPort + 1);
		}

		var model = _model;
		var onlySelfLoops = true;
		for (var e = 0; e < model.Degree(lPort); e++)
		{
			if (!model.IsSelfLoop(model.ConnectedEdge(lPort, e)))
				onlySelfLoops = false;
		}

		_lPort[slPort] = lPort;
		_hadOnlySelfLoops[slPort] = onlySelfLoops;
		_hidden[slPort] = false;
		_incoming[slPort] = model.Lists.Create();
		_outgoing[slPort] = model.Lists.Create();
		_count = slPort + 1;
		return slPort;
	}

	public int LPort(int slPort) => _lPort[slPort];

	/// <summary>Whether every edge of the port was a self loop when it was made, so it may be hidden from its node.</summary>
	public bool HadOnlySelfLoops(int slPort) => _hadOnlySelfLoops[slPort];

	/// <summary>Whether the port is off its node, as <see cref="SelfLoopPreProcessor"/> hides it.</summary>
	public bool IsHidden(int slPort) => _hidden[slPort];

	public void SetHidden(int slPort, bool hidden) => _hidden[slPort] = hidden;

	public int IncomingSLEdges(int slPort) => _incoming[slPort];

	public int OutgoingSLEdges(int slPort) => _outgoing[slPort];

	/// <summary>The self loops that enter the port less those that leave it, as <c>getSLNetFlow</c>.</summary>
	public int SLNetFlow(int slPort) => _model.Lists.Count(_incoming[slPort]) - _model.Lists.Count(_outgoing[slPort]);
}
