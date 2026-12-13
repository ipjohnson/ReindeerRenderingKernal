// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later

using SplashTheMusical.Layout.Dagre;
using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Layout.Layered;

/// <summary>
/// The collections and arrays the engine's stages use again from one layout to the next. A <see cref="DagreScratch"/>
/// holds one in <see cref="DagreScratch.Engine{T}"/>, so a caller's scratch serves the dagre port and the layered
/// engine. The graph of a layout stays valid until the next layout starts with the same instance. An array may be
/// longer than the graph needs, so a stage reads only the part it asked for.
/// </summary>
/// <remarks>
/// Each stage owns its fields, so a stage may hold what an earlier stage returned while it runs. A stage takes a field,
/// fills it and is done with it before the stage returns, except for what <see cref="Placement.Geometry"/> holds, which
/// <see cref="Routing"/>, <see cref="SelfLoops"/> and <see cref="Labels"/> read.
/// </remarks>
internal sealed class LayeredScratch : IEngineScratch
{
	/// <summary>The node index of the graph, which the graph keeps.</summary>
	public Dictionary<string, int> Index { get; } = new(StringComparer.Ordinal);

	public HashSet<LayeredNode> Seen { get; } = new(ReferenceEqualityComparer.Instance);

	public Stack<(LayeredNode Node, int Parent)> Pending { get; } = new();

	public HashSet<string> EdgeIds { get; } = new(StringComparer.Ordinal);

	/// <summary>The new engine's arrays, made when a layout of the new engine first asks.</summary>
	public RrkScratch Rrk => _rrk ??= new RrkScratch();

	/// <summary>The input's nodes at their ids in <see cref="RrkScratch.Graph"/>, which <see cref="RrkLayered.Fill(RrkGraph, LayeredInput, List{LayeredNode}, Dictionary{string, int})"/> fills.</summary>
	public List<LayeredNode> RrkNodes { get; } = [];

	private RrkScratch? _rrk;

	/// <summary>The check of the layout that runs, which the stages tick in their loops. <see cref="LayoutCheck.None"/> between layouts.</summary>
	public LayoutCheck Check { get; set; } = LayoutCheck.None;

	// S1.
	internal (int Tail, int Head)[] CycleEdges = [];
	internal bool[] Reversed = [];
	internal int[] CycleOutStart = [];
	internal int[] CycleOut = [];
	internal int[] CycleFilled = [];
	internal bool[] Entered = [];
	internal byte[] State = [];
	internal (int Node, int Next)[] DfsStack = [];

	// S2.
	internal int[] UnionParent = [];
	internal int[] PartOf = [];
	internal int[] Local = [];
	internal readonly List<LayeredGraphEdge> RankedEdges = [];
	internal readonly List<List<int>> PartLeaves = [];
	internal readonly List<List<LayeredGraphEdge>> PartEdges = [];
	internal readonly List<Layering.RankEdge> RankEdges = [];
	internal int[] Handles = [];
	internal int[] Ranks = [];
	internal int[] RankSizes = [];
	internal int[] Incoming = [];
	internal int[] Outgoing = [];
	internal int[] Ready = [];
	internal int[] OutStart = [];
	internal int[] OutEdges = [];
	internal readonly List<string> Names = [];

	// S0, for the components S3 orders.
	internal int[] Slot = [];
	internal int[] ComponentParent = [];
	internal bool[] EnteredNodes = [];
	internal int[] GroupOf = [];
	internal (int Source, int Any)[] Places = [];
	internal int[] GroupOrder = [];
	internal readonly List<int> LeafStack = [];
	internal readonly List<List<int>> Groups = [];
	internal readonly List<List<int>> Components = [];

