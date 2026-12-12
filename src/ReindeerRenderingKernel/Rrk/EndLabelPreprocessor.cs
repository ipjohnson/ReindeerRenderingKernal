// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
using SplashTheMusical.Common;

namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// The part of ELK's <c>intermediate.EndLabelPreprocessor</c> that <see cref="LabelSideSelector"/> calls:
/// <c>gatherLabels</c>, which collects the end labels to be placed at a port. Placing them is not ported yet.
/// </summary>
internal sealed class EndLabelPreprocessor
{
	/// <summary>ELK's <c>NO_INCIDENT_EDGE_THICKNESS</c>.</summary>
	private const double NoIncidentEdgeThickness = -1;

	/// <summary>The labels the last <see cref="GatherLabels"/> found, the first <see cref="LabelCount"/> of them.</summary>
	public int[] Labels = new int[16];

	public int LabelCount;

	/// <summary>
	/// <c>gatherLabels(LPort)</c>: puts the end labels of the port's edges in <see cref="Labels"/>, the tail labels of
	/// each edge that leaves it and the head labels of each that enters it, in the order of its connected edges. Gives
	/// each label the edge it came from where it has none, and the port the largest thickness of its edges where it found
	/// a label. Returns false where no edge meets the port, where ELK returns null.
	/// </summary>
	/// <remarks>
	/// ELK also looks through the ports of the port's <c>PORT_DUMMY</c> whose origin is the port. Only
	/// <c>NorthSouthPortPreprocessor</c> gives a dummy's port a port as its origin, and it does not run for mermaid's
	/// options, so that search finds nothing and is left out.
	/// </remarks>
	public bool GatherLabels(RrkModel model, int port)
	{
		LabelCount = 0;
		var lists = model.Lists;
		var maxEdgeThickness = NoIncidentEdgeThickness;
		var degree = model.Degree(port);
		for (var e = 0; e < degree; e++)
		{
			var incidentEdge = model.ConnectedEdge(port, e);
			maxEdgeThickness = JavaMath.Max(maxEdgeThickness, model.EdgeThickness[incidentEdge]);
			var placement = model.Source(incidentEdge) == port ? EdgeLabelPlacement.Tail : EdgeLabelPlacement.Head;
			var labels = model.EdgeLabels(incidentEdge);
			for (var l = 0; l < lists.Count(labels); l++)
			{
				var label = lists.Get(labels, l);
				if (model.LabelPlacement(label) != placement)
					continue;
				if (model.EndLabelEdge(label) < 0)
					model.SetEndLabelEdge(label, incidentEdge);
				Labels = RrkScratch.GrowInts(Labels, LabelCount + 1);
				Labels[LabelCount] = label;
				LabelCount++;
			}
		}

		if (LabelCount > 0)
			model.PortMaxEdgeThickness[port] = maxEdgeThickness;
		return maxEdgeThickness != NoIncidentEdgeThickness;
	}
}
