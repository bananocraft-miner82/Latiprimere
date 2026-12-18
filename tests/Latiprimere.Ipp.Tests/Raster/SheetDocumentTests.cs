using Latiprimere.Ipp.Raster;
using Latiprimere.Rendering;
using Xunit;

namespace Latiprimere.Ipp.Tests.Raster;

/// <summary>
/// Sheets of several pages, rendered as one document's pages are (ADR 0083).
/// </summary>
public sealed class SheetDocumentTests
{
	/// <summary>A square sheet, 200 points a side, rendered here at one pixel a point.</summary>
	private static readonly PageSize Square = new PageSize(200, 200);

	[Fact]
	public void GivenOnePagePerSheetWhenSheetsMadeThenTheDocumentIsGivenBack()
	{
		// Arrange
		using QuadrantDocument document = new QuadrantDocument(SheetDocumentTests.Square);

		// Act
		IRasterDocument sheets = SheetDocument.Create(document, [], 1, SheetDocumentTests.Square, PageOrientation.PrinterDefault);

		// Assert
		Assert.Same(document, sheets);
	}

	[Theory]
	[InlineData(4, 4, 1)]
	[InlineData(5, 4, 2)]
	[InlineData(9, 2, 5)]
	[InlineData(3, 7, 1)]
	public void GivenPagesWhenPlacedOnSheetsThenThereAreAsManySheetsAsNeeded(int pages, int pagesPerSheet, int sheetCount)
	{
		// Arrange
		using QuadrantDocument document = new QuadrantDocument(Enumerable.Repeat(SheetDocumentTests.Square, pages).ToArray());

		// Act
		using IRasterDocument sheets = SheetDocument.Create(document, [], pagesPerSheet, SheetDocumentTests.Square, PageOrientation.PrinterDefault);

		// Assert
		Assert.Equal(sheetCount, sheets.PageCount);
		Assert.Equal(SheetDocumentTests.Square, sheets.GetPageSize(sheetCount - 1));
	}

	[Fact]
	public void GivenPageRangesWhenPlacedOnSheetsThenOnlyThosePagesArePlaced()
	{
		// Arrange: pages 2 to 5 of six are one sheet of four
		using QuadrantDocument document = new QuadrantDocument(Enumerable.Repeat(SheetDocumentTests.Square, 6).ToArray());

		// Act
		using IRasterDocument sheets = SheetDocument.Create(document, [new PageRange(2, 5)], 4, SheetDocumentTests.Square, PageOrientation.PrinterDefault);
		SheetDocumentTests.Render(sheets, 0, 200, 200);

		// Assert
		Assert.Equal(1, sheets.PageCount);
		Assert.Equal(4, document.Bands.Count);
	}

	[Fact]
	public void GivenThreePagesAtFourPerSheetWhenRenderedThenEachIsInItsQuarterAndTheLastQuarterIsWhite()
	{
		// Arrange
		using QuadrantDocument document = new QuadrantDocument(SheetDocumentTests.Square, SheetDocumentTests.Square, SheetDocumentTests.Square);
		using IRasterDocument sheets = SheetDocument.Create(document, [], 4, SheetDocumentTests.Square, PageOrientation.PrinterDefault);

		// Act
		byte[] pixels = SheetDocumentTests.Render(sheets, 0, 200, 200);

		// Assert: each page's own quadrants, black top left and red top right, a quarter of the sheet each
		Assert.Equal(QuadrantDocument.Black, SheetDocumentTests.At(pixels, 200, 10, 10));
		Assert.Equal(QuadrantDocument.Red, SheetDocumentTests.At(pixels, 200, 60, 10));
		Assert.Equal(QuadrantDocument.Black, SheetDocumentTests.At(pixels, 200, 110, 10));
		Assert.Equal(QuadrantDocument.Green, SheetDocumentTests.At(pixels, 200, 110, 60));
		Assert.Equal(QuadrantDocument.Black, SheetDocumentTests.At(pixels, 200, 10, 110));
		Assert.Equal(QuadrantDocument.White, SheetDocumentTests.At(pixels, 200, 110, 110));
		Assert.Equal(QuadrantDocument.White, SheetDocumentTests.At(pixels, 200, 160, 110));
	}

