// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.loops.SelfHyperLoop</c>, the self loops of a node that share ports, with the ports they join,
/// as arrays indexed by the id of each one, its place in the order it was made. Its ports, edges and ports per side are
/// lists of <see cref="RrkModel.Lists"/>. <see cref="Reset"/> forgets every one and keeps the arrays.
/// </summary>
/// <remarks>
/// ELK keeps the edges in a <c>HashSet</c>, which no step iterates in an order that changes its result, so they are a
/// list in the order they were added. Its multimap of ports per side is a list per side, each in the order of the
/// loop's ports, as <c>ArrayListMultimap</c> keeps them. Its <c>EnumSet</c> of occupied sides is a bit per side, so it
/// iterates in the order of <see cref="PortSide"/> as ELK's does.
/// </remarks>
internal sealed class SelfHyperLoop
{
	private const int FirstLength = 16;
	private const int Sides = 4;

	private readonly RrkModel _model;
	private int _count;
	private int[] _holder = new int[FirstLength];
	private int[] _ports = new int[FirstLength];
	private int[] _edges = new int[FirstLength];
	private int[] _type = new int[FirstLength];
	private int[] _portsBySide = new int[FirstLength * Sides];
	private int[] _labels = new int[FirstLength];
	private int[] _leftmost = new int[FirstLength];
	private int[] _rightmost = new int[FirstLength];
	private int[] _occupied = new int[FirstLength];
	private int[] _routingSlot = new int[FirstLength * Sides];

	public SelfHyperLoop(RrkModel model)
	{
		_model = model;
	}

	public int Count => _count;

	public void Reset() => _count = 0;

	/// <summary>A new one of the holder, without ports or edges, as the constructor.</summary>
	public int Create(int slHolder)
	{
		var slLoop = _count;
		if (slLoop == _holder.Length)
		{
			_holder = RrkScratch.GrowInts(_holder, slLoop + 1);
			_ports = RrkScratch.GrowInts(_ports, slLoop + 1);
			_edges = RrkScratch.GrowInts(_edges, slLoop + 1);
			_type = RrkScratch.GrowInts(_type, slLoop + 1);
			_portsBySide = RrkScratch.GrowInts(_portsBySide, (slLoop + 1) * Sides);
			_labels = RrkScratch.GrowInts(_labels, slLoop + 1);
			_leftmost = RrkScratch.GrowInts(_leftmost, slLoop + 1);
			_rightmost = RrkScratch.GrowInts(_rightmost, slLoop + 1);
			_occupied = RrkScratch.GrowInts(_occupied, slLoop + 1);
			_routingSlot = RrkScratch.GrowInts(_routingSlot, (slLoop + 1) * Sides);
		}

		_holder[slLoop] = slHolder;
		_ports[slLoop] = _model.Lists.Create();
		_edges[slLoop] = _model.Lists.Create();
		_type[slLoop] = (int)SelfLoopType.OneSide;
		Array.Fill(_portsBySide, -1, slLoop * Sides, Sides);
		_labels[slLoop] = -1;
		_leftmost[slLoop] = -1;
		_rightmost[slLoop] = -1;
		_occupied[slLoop] = 0;
		Array.Fill(_routingSlot, 0, slLoop * Sides, Sides);
		_count = slLoop + 1;
		return slLoop;
	}

	public int SLHolder(int slLoop) => _holder[slLoop];

	/// <summary>The loop's ports, in the order its edges brought them until <see cref="PortSideAssigner"/> sorts them.</summary>
	public int SLPorts(int slLoop) => _ports[slLoop];

	public int SLEdges(int slLoop) => _edges[slLoop];

	/// <summary>The loop's type, which <see cref="ComputePortsPerSide"/> sets.</summary>
	public SelfLoopType SelfLoopTypeOf(int slLoop) => (SelfLoopType)_type[slLoop];

	/// <summary>The list of the loop's ports on the side, which <see cref="ComputePortsPerSide"/> makes, in the order of <see cref="SLPorts"/>.</summary>
	public int SLPortsBySide(int slLoop, PortSide side) => _portsBySide[slLoop * Sides + (int)side - 1];

	public bool HasSLPortsOnSide(int slLoop, PortSide side) => _model.Lists.Count(SLPortsBySide(slLoop, side)) > 0;

	/// <summary>The loop's <see cref="SelfHyperLoopLabels"/>, or -1 when none of its edges has a label.</summary>
	public int SLLabels(int slLoop) => _labels[slLoop];

	/// <summary>The <see cref="SelfLoopPort"/> the loop's trunk starts at clockwise, which <see cref="RoutingDirector"/> sets.</summary>
	public int LeftmostPort(int slLoop) => _leftmost[slLoop];

	public void SetLeftmostPort(int slLoop, int slPort) => _leftmost[slLoop] = slPort;

