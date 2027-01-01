using System.Collections.Specialized;
using Latiprimere.Rendering;
using Latiprimere.Scanning.Dialogs.Avalonia.Pages;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests.Pages;

/// <summary>
/// <see cref="PageList"/>: what the user does with the pages.
/// </summary>
public sealed class PageListTests
{
	[Fact]
	public void GivenPagesWhenAddedThenTheyAreNumberedCountedAndTheFirstIsChosen()
	{
		// Act
		PageList list = PageListTests.MakeList(3);

		// Assert
		Assert.Equal("1:1 2:2 3:3", PageListTests.Describe(list));
		Assert.Equal(6, list.TotalBytes);
		Assert.Same(list.Items[0], list.Selected);
	}

	[Fact]
	public void GivenAPageChosenWhenAnotherArrivesThenItIsNotChosenAgainButCanBeMovedLater()
	{
		// Arrange — choosing it again would scroll the list back to it
		PageList list = PageListTests.MakeList(1);
		List<string?> changed = [];
		bool canMoveLater = false;
		list.PropertyChanged += (_, args) => changed.Add(args.PropertyName);
		list.MoveLaterCommand.CanExecuteChanged += (_, _) => canMoveLater = list.MoveLaterCommand.CanExecute(null);

		// Act
		list.Add(new PageItem(new byte[2], 300, 80, 100), false);

		// Assert
		Assert.DoesNotContain(nameof(list.Selected), changed);
		Assert.True(canMoveLater);
		Assert.Same(list.Items[0], list.Selected);
	}

	[Theory]
	[InlineData(0, "2:1 3:2", 0)]
	[InlineData(1, "1:1 3:2", 1)]
	[InlineData(2, "1:1 2:2", 1)]
	public void GivenAPageChosenWhenDeletedThenTheOneAfterItOrTheLastIsChosen(int chosen, string expected, int next)
	{
		// Arrange
		PageList list = PageListTests.MakeList(3);
		list.Selected = list.Items[chosen];

		// Act
		list.DeleteCommand.Execute(null);

		// Assert
		Assert.Equal(expected, PageListTests.Describe(list));
		Assert.Equal(6 - (chosen + 1), list.TotalBytes);
		Assert.Same(list.Items[next], list.Selected);
	}

	[Theory]
	[InlineData(0, true, 1)]
	[InlineData(1, false, 0)]
	[InlineData(0, false, 0)]
	[InlineData(2, true, 2)]
	public void GivenAPageChosenWhenTheOneBesideItIsThenItIsUnlessThereIsNone(int chosen, bool isLater, int expected)
	{
		// Arrange
		PageList list = PageListTests.MakeList(3);
		list.Selected = list.Items[chosen];

		// Act
		list.ChooseBeside(isLater);

		// Assert
		Assert.Same(list.Items[expected], list.Selected);
	}

	[Fact]
	public void GivenTheOnlyPageWhenDeletedThenNothingCanBeDone()
	{
		// Arrange
		PageList list = PageListTests.MakeList(1);

		// Act
		list.DeleteCommand.Execute(null);

		// Assert
		Assert.Null(list.Selected);
		Assert.Empty(list.Items);
		Assert.Equal(0, list.TotalBytes);
		Assert.False(list.DeleteCommand.CanExecute(null) || list.TurnLeftCommand.CanExecute(null) || list.TurnRightCommand.CanExecute(null));
		Assert.False(list.MoveEarlierCommand.CanExecute(null) || list.MoveLaterCommand.CanExecute(null));
	}

	[Fact]
	public void GivenAPageWhenTurnedThenItGoesRoundEitherWay()
	{
		// Arrange
		PageList list = PageListTests.MakeList(2);
		List<RasterRotation> rotations = [];

		// Act
		list.TurnLeftCommand.Execute(null);
		rotations.Add(list.Items[0].Rotation);
		list.TurnRightCommand.Execute(null);
		rotations.Add(list.Items[0].Rotation);
		list.TurnRightCommand.Execute(null);
		rotations.Add(list.Items[0].Rotation);

		// Assert
		Assert.Equal([RasterRotation.Counterclockwise90, RasterRotation.None, RasterRotation.Clockwise90], rotations);
		Assert.Equal(RasterRotation.None, list.Items[1].Rotation);
		Assert.Equal(RasterRotation.Clockwise90, list.Items[0].ToScannedPage().Rotation);
	}

