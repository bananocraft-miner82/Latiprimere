using Latiprimere.Scanning.Dialogs.Avalonia.Pages;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests.Pages;

/// <summary>
/// <see cref="PageAdjuster"/>: the numbers and the frame while a page is adjusted.
/// </summary>
public sealed class PageAdjusterTests
{
	/// <summary>A page of 101.6 by 203.2 mm.</summary>
	private readonly PageItem page = new PageItem([1], 100, 400, 800);

	[Fact]
	public void GivenNumbersTypedWhenTheyGoTooFarThenSomeOfThePageIsLeft()
	{
		// Arrange
		PageAdjuster adjuster = new PageAdjuster(this.page, false);

		// Act
		adjuster.Left = 60;
		adjuster.Right = 90;
		adjuster.Top = -3;
		adjuster.Bottom = 1_000_000;

		// Assert — 5 mm, and less than a tenth more
		Assert.Equal((60m, 0m, 36.6m, 198.2m), (adjuster.Left, adjuster.Top, adjuster.Right, adjuster.Bottom));
		Assert.Equal((60m, 0m, 36.6m, 198.2m), (adjuster.MaxLeft, adjuster.MaxTop, adjuster.MaxRight, adjuster.MaxBottom));
	}

	[Fact]
	public void GivenAnEmptyFieldWhenReadThenNothingIsCutOffThere()
	{
		// Arrange
		PageAdjuster adjuster = new PageAdjuster(this.page, false) { Left = 7, Top = 8 };

		// Act
		adjuster.Left = null;

		// Assert — it stays empty, as the user may be about to type
		Assert.Null(adjuster.Left);
		Assert.Equal(new PageCrop(0, 8, 0, 0), adjuster.Crop);
	}

	[Theory]
	[InlineData((int)PageEdges.Left, 30, 40, "30 10 10 10")]
	[InlineData((int)PageEdges.Top, 30, 40, "10 40 10 10")]
	[InlineData((int)PageEdges.Right, 30, 40, "10 10 71.6 10")]
	[InlineData((int)PageEdges.Bottom, 30, 40, "10 10 10 163.2")]
	[InlineData((int)(PageEdges.Left | PageEdges.Bottom), 30.04, 40.06, "30 10 10 163.1")]
	[InlineData((int)(PageEdges.Right | PageEdges.Top), 500, -500, "10 0 0 10")]
	[InlineData((int)(PageEdges.Left | PageEdges.Top), 500, 500, "86.6 188.2 10 10")]
	public void GivenEdgesWhenDraggedThenOnlyTheyMoveAndStopInTime(int edges, double x, double y, string expected)
	{
		// Arrange
		PageAdjuster adjuster = new PageAdjuster(this.page, false);
		adjuster.SetCrop(new PageCrop(10, 10, 10, 10));

		// Act
		adjuster.Move((PageEdges)edges, x, y);

		// Assert — left, top, right and bottom
		PageCrop crop = adjuster.Crop;
		Assert.Equal(expected, FormattableString.Invariant($"{crop.Left} {crop.Top} {crop.Right} {crop.Bottom}"));
	}

	[Fact]
	public void GivenAPageSmallerThanWhatIsLeftOfOneWhenCroppedThenNothingGoesOff()
	{
		// Arrange — 2.54 by 25.4 mm
		PageAdjuster adjuster = new PageAdjuster(new PageItem([1], 100, 10, 100), false);

		// Act
		adjuster.Left = 1;
		adjuster.Move(PageEdges.Right, 0, 0);
		adjuster.Top = 3;

		// Assert
		Assert.Equal(new PageCrop(0, 3, 0, 0), adjuster.Crop);
		Assert.True(adjuster.Page.TryAdjust(new PageAdjustments { Crop = adjuster.Crop }));
	}

	[Fact]
	public void GivenACropWhenSetBackThenItSaysSoAndThePageIsNotChangedYet()
	{
		// Arrange
		this.page.TryAdjust(new PageAdjustments { Crop = new PageCrop(1, 2, 3, 4) });
		PageAdjuster adjuster = new PageAdjuster(this.page, false);
		List<string?> changed = new List<string?>();
		adjuster.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

		// Act
		bool couldBefore = adjuster.ResetToScannedCommand.CanExecute(null);
		adjuster.ResetToScannedCommand.Execute(null);

		// Assert
		Assert.True(couldBefore);
		Assert.False(adjuster.ResetToScannedCommand.CanExecute(null));
		Assert.Equal(default, adjuster.Crop);
		Assert.Equal(new PageCrop(1, 2, 3, 4), this.page.SeenCrop);
		Assert.Superset(new HashSet<string?> { "Left", "Top", "Right", "Bottom", "MaxLeft", "MaxTop", "MaxRight", "MaxBottom", "Crop" }, changed.ToHashSet());
	}

	[Fact]
	public void GivenAPageAdjustedBeforeWhenTheToolsOpenThenTheyHaveItsNumbers()
	{
		// Arrange
		PageAdjustments before = new PageAdjustments { Angle = -1.3, Crop = new PageCrop(1, 2, 3, 4), Brightness = 20, Contrast = -30 };
		this.page.TryAdjust(before);

		// Act
		PageAdjuster adjuster = new PageAdjuster(this.page, false);

		// Assert
		Assert.Equal((-1.3m, 20m, -30m), (adjuster.Angle.Typed, adjuster.Brightness.Typed, adjuster.Contrast.Typed));
		Assert.Equal(before with { Crop = default }, adjuster.Preview);
		Assert.Equal(before, adjuster.GetFor(this.page));
	}

