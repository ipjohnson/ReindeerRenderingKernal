// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>The ports of ELK's <c>LPort</c>.</summary>
internal sealed partial class RrkModel
{
	private int _portCount;
	private int[] _portNode = RrkScratch.NoInts;
	private int[] _portSide = RrkScratch.NoInts;
	private int[] _portIncoming = RrkScratch.NoInts;
	private int[] _portOutgoing = RrkScratch.NoInts;
	private int[] _portLabels = RrkScratch.NoInts;
	private bool[] _portExplicitAnchor = RrkScratch.NoBools;
	private bool[] _portConnectedToExternalNodes = RrkScratch.NoBools;
	private int[] _portDummy = RrkScratch.NoInts;
	private bool[] _portInsideConnections = RrkScratch.NoBools;
	private int[] _portLongEdgeTargetNode = RrkScratch.NoInts;
	private int[] _portEndLabelCell = RrkScratch.NoInts;
	private int[] _portEndLabels = RrkScratch.NoInts;
	public double[] PortX = RrkScratch.NoDoubles;
	public double[] PortY = RrkScratch.NoDoubles;
	public double[] PortWidth = RrkScratch.NoDoubles;
	public double[] PortHeight = RrkScratch.NoDoubles;
	public double[] PortAnchorX = RrkScratch.NoDoubles;
	public double[] PortAnchorY = RrkScratch.NoDoubles;
	public double[] PortMargin = RrkScratch.NoDoubles;

	/// <summary>The largest thickness of an edge at a port with end labels, ELK's <c>MAX_EDGE_THICKNESS</c>, which <see cref="EndLabelPreprocessor.GatherLabels"/> sets.</summary>
	public double[] PortMaxEdgeThickness = RrkScratch.NoDoubles;

	/// <summary>The port's <c>port.borderOffset</c>: how far it stands outside its node's border, 0 where none is set.</summary>
	public double[] PortBorderOffset = RrkScratch.NoDoubles;

	/// <summary>Each port's <c>id</c>, a number a processor sets for its own use, 0 for a new port as in Java.</summary>
	public int[] PortId = RrkScratch.NoInts;

	public int PortCount => _portCount;

	/// <summary>A new <c>LPort</c> on no node, of side <see cref="PortSide.Undefined"/>, without edges.</summary>
	public int AddPort()
	{
		var port = _portCount;
		if (port == _portNode.Length)
			GrowPorts(port + 1);
		_portNode[port] = -1;
		_portSide[port] = (int)PortSide.Undefined;
		_portIncoming[port] = Lists.Create();
		_portOutgoing[port] = Lists.Create();
		_portLabels[port] = Lists.Create();
		_portExplicitAnchor[port] = false;
		_portConnectedToExternalNodes[port] = true;
		_portDummy[port] = -1;
		_portInsideConnections[port] = false;
		_portLongEdgeTargetNode[port] = -1;
		_portEndLabelCell[port] = -1;
		_portEndLabels[port] = -1;
		PortX[port] = 0.0;
		PortY[port] = 0.0;
		PortWidth[port] = 0.0;
		PortHeight[port] = 0.0;
		PortAnchorX[port] = 0.0;
		PortAnchorY[port] = 0.0;
		Array.Fill(PortMargin, 0.0, port * 4, 4);
		PortMaxEdgeThickness[port] = 0.0;
		PortBorderOffset[port] = 0.0;
		PortId[port] = 0;
		_portCount = port + 1;
		return port;
	}

	/// <summary>The port's node, or -1.</summary>
	public int PortNode(int port) => _portNode[port];

	/// <summary>Moves the port from its node's port list to the end of <paramref name="node"/>'s, as <c>LPort.setNode</c>.</summary>
	public void SetNode(int port, int node)
	{
		var old = _portNode[port];
		if (old >= 0)
			Lists.Remove(_nodePorts[old], port);
		_portNode[port] = node;
		if (node >= 0)
			Lists.Add(_nodePorts[node], port);
	}

	public PortSide Side(int port) => (PortSide)_portSide[port];

