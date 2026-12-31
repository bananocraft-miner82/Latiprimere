using Latiprimere.Rendering;
using Latiprimere.Scanning.Dialogs.Avalonia.Pages;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests.Pages;

/// <summary>
/// <see cref="PageItem"/>: its size as the user sees it, and what is cut off it.
/// </summary>
public sealed class PageItemTests
{
	[Theory]
	[InlineData(1, 0, 25.4, 101.6)]
	[InlineData(3, 2, 25.4, 101.6)]
	[InlineData(6, 0, 101.6, 25.4)]
	[InlineData(1, 1, 101.6, 25.4)]
	[InlineData(8, 3, 25.4, 101.6)]
	public void GivenAPageStoredAndTurnedAnyWayWhenMeasuredThenItsSizeIsAsTheUserSeesIt(int orientation, int turns, double width, double height)
	{
		// Arrange — as many pixels each way, but four times as fine across
		PageItem page = new PageItem([1], null, 400, 400, orientation) { Dpi = (400, 100) };

		// Act
		Turn(page, turns);

		// Assert
		Assert.Equal((width, height), (Math.Round(page.SeenSize.Width, 6), Math.Round(page.SeenSize.Height, 6)));
	}

	[Fact]
	public void GivenACropWhenThePageIsTurnedThenItStaysWithWhatIsOnThePage()
	{
		// Arrange
		PageItem page = new PageItem([1], 100, 400, 800);
		page.Place(1, 3);
		page.Turn(isClockwise: true);

		// Act — off the top as it is seen, which is the left as stored
		bool isDone = page.TryAdjust(new PageAdjustments { Crop = new PageCrop(0, 9, 0, 0) });
		page.Turn(isClockwise: true);

		// Assert — which is the right, once it is upside down
		Assert.True(isDone);
		Assert.Equal(new PageCrop(9, 0, 0, 0), page.Adjustments.Crop);
		Assert.Equal(new PageCrop(0, 0, 9, 0), page.SeenCrop);
		Assert.Equal("Page 1 of 3, turned upside down, adjusted", page.Name);
	}

	[Theory]
	[InlineData(96.6, 0, true)]
	[InlineData(96.7, 0, false)]
	[InlineData(50, 198.2, true)]
	[InlineData(50, 198.3, false)]
	public void GivenACropWhenLittleWouldBeLeftThenThePageStaysAsItWas(double left, double bottom, bool isDone)
	{
		// Arrange — 101.6 by 203.2 mm
		PageItem page = new PageItem([1], 100, 400, 800);
		page.TryAdjust(new PageAdjustments { Crop = new PageCrop(1, 1, 1, 1) });

		// Act
		bool result = page.TryAdjust(new PageAdjustments { Crop = new PageCrop(left, 0, 0, bottom) });

		// Assert
		Assert.Equal((isDone, isDone ? left : 1), (result, page.SeenCrop.Left));
	}

	[Theory]
	[InlineData(5000, 10_000, true)]
	[InlineData(5001, 10_000, false)]
	public void GivenALargePageWhenCroppedThenOneThatTakesTooMuchMemoryIsNot(int width, int height, bool isDone)
	{
		// Arrange
		PageItem page = new PageItem([1], 600, width, height);

		// Assert — nothing cut off is always possible
		Assert.Equal(isDone, page.CanBeAdjusted);
		Assert.Equal(isDone, page.TryAdjust(new PageAdjustments { Crop = new PageCrop(1, 0, 0, 0) }));
		Assert.Equal(isDone, page.IsAdjusted);
		Assert.True(page.TryAdjust(PageAdjustments.None));
		Assert.False(page.IsAdjusted);
	}

	/// <summary>Turns a page some quarters clockwise.</summary>
	private static void Turn(PageItem page, int turns)
	{
		for (int turn = 0; turn < turns; turn++)
		{
			page.Turn(isClockwise: true);
		}

		Assert.Equal((RasterRotation)turns, page.Rotation);
	}
}
