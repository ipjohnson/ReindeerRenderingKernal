// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>InLayerConstraintProcessor</c>: moves each node with the in-layer constraint <see cref="InLayerConstraint.Top"/>
/// up to just after the top-constrained nodes before it, and each <see cref="InLayerConstraint.Bottom"/> node to the end
/// of its layer, both in the order they had.
/// </summary>
internal sealed class InLayerConstraintProcessor
{
	private const int FirstLength = 16;

	private int[] _nodes = new int[FirstLength];
	private int[] _bottom = new int[FirstLength];

	public void Process(RrkModel model, int graph)
	{
		var lists = model.Lists;
		var layers = model.Layers(graph);
		for (var l = 0; l < lists.Count(layers); l++)
		{
			var layer = lists.Get(layers, l);
			var layerNodes = model.LayerNodes(layer);
			var count = lists.Count(layerNodes);
			_nodes = RrkScratch.GrowInts(_nodes, count);
			_bottom = RrkScratch.GrowInts(_bottom, count);
			for (var i = 0; i < count; i++)
				_nodes[i] = lists.Get(layerNodes, i);

			var topInsertionIndex = -1;
			var bottomCount = 0;
			for (var i = 0; i < count; i++)
			{
				var node = _nodes[i];
				var constraint = model.NodeInLayerConstraint(node);
				if (topInsertionIndex == -1)
				{
					if (constraint != InLayerConstraint.Top)
						topInsertionIndex = i;
				}
				else if (constraint == InLayerConstraint.Top)
				{
					model.SetLayer(node, -1);
					model.SetLayerAt(node, topInsertionIndex, layer);
					topInsertionIndex++;
				}

				if (constraint == InLayerConstraint.Bottom)
				{
					_bottom[bottomCount] = node;
					bottomCount++;
				}
			}

			for (var i = 0; i < bottomCount; i++)
			{
				model.SetLayer(_bottom[i], -1);
				model.SetLayer(_bottom[i], layer);
			}
		}
	}
}