	[Theory]
	[InlineData(2, true, false, 1, "L-")]
	[InlineData(2, false, false, 1, "-L")]
	[InlineData(3, true, true, 2, "R-R")]
	[InlineData(3, false, true, 1, "-R-")]
	[InlineData(6, true, true, 3, "R-R-R-")]
	[InlineData(6, false, false, 3, "-L-L-L")]
	public void GivenPagesWhenTheOddOrTheEvenOnesAreTurnedThenOnlyThoseAre(int count, bool isOdd, bool isClockwise, int turned, string expected)
	{
		// Arrange
		PageList list = PageListTests.MakeList(count);
		list.Selected = list.Items[1];

		// Act
		int actual = list.TurnSome(isOdd, isClockwise);

		// Assert
		Assert.Equal(turned, actual);
		Assert.Equal(expected, PageListTests.DescribeTurns(list));
		Assert.Same(list.Items[1], list.Selected);
	}

	[Fact]
	public void GivenPagesAlreadyTurnedWhenTheOddOnesAreTurnedThenEachGoesAQuarterFurtherAndTheOtherWayUndoesIt()
	{
		// Arrange
		PageList list = PageListTests.MakeList(5);
		list.Items[0].Turn(isClockwise: true);
		list.Items[2].TurnHalf();
		list.Items[3].Turn(isClockwise: false);

		// Act
		list.TurnSome(isOdd: true, isClockwise: true);
		string once = PageListTests.DescribeTurns(list);
		list.TurnSome(isOdd: true, isClockwise: false);

		// Assert
		Assert.Equal("H-LLR", once);
		Assert.Equal("R-HL-", PageListTests.DescribeTurns(list));
	}

	[Fact]
	public void GivenAPageMovedOrDeletedWhenTheOddOnesAreTurnedThenTheNumbersAreThoseOfNow()
	{
		// Arrange — the pages are 2, 3 and 4 as they were added, and then 3, 2 and 4
		PageList list = PageListTests.MakeList(4);
		PageItem[] added = [.. list.Items];
		list.DeleteCommand.Execute(null);
		list.Move(added[1], 1);

		// Act
		list.TurnSome(isOdd: true, isClockwise: true);

		// Assert
		Assert.Equal([RasterRotation.None, RasterRotation.Clockwise90, RasterRotation.Clockwise90], added[1..].Select(page => page.Rotation));
	}

	[Theory]
	[InlineData(1, false, false)]
	[InlineData(3, true, false)]
	[InlineData(3, false, true)]
	public void GivenOnePageOrPagesThatAreHeldWhenTheOddOnesAreTurnedThenNoneIs(int count, bool isLocked, bool isFrozen)
	{
		// Arrange
		PageList list = PageListTests.MakeList(count);
		list.IsLocked = isLocked;
		list.IsFrozen = isFrozen;

		// Act
		int turned = list.TurnSome(isOdd: true, isClockwise: true);

		// Assert
		Assert.Equal((0, false), (turned, list.CanTurnSome));
		Assert.All(list.Items, page => Assert.Equal(RasterRotation.None, page.Rotation));
	}

	[Fact]
	public void GivenAPageWhenMovedByCommandThenItStaysChosenAndStopsAtTheEnds()
	{
		// Arrange
		PageList list = PageListTests.MakeList(3);
		PageItem first = list.Items[0];

		// A list lets go of a page as it moves, and takes it up again when told what is chosen
		PageItem? shown = first;

		((INotifyCollectionChanged)list.Items).CollectionChanged += (_, _) =>
		{
			shown = null;
			list.Selected = null;
		};

		list.PropertyChanged += (_, args) => shown = args.PropertyName == nameof(list.Selected) ? list.Selected : shown;

		// Act
		bool canBefore = list.MoveEarlierCommand.CanExecute(null);
		list.MoveLaterCommand.Execute(null);
		string once = PageListTests.Describe(list);
		list.MoveLaterCommand.Execute(null);

		// Assert
		Assert.False(canBefore);
		Assert.Equal("2:1 1:2 3:3", once);
		Assert.Equal("2:1 3:2 1:3", PageListTests.Describe(list));
		Assert.Same(first, list.Selected);
		Assert.Same(first, shown);
		Assert.False(list.MoveLaterCommand.CanExecute(null));
		Assert.True(list.MoveEarlierCommand.CanExecute(null));
	}