	// S3.
	internal List<int>?[] OrderUp = [];
	internal List<int>?[] OrderDown = [];
	internal readonly List<List<int>> AdjacencyLists = [];
	internal int[] ComponentOf = [];
	internal int[] OrderPosition = [];
	internal int[] OrderLinkUp = [];
	internal readonly List<List<int>> OrderLayers = [];
	internal readonly List<List<int>> OrderView = [];
	internal int[] LayerStarts = [];
	internal int[] SweepFirst = [];
	internal int[] SweepOther = [];
	internal int[] SweepThird = [];
	internal readonly List<Ordering.EndLink> OrderEnds = [];
	internal int[] OrderSideOf = [];
	internal readonly List<List<double>> OrderSideFixed = [];
	internal bool[] OrderSideOwn = [];
	internal (List<double>? Up, List<double>? Down)[] OrderOffsets = [];
	internal readonly List<List<double>> OrderOffsetLists = [];
	internal int[] SweepBest = [];
	internal (double Key, int Link, int Tie, int Vertex)[] Keys = [];
	internal (int Upper, int Lower)[] CrossLinks = [];
	internal long[] Tree = [];

	// S4 and S5.
	internal double[] Across = [];
	internal double[] Along = [];
	internal double[] Before = [];
	internal double[] After = [];
	internal double[] Loops = [];
	internal double[] Overhang = [];
	internal double[] Margin = [];
	internal bool[] IsDummy = [];
	internal bool[] IsEdge = [];
	internal bool[] EnteredFromOutside = [];
	internal bool[] LeftToOutside = [];
	internal double[] TrackSpacing = [];
	internal List<int>?[] VertexUp = [];
	internal List<int>?[] VertexDown = [];
	internal readonly List<List<int>> LinkLists = [];
	internal int[] Position = [];
	internal readonly List<Placement.Link> LinkPool = [];
	internal readonly List<Placement.Link> Links = [];
	internal readonly List<(int Node, bool Upper, int Link, LayeredLabel Label)> EndLabels = [];
	internal bool[] EndLabelDone = [];
	internal (double Start, double Size, double Length)[] StackItems = [];
	internal double[] StackOffsets = [];
	internal int[] PortOrder = [];
	internal readonly List<List<int>> PlacedLayers = [];
	internal double[] Centre = [];
	internal double[] AcrossStart = [];
	internal double[] AlongStart = [];
	internal (double Start, double End)[] Gaps = [];
	internal (double Start, double End)[] Spans = [];
	internal (double X, double Y)[] Absolute = [];
	internal double[] BalancedX = [];
	internal readonly double[][] Alignments = [[], [], [], []];
	internal bool[] Conflicts = [];
	internal int[] Root = [];
	internal int[] Align = [];
	internal double[] Offset = [];
	internal int[] Place = [];
	internal int[] Sorted = [];
	internal int[] VertexLayer = [];
	internal int[] Sink = [];
	internal double[] Shift = [];
	internal double[] BlockX = [];
	internal byte[] Placed = [];
	internal (int V, int W, bool Initial, double Threshold, bool Returned)[] PlaceFrames = [];
	internal (int Vertex, int Link)[] StraightenQueue = [];
	internal (int From, int To, double Slack, int Next)[] ClassConstraints = [];
	internal int[] FirstConstraint = [];
	internal int[] PendingConstraints = [];
	internal int[] ClassQueue = [];

	// S6, with the jogs and tracks S5 also counts.
	internal readonly List<Routing.Jog> Jogs = [];
	internal readonly List<List<int>> Above = [];
	internal readonly List<int> Owner = [];
	internal int[] Depth = [];
	internal int[] DepthState = [];
	internal int[] Track = [];
	internal int[] Split = [];
	internal int[] BendKind = [];
	internal (double Start, double End, double First, double Second, double Middle)[] Bends = [];
	internal readonly List<LayeredPoint> Points = [];

	// S8.
	internal int[] LayerOf = [];
	internal readonly List<(LayeredGraphEdge Edge, LayeredBox[] Boxes)> Routed = [];
	internal readonly List<((int Node, int Outward) Key, LayeredBox[] Boxes, int Index, double End, double Side, LayeredLabel Label)> Ends = [];

