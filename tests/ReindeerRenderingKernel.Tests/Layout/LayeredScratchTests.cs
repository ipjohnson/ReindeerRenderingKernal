using System.Globalization;
using System.Text;
using SplashTheMusical.Benchmarks;
using SplashTheMusical.Layout.Dagre;
using SplashTheMusical.Layout.Layered;
using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

/// <summary>
/// The layered engine with a caller's <see cref="DagreScratch"/>: the same numbers to the bit as with new buffers, on
/// every graph of <see cref="LayoutCases"/> up to 100 nodes.
/// </summary>
public class LayeredScratchTests
{
	private static readonly string[] Cases = [.. LayoutCases.Names.Where(n => n is not "graph-1000")];

	[VerifyTest]
	public void GivesTheSameValuesWithNewBuffersAndWithAScratchEveryCaseShares()
	{
		var shared = new DagreScratch();
		var problems = new List<string>();
		foreach (var pass in new[] { 1, 2 })
		{
			foreach (var name in Cases)
			{
				foreach (var input in LayoutCases.Get(name).Layered)
				{
					var expected = Dump(input, null);
					var actual = Dump(input, shared);
					if (actual != expected)
					{
						problems.Add($"{name}, pass {pass}:\n{expected}\n---\n{actual}");
					}
				}
			}
		}

		problems.Should().BeEmpty($"{string.Join('\n', problems)}");
	}

	[VerifyTest]
	public void LaysOutAGraphWithoutEdgesTheSameWithAndWithoutAScratch()
	{
		var scratch = new DagreScratch();
		foreach (var size in LayoutCases.EdgelessSizes)
		{
			var input = LayoutCases.Get("nodes-" + size.ToString(CultureInfo.InvariantCulture)).Layered[0];
			var expected = LayeredEngine.Run(input);
			var actual = LayeredEngine.Run(input, scratch);
			actual.Nodes.SequenceEqual(expected.Nodes).Should().BeTrue();
		}
	}

	[VerifyTest]
	public void ReleaseEmptiesTheEnginesCollectionsAndClearLetsThemGo()
	{
		var scratch = new DagreScratch();
		_ = LayeredEngine.Run(LayoutCases.Get("nodes-100").Layered[0], scratch);
		var used = scratch.Size;

		scratch.Rrk!.Index.Count.Should().Be(101);
		scratch.HoldsNoGraph.Should().BeFalse();
		scratch.Release();
		scratch.HoldsNoGraph.Should().BeTrue();
		scratch.Size.Should().Be(used);
		scratch.Clear();
		scratch.Size.Should().BeLessThan(used);
	}

	[VerifyTest]
	public void TheNewEngineKeepsItsArraysInTheScratchAndReleaseLetsGoOfTheInput()
	{
		var scratch = new DagreScratch();
		var input = LayoutCases.Get("graph-10").Layered[0];
		var expected = RrkLayered.Run(input);
		var first = RrkLayered.Run(input, scratch);
		var rrk = scratch.Rrk!.Scratch;
		var second = RrkLayered.Run(input, scratch);

		scratch.Rrk!.Scratch.Should().BeSameAs(rrk);
		scratch.Rrk!.Nodes.Should().HaveCount(11);
		first.Nodes.SequenceEqual(expected.Nodes).Should().BeTrue();
		second.Nodes.SequenceEqual(expected.Nodes).Should().BeTrue();
		scratch.Release();
		scratch.Rrk!.Nodes.Should().BeEmpty();
		scratch.HoldsNoGraph.Should().BeTrue();
		DagreScratch.Unpooled().Rrk.Should().BeNull();
		RrkLayered.Run(input, DagreScratch.Unpooled()).Nodes.SequenceEqual(expected.Nodes).Should().BeTrue();
	}

	[VerifyTest]
	public void AnInstanceThatKeepsNothingHasNoBuffersForTheEngine()
	{
		DagreScratch.Unpooled().Rrk.Should().BeNull();
	}

	/// <summary>Every number of the layout: each node's box, and each edge's container, points and label boxes.</summary>
	private static string Dump(LayeredInput input, DagreScratch? scratch)
	{
		var layout = LayeredEngine.Run(input, scratch);
		var text = new StringBuilder();
		foreach (var (id, box) in layout.Nodes)
		{
			text.Append(CultureInfo.InvariantCulture, $"{id} {box.X:R} {box.Y:R} {box.Width:R} {box.Height:R}\n");
		}

		foreach (var (id, route) in layout.Edges)
		{
			text.Append(CultureInfo.InvariantCulture, $"{id} {route.Container} {string.Join(' ', route.Points.Select(p => $"{p.X:R},{p.Y:R}"))} | {string.Join(' ', route.Labels)}\n");
		}

		return text.ToString();
	}
}
