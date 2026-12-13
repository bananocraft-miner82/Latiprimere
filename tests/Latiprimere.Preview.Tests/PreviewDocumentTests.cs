using Latiprimere.Preview.Tests.Fakes;
using Latiprimere.Rendering;
using Xunit;

namespace Latiprimere.Preview.Tests;

/// <summary>
/// Rendering a preview's pages: the page placed on the paper, turned, in grey or black and white, in bands or whole
/// (ADR 0074, D4 and D6).
/// </summary>
public sealed class PreviewDocumentTests
{
	/// <summary>A4 at 72 dpi, as libcups counts pixels: 595 by 841.</summary>
	private const int PaperWidth = 595;

	/// <summary>A4's height at 72 dpi.</summary>
	private const int PaperHeight = 841;

	/// <summary>Where the small page's left edge falls at 72 dpi: centred, (595 − 300) / 2.</summary>
	private const int PageLeft = 147;

	/// <summary>Where its top falls: (841 − 400) / 2.</summary>
	private const int PageTop = 220;

	[Fact]
	public async Task GivenASmallPageWhenRenderedThenItIsCentredOnWhitePaperAtItsOwnSize()
	{
		// Arrange
		using PreviewDocument document = await PreviewDocumentTests.OpenAsync(PreviewTestData.SmallPortrait);

		// Act
		byte[] pixels = PreviewDocumentTests.RenderGrey(document, RasterRotation.None);

		// Assert — the quadrants, from the page's top left, and white around them
		Assert.Equal(QuadrantDocument.White, PreviewDocumentTests.Grey(pixels, PaperWidth, 10, 10));
		Assert.Equal(QuadrantDocument.White, PreviewDocumentTests.Grey(pixels, PaperWidth, PageLeft - 1, PageTop));
		Assert.Equal(QuadrantDocument.Black, PreviewDocumentTests.Grey(pixels, PaperWidth, PageLeft, PageTop));
		Assert.Equal(QuadrantDocument.Red, PreviewDocumentTests.Grey(pixels, PaperWidth, PageLeft + 299, PageTop));
		Assert.Equal(QuadrantDocument.Green, PreviewDocumentTests.Grey(pixels, PaperWidth, PageLeft, PageTop + 399));
		Assert.Equal(QuadrantDocument.White, PreviewDocumentTests.Grey(pixels, PaperWidth, PageLeft, PageTop + 400));
	}

	[Fact]
	public async Task GivenABandTurnedAnticlockwiseWhenRenderedThenThePageIsTurnedWithThePaperAndCentredOnIt()
	{
		// Arrange
		using PreviewDocument document = await PreviewDocumentTests.OpenAsync(PreviewTestData.SmallPortrait);

		// Act — the paper as a landscape printer would take it: 841 wide, 595 high
		byte[] pixels = PreviewDocumentTests.RenderGrey(document, RasterRotation.Counterclockwise90);

		// Assert — the page's top is to the left: its top right, red, is at the top left, and its top left, black, below
		int left = (PaperHeight - 400) / 2;
		int top = (PaperWidth - 300) / 2;
		Assert.Equal(QuadrantDocument.Red, PreviewDocumentTests.Grey(pixels, PaperHeight, left, top));
		Assert.Equal(QuadrantDocument.Black, PreviewDocumentTests.Grey(pixels, PaperHeight, left, top + 299));
		Assert.Equal(QuadrantDocument.White, PreviewDocumentTests.Grey(pixels, PaperHeight, left + 399, top));
		Assert.Equal(QuadrantDocument.White, PreviewDocumentTests.Grey(pixels, PaperHeight, left - 1, top));
	}

	[Fact]
	public async Task GivenABandTurnedHalfWayWhenRenderedThenThePageIsUpsideDown()
	{
		// Arrange
		using PreviewDocument document = await PreviewDocumentTests.OpenAsync(PreviewTestData.SmallPortrait);

		// Act
		byte[] pixels = PreviewDocumentTests.RenderGrey(document, RasterRotation.Half);

		// Assert — its bottom right, white, is at the top left, and its top left, black, at the bottom right
		Assert.Equal(QuadrantDocument.Green, PreviewDocumentTests.Grey(pixels, PaperWidth, PageLeft + 299, PageTop));
		Assert.Equal(QuadrantDocument.Black, PreviewDocumentTests.Grey(pixels, PaperWidth, PageLeft + 299, PageTop + 399));
		Assert.Equal(QuadrantDocument.Red, PreviewDocumentTests.Grey(pixels, PaperWidth, PageLeft, PageTop + 399));
	}

