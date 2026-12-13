using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

public sealed class RrkScratchTests
{
	[VerifyTest]
	public void GrowIntsKeepsAnArrayLongEnoughAndDoublesOneThatIsNot()
	{
		var array = new int[16];
		array[3] = 7;

		ReferenceEquals(RrkScratch.GrowInts(array, 16), array).Should().BeTrue();
		ReferenceEquals(RrkScratch.GrowInts(array, 2), array).Should().BeTrue();
		var grown = RrkScratch.GrowInts(array, 17);
		var twice = RrkScratch.GrowInts(array, 65);

		grown.Length.Should().Be(32);
		grown[3].Should().Be(7);
		twice.Length.Should().Be(128);
		twice[3].Should().Be(7);
		RrkScratch.GrowInts(RrkScratch.NoInts, 1).Length.Should().Be(4);
		RrkScratch.GrowInts(RrkScratch.NoInts, 5).Length.Should().Be(8);
		RrkScratch.NoInts.Should().BeEmpty();
		ReferenceEquals(RrkScratch.GrowInts(RrkScratch.NoInts, 0), RrkScratch.NoInts).Should().BeTrue();
	}

	[VerifyTest]
	public void GrowDoublesKeepsAnArrayLongEnoughAndDoublesOneThatIsNot()
	{
		var array = new double[20];
		array[19] = 2.5;

		ReferenceEquals(RrkScratch.GrowDoubles(array, 20), array).Should().BeTrue();
		var grown = RrkScratch.GrowDoubles(array, 21);

		grown.Length.Should().Be(40);
		grown[19].Should().Be(2.5);
		RrkScratch.GrowDoubles([], 0).Length.Should().Be(0);
	}

	[VerifyTest]
	public void SortGrowsItsArrayAndNeverShrinksIt()
	{
		var scratch = new RrkScratch();
		int[] few = [5, 3, 9, 1];
		var many = Enumerable.Range(0, 40).Select(i => 39 - i).ToArray();

		scratch.Sort(few, (left, right) => left - right);
		var first = scratch.SortLength;
		scratch.Sort(many, (left, right) => left - right);
		var second = scratch.SortLength;
		scratch.Sort(few, (left, right) => right - left);

		few.Should().Equal([9, 5, 3, 1]);
		many.Should().Equal(Enumerable.Range(0, 40));
		first.Should().Be(16);
		second.Should().Be(64);
		scratch.SortLength.Should().Be(64);
	}
}