	[Fact]
	public void GivenTwoPortraitPagesWhenRenderedThenTheFirstIsAtTheBottomTurnedTopToTheLeft()
	{
		// Arrange: a sheet 200 wide and 283 tall, A4's shape, and pages the same
		PageSize portrait = new PageSize(200, 283);
		using QuadrantDocument document = new QuadrantDocument(portrait, portrait);
		using IRasterDocument sheets = SheetDocument.Create(document, [], 2, portrait, PageOrientation.PrinterDefault);

		// Act
		byte[] pixels = SheetDocumentTests.Render(sheets, 0, 200, 283);

		// Assert: the first page, in the bottom half, turned so its top left (black) is at the bottom left of its
		// place, its top right (red) at the top left and its bottom left (green) at the bottom right; the second page
		// the same in the top half
		Assert.Equal(QuadrantDocument.Black, SheetDocumentTests.At(pixels, 200, 5, 272));
		Assert.Equal(QuadrantDocument.Red, SheetDocumentTests.At(pixels, 200, 5, 152));
		Assert.Equal(QuadrantDocument.Green, SheetDocumentTests.At(pixels, 200, 195, 272));
		Assert.Equal(QuadrantDocument.Black, SheetDocumentTests.At(pixels, 200, 5, 130));
		Assert.Equal(QuadrantDocument.Green, SheetDocumentTests.At(pixels, 200, 195, 130));
		Assert.All(document.Bands, band => Assert.Equal(RasterRotation.Counterclockwise90, band.Rotation));
	}

	[Fact]
	public void GivenSheetRenderedInBandsWhenComparedWithItWholeThenTheyAreTheSame()
	{
		// Arrange
		using QuadrantDocument document = new QuadrantDocument(Enumerable.Repeat(SheetDocumentTests.Square, 4).ToArray());
		using IRasterDocument sheets = SheetDocument.Create(document, [], 4, SheetDocumentTests.Square, PageOrientation.PrinterDefault);
		byte[] whole = SheetDocumentTests.Render(sheets, 0, 200, 200);

		// Act: bands of 30 rows, which cross the cells' edges
		byte[] banded = new byte[200 * 200];

		for (int top = 0; top < 200; top += 30)
		{
			int rows = Math.Min(30, 200 - top);
			RasterBand band = new RasterBand(200, 200, top, rows, 200) { PixelFormat = RasterPixelFormat.Gray8 };
			sheets.RenderBand(0, band, banded.AsSpan(top * 200, rows * 200));
		}

		// Assert
		Assert.Equal(whole, banded);
	}

	[Fact]
	public void GivenSheetTurnedHalfWhenRenderedThenItIsTheSheetUpsideDown()
	{
		// Arrange
		using QuadrantDocument document = new QuadrantDocument(SheetDocumentTests.Square, SheetDocumentTests.Square, SheetDocumentTests.Square);
		using IRasterDocument sheets = SheetDocument.Create(document, [], 4, SheetDocumentTests.Square, PageOrientation.PrinterDefault);
		byte[] upright = SheetDocumentTests.Render(sheets, 0, 200, 200);

		// Act
		byte[] turned = SheetDocumentTests.Render(sheets, 0, 200, 200, RasterRotation.Half);

		// Assert
		for (int y = 0; y < 200; y += 7)
		{
			for (int x = 0; x < 200; x += 7)
			{
				Assert.Equal(SheetDocumentTests.At(upright, 200, x, y), SheetDocumentTests.At(turned, 200, 199 - x, 199 - y));
			}
		}
	}

	[Theory]
	[InlineData(RasterRotation.None, 10, 20, 30, 40)]
	[InlineData(RasterRotation.Clockwise90, 140, 10, 40, 30)]
	[InlineData(RasterRotation.Half, 60, 140, 30, 40)]
	[InlineData(RasterRotation.Counterclockwise90, 20, 60, 40, 30)]
	public void GivenRectangleWhenSheetTurnedThenItGoesWhereTheTurnTakesIt(RasterRotation rotation, int x, int y, int width, int height)
	{
		// Arrange: a rectangle 30 by 40 at (10, 20) on a sheet 100 wide and 200 tall

		// Act
		(int X, int Y, int Width, int Height) turned = SheetDocument.TurnRectangle(10, 20, 30, 40, 100, 200, rotation);

		// Assert
		Assert.Equal((x, y, width, height), turned);
	}