	[Fact]
	public async Task GivenALandscapePageWhenRenderedThenItIsUprightOnLandscapePaper()
	{
		// Arrange
		using PreviewDocument document = await PreviewDocumentTests.OpenAsync(PreviewTestData.LandscapeA4);
		PageSize size = document.GetPageSize(0);

		// Act
		PreviewImage image = document.RenderPage(0, 297);

		// Assert — A4 landscape, 297 by 210, with the page's top left, black, at the top left
		Assert.True(size.IsLandscape);
		Assert.Equal((297, 210), (image.Width, image.Height));
		Assert.Equal(new byte[] { 0, 0, 0 }, image.Pixels.Span[..3].ToArray());
	}

	[Fact]
	public async Task GivenAGreyJobWhenRenderedInColourThenTheGreyIsWidenedToEachChannel()
	{
		// Arrange
		PrinterCapabilities monochrome = new PrinterCapabilities { ColorModes = [ColorMode.Monochrome] };
		using PreviewDocument document = await PreviewDocumentTests.OpenAsync(PreviewTestData.SmallPortrait, capabilities: monochrome);
		RasterBand band = RasterBand.Create(PaperWidth, PaperHeight, PageTop, 1, RasterPixelFormat.Bgra32);
		byte[] pixels = new byte[band.ByteCount];

		// Act
		document.RenderBand(0, band, pixels);

		// Assert — the red quadrant in grey, in blue, green and red alike
		int at = (PageLeft + 299) * 4;
		Assert.Equal(RasterPixelFormat.Gray8, document.PixelFormat);
		Assert.Equal(new byte[] { QuadrantDocument.Red, QuadrantDocument.Red, QuadrantDocument.Red, 0xFF }, pixels[at..(at + 4)]);
	}

	[Fact]
	public async Task GivenABlackAndWhiteJobWhenRenderedThenItIsRenderedSharpAndThresholdedAsItPrints()
	{
		// Arrange
		QuadrantRasterizer rasterizer = new QuadrantRasterizer(PreviewTestData.SmallPortrait);
		using PreviewDocument document = await PreviewDocumentTests.OpenAsync(rasterizer, ColorMode.BiLevel);

		// Act
		byte[] pixels = PreviewDocumentTests.RenderGrey(document, RasterRotation.None);

		// Assert — red, darker than half grey, is black; green, lighter, is white
		Assert.Equal(0, PreviewDocumentTests.Grey(pixels, PaperWidth, PageLeft + 299, PageTop));
		Assert.Equal(255, PreviewDocumentTests.Grey(pixels, PaperWidth, PageLeft, PageTop + 399));
		Assert.All(rasterizer.Opened!.RenderOptions, options => Assert.False(options?.SmoothText));
	}

	[Fact]
	public async Task GivenARasteriserThatCantRenderSharpWhenABlackAndWhiteJobIsRenderedThenItIsThresholdedFromTheDefaults()
	{
		// Arrange
		QuadrantRasterizer rasterizer = new QuadrantRasterizer(PreviewTestData.SmallPortrait) { RefusesSharpEdges = true };
		using PreviewDocument document = await PreviewDocumentTests.OpenAsync(rasterizer, ColorMode.BiLevel);

		// Act
		byte[] pixels = PreviewDocumentTests.RenderGrey(document, RasterRotation.None);

		// Assert
		Assert.Equal(0, PreviewDocumentTests.Grey(pixels, PaperWidth, PageLeft + 299, PageTop));
		Assert.Null(Assert.Single(rasterizer.Opened!.RenderOptions));
	}

	[Fact]
	public async Task GivenRenderOptionsWhenAColourJobIsRenderedThenTheyReachTheRasteriser()
	{
		// Arrange
		QuadrantRasterizer rasterizer = new QuadrantRasterizer(PreviewTestData.SmallPortrait);
		using PreviewDocument document = await PreviewDocumentTests.OpenAsync(rasterizer, ColorMode.Color);
		RasterRenderOptions options = new RasterRenderOptions { SmoothImages = false };
		RasterBand band = RasterBand.Create(PaperWidth, PaperHeight, 0, PaperHeight);

		// Act
		document.RenderBand(0, band, new byte[band.ByteCount], options);

		// Assert
		Assert.Same(options, Assert.Single(rasterizer.Opened!.RenderOptions));
	}