	/// <summary>Sets the side, and the anchor to the middle of that side of the port when none was given, as <c>LPort.setSide</c>.</summary>
	public void SetSide(int port, PortSide side)
	{
		_portSide[port] = (int)side;
		if (_portExplicitAnchor[port])
			return;
		switch (side)
		{
			case PortSide.North:
				PortAnchorX[port] = PortWidth[port] / 2;
				PortAnchorY[port] = 0;
				break;
			case PortSide.East:
				PortAnchorX[port] = PortWidth[port];
				PortAnchorY[port] = PortHeight[port] / 2;
				break;
			case PortSide.South:
				PortAnchorX[port] = PortWidth[port] / 2;
				PortAnchorY[port] = PortHeight[port];
				break;
			case PortSide.West:
				PortAnchorX[port] = 0;
				PortAnchorY[port] = PortHeight[port] / 2;
				break;
		}
	}

	public bool IsExplicitlySuppliedPortAnchor(int port) => _portExplicitAnchor[port];

	public void SetExplicitlySuppliedPortAnchor(int port, bool explicitly) => _portExplicitAnchor[port] = explicitly;

	public bool IsConnectedToExternalNodes(int port) => _portConnectedToExternalNodes[port];

	public void SetConnectedToExternalNodes(int port, bool connected) => _portConnectedToExternalNodes[port] = connected;

	/// <summary>The external port dummy that stands for the port, ELK's <c>PORT_DUMMY</c>, or -1.</summary>
	public int PortDummy(int port) => _portDummy[port];

	public void SetPortDummy(int port, int dummy) => _portDummy[port] = dummy;

	/// <summary>Whether an edge of the port runs inside its node, ELK's <c>INSIDE_CONNECTIONS</c>.</summary>
	public bool HasInsideConnections(int port) => _portInsideConnections[port];

	public void SetInsideConnections(int port, bool inside) => _portInsideConnections[port] = inside;

	/// <summary>
	/// The node the long edge of the port's first outgoing edge ends at, ELK's <c>LONG_EDGE_TARGET_NODE</c>, which
	/// <see cref="SortByInputModelProcessor"/> sets, or -1.
	/// </summary>
	public int LongEdgeTargetNode(int port) => _portLongEdgeTargetNode[port];

	public void SetLongEdgeTargetNode(int port, int node) => _portLongEdgeTargetNode[port] = node;

	/// <summary>The label cell of <see cref="EndLabelCells"/> that holds the port's end labels, the port's entry of its node's <c>END_LABELS</c>, or -1.</summary>
	public int PortEndLabelCell(int port) => _portEndLabelCell[port];

	public void SetPortEndLabelCell(int port, int cell) => _portEndLabelCell[port] = cell;

	/// <summary>The list of the labels in the port's end label cell, in the order the cell places them, or -1.</summary>
	public int PortEndLabels(int port) => _portEndLabels[port];

	public void SetPortEndLabels(int port, int list) => _portEndLabels[port] = list;

	/// <summary>The anchor in its node's graph, as <c>LPort.getAbsoluteAnchor</c> sums the node's position, the port's and the anchor.</summary>
	public double AbsoluteAnchorX(int port) => 0.0 + NodeX[_portNode[port]] + PortX[port] + PortAnchorX[port];

	public double AbsoluteAnchorY(int port) => 0.0 + NodeY[_portNode[port]] + PortY[port] + PortAnchorY[port];

	/// <summary>The list of the edges that enter the port, in the order their targets were set.</summary>
	public int Incoming(int port) => _portIncoming[port];

	/// <summary>The list of the edges that leave the port, in the order their sources were set.</summary>
	public int Outgoing(int port) => _portOutgoing[port];

	public int PortLabels(int port) => _portLabels[port];

	public int Degree(int port) => Lists.Count(_portIncoming[port]) + Lists.Count(_portOutgoing[port]);

	public int NetFlow(int port) => Lists.Count(_portIncoming[port]) - Lists.Count(_portOutgoing[port]);

	/// <summary>
	/// The edge at <paramref name="index"/> of the port's incoming edges followed by its outgoing ones, the order of
	/// <c>LPort.getConnectedEdges</c>, for an index under <see cref="Degree"/>.
	/// </summary>
	public int ConnectedEdge(int port, int index)
	{
		var incoming = _portIncoming[port];
		var incomingCount = Lists.Count(incoming);
		return index < incomingCount ? Lists.Get(incoming, index) : Lists.Get(_portOutgoing[port], index - incomingCount);
	}