	// S9, for the order of a container's children without edges.
	internal int[] OutsideRank = [];
	internal int[] ChildSlot = [];
	internal double[] ChildSum = [];
	internal int[] ChildEnds = [];
	internal int[] ChildOrder = [];
	internal readonly List<int> ChildrenInOrder = [];

	/// <summary>The slots of the collections and arrays, which a caller that keeps the instance can limit.</summary>
	public long Size
	{
		get
		{
			long size = Index.EnsureCapacity(0) + Seen.EnsureCapacity(0) + Pending.EnsureCapacity(0) + EdgeIds.EnsureCapacity(0) + RrkNodes.Capacity;
			size += CycleEdges.Length + Reversed.Length + CycleOutStart.Length + CycleOut.Length + CycleFilled.Length + Entered.Length + State.Length + DfsStack.Length;
			size += UnionParent.Length + PartOf.Length + Local.Length + RankedEdges.Capacity + Nested(PartLeaves) + PartEdges.Capacity + RankEdges.Capacity
				+ Handles.Length + Ranks.Length + RankSizes.Length + Incoming.Length + Outgoing.Length + Ready.Length
				+ OutStart.Length + OutEdges.Length + Names.Capacity;
			foreach (var list in PartEdges)
			{
				size += list.Capacity;
			}

			size += Slot.Length + ComponentParent.Length + EnteredNodes.Length + GroupOf.Length + Places.Length + GroupOrder.Length
				+ LeafStack.Capacity + Nested(Groups) + Components.Capacity;
			size += OrderUp.Length + OrderDown.Length + Nested(AdjacencyLists) + ComponentOf.Length + OrderPosition.Length + OrderLinkUp.Length + Nested(OrderLayers)
				+ OrderView.Capacity + LayerStarts.Length + SweepFirst.Length + SweepOther.Length + SweepThird.Length + SweepBest.Length + Keys.Length + CrossLinks.Length + Tree.Length
				+ OrderEnds.Capacity + OrderSideOf.Length + Nested(OrderSideFixed) + OrderSideOwn.Length + OrderOffsets.Length + Nested(OrderOffsetLists);
			size += Across.Length + Along.Length + Before.Length + After.Length + Loops.Length + Overhang.Length + Margin.Length + IsDummy.Length + IsEdge.Length
				+ EnteredFromOutside.Length + LeftToOutside.Length + TrackSpacing.Length + VertexUp.Length + VertexDown.Length + Nested(LinkLists) + Position.Length + LinkPool.Capacity + Links.Capacity + EndLabels.Capacity
				+ EndLabelDone.Length + StackItems.Length + StackOffsets.Length + PortOrder.Length + PlacedLayers.Capacity + Centre.Length
				+ AcrossStart.Length + AlongStart.Length + Gaps.Length + Spans.Length + Absolute.Length + BalancedX.Length + Conflicts.Length
				+ Root.Length + Align.Length + Offset.Length + Place.Length + Sorted.Length + VertexLayer.Length + Sink.Length + Shift.Length
				+ BlockX.Length + Placed.Length + PlaceFrames.Length + StraightenQueue.Length + ClassConstraints.Length + FirstConstraint.Length
				+ PendingConstraints.Length + ClassQueue.Length;
			foreach (var alignment in Alignments)
			{
				size += alignment.Length;
			}

			size += Jogs.Capacity + Nested(Above) + Owner.Capacity + Depth.Length + DepthState.Length + Track.Length + Split.Length
				+ BendKind.Length + Bends.Length + Points.Capacity;
			size += LayerOf.Length + Routed.Capacity + Ends.Capacity;
			size += OutsideRank.Length + ChildSlot.Length + ChildSum.Length + ChildEnds.Length + ChildOrder.Length + ChildrenInOrder.Capacity;
			return size;
		}
	}

