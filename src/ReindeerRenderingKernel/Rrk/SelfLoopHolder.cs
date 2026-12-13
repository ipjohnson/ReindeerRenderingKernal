// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>intermediate.loops.SelfLoopHolder</c>, the self loops of one node gathered into <see cref="SelfHyperLoop"/>s,
/// as arrays indexed by the id of each holder, its place in the order it was made. A node's holder is
/// <see cref="RrkModel.NodeSelfLoopHolder"/>. <see cref="Reset"/> forgets every holder and keeps the arrays.
/// </summary>
/// <remarks>
/// ELK maps each port to its <see cref="SelfLoopPort"/> in a <c>LinkedHashMap</c>, so the values are a list in the
/// order the ports were added, and a lookup searches it. Its number of routing slots per side is four ints per holder,
/// one per side in the order of <see cref="PortSide"/>.
/// </remarks>
internal sealed class SelfLoopHolder
{
	private const int FirstLength = 16;
	private const int Unvisited = 0;
	private const int Visited = 1;
	private const int Sides = 4;

	private readonly RrkModel _model;
	private int _count;
	private int[] _node = new int[FirstLength];
	private int[] _hyperLoops = new int[FirstLength];
	private int[] _ports = new int[FirstLength];
	private bool[] _portsHidden = new bool[FirstLength];
	private int[] _routingSlotCount = new int[FirstLength * Sides];
	private int[] _queue = new int[FirstLength];

	public SelfLoopHolder(RrkModel model)
	{
		_model = model;
	}

	public int Count => _count;

	public void Reset() => _count = 0;

	/// <summary>Whether the node is a normal node with an outgoing self loop, as <c>needsSelfLoopProcessing</c>.</summary>
	public static bool NeedsSelfLoopProcessing(RrkModel model, int lNode)
	{
		if (model.TypeOf(lNode) != NodeType.Normal)
			return false;
		var lists = model.Lists;
		var ports = model.Ports(lNode);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var outgoing = model.Outgoing(lists.Get(ports, p));
			for (var e = 0; e < lists.Count(outgoing); e++)
			{
				if (model.IsSelfLoop(lists.Get(outgoing, e)))
					return true;
			}
		}