	/// <summary>
	/// The index in the node's port list of the first port of the side's view, as <c>LNode.getPortSideView</c> finds it:
	/// the last run of ports of that side, or an empty view at 0 when there is none.
	/// </summary>
	public int PortSideStart(int node, PortSide side)
	{
		var ports = _nodePorts[node];
		var itemsStart = Lists.Start(ports);
		var itemsCount = Lists.Count(ports);
		var items = Lists.Items.AsSpan(itemsStart, itemsCount);
		var portSides = _portSide;
		var wanted = (int)side;
		var start = 0;
		var first = 0;
		var current = (int)PortSide.North;
		for (var i = 0; i < items.Length; i++)
		{
			var portSide = portSides[items[i]];
			if (portSide != current)
			{
				if (first != i && current == wanted)
					start = first;
				current = portSide;
				first = i;
			}
		}

		return current == wanted ? first : start;
	}

	/// <summary>The index after the last port of the side's view that <see cref="PortSideStart"/> begins.</summary>
	public int PortSideEnd(int node, PortSide side)
	{
		var ports = _nodePorts[node];
		var itemsStart = Lists.Start(ports);
		var itemsCount = Lists.Count(ports);
		var items = Lists.Items.AsSpan(itemsStart, itemsCount);
		var portSides = _portSide;
		var wanted = (int)side;
		var end = 0;
		var first = 0;
		var current = (int)PortSide.North;
		for (var i = 0; i < items.Length; i++)
		{
			var portSide = portSides[items[i]];
			if (portSide != current)
			{
				if (first != i && current == wanted)
					end = i;
				current = portSide;
				first = i;
			}
		}

		return current == wanted ? items.Length : end;
	}

	/// <summary>The port's index in its node's port list, or -1, as <c>LPort.getIndex</c>.</summary>
	public int PortIndex(int port)
	{
		var node = _portNode[port];
		return node < 0 ? -1 : Lists.IndexOf(_nodePorts[node], port);
	}

	private void GrowPorts(int length)
	{
		_portNode = RrkScratch.GrowInts(_portNode, length);
		_portSide = RrkScratch.GrowInts(_portSide, length);
		_portIncoming = RrkScratch.GrowInts(_portIncoming, length);
		_portOutgoing = RrkScratch.GrowInts(_portOutgoing, length);
		_portLabels = RrkScratch.GrowInts(_portLabels, length);
		_portExplicitAnchor = RrkScratch.GrowBools(_portExplicitAnchor, length);
		_portConnectedToExternalNodes = RrkScratch.GrowBools(_portConnectedToExternalNodes, length);
		_portDummy = RrkScratch.GrowInts(_portDummy, length);
		_portInsideConnections = RrkScratch.GrowBools(_portInsideConnections, length);
		_portLongEdgeTargetNode = RrkScratch.GrowInts(_portLongEdgeTargetNode, length);
		_portEndLabelCell = RrkScratch.GrowInts(_portEndLabelCell, length);
		_portEndLabels = RrkScratch.GrowInts(_portEndLabels, length);
		PortX = RrkScratch.GrowDoubles(PortX, length);
		PortY = RrkScratch.GrowDoubles(PortY, length);
		PortWidth = RrkScratch.GrowDoubles(PortWidth, length);
		PortHeight = RrkScratch.GrowDoubles(PortHeight, length);
		PortAnchorX = RrkScratch.GrowDoubles(PortAnchorX, length);
		PortAnchorY = RrkScratch.GrowDoubles(PortAnchorY, length);
		PortMargin = RrkScratch.GrowDoubles(PortMargin, _portNode.Length * 4);
		PortMaxEdgeThickness = RrkScratch.GrowDoubles(PortMaxEdgeThickness, length);
		PortBorderOffset = RrkScratch.GrowDoubles(PortBorderOffset, length);
		PortId = RrkScratch.GrowInts(PortId, length);
	}
}
