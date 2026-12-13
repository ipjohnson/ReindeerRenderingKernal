using CsCheck;
using SplashTheMusical.Layout.Rrk;

namespace SplashTheMusical.Tests.Layout;

public sealed class RrkListsTests
{
	/// <summary>Adds, inserts and removals on four lists at once, which move each other's runs, leave each list as a List would.</summary>
	[VerifyTest]
	public void EveryListHoldsWhatAListWouldThroughTheMovesOfTheOthers() =>
		Gen.Select(Gen.Int[0, 3], Gen.Int[0, 4], Gen.Int[0, 100], Gen.Int[0, 50]).Array[0, 300].Sample(operations =>
		{
			var lists = new RrkLists();
			var expected = new List<int>[4];
			var ids = new int[4];
			for (var i = 0; i < 4; i++)
			{
				expected[i] = [];
				ids[i] = lists.Create();
			}

			foreach (var (which, kind, value, at) in operations)
			{
				var list = expected[which];
				var id = ids[which];
				switch (kind)
				{
					case 0 or 1:
						list.Add(value);
						lists.Add(id, value);
						break;
					case 2:
						var index = at % (list.Count + 1);
						list.Insert(index, value);
						lists.Insert(id, index, value);
						break;
					case 3 when list.Count > 0:
						lists.RemoveAt(id, at % list.Count);
						list.RemoveAt(at % list.Count);
						break;
					case 4:
						lists.Remove(id, value).Should().Be(list.Remove(value));
						break;
				}
			}

			for (var i = 0; i < 4; i++)
			{
				var actual = Enumerable.Range(0, lists.Count(ids[i])).Select(index => lists.Get(ids[i], index)).ToList();
				actual.Should().Equal(expected[i]);
				foreach (var value in expected[i])
					lists.IndexOf(ids[i], value).Should().Be(expected[i].IndexOf(value));
				lists.IndexOf(ids[i], 1000).Should().Be(-1);
			}
		});

	[VerifyTest]
	public void AResetKeepsTheItemsSoTheSameListsMadeAgainAllocateNothing()
	{
		var lists = new RrkLists();
		void Fill()
		{
			for (var list = 0; list < 30; list++)
			{
				var id = lists.Create();
				for (var i = 0; i <= list; i++)
					lists.Add(id, i);
			}
		}

		Fill();
		var items = lists.Items;
		var used = lists.Used;
		lists.Reset();
		lists.ListCount.Should().Be(0);
		Fill();

		ReferenceEquals(lists.Items, items).Should().BeTrue();
		lists.Used.Should().Be(used);
		lists.ListCount.Should().Be(30);
		lists.Count(29).Should().Be(30);
		lists.Last(29).Should().Be(29);
	}

	[VerifyTest]
	public void SetClearAndTheIndexesOutsideAListThrow()
	{
		var lists = new RrkLists();
		var id = lists.Create();
		lists.Add(id, 5);
		lists.Add(id, 6);
		lists.Set(id, 1, 9);

		lists.Get(id, 1).Should().Be(9);
		Throws<ArgumentOutOfRangeException>(() => lists.Get(id, 2));
		Throws<ArgumentOutOfRangeException>(() => lists.Set(id, -1, 0));
		Throws<ArgumentOutOfRangeException>(() => lists.Insert(id, 3, 0));
		Throws<ArgumentOutOfRangeException>(() => lists.RemoveAt(id, 2));
		lists.Clear(id);
		lists.Count(id).Should().Be(0);
		Throws<ArgumentOutOfRangeException>(() => lists.Last(id));
	}
}
