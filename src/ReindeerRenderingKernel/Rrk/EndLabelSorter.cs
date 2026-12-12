// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>EndLabelSorter</c>: at a port of a normal node where end labels of two edges or more meet, orders the labels
/// of the port's cell by edge: by the source port of the edge, then by its target node, then by its target port
/// backwards, each by the ids <c>initialize</c> gives the graph's nodes and ports in layer order.
/// </summary>
/// <remarks>
/// Mermaid's graphs give each edge end a port of its own, so no port has two edges and nothing is sorted. ELK groups
/// the labels by edge in a <c>HashMap</c> and sorts its values, so two groups the comparator ties keep the order of
/// the map. Here the groups are in the order their first labels come, which differs from ELK's only for two edges with
/// the same source port and target port.
/// </remarks>
internal sealed class EndLabelSorter
{
	private const int FirstLength = 16;

	private readonly RrkScratch _scratch;
	private readonly RrkModel _model;
	private readonly RrkLists _groupLists = new RrkLists();
	private readonly IntComparison _compareLabelGroups;
	private int[] _groupEdge = new int[FirstLength];
	private int[] _groupLabels = new int[FirstLength];
	private int[] _groups = new int[FirstLength];

	public EndLabelSorter(RrkScratch scratch)
	{
		_scratch = scratch;
		_model = scratch.Model;
		_compareLabelGroups = CompareLabelGroups;
	}

	public void Process(int graph)
	{
		var model = _model;
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var node = lists.Get(nodes, n);
				if (model.TypeOf(node) == NodeType.Normal)
					ProcessNode(node);
			}
		}
	}

	private void ProcessNode(int node)
	{
		var model = _model;
		if (!model.HasEndLabels(node))
			return;
		var lists = model.Lists;
		var initializeMethodCalled = false;
		var ports = model.Ports(node);
		for (var i = 0; i < lists.Count(ports); i++)
		{
			var port = lists.Get(ports, i);
			if (!NeedsSorting(port))
				continue;
			if (!initializeMethodCalled)
			{
				Initialize(model.NodeGraph(node));
				initializeMethodCalled = true;
			}

			Sort(model.PortEndLabels(port));
		}
	}

	/// <summary><c>needsSorting</c>: whether end labels of at least two edges are at the port.</summary>
	private bool NeedsSorting(int port)
	{
		var model = _model;
		var lists = model.Lists;
		var edgesWithEndLabels = 0;
		var incoming = model.Incoming(port);
		for (var i = 0; i < lists.Count(incoming); i++)
		{
			if (HasLabel(lists.Get(incoming, i), EdgeLabelPlacement.Head))
				edgesWithEndLabels++;
		}

		var outgoing = model.Outgoing(port);
		for (var i = 0; i < lists.Count(outgoing); i++)
		{
			if (HasLabel(lists.Get(outgoing, i), EdgeLabelPlacement.Tail))
				edgesWithEndLabels++;
		}

		return edgesWithEndLabels >= 2;
	}

	private bool HasLabel(int edge, EdgeLabelPlacement placement)
	{
		var model = _model;
		var lists = model.Lists;
		var labels = model.EdgeLabels(edge);
		for (var i = 0; i < lists.Count(labels); i++)
		{
			if (model.LabelPlacement(lists.Get(labels, i)) == placement)
				return true;
		}

		return false;
	}

	/// <summary><c>initialize</c>: gives the graph's nodes and their ports ascending ids, layer by layer.</summary>
	private void Initialize(int graph)
	{
		var model = _model;
		var lists = model.Lists;
		var nextElementId = 0;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var nodes = model.LayerNodes(lists.Get(layers, l));
			for (var n = 0; n < lists.Count(nodes); n++)
			{
				var node = lists.Get(nodes, n);
				model.NodeId[node] = nextElementId++;
				var ports = model.Ports(node);
				for (var p = 0; p < lists.Count(ports); p++)
					model.PortId[lists.Get(ports, p)] = nextElementId++;
			}
		}
	}

	/// <summary><c>sort</c>: groups the cell's labels by their <c>END_LABEL_EDGE</c>, sorts the groups and puts the labels back in that order.</summary>
	private void Sort(int labels)
	{
		var model = _model;
		var lists = model.Lists;
		var groupLists = _groupLists;
		groupLists.Reset();
		var groupCount = 0;
		for (var i = 0; i < lists.Count(labels); i++)
		{
			var label = lists.Get(labels, i);
			var edge = model.EndLabelEdge(label);
			var group = 0;
			while (group < groupCount && _groupEdge[group] != edge)
				group++;
			if (group == groupCount)
			{
				_groupEdge = RrkScratch.GrowInts(_groupEdge, groupCount + 1);
				_groupLabels = RrkScratch.GrowInts(_groupLabels, groupCount + 1);
				_groups = RrkScratch.GrowInts(_groups, groupCount + 1);
				_groupEdge[group] = edge;
				_groupLabels[group] = groupLists.Create();
				_groups[group] = group;
				groupCount++;
			}

			groupLists.Add(_groupLabels[group], label);
		}

		_scratch.Sort(_groups.AsSpan(0, groupCount), _compareLabelGroups);
		lists.Clear(labels);
		for (var i = 0; i < groupCount; i++)
		{
			var groupLabels = _groupLabels[_groups[i]];
			for (var k = 0; k < groupLists.Count(groupLabels); k++)
				lists.Add(labels, groupLists.Get(groupLabels, k));
		}
	}

	/// <summary><c>LABEL_GROUP_COMPARATOR</c>.</summary>
	private int CompareLabelGroups(int group1, int group2)
	{
		var model = _model;
		var edge1 = _groupEdge[group1];
		var edge2 = _groupEdge[group2];
		var sourcePortDiff = JavaMath.CompareInt(model.PortId[model.Source(edge1)], model.PortId[model.Source(edge2)]);
		if (sourcePortDiff != 0)
			return sourcePortDiff;
		var targetNodeDiff = JavaMath.CompareInt(
			model.NodeId[model.PortNode(model.Target(edge1))],
			model.NodeId[model.PortNode(model.Target(edge2))]);
		if (targetNodeDiff != 0)
			return targetNodeDiff;
		return JavaMath.CompareInt(model.PortId[model.Target(edge2)], model.PortId[model.Target(edge1)]);
	}
}
