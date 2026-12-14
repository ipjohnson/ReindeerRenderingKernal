namespace ReindeerRenderingKernel.Tests.Layout;

/// <summary>
/// <see cref="RrkLayout"/> with a caller's <see cref="RrkBuffers"/>, <see cref="RrkCheck"/> and
/// <see cref="CancellationToken"/>: the same numbers to the bit as with new buffers and no check, on every graph of
/// <see cref="LayeredGraphs"/> up to 100 nodes.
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
				var expected = Dump(name, null);
				var actual = Dump(name, shared);
				if (actual != expected)
				{
					problems.Add($"{name}, pass {pass}:\n{expected}\n---\n{actual}");
				}
			}
		}

		problems.Should().BeEmpty($"{string.Join('\n', problems)}");
	}

	[VerifyTest]
	public void ReleaseEmptiesTheEnginesCollectionsAndKeepsItsScratch()
	{
		var buffers = new RrkBuffers();
		_ = RrkLayout.Layout(LayeredGraphs.Get("nodes-100"), buffers);
		var scratch = buffers.Scratch;

		buffers.Index.Count.Should().Be(101);
		buffers.Nodes.Should().HaveCount(101);
		buffers.Release();
		buffers.Index.Count.Should().Be(0);
		buffers.Nodes.Should().BeEmpty();
		buffers.Edges.Should().BeEmpty();
		buffers.Scratch.Should().BeSameAs(scratch);
	}

	[VerifyTest]
	public void TheEngineKeepsItsArraysInTheBuffersAndGivesTheSameLayoutAfterARelease()
	{
		var buffers = new RrkBuffers();
		var expected = Dump("graph-10", null);
		var first = Dump("graph-10", buffers);
		var rrk = buffers.Scratch;
		var second = Dump("graph-10", buffers);

		buffers.Scratch.Should().BeSameAs(rrk);
		buffers.Nodes.Should().HaveCount(11);
		first.Should().Be(expected);
		second.Should().Be(expected);
		buffers.Release();
		buffers.Nodes.Should().BeEmpty();
		Dump("graph-10", buffers).Should().Be(expected);
	}

	[VerifyTest]
	public void ACheckThatDoesNotThrowIsCalledAndChangesNoNumber()
	{
		var calls = 0;
		var buffers = new RrkBuffers();
		var expected = Dump("graph-100", null);

		Dump("graph-100", buffers, () => calls++).Should().Be(expected);
		calls.Should().BeGreaterThan(0);
	}

	[VerifyTest]
	public void ACheckThatThrowsStopsTheLayoutWithItsException()
	{
		var buffers = new RrkBuffers();

		Throws<OperationCanceledException>(() => RrkLayout.Layout(LayeredGraphs.Get("graph-100"), buffers, static () => throw new OperationCanceledException()));
	}

	[VerifyTest]
	public void TheCheckOfOneLayoutIsNotCalledInTheNextLayoutWithTheSameBuffers()
	{
		var calls = 0;
		var buffers = new RrkBuffers();
		_ = RrkLayout.Layout(LayeredGraphs.Get("graph-100"), buffers, () => calls++);
		var after = calls;

		_ = RrkLayout.Layout(LayeredGraphs.Get("graph-100"), buffers);
		calls.Should().Be(after);
		Throws<OperationCanceledException>(() => RrkLayout.Layout(LayeredGraphs.Get("graph-100"), buffers, static () => throw new OperationCanceledException()));
		Dump("graph-100", buffers).Should().Be(Dump("graph-100", null));
	}

	[VerifyTest]
	public void ATokenThatIsNotCancelledChangesNoNumber()
	{
		using var source = new CancellationTokenSource();
		var expected = Dump("graph-100", null);

		ElkTestGraphs.Dump(RrkLayout.Layout(LayeredGraphs.Get("graph-100"), source.Token, new RrkBuffers())).Should().Be(expected);
		ElkTestGraphs.Dump(RrkLayout.Layout(LayeredGraphs.Get("graph-100"), CancellationToken.None)).Should().Be(expected);
	}

	[VerifyTest]
	public void ACancelledTokenStopsTheLayout()
	{
		using var source = new CancellationTokenSource();
		source.Cancel();
		var graph = LayeredGraphs.Get("graph-10");

		Throws<OperationCanceledException>(() => RrkLayout.Layout(graph, source.Token));
		graph.Edges.Should().OnlyContain(e => e.Sections.Count == 0 && e.Container == null);
	}

	/// <summary>Every number of the layout of the graph <paramref name="name"/> of <see cref="LayeredGraphs"/>.</summary>
	private static string Dump(string name, RrkBuffers? buffers, RrkCheck? check = null) =>
		ElkTestGraphs.Dump(RrkLayout.Layout(LayeredGraphs.Get(name), buffers, check));
}
