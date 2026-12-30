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

	/// <summary>Writes each page as it was first numbered, and its number now.</summary>
	private static string Describe(PageList list)
	{
		return string.Join(' ', list.Items.Select(page => $"{page.Jpeg.Length}:{page.Number}"));
	}
}