	/// <summary>Whether the instance holds no graph: the node index is empty between layouts.</summary>
	public bool HoldsNoGraph => Index.Count == 0;

	/// <summary>Empties the collections for the next layout and keeps their buffers.</summary>
	public void Start()
	{
		Index.Clear();
		Seen.Clear();
		Pending.Clear();
		EdgeIds.Clear();
	}

	/// <summary>
	/// Empties every collection that holds an object of a layout, and keeps the buffers, so that the instance holds
	/// nothing of the layouts it served.
	/// </summary>
	public void Release()
	{
		Start();
		Check = LayoutCheck.None;
		RrkNodes.Clear();
		RankedEdges.Clear();
		foreach (var list in PartEdges)
		{
			list.Clear();
		}

		RankEdges.Clear();
		Array.Clear(OrderUp);
		Array.Clear(OrderDown);
		Array.Clear(VertexUp);
		Array.Clear(VertexDown);
		Components.Clear();
		OrderView.Clear();
		OrderEnds.Clear();
		Array.Clear(OrderOffsets);
		PlacedLayers.Clear();
		Links.Clear();
		EndLabels.Clear();
		Array.Clear(StackItems);
		Jogs.Clear();
		Points.Clear();
		Routed.Clear();
		Ends.Clear();
	}

	/// <summary>An array of at least <paramref name="size"/> items whose first <paramref name="size"/> are the default.</summary>
	internal static T[] Cleared<T>(ref T[] array, int size)
	{
		if (array.Length < size)
		{
			array = new T[Math.Max(size, array.Length * 2)];
		}
		else
		{
			Array.Clear(array, 0, size);
		}

		return array;
	}

	/// <summary>An array of at least <paramref name="size"/> items whose content is left as it was.</summary>
	internal static T[] Sized<T>(ref T[] array, int size)
	{
		if (array.Length < size)
		{
			array = new T[Math.Max(size, array.Length * 2)];
		}

		return array;
	}

	/// <summary>An array of at least <paramref name="size"/> items that keeps its content when it grows.</summary>
	internal static T[] Grown<T>(ref T[] array, int size)
	{
		if (array.Length < size)
		{
			Array.Resize(ref array, Math.Max(size, array.Length * 2));
		}

		return array;
	}

	/// <summary>The first <paramref name="count"/> lists of <paramref name="pool"/>, each empty, made where the pool lacks them.</summary>
	internal static List<T> List<T>(List<List<T>> pool, int index)
	{
		while (pool.Count <= index)
		{
			pool.Add([]);
		}

		var list = pool[index];
		list.Clear();
		return list;
	}

	/// <summary>
	/// An array of <paramref name="size"/> slots, each null, with <see cref="Adjacent"/> to give a slot an empty list from
	/// <paramref name="lists"/> when it is first written.
	/// </summary>
	internal static List<int>?[] Adjacency(ref List<int>?[] array, int size)
	{
		if (array.Length < size)
		{
			array = new List<int>?[Math.Max(size, array.Length * 2)];
		}
		else
		{
			Array.Clear(array, 0, size);
		}

		return array;
	}

	/// <summary>The list of slot <paramref name="index"/>, taken empty from the pool at <paramref name="used"/> when the slot has none.</summary>
	internal static List<int> Adjacent(List<int>?[] array, int index, List<List<int>> lists, ref int used) =>
		array[index] ??= List(lists, used++);

	/// <summary>The name of the number <paramref name="i"/>, kept for the next layout.</summary>
	internal string Name(int i)
	{
		while (Names.Count <= i)
		{
			Names.Add(Names.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
		}

		return Names[i];
	}

	private static long Nested<T>(List<List<T>> lists)
	{
		long size = lists.Capacity;
		foreach (var list in lists)
		{
			size += list.Capacity;
		}

		return size;
	}
}
