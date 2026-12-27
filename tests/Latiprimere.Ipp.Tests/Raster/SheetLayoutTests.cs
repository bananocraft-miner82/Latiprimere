using Latiprimere.Ipp.Raster;
using Latiprimere.Rendering;
using Xunit;
using Placement = (double X, double Y, double Width, double Height, Latiprimere.Rendering.RasterRotation Rotation);

namespace Latiprimere.Ipp.Tests.Raster;

/// <summary>
/// Placing several pages on each sheet: the grid, the order and each page's fit (ADR 0083).
/// </summary>
public sealed class SheetLayoutTests
{
	/// <summary>A4 portrait, in points.</summary>
	private static readonly PageSize A4 = new PageSize(595.28, 841.89);

	[Theory]
	[InlineData(1, 1, 1, false)]
	[InlineData(2, 2, 1, true)]
	[InlineData(3, 2, 2, false)]
	[InlineData(4, 2, 2, false)]
	[InlineData(6, 3, 2, true)]
	[InlineData(8, 4, 2, true)]
	[InlineData(9, 3, 3, false)]
	[InlineData(16, 4, 4, false)]
	public void GivenPortraitPagesOnPortraitSheetWhenGridChosenThenItIsTheUsualOne(int pagesPerSheet, int columns, int rows, bool isTurned)
	{
		// Arrange (provided by InlineData above)

		// Act
		SheetLayout layout = SheetLayout.Choose(SheetLayoutTests.A4, SheetLayoutTests.A4, pagesPerSheet);

		// Assert: columns and rows as the sheet is read
		Assert.Equal((columns, rows, isTurned), (layout.Columns, layout.Rows, layout.IsTurned));
	}

	[Theory]
	[InlineData(2, 1, 2, false)]
	[InlineData(4, 2, 2, true)]
	public void GivenLandscapePagesOnPortraitSheetWhenGridChosenThenTheyGetTheMostRoom(int pagesPerSheet, int columns, int rows, bool isTurned)
	{
		// Arrange: two stay upright, one above the other; four are turned, so the sheet is read landscape
		PageSize landscape = new PageSize(SheetLayoutTests.A4.HeightPoints, SheetLayoutTests.A4.WidthPoints);

		// Act
		SheetLayout layout = SheetLayout.Choose(SheetLayoutTests.A4, landscape, pagesPerSheet);

		// Assert
		Assert.Equal((columns, rows, isTurned), (layout.Columns, layout.Rows, layout.IsTurned));
	}

	[Fact]
	public void GivenFourPerSheetWhenPlacedThenTheyGoLeftToRightThenTopToBottom()
	{
		// Arrange
		SheetLayout layout = SheetLayout.Choose(SheetLayoutTests.A4, SheetLayoutTests.A4, 4);

		// Act
		List<Placement> places = Enumerable.Range(0, 4).Select(slot => layout.Place(slot, SheetLayoutTests.A4)).ToList();

		// Assert: each half the page's size, filling a quarter of the sheet
		double halfWidth = SheetLayoutTests.A4.WidthPoints / 2;
		double halfHeight = SheetLayoutTests.A4.HeightPoints / 2;
		Assert.Equal((0, 0), (Math.Round(places[0].X, 6), Math.Round(places[0].Y, 6)));
		Assert.Equal((Math.Round(halfWidth, 6), 0), (Math.Round(places[1].X, 6), Math.Round(places[1].Y, 6)));
		Assert.Equal((0, Math.Round(halfHeight, 6)), (Math.Round(places[2].X, 6), Math.Round(places[2].Y, 6)));
		Assert.Equal((Math.Round(halfWidth, 6), Math.Round(halfHeight, 6)), (Math.Round(places[3].X, 6), Math.Round(places[3].Y, 6)));
		Assert.All(places, place => Assert.Equal(RasterRotation.None, place.Rotation));
		Assert.All(places, place => Assert.Equal(Math.Round(halfWidth, 6), Math.Round(place.Width, 6)));
	}

	[Fact]
	public void GivenTwoPerSheetWhenPlacedThenTheFirstIsAtTheBottomTurnedTopToTheLeft()
	{
		// Arrange: read turned a quarter clockwise, the reader's left is the sheet's bottom
		SheetLayout layout = SheetLayout.Choose(SheetLayoutTests.A4, SheetLayoutTests.A4, 2);

		// Act
		Placement first = layout.Place(0, SheetLayoutTests.A4);
		Placement second = layout.Place(1, SheetLayoutTests.A4);

		// Assert
		Assert.Equal(RasterRotation.Counterclockwise90, first.Rotation);
		Assert.True(first.Y > second.Y, $"first at {first.Y}, second at {second.Y}");
		Assert.True(first.Width > first.Height, "a turned portrait page is wider than tall");
		Assert.True(first.Y + first.Height <= SheetLayoutTests.A4.HeightPoints + 1e-6);
		Assert.True(second.Y >= -1e-6);
	}

	[Fact]
	public void GivenSmallPagesWhenPlacedThenTheyAreNotEnlargedAndAreCentredInTheirCells()
	{
		// Arrange: a 2-inch square, two to a sheet
		PageSize label = new PageSize(144, 144);
		SheetLayout layout = SheetLayout.Choose(SheetLayoutTests.A4, label, 2);

		// Act
		Placement place = layout.Place(0, label);

		// Assert: actual size, upright, as tie-breaks keep it
		Assert.Equal((144, 144), (Math.Round(place.Width, 6), Math.Round(place.Height, 6)));
		Assert.False(layout.IsTurned);
		Assert.Equal(Math.Round((SheetLayoutTests.A4.WidthPoints - 144) / 2, 6), Math.Round(place.X, 6));
	}

	[Theory]
	[InlineData(PageOrientation.PrinterDefault, false)]
	[InlineData(PageOrientation.Portrait, false)]
	[InlineData(PageOrientation.Landscape, true)]
	[InlineData(PageOrientation.ReverseLandscape, true)]
	[InlineData(PageOrientation.ReversePortrait, false)]
	public void GivenOrientationWhenSheetSizedThenItIsLandscapeOnlyWhenAsked(PageOrientation orientation, bool isLandscape)
	{
		// Arrange (provided by InlineData above)

		// Act
		PageSize sheet = SheetLayout.GetSheetSize(SheetLayoutTests.A4, orientation);

		// Assert
		Assert.Equal(isLandscape, sheet.IsLandscape);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-1)]
	public void GivenNoPagesPerSheetWhenGridChosenThenThrowsArgumentOutOfRangeException(int pagesPerSheet)
	{
		// Arrange (provided by InlineData above)

		// Act
		Func<object> choose = () => SheetLayout.Choose(SheetLayoutTests.A4, SheetLayoutTests.A4, pagesPerSheet);

		// Assert
		Assert.Throws<ArgumentOutOfRangeException>(choose);
	}
}