	[Theory]
	[InlineData(2, 0, "3:1 1:2 2:3")]
	[InlineData(0, 99, "2:1 3:2 1:3")]
	[InlineData(1, -1, "2:1 1:2 3:3")]
	[InlineData(1, 1, "1:1 2:2 3:3")]
	public void GivenAPageWhenDraggedThenItGoesThere(int from, int to, string expected)
	{
		// Arrange
		PageList list = PageListTests.MakeList(3);

		// Act
		list.Move(list.Items[from], to);

		// Assert
		Assert.Equal(expected, PageListTests.Describe(list));
	}

	[Fact]
	public void GivenLockedPagesWhenMovedOrDeletedThenTheyStayButCanBeTurned()
	{
		// Arrange
		PageList list = PageListTests.MakeList(3);
		list.Selected = list.Items[1];
		int rearranged = 0;
		list.Rearranged += (_, _) => rearranged++;

		// Act
		list.IsLocked = true;
		bool[] locked = PageListTests.ListCommands(list);
		list.Move(list.Items[0], 2);
		list.IsLocked = false;
		bool[] unlocked = PageListTests.ListCommands(list);

		// Assert
		Assert.Equal([false, false, false, true], locked);
		Assert.Equal([true, true, true, true], unlocked);
		Assert.Equal(("1:1 2:2 3:3", 0), (PageListTests.Describe(list), rearranged));
	}

	[Fact]
	public void GivenPagesWhenArrangedThenOnlyThoseMoveAndTheUserIsNotTheOneWhoDidIt()
	{
		// Arrange
		PageList list = PageListTests.MakeList(5);
		PageItem[] pages = [.. list.Items];
		list.Selected = pages[4];
		int rearranged = 0;
		list.Rearranged += (_, _) => rearranged++;

		// Act
		list.Arrange([pages[1], pages[4], pages[2], pages[3]], null);

		// Assert
		Assert.Equal(("1:1 2:2 5:3 3:4 4:5", 0), (PageListTests.Describe(list), rearranged));
		Assert.Same(pages[4], list.Selected);
		Assert.Equal(15, list.TotalBytes);
	}

	[Fact]
	public void GivenPagesWhenTheUserMovesOrDeletesOneThenItIsSaid()
	{
		// Arrange
		PageList list = PageListTests.MakeList(3);
		int rearranged = 0;
		list.Rearranged += (_, _) => rearranged++;

		// Act
		list.Move(list.Items[0], 2);
		list.DeleteCommand.Execute(null);

		// Assert
		Assert.Equal(2, rearranged);
	}

	[Fact]
	public void GivenPagesWhenRemovedThenTheirRoomIsFreeAndAnotherIsChosen()
	{
		// Arrange
		PageList list = PageListTests.MakeList(4);
		list.Selected = list.Items[3];

		// Act
		list.Remove([list.Items[2], list.Items[3]]);

		// Assert
		Assert.Equal(("1:1 2:2", 3), (PageListTests.Describe(list), list.TotalBytes));
		Assert.Same(list.Items[1], list.Selected);
	}

	[Fact]
	public void GivenAPageThatIsGoneWhenMovedOrChosenThenNothingChanges()
	{
		// Arrange
		PageList list = PageListTests.MakeList(2);
		PageItem gone = list.Items[0];
		list.DeleteCommand.Execute(null);

		// Act
		list.Move(gone, 0);
		list.Selected = gone;

		// Assert
		Assert.Equal("2:1", PageListTests.Describe(list));
		Assert.Same(list.Items[0], list.Selected);
	}

	/// <summary>Makes a list of pages of 1, 2, 3 bytes and so on, which tells them apart.</summary>
	private static PageList MakeList(int count)
	{
		PageList list = new PageList();

		for (int number = 1; number <= count; number++)
		{
			list.Add(new PageItem(new byte[number], 300, 80, 100), false);
		}

		return list;
	}

	/// <summary>Lists whether the page chosen can be deleted, moved earlier, moved later and turned.</summary>
	private static bool[] ListCommands(PageList list)
	{
		return
		[
			list.DeleteCommand.CanExecute(null),
			list.MoveEarlierCommand.CanExecute(null),
			list.MoveLaterCommand.CanExecute(null),
			list.TurnLeftCommand.CanExecute(null)
		];
	}

	/// <summary>Writes each page as it was first numbered, and its number now.</summary>
	private static string Describe(PageList list)
	{
		return string.Join(' ', list.Items.Select(page => $"{page.Jpeg.Length}:{page.Number}"));
	}

	/// <summary>Writes how far each page is turned: right, half or left, or "-".</summary>
	private static string DescribeTurns(PageList list)
	{
		return string.Concat(list.Items.Select(page => "-RHL"[(int)page.Rotation]));
	}
}