	[Theory]
	[InlineData(1, 0, 0)]
	[InlineData(0, 1, 0)]
	[InlineData(0, 0, 1)]
	public void GivenOneNumberWhenChangedAndSetBackThenThePreviewFollows(int angle, int brightness, int contrast)
	{
		// Arrange
		PageAdjuster adjuster = new PageAdjuster(this.page, false);
		int previews = 0;
		int possible = 0;
		adjuster.PropertyChanged += (_, e) => previews += e.PropertyName == nameof(PageAdjuster.Preview) ? 1 : 0;
		adjuster.ResetToScannedCommand.CanExecuteChanged += (_, _) => possible++;

		// Act
		bool couldBefore = adjuster.ResetToScannedCommand.CanExecute(null);
		(adjuster.Angle.Typed, adjuster.Brightness.Typed, adjuster.Contrast.Typed) = (angle, brightness, contrast);
		PageAdjustments shown = adjuster.Preview;
		(int, int, bool) meanwhile = (previews, possible, adjuster.ResetToScannedCommand.CanExecute(null));
		adjuster.ResetToScannedCommand.Execute(null);

		// Assert
		Assert.False(couldBefore);
		Assert.Equal(new PageAdjustments { Angle = angle, Brightness = brightness, Contrast = contrast }, shown);
		Assert.Equal((1, 1, true), meanwhile);
		Assert.Equal(PageAdjustments.None, adjuster.Preview);
		Assert.False(adjuster.ResetToScannedCommand.CanExecute(null));
	}

	[Fact]
	public void GivenAnotherPageWhenOnlyTonesAreUsedThenItsCropAndAngleStay()
	{
		// Arrange
		PageItem other = new PageItem([1], 100, 400, 800);
		other.TryAdjust(new PageAdjustments { Angle = 3, Crop = new PageCrop(9, 0, 0, 0), Contrast = 7 });
		PageAdjuster adjuster = new PageAdjuster(this.page, true);

		// Act
		adjuster.Angle.Typed = 1;
		adjuster.Brightness.Typed = 40;

		// Assert
		Assert.Equal(new PageAdjustments { Angle = 3, Crop = new PageCrop(9, 0, 0, 0), Brightness = 40 }, adjuster.GetFor(other));
		Assert.Equal(new PageAdjustments { Angle = 1, Brightness = 40 }, adjuster.GetFor(this.page));
	}

	[Fact]
	public void GivenAnotherPageWhenOnlyACropIsUsedThenItsTonesStay()
	{
		// Arrange
		PageItem other = new PageItem([1], 100, 400, 800);
		other.TryAdjust(new PageAdjustments { Crop = new PageCrop(9, 0, 0, 0), Brightness = 5, Contrast = 7 });
		PageAdjuster adjuster = new PageAdjuster(this.page, true);

		// Act
		adjuster.Top = 6;

		// Assert
		Assert.Equal(new PageAdjustments { Crop = new PageCrop(0, 6, 0, 0), Brightness = 5, Contrast = 7 }, adjuster.GetFor(other));
	}

	[Fact]
	public void GivenOnlyTheCropUndoneWhenForEveryPageThenTheTonesStay()
	{
		// Arrange
		PageItem other = new PageItem([1], 100, 400, 800);
		this.page.TryAdjust(new PageAdjustments { Crop = new PageCrop(9, 0, 0, 0), Contrast = 8 });
		other.TryAdjust(new PageAdjustments { Crop = new PageCrop(9, 0, 0, 0), Contrast = 8 });
		PageAdjuster adjuster = new PageAdjuster(this.page, true);

		// Act
		adjuster.Left = 0;

		// Assert
		Assert.Equal(new PageAdjustments { Contrast = 8 }, adjuster.GetFor(other));
	}

	[Fact]
	public void GivenOneToolUndoneWhenForEveryPageThenOnlyThatIsUndoneThere()
	{
		// Arrange — both pages were brightened, and the other one cropped by itself
		PageItem other = new PageItem([1], 100, 400, 800);
		this.page.TryAdjust(new PageAdjustments { Angle = 1, Brightness = 40 });
		other.TryAdjust(new PageAdjustments { Angle = 2, Crop = new PageCrop(9, 0, 0, 0), Brightness = 40 });
		PageAdjuster adjuster = new PageAdjuster(this.page, true);

		// Act
		adjuster.Brightness.Typed = 0;
		PageAdjustments one = adjuster.GetFor(other);
		adjuster.ResetToScannedCommand.Execute(null);
		PageAdjustments all = adjuster.GetFor(other);

		// Assert — as scanned undoes everything but how it is straightened
		Assert.Equal(new PageAdjustments { Angle = 2, Crop = new PageCrop(9, 0, 0, 0) }, one);
		Assert.Equal(new PageAdjustments { Angle = 2 }, all);
	}
}