	[Fact]
	public async Task GivenAPageRenderedInBandsWhenComparedWithItWholeThenEveryPixelIsTheSame()
	{
		// Arrange
		using PreviewDocument document = await PreviewDocumentTests.OpenAsync(PreviewTestData.SmallPortrait);
		byte[] whole = PreviewDocumentTests.RenderGrey(document, RasterRotation.None);
		byte[] banded = new byte[whole.Length];
		const int rows = 37;

		// Act
		for (int top = 0; top < PaperHeight; top += rows)
		{
			RasterBand band = RasterBand.Create(PaperWidth, PaperHeight, top, Math.Min(rows, PaperHeight - top), RasterPixelFormat.Gray8);
			document.RenderBand(0, band, banded.AsSpan(top * PaperWidth));
		}

		// Assert
		Assert.Equal(whole, banded);
	}

	[Fact]
	public async Task GivenAWidthWhenAPageIsRenderedWholeThenItsHeightFollowsThePapersShape()
	{
		// Arrange
		using PreviewDocument document = await PreviewDocumentTests.OpenAsync(PreviewTestData.PortraitA4);

		// Act
		PreviewImage image = document.RenderPage(0, 200);

		// Assert — 200 × 297 / 210, rounded
		Assert.Equal((200, 283, 800, RasterPixelFormat.Bgra32), (image.Width, image.Height, image.Stride, image.PixelFormat));
		Assert.Equal(800 * 283, image.Pixels.Length);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(5000)]
	public async Task GivenAWidthTooSmallOrTooLargeWhenAPageIsRenderedWholeThenItIsRefused(int width)
	{
		// Arrange
		using PreviewDocument document = await PreviewDocumentTests.OpenAsync(PreviewTestData.PortraitA4);

		// Act
		Exception? exception = Record.Exception(() => document.RenderPage(0, width));

		// Assert
		Assert.IsType<ArgumentOutOfRangeException>(exception);
	}

	[Fact]
	public async Task GivenABandPastThePageWhenRenderedThenItIsRefused()
	{
		// Arrange
		using PreviewDocument document = await PreviewDocumentTests.OpenAsync(PreviewTestData.PortraitA4);
		RasterBand band = RasterBand.Create(100, 100, 90, 20);

		// Act
		Exception? exception = Record.Exception(() => document.RenderBand(0, band, new byte[band.ByteCount]));

		// Assert
		Assert.IsType<ArgumentOutOfRangeException>(exception);
	}

	[Fact]
	public async Task GivenABandSoWideItsRowsOverflowWhenRenderedThenItIsRefused()
	{
		// Arrange — 600 million pixels of four bytes is past int's range, so unchecked it would wrap to below a stride
		// of four bytes
		using PreviewDocument document = await PreviewDocumentTests.OpenAsync(PreviewTestData.PortraitA4);
		RasterBand band = new RasterBand(600_000_000, 1, 0, 1, 4);

		// Act
		Exception? exception = Record.Exception(() => document.RenderBand(0, band, new byte[4]));

		// Assert
		Assert.IsType<ArgumentOutOfRangeException>(exception);
	}

	[Fact]
	public async Task GivenABufferTooSmallWhenRenderedThenItIsRefused()
	{
		// Arrange
		using PreviewDocument document = await PreviewDocumentTests.OpenAsync(PreviewTestData.PortraitA4);
		RasterBand band = RasterBand.Create(100, 100, 0, 10);

		// Act
		Exception? exception = Record.Exception(() => document.RenderBand(0, band, new byte[band.ByteCount - 1]));

		// Assert
		Assert.IsType<ArgumentException>(exception);
	}

	[Theory]
	[InlineData(-1)]
	[InlineData(1)]
	public async Task GivenAPageThatIsntThereWhenAskedForThenItIsRefused(int pageIndex)
	{
		// Arrange
		using PreviewDocument document = await PreviewDocumentTests.OpenAsync(PreviewTestData.PortraitA4);

		// Act
		Exception? exception = Record.Exception(() => document.GetPageSize(pageIndex));

		// Assert
		Assert.IsType<ArgumentOutOfRangeException>(exception);
	}