	[Fact]
	public void GivenDocumentThatDrawsWhenPlacedOnSheetsThenEachPageIsDrawnInItsPlace()
	{
		// Arrange
		using DrawingDocument document = new DrawingDocument(4, SheetDocumentTests.Square);
		using IRasterDocument sheets = SheetDocument.Create(document, [], 4, SheetDocumentTests.Square, PageOrientation.PrinterDefault);

		// Act
		IPdfPageDrawer drawer = Assert.IsAssignableFrom<IPdfPageDrawer>(sheets);
		drawer.DrawPage(0, 1, 1000, 2000, 400, 400, RasterRotation.None, grayscale: true);

		// Assert
		Assert.Equal
		(
			[
				(0, 1000, 2000, 200, 200),
				(1, 1200, 2000, 200, 200),
				(2, 1000, 2200, 200, 200),
				(3, 1200, 2200, 200, 200),
			],
			document.Drawn
		);
	}

	/// <summary>
	/// Renders a sheet whole, in grey.
	/// </summary>
	/// <param name="document">The sheets.</param>
	/// <param name="sheet">The sheet.</param>
	/// <param name="width">Its width in pixels.</param>
	/// <param name="height">Its height in pixels.</param>
	/// <param name="rotation">How far to turn it.</param>
	/// <returns>The pixels.</returns>
	private static byte[] Render(IRasterDocument document, int sheet, int width, int height, RasterRotation rotation = RasterRotation.None)
	{
		byte[] pixels = new byte[width * height];
		RasterBand band = new RasterBand(width, height, 0, height, width) { PixelFormat = RasterPixelFormat.Gray8, Rotation = rotation };
		document.RenderBand(sheet, band, pixels);

		return pixels;
	}

	/// <summary>
	/// Reads a grey pixel.
	/// </summary>
	/// <param name="pixels">The pixels.</param>
	/// <param name="width">Their width.</param>
	/// <param name="x">Across.</param>
	/// <param name="y">Down.</param>
	/// <returns>The grey.</returns>
	private static int At(byte[] pixels, int width, int x, int y)
	{
		return pixels[(y * width) + x];
	}

	/// <summary>
	/// A document that records where it is asked to draw its pages.
	/// </summary>
	private sealed class DrawingDocument : IRasterDocument, IPdfPageDrawer
	{
		private readonly int pageCount; // Its pages
		private readonly PageSize size;  // Each page's size

		/// <summary>
		/// Initialises a new instance of the <see cref="DrawingDocument"/> class.
		/// </summary>
		/// <param name="pageCount">Its pages.</param>
		/// <param name="size">Each page's size.</param>
		internal DrawingDocument(int pageCount, PageSize size)
		{
			this.pageCount = pageCount;
			this.size = size;
		}

		/// <summary>Gets each page drawn, and where.</summary>
		internal List<(int Page, int X, int Y, int Width, int Height)> Drawn { get; } = [];

		/// <inheritdoc/>
		public int PageCount
		{
			get
			{
				return this.pageCount;
			}
		}

		/// <inheritdoc/>
		public PageSize GetPageSize(int pageIndex)
		{
			return this.size;
		}

		/// <inheritdoc/>
		public void RenderBand(int pageIndex, RasterBand band, Span<byte> pixels, RasterRenderOptions? options = null)
		{
			throw new NotSupportedException();
		}

		/// <inheritdoc/>
		public void DrawPage(int pageIndex, nint deviceContext, int x, int y, int width, int height, RasterRotation rotation, bool grayscale)
		{
			this.Drawn.Add((pageIndex, x, y, width, height));
		}

		/// <inheritdoc/>
		public void Dispose()
		{
		}
	}
}