	/// <summary>The <see cref="SelfLoopPort"/> the loop's trunk ends at clockwise, which <see cref="RoutingDirector"/> sets.</summary>
	public int RightmostPort(int slLoop) => _rightmost[slLoop];

	public void SetRightmostPort(int slLoop, int slPort) => _rightmost[slLoop] = slPort;

	/// <summary>Whether the loop is routed along the side, a member of ELK's <c>occupiedPortSides</c>.</summary>
	public bool OccupiesPortSide(int slLoop, PortSide side) => (_occupied[slLoop] & (1 << (int)side)) != 0;

	public void AddOccupiedPortSide(int slLoop, PortSide side) => _occupied[slLoop] |= 1 << (int)side;

	/// <summary>The first side the loop is routed along in the order of <see cref="PortSide"/>, as the first of ELK's <c>EnumSet</c>.</summary>
	public PortSide FirstOccupiedPortSide(int slLoop)
	{
		for (var side = (int)PortSide.North; side <= (int)PortSide.West; side++)
		{
			if (OccupiesPortSide(slLoop, (PortSide)side))
				return (PortSide)side;
		}

		throw new InvalidOperationException("The loop occupies no port side");
	}

	/// <summary>The routing slot the loop takes on the side.</summary>
	public int RoutingSlot(int slLoop, PortSide side) => _routingSlot[slLoop * Sides + (int)side - 1];

	/// <summary>Sets the loop's routing slot on the side and raises its holder's number of slots there to hold it, as <c>setRoutingSlot</c>.</summary>
	public void SetRoutingSlot(int slLoop, PortSide side, int slot)
	{
		_routingSlot[slLoop * Sides + (int)side - 1] = slot;
		_model.SelfLoopHolders.RaiseRoutingSlotCount(_holder[slLoop], side, slot + 1);
	}

	/// <summary>
	/// Adds the edge and its ports unless it is in the loop already, and the edge's labels to the loop's labels, made for
	/// the first edge with a label, as <c>addSelfLoopEdge</c>.
	/// </summary>
	public void AddSelfLoopEdge(int slLoop, int slEdge)
	{
		var model = _model;
		var lists = model.Lists;
		var edges = _edges[slLoop];
		if (lists.IndexOf(edges, slEdge) >= 0)
			return;
		lists.Add(edges, slEdge);
		var slEdges = model.SelfLoopEdges;
		slEdges.SetSLHyperLoop(slEdge, slLoop);

		var ports = _ports[slLoop];
		var slSource = slEdges.SLSource(slEdge);
		if (lists.IndexOf(ports, slSource) < 0)
			lists.Add(ports, slSource);
		var slTarget = slEdges.SLTarget(slEdge);
		if (lists.IndexOf(ports, slTarget) < 0)
			lists.Add(ports, slTarget);

		var lLabels = model.EdgeLabels(slEdges.LEdge(slEdge));
		if (lists.Count(lLabels) > 0)
		{
			if (_labels[slLoop] < 0)
				_labels[slLoop] = model.SelfLoopLabels.Create(_holder[slLoop]);
			model.SelfLoopLabels.AddLLabels(_labels[slLoop], lLabels);
		}
	}

	/// <summary>
	/// Puts each port in the list of its side and sets the loop's type from the sides it uses, as
	/// <c>computePortsPerSide</c> with <c>SelfLoopType.fromPortSides</c>, which refuses a port of no side.
	/// </summary>
	public void ComputePortsPerSide(int slLoop)
	{
		var model = _model;
		var lists = model.Lists;
		for (var s = 0; s < Sides; s++)
			_portsBySide[slLoop * Sides + s] = lists.Create();
		var ports = _ports[slLoop];
		for (var i = 0; i < lists.Count(ports); i++)
		{
			var slPort = lists.Get(ports, i);
			var side = model.Side(model.SelfLoopPorts.LPort(slPort));
			if (side == PortSide.Undefined)
				throw new InvalidOperationException("Port sides must not contain UNDEFINED");
			lists.Add(SLPortsBySide(slLoop, side), slPort);
		}

		var north = HasSLPortsOnSide(slLoop, PortSide.North);
		var east = HasSLPortsOnSide(slLoop, PortSide.East);
		var south = HasSLPortsOnSide(slLoop, PortSide.South);
		var west = HasSLPortsOnSide(slLoop, PortSide.West);
		var sides = (north ? 1 : 0) + (east ? 1 : 0) + (south ? 1 : 0) + (west ? 1 : 0);
		var type = SelfLoopType.FourSides;
		if (sides == 1)
			type = SelfLoopType.OneSide;
		else if (sides == 2)
			type = (east && west) || (north && south) ? SelfLoopType.TwoSidesOpposing : SelfLoopType.TwoSidesCorner;
		else if (sides == 3)
			type = SelfLoopType.ThreeSides;
		_type[slLoop] = (int)type;
	}
}