	[Fact]
	public async Task GivenAPreviewWhenDisposedThenTheDocumentIsClosedAndCantBeUsed()
	{
		// Arrange
		QuadrantRasterizer rasterizer = new QuadrantRasterizer(PreviewTestData.PortraitA4);
		PreviewDocument document = await PreviewDocumentTests.OpenAsync(rasterizer, ColorMode.PrinterDefault);

		// Act
		document.Dispose();
		document.Dispose();

		// Assert
		Assert.True(rasterizer.Opened!.IsDisposed);
		Assert.Throws<ObjectDisposedException>(() => document.RenderPage(0, 10));
	}

	[Theory]
	[InlineData(4960, 210, 600)]
	[InlineData(2480, 210, 300)]
	[InlineData(595, 210, 72)]
	[InlineData(5100, 215.9, 600)]
	public void GivenTheSizeAPaperHasAtAWholeResolutionWhenResolvedThenThatResolutionIsUsed(int pixels, double millimetres, double expected)
	{
		// Arrange (provided by InlineData above)

		// Act
		double dpi = PreviewDocument.ResolveDpi(pixels, millimetres);

		// Assert
		Assert.Equal(expected, dpi);
	}

	[Fact]
	public void GivenAnySizeWhenResolvedThenTheResolutionIsExact()
	{
		// Arrange
		// At 210 mm, 121 dpi gives 1,000 pixels and 122 gives 1,008, so no whole resolution gives 1,003
		const int pixels = 1003;

		// Act
		double dpi = PreviewDocument.ResolveDpi(pixels, 210);

		// Assert
		Assert.Equal(1003 * 25.4 / 210, dpi, 6);
	}

	/// <summary>
	/// Opens a one-page preview of a quadrant page on A4.
	/// </summary>
	/// <param name="page">The page's size.</param>
	/// <param name="capabilities">The printer's capabilities, or <see langword="null"/>.</param>
	/// <returns>The preview.</returns>
	private static Task<PreviewDocument> OpenAsync(PageSize page, PrinterCapabilities? capabilities = null)
	{
		PrintPreview preview = new PrintPreview(new QuadrantRasterizer(page));

		return preview.OpenAsync(PreviewTestData.AnyPdf(), PreviewTestData.OnA4(), capabilities, TestContext.Current.CancellationToken);
	}

	/// <summary>
	/// Opens a preview on A4 through a rasteriser, in a colour mode.
	/// </summary>
	/// <param name="rasterizer">The rasteriser.</param>
	/// <param name="colorMode">The colour mode.</param>
	/// <returns>The preview.</returns>
	private static Task<PreviewDocument> OpenAsync(QuadrantRasterizer rasterizer, ColorMode colorMode)
	{
		PrintPreview preview = new PrintPreview(rasterizer);
		PrintOptions options = PreviewTestData.OnA4() with { ColorMode = colorMode };

		return preview.OpenAsync(PreviewTestData.AnyPdf(), options, null, TestContext.Current.CancellationToken);
	}

	/// <summary>
	/// Renders the first page whole, in grey, at A4's size at 72 dpi, turned or not.
	/// </summary>
	/// <param name="document">The preview.</param>
	/// <param name="rotation">The turn.</param>
	/// <returns>The pixels, a byte each, rows as wide as the turned page.</returns>
	private static byte[] RenderGrey(PreviewDocument document, RasterRotation rotation)
	{
		bool quarter = rotation is RasterRotation.Clockwise90 or RasterRotation.Counterclockwise90;
		int width = quarter ? PaperHeight : PaperWidth;
		int height = quarter ? PaperWidth : PaperHeight;
		RasterBand band = RasterBand.Create(width, height, 0, height, RasterPixelFormat.Gray8) with { Rotation = rotation };
		byte[] pixels = new byte[band.ByteCount];
		document.RenderBand(0, band, pixels);

		return pixels;
	}

	/// <summary>
	/// Reads a grey pixel.
	/// </summary>
	/// <param name="pixels">The pixels.</param>
	/// <param name="width">The row width.</param>
	/// <param name="x">The column.</param>
	/// <param name="y">The row.</param>
	/// <returns>The grey.</returns>
	private static int Grey(byte[] pixels, int width, int x, int y)
	{
		return pixels[(y * width) + x];
	}
}