		return false;
	}

	/// <summary>Makes the node's holder, sets it on the node and gathers the node's self loops into it, as <c>install</c>.</summary>
	public int Install(int lNode)
	{
		var holder = _count;
		if (holder == _node.Length)
		{
			_node = RrkScratch.GrowInts(_node, holder + 1);
			_hyperLoops = RrkScratch.GrowInts(_hyperLoops, holder + 1);
			_ports = RrkScratch.GrowInts(_ports, holder + 1);
			_portsHidden = RrkScratch.GrowBools(_portsHidden, holder + 1);
			_routingSlotCount = RrkScratch.GrowInts(_routingSlotCount, (holder + 1) * Sides);
		}

		var model = _model;
		_node[holder] = lNode;
		_hyperLoops[holder] = model.Lists.Create();
		_ports[holder] = model.Lists.Create();
		_portsHidden[holder] = false;
		Array.Fill(_routingSlotCount, 0, holder * Sides, Sides);
		_count = holder + 1;
		model.SetNodeSelfLoopHolder(lNode, holder);
		Initialize(holder);
		return holder;
	}

	public int LNode(int holder) => _node[holder];

	/// <summary>The list of the holder's <see cref="SelfHyperLoop"/>s, in the order they were found.</summary>
	public int SLHyperLoops(int holder) => _hyperLoops[holder];

	/// <summary>The list of the holder's <see cref="SelfLoopPort"/>s, the values of ELK's <c>slPorts</c> map in its order.</summary>
	public int SLPorts(int holder) => _ports[holder];

	/// <summary>Whether a port of the holder is off its node, as <c>arePortsHidden</c>.</summary>
	public bool ArePortsHidden(int holder) => _portsHidden[holder];

	public void SetPortsHidden(int holder, bool hidden) => _portsHidden[holder] = hidden;

	/// <summary>The number of routing slots on the side of the holder's node, as <c>getRoutingSlotCount</c>.</summary>
	public int RoutingSlotCount(int holder, PortSide side) => _routingSlotCount[holder * Sides + (int)side - 1];

	/// <summary>Raises the number of routing slots on the side to <paramref name="count"/> unless it is higher already.</summary>
	public void RaiseRoutingSlotCount(int holder, PortSide side, int count)
	{
		var index = holder * Sides + (int)side - 1;
		_routingSlotCount[index] = JavaMath.MaxInt(_routingSlotCount[index], count);
	}

	/// <summary>
	/// Makes a <see cref="SelfLoopEdge"/> for each outgoing self loop of the node, with the ports at its ends, then gathers
	/// the edges into hyper loops by a breadth-first search from each port not yet visited, as <c>initialize</c>.
	/// </summary>
	private void Initialize(int holder)
	{
		var model = _model;
		var lists = model.Lists;
		var ports = model.Ports(_node[holder]);
		for (var p = 0; p < lists.Count(ports); p++)
		{
			var outgoing = model.Outgoing(lists.Get(ports, p));
			for (var e = 0; e < lists.Count(outgoing); e++)
			{
				var lEdge = lists.Get(outgoing, e);
				if (!model.IsSelfLoop(lEdge))
					continue;
				var slSource = SelfLoopPortFor(holder, model.Source(lEdge));
				var slTarget = SelfLoopPortFor(holder, model.Target(lEdge));
				model.SelfLoopEdges.Create(lEdge, slSource, slTarget);
			}
		}

		var slPorts = _ports[holder];
		var selfLoopPorts = model.SelfLoopPorts;
		for (var i = 0; i < lists.Count(slPorts); i++)
			model.PortId[selfLoopPorts.LPort(lists.Get(slPorts, i))] = Unvisited;

		for (var i = 0; i < lists.Count(slPorts); i++)
		{
			var slPort = lists.Get(slPorts, i);
			if (model.PortId[selfLoopPorts.LPort(slPort)] == Unvisited)
				lists.Add(_hyperLoops[holder], InitializeHyperLoop(holder, slPort));
		}
	}

	/// <summary>The holder's <see cref="SelfLoopPort"/> of the port, made now when it has none, as <c>selfLoopPortFor</c>.</summary>
	private int SelfLoopPortFor(int holder, int lPort)
	{
		var model = _model;
		var lists = model.Lists;
		var slPorts = _ports[holder];
		for (var i = 0; i < lists.Count(slPorts); i++)
		{
			var slPort = lists.Get(slPorts, i);
			if (model.SelfLoopPorts.LPort(slPort) == lPort)
				return slPort;
		}

		var created = model.SelfLoopPorts.Create(lPort);
		lists.Add(slPorts, created);
		return created;
	}

	/// <summary>
	/// A new hyper loop of every self loop reached from the port, as <c>initializeHyperLoop</c>: a queue that marks a port
	/// visited when it leaves the queue, so a port may enter it more than once, and adds each port's outgoing self loops
	/// before its incoming ones.
	/// </summary>
	private int InitializeHyperLoop(int holder, int slPort)
	{
		var model = _model;
		var lists = model.Lists;
		var selfLoopPorts = model.SelfLoopPorts;
		var selfLoopEdges = model.SelfLoopEdges;
		var slLoop = model.SelfHyperLoops.Create(holder);
		var head = 0;
		var tail = Enqueue(0, slPort);
		while (head < tail)
		{
			var current = _queue[head];
			head++;
			model.PortId[selfLoopPorts.LPort(current)] = Visited;

			var outgoing = selfLoopPorts.OutgoingSLEdges(current);
			for (var e = 0; e < lists.Count(outgoing); e++)
			{
				var slEdge = lists.Get(outgoing, e);
				model.SelfHyperLoops.AddSelfLoopEdge(slLoop, slEdge);
				var slTarget = selfLoopEdges.SLTarget(slEdge);
				if (model.PortId[selfLoopPorts.LPort(slTarget)] == Unvisited)
					tail = Enqueue(tail, slTarget);
			}

			var incoming = selfLoopPorts.IncomingSLEdges(current);
			for (var e = 0; e < lists.Count(incoming); e++)
			{
				var slEdge = lists.Get(incoming, e);
				model.SelfHyperLoops.AddSelfLoopEdge(slLoop, slEdge);
				var slSource = selfLoopEdges.SLSource(slEdge);
				if (model.PortId[selfLoopPorts.LPort(slSource)] == Unvisited)
					tail = Enqueue(tail, slSource);
			}
		}

		return slLoop;
	}

	private int Enqueue(int tail, int slPort)
	{
		_queue = RrkScratch.GrowInts(_queue, tail + 1);
		_queue[tail] = slPort;
		return tail + 1;
	}
}
