using Latiprimere.Ipp.Raster;
using Latiprimere.Rendering;
using Xunit;

namespace Latiprimere.Ipp.Tests.Raster;

/// <summary>
/// Booklets laid out on sheets: the order that reads right when the sheets are folded and stacked, padded with blank
/// pages, two pages on each side of a sheet read in landscape (ADR 0084).
/// </summary>
public sealed class BookletDocumentTests
{
	/// <summary>A4 portrait, in points.</summary>
	private static readonly PageSize A4 = new PageSize(595, 842);

	[Theory]
	[InlineData(4, new[] { 3, 0, 1, 2 })]
	[InlineData(8, new[] { 7, 0, 1, 6, 5, 2, 3, 4 })]
	[InlineData(5, new[] { -1, 0, 1, -1, -1, 2, 3, 4 })]
	[InlineData(1, new[] { -1, 0, -1, -1 })]
	[InlineData(0, new int[0])]
	public void GivenACountOfPagesWhenOrderedForABookletThenEachSideHasTheLastUnplacedAndTheFirst(int count, int[] expected)
	{
		// Arrange: a side's left, then its right; a sheet's front, then its back; -1 is a blank page

		// Act
		int[] order = SheetDocument.BookletOrder(count);

		// Assert
		Assert.Equal(expected, order);
	}

	[Fact]
	public void GivenEightPagesWhenMadeABookletThenFourSidesOfTwoPagesSideBySideOnTheTurnedSheet()
	{
		// Arrange
		using QuadrantDocument document = new QuadrantDocument(Enumerable.Repeat(BookletDocumentTests.A4, 8).ToArray());

		// Act
		using IRasterDocument booklet = SheetDocument.CreateBooklet(document, [], BookletDocumentTests.A4);
		SheetDocument sheets = Assert.IsAssignableFrom<SheetDocument>(booklet);
		SheetDocument.Cell[] front = sheets.GetCells(0, 595, 842, RasterRotation.None).ToArray();

		// Assert: the paper as it is, a side for each raster page; read turned a quarter, page 8 at the reader's left,
		// which is the paper's bottom, and page 1 at the right, its top
		Assert.Equal(4, booklet.PageCount);
		Assert.Equal(BookletDocumentTests.A4, booklet.GetPageSize(3));
		Assert.Equal([7, 0], front.Select(cell => cell.PageIndex));
		Assert.All(front, cell => Assert.Equal(RasterRotation.Counterclockwise90, cell.Rotation));
		Assert.True(front[0].Y > front[1].Y);
		Assert.All(front, cell => Assert.True(cell.Height <= 421 && cell.Width <= 595));
	}

	[Fact]
	public void GivenFivePagesWhenMadeABookletThenTheBlankPagesAreWhiteAndNotRendered()
	{
		// Arrange
		using QuadrantDocument document = new QuadrantDocument(Enumerable.Repeat(BookletDocumentTests.A4, 5).ToArray());
		using IRasterDocument booklet = SheetDocument.CreateBooklet(document, [], BookletDocumentTests.A4);
		SheetDocument sheets = (SheetDocument)booklet;

		// Act: the first side holds a blank page and page 1
		SheetDocument.Cell[] first = sheets.GetCells(0, 595, 842, RasterRotation.None).ToArray();
		byte[] pixels = new byte[595 * 842];
		booklet.RenderBand(0, new RasterBand(595, 842, 0, 842, 595), pixels);

		// Assert
		Assert.Equal(4, booklet.PageCount);
		Assert.Equal([0], first.Select(cell => cell.PageIndex));
		Assert.Single(document.Bands);
		Assert.Equal(QuadrantDocument.White, pixels[(800 * 595) + 300]);
	}

	[Fact]
	public void GivenPageRangesWhenMadeABookletThenOnlyThosePagesAreInIt()
	{
		// Arrange: pages 3 to 6 of eight make one sheet
		using QuadrantDocument document = new QuadrantDocument(Enumerable.Repeat(BookletDocumentTests.A4, 8).ToArray());

		// Act
		using IRasterDocument booklet = SheetDocument.CreateBooklet(document, [new PageRange(3, 6)], BookletDocumentTests.A4);
		SheetDocument sheets = (SheetDocument)booklet;

		// Assert
		Assert.Equal(2, booklet.PageCount);
		Assert.Equal([5, 2], sheets.GetCells(0, 595, 842, RasterRotation.None).Select(cell => cell.PageIndex));
		Assert.Equal([3, 4], sheets.GetCells(1, 595, 842, RasterRotation.None).Select(cell => cell.PageIndex));
	}

	[Fact]
	public void GivenLandscapePaperWhenMadeABookletThenThePagesAreSideBySideUpright()
	{
		// Arrange
		PageSize landscape = new PageSize(842, 595);
		using QuadrantDocument document = new QuadrantDocument(Enumerable.Repeat(BookletDocumentTests.A4, 4).ToArray());

		// Act
		using IRasterDocument booklet = SheetDocument.CreateBooklet(document, [], landscape);
		SheetDocument.Cell[] front = ((SheetDocument)booklet).GetCells(0, 842, 595, RasterRotation.None).ToArray();

		// Assert
		Assert.Equal([3, 0], front.Select(cell => cell.PageIndex));
		Assert.All(front, cell => Assert.Equal(RasterRotation.None, cell.Rotation));
		Assert.True(front[0].X < front[1].X);
	}

	[Fact]
	public void GivenAnEmptyDocumentWhenMadeABookletThenItStaysEmpty()
	{
		// Arrange
		using QuadrantDocument document = new QuadrantDocument();

		// Act
		IRasterDocument booklet = SheetDocument.CreateBooklet(document, [], BookletDocumentTests.A4);

		// Assert
		Assert.Same(document, booklet);
	}
}
