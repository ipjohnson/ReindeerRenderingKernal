using VerificationGlue;

namespace ReindeerRenderingKernel.Conformance;

public class LineAssertTests
{
	[VerifyTest]
	public void EqualLinesPass() => LineAssert.Equal(["a", "b"], "a", "b");

	[VerifyTest]
	public void AFailureNamesTheFirstDifferingLineWithBothValues()
	{
		var failure = Throws<VerifyException>(() => LineAssert.Equal(["node\tA", "edge\tA\tB", "node\tC"], "node\tA", "edge\tA\tC", "node\tD"));

		failure.Message.Should().Contain("line 2 of 3 expected, 3 actual, differs", $"{failure.Message}");
		failure.Message.Should().Contain("expected: \"edge\tA\tC\"", $"{failure.Message}");
		failure.Message.Should().Contain("actual:   \"edge\tA\tB\"", $"{failure.Message}");
	}

	[VerifyTest]
	public void AMissingLineShowsAsNone()
	{
		var failure = Throws<VerifyException>(() => LineAssert.Equal(["a"], ["a", "b"], "the reason"));

		failure.Message.Should().Contain("the reason\n    line 2 of 2 expected, 1 actual, differs", $"{failure.Message}");
		failure.Message.Should().Contain("actual:   (none)", $"{failure.Message}");
	}
}
