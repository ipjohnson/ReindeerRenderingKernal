using System.Globalization;
using System.Text;

namespace ReindeerRenderingKernel.Tests.Layout;

/// <summary>
/// The layered engine with a caller's <see cref="RrkBuffers"/> and <see cref="RrkCheck"/>: the same numbers to the bit
/// as with new buffers and no check, on every graph of <see cref="LayeredGraphs"/> up to 100 nodes.
/// </summary>
public class LayeredScratchTests
{
	[VerifyTest]
	public void GivesTheSameValuesWithNewBuffersAndWithBuffersEveryCaseShares()
	{
		var shared = new RrkBuffers();
		var problems = new List<string>();
		foreach (var pass in new[] { 1, 2 })
		{
			foreach (var name in LayeredGraphs.Names)
			{
				var input = LayeredGraphs.Get(name);
				var expected = Dump(input, null);
				var actual = Dump(input, shared);
				if (actual != expected)
				{
					problems.Add($"{name}, pass {pass}:\n{expected}\n---\n{actual}");
				}
			}
		}

		problems.Should().BeEmpty($"{string.Join('\n', problems)}");
	}

	[VerifyTest]
	public void LaysOutAGraphWithoutEdgesTheSameWithAndWithoutBuffers()
	{
		var buffers = new RrkBuffers();
		foreach (var size in LayeredGraphs.Sizes)
		{
			var input = LayeredGraphs.Get("nodes-" + size.ToString(CultureInfo.InvariantCulture));
			var expected = LayeredEngine.Run(input);
			var actual = LayeredEngine.Run(input, buffers);
			actual.Nodes.SequenceEqual(expected.Nodes).Should().BeTrue();
		}
	}

	[VerifyTest]
	public void ReleaseEmptiesTheEnginesCollectionsAndKeepsItsScratch()
	{
		var buffers = new RrkBuffers();
		_ = LayeredEngine.Run(LayeredGraphs.Get("nodes-100"), buffers);
		var scratch = buffers.Scratch;

		buffers.Index.Count.Should().Be(101);
		buffers.Nodes.Should().HaveCount(101);
		buffers.Release();
		buffers.Index.Count.Should().Be(0);
		buffers.Nodes.Should().BeEmpty();
		buffers.Scratch.Should().BeSameAs(scratch);
	}

	[VerifyTest]
	public void TheEngineKeepsItsArraysInTheBuffersAndGivesTheSameLayoutAfterARelease()
	{
		var buffers = new RrkBuffers();
		var input = LayeredGraphs.Get("graph-10");
		var expected = RrkLayered.Run(input);
		var first = RrkLayered.Run(input, buffers);
		var rrk = buffers.Scratch;
		var second = RrkLayered.Run(input, buffers);

		buffers.Scratch.Should().BeSameAs(rrk);
		buffers.Nodes.Should().HaveCount(11);
		first.Nodes.SequenceEqual(expected.Nodes).Should().BeTrue();
		second.Nodes.SequenceEqual(expected.Nodes).Should().BeTrue();
		buffers.Release();
		buffers.Nodes.Should().BeEmpty();
		RrkLayered.Run(input, buffers).Nodes.SequenceEqual(expected.Nodes).Should().BeTrue();
	}

	[VerifyTest]
	public void ACheckThatDoesNotThrowIsCalledAndChangesNoNumber()
	{
		var calls = 0;
		var buffers = new RrkBuffers();
		var input = LayeredGraphs.Get("graph-100");
		var expected = Dump(input, null);

		Dump(input, buffers, () => calls++).Should().Be(expected);
		calls.Should().BeGreaterThan(0);
	}

	[VerifyTest]
	public void ACheckThatThrowsStopsTheLayoutWithItsException()
	{
		var buffers = new RrkBuffers();
		var input = LayeredGraphs.Get("graph-100");

		Throws<OperationCanceledException>(() => RrkLayered.Run(input, buffers, static () => throw new OperationCanceledException()));
	}

	[VerifyTest]
	public void TheCheckOfOneLayoutIsNotCalledInTheNextLayoutWithTheSameBuffers()
	{
		var calls = 0;
		var buffers = new RrkBuffers();
		var input = LayeredGraphs.Get("graph-100");
		_ = RrkLayered.Run(input, buffers, () => calls++);
		var after = calls;

		_ = RrkLayered.Run(input, buffers);
		calls.Should().Be(after);
		Throws<OperationCanceledException>(() => RrkLayered.Run(input, buffers, static () => throw new OperationCanceledException()));
		RrkLayered.Run(input, buffers).Nodes.SequenceEqual(RrkLayered.Run(input).Nodes).Should().BeTrue();
	}

	/// <summary>Every number of the layout: each node's box, and each edge's container, points and label boxes.</summary>
	private static string Dump(LayeredInput input, RrkBuffers? buffers, RrkCheck? check = null)
	{
		var layout = LayeredEngine.Run(input, buffers, check);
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
