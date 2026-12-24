using System.Text;
using Latiprimere.Preview.Tests.Fakes;
using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;
using Latiprimere.Testing.Fakes;
using Latiprimere.Testing.Fixtures;
using Xunit;

namespace Latiprimere.Preview.Tests;

/// <summary>
/// Opening a preview: the paper, the pages, the page ranges, the colour and the margins (ADR 0074, D3 and D4).
/// </summary>
public sealed class PrintPreviewTests
{
	[Fact]
	public void GivenNoRasterizerWhenMadeThenItIsRefused()
	{
		// Arrange
		IPdfRasterizer? rasterizer = null;

		// Act
		Exception? exception = Record.Exception(() => new PrintPreview(rasterizer!));

		// Assert
		Assert.IsType<ArgumentNullException>(exception);
	}

	[Fact]
	public async Task GivenNoPaperAndNoCapabilitiesWhenOpenedThenItIsRefused()
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new QuadrantRasterizer(PreviewTestData.PortraitA4));

		// Act
		Exception? exception = await Record.ExceptionAsync(() => preview.OpenAsync(PreviewTestData.AnyPdf(), PrintOptions.Default, null, TestContext.Current.CancellationToken));

		// Assert
		ArgumentException refusal = Assert.IsType<ArgumentException>(exception);
		Assert.Contains("PrintOptions.MediaSize", refusal.Message, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenCapabilitiesWithADefaultPaperWhenOpenedWithoutOneThenTheDefaultIsUsed()
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new QuadrantRasterizer(PreviewTestData.PortraitA4));
		PrinterCapabilities capabilities = new PrinterCapabilities { DefaultMediaSize = PreviewTestData.Letter };

		// Act
		using PreviewDocument document = await preview.OpenAsync(PreviewTestData.AnyPdf(), PrintOptions.Default, capabilities, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PreviewTestData.Letter, document.Paper);
		Assert.Equal(612, document.GetPageSize(0).WidthPoints, 1);
		Assert.Equal(792, document.GetPageSize(0).HeightPoints, 1);
	}

	[Fact]
	public async Task GivenAPaperInTheOptionsWhenOpenedThenItWinsOverThePrintersDefault()
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new QuadrantRasterizer(PreviewTestData.PortraitA4));
		PrinterCapabilities capabilities = new PrinterCapabilities { DefaultMediaSize = PreviewTestData.Letter };

		// Act
		using PreviewDocument document = await preview.OpenAsync(PreviewTestData.AnyPdf(), PreviewTestData.OnA4(), capabilities, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PreviewTestData.A4, document.Paper);
	}

	[Fact]
	public async Task GivenRawDataWhenOpenedThenItIsRefusedAsThePrintersOwnLanguage()
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new QuadrantRasterizer(PreviewTestData.PortraitA4));
		PrintContent content = PrintContent.FromRaw(new MemoryStream("^XA^XZ"u8.ToArray()));

		// Act
		Exception? exception = await Record.ExceptionAsync(() => preview.OpenAsync(content, PreviewTestData.OnA4(), null, TestContext.Current.CancellationToken));

		// Assert
		NotSupportedException refusal = Assert.IsType<NotSupportedException>(exception);
		Assert.Contains("ZPL", refusal.Message, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenAPdfWhenOpenedThenEveryPageIsThePaperAndPrinted()
	{
		// Arrange
		QuadrantRasterizer rasterizer = new QuadrantRasterizer(PreviewTestData.PortraitA4, PreviewTestData.SmallPortrait, PreviewTestData.PortraitA4);
		PrintPreview preview = new PrintPreview(rasterizer);

		// Act
		using PreviewDocument document = await preview.OpenAsync(PreviewTestData.AnyPdf(), PreviewTestData.OnA4(), null, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(3, document.PageCount);

		for (int page = 0; page < 3; page++)
		{
			Assert.Equal(595.28, document.GetPageSize(page).WidthPoints, 1);
			Assert.Equal(841.89, document.GetPageSize(page).HeightPoints, 1);
			Assert.True(document.IsPrinted(page));
		}
	}

	[Fact]
	public async Task GivenAPdfOfMoreThanTheMostPagesWhenOpenedThenItIsRefusedAndClosed()
	{
		// Arrange
		QuadrantRasterizer rasterizer = new QuadrantRasterizer([.. Enumerable.Repeat(PreviewTestData.PortraitA4, 10_001)]);
		PrintPreview preview = new PrintPreview(rasterizer);

		// Act
		Func<Task> open = () => preview.OpenAsync(PreviewTestData.AnyPdf(), PreviewTestData.OnA4(), null, TestContext.Current.CancellationToken);

		// Assert
		PrintException exception = await Assert.ThrowsAsync<PrintException>(open);
		Assert.Contains("10001", exception.Message.Replace(",", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
		Assert.True(rasterizer.Opened!.IsDisposed);
		Assert.Equal(0, rasterizer.Opened.PageSizeReads);
	}

	[Fact]
	public async Task GivenATokenCancelledWhileThePagesAreReadWhenOpenedThenItStopsAndCloses()
	{
		// Arrange — cancelled as the first page is read, of a thousand
		using CancellationTokenSource cancellation = new CancellationTokenSource();
		QuadrantRasterizer rasterizer = new QuadrantRasterizer([.. Enumerable.Repeat(PreviewTestData.PortraitA4, 1_000)])
		{
			PageSizeRead = _ => cancellation.Cancel(),
		};
		PrintPreview preview = new PrintPreview(rasterizer);

		// Act
		Func<Task> open = () => preview.OpenAsync(PreviewTestData.AnyPdf(), PreviewTestData.OnA4(), null, cancellation.Token);

		// Assert
		await Assert.ThrowsAnyAsync<OperationCanceledException>(open);
		Assert.True(rasterizer.Opened!.IsDisposed);
		Assert.True(rasterizer.Opened.PageSizeReads < 1_000, $"{rasterizer.Opened.PageSizeReads} pages were read");
	}

	[Theory]
	[InlineData(PageOrientation.PrinterDefault, true)]
	[InlineData(PageOrientation.Portrait, false)]
	[InlineData(PageOrientation.Landscape, true)]
	[InlineData(PageOrientation.ReverseLandscape, true)]
	[InlineData(PageOrientation.ReversePortrait, false)]
	public async Task GivenALandscapePageWhenOpenedThenThePaperIsShownTheWayThePageIsUpright(PageOrientation orientation, bool isLandscape)
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new QuadrantRasterizer(PreviewTestData.LandscapeA4));

		// Act
		using PreviewDocument document = await preview.OpenAsync(PreviewTestData.AnyPdf(), PreviewTestData.OnA4(orientation), null, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(isLandscape, document.GetPageSize(0).IsLandscape);
	}

	[Fact]
	public async Task GivenPageRangesWhenOpenedThenEveryPageIsThereAndOnlyThoseInTheRangesPrint()
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new QuadrantRasterizer(PreviewTestData.PortraitA4, PreviewTestData.PortraitA4, PreviewTestData.PortraitA4));
		PrintOptions options = PreviewTestData.OnA4() with { PageRanges = [new PageRange(2, 3)] };

		// Act
		using PreviewDocument document = await preview.OpenAsync(PreviewTestData.AnyPdf(), options, null, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(3, document.PageCount);
		Assert.Equal([false, true, true], [document.IsPrinted(0), document.IsPrinted(1), document.IsPrinted(2)]);
	}

	[Fact]
	public async Task GivenPagesPerSheetWithPageRangesWhenOpenedThenTheSheetsOfThePagesChosenAreShown()
	{
		// Arrange — five pages, the last four chosen, two on each sheet
		QuadrantRasterizer rasterizer = new QuadrantRasterizer(PreviewTestData.PortraitA4, PreviewTestData.PortraitA4, PreviewTestData.PortraitA4, PreviewTestData.PortraitA4, PreviewTestData.PortraitA4);
		PrintPreview preview = new PrintPreview(rasterizer);
		PrintOptions options = PreviewTestData.OnA4() with { PageRanges = [new PageRange(2, 5)], PagesPerSheet = 2 };

		// Act
		PreviewDocument document = await preview.OpenAsync(PreviewTestData.AnyPdf(), options, null, TestContext.Current.CancellationToken);

		// Assert — portrait sheets of A4, every one printed; the PDF is closed with the preview (ADR 0083)
		Assert.Equal(2, document.PageCount);
		Assert.Equal([true, true], [document.IsPrinted(0), document.IsPrinted(1)]);
		Assert.False(document.GetPageSize(0).IsLandscape);
		Assert.False(rasterizer.Opened?.IsDisposed);
		document.Dispose();
		Assert.True(rasterizer.Opened?.IsDisposed);
	}

	[Fact]
	public async Task GivenABookletWhenOpenedThenItsSidesAreShownOnThePaperAsItIsFed()
	{
		// Arrange — five pages, padded to eight: two sheets, four sides of portrait A4
		QuadrantRasterizer rasterizer = new QuadrantRasterizer(PreviewTestData.PortraitA4, PreviewTestData.PortraitA4, PreviewTestData.PortraitA4, PreviewTestData.PortraitA4, PreviewTestData.PortraitA4);
		PrintPreview preview = new PrintPreview(rasterizer);
		PrintOptions options = PreviewTestData.OnA4() with { Booklet = true };

		// Act
		using PreviewDocument document = await preview.OpenAsync(PreviewTestData.AnyPdf(), options, null, TestContext.Current.CancellationToken);
		PreviewImage first = document.RenderPage(0, 210);

		// Assert (ADR 0084)
		Assert.Equal(4, document.PageCount);
		Assert.All(Enumerable.Range(0, 4), side => Assert.True(document.IsPrinted(side)));
		Assert.False(document.GetPageSize(0).IsLandscape);
		Assert.NotNull(first);
	}

	[Fact]
	public async Task GivenABookletWithTwoPagesPerSheetWhenOpenedThenItFailsAsPrintingDoes()
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new QuadrantRasterizer(PreviewTestData.PortraitA4));
		PrintOptions options = PreviewTestData.OnA4() with { Booklet = true, PagesPerSheet = 2 };

		// Act
		Func<Task> open = () => preview.OpenAsync(PreviewTestData.AnyPdf(), options, null, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<ArgumentException>(open);
	}

	[Fact]
	public async Task GivenPageRangesSelectingNoPageWhenOpenedThenItFailsAsPrintingDoesAndTheDocumentIsClosed()
	{
		// Arrange
		QuadrantRasterizer rasterizer = new QuadrantRasterizer(PreviewTestData.PortraitA4);
		PrintPreview preview = new PrintPreview(rasterizer);
		PrintOptions options = PreviewTestData.OnA4() with { PageRanges = [new PageRange(5, 6)] };

		// Act
		Exception? exception = await Record.ExceptionAsync(() => preview.OpenAsync(PreviewTestData.AnyPdf(), options, null, TestContext.Current.CancellationToken));

		// Assert
		Assert.IsType<ArgumentException>(exception);
		Assert.True(rasterizer.Opened?.IsDisposed);
	}

	[Fact]
	public async Task GivenAPasswordProtectedPdfWhenOpenedThenItsPasswordIsUsed()
	{
		// Arrange
		QuadrantRasterizer rasterizer = new QuadrantRasterizer(PreviewTestData.PortraitA4);
		PrintPreview preview = new PrintPreview(rasterizer);
		PrintContent content = PrintContent.FromPdf(new MemoryStream("%PDF-1.7"u8.ToArray()), "secret");

		// Act
		using PreviewDocument document = await preview.OpenAsync(content, PreviewTestData.OnA4(), null, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("secret", rasterizer.OpenOptions?.Password);
	}

	[Theory]
	[InlineData(ColorMode.PrinterDefault, null, new ColorMode[0], RasterPixelFormat.Bgra32)]
	[InlineData(ColorMode.PrinterDefault, ColorMode.Monochrome, new[] { ColorMode.Color, ColorMode.Monochrome }, RasterPixelFormat.Gray8)]
	[InlineData(ColorMode.PrinterDefault, null, new[] { ColorMode.Monochrome }, RasterPixelFormat.Gray8)]
	[InlineData(ColorMode.PrinterDefault, null, new[] { ColorMode.BiLevel }, RasterPixelFormat.Gray8)]
	[InlineData(ColorMode.PrinterDefault, null, new[] { ColorMode.Color, ColorMode.Monochrome }, RasterPixelFormat.Bgra32)]
	[InlineData(ColorMode.Monochrome, null, new[] { ColorMode.Color }, RasterPixelFormat.Gray8)]
	[InlineData(ColorMode.BiLevel, null, new ColorMode[0], RasterPixelFormat.Gray8)]
	[InlineData(ColorMode.Color, ColorMode.Monochrome, new[] { ColorMode.Monochrome }, RasterPixelFormat.Bgra32)]
	[InlineData(ColorMode.Auto, null, new ColorMode[0], RasterPixelFormat.Bgra32)]
	public async Task GivenAColourModeWhenOpenedThenThePreviewIsInTheFormatTheJobPrintsIn(ColorMode requested, ColorMode? printerDefault, ColorMode[] modes, RasterPixelFormat expected)
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new QuadrantRasterizer(PreviewTestData.PortraitA4));
		PrinterCapabilities capabilities = new PrinterCapabilities { DefaultColorMode = printerDefault, ColorModes = modes };
		PrintOptions options = PreviewTestData.OnA4() with { ColorMode = requested };

		// Act
		using PreviewDocument document = await preview.OpenAsync(PreviewTestData.AnyPdf(), options, capabilities, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(expected, document.PixelFormat);
	}

	[Fact]
	public async Task GivenThePrintersMarginsWhenOpenedThenTheyAreGivenForThePaper()
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new QuadrantRasterizer(PreviewTestData.PortraitA4));

		// Act
		using PreviewDocument document = await preview.OpenAsync(PreviewTestData.AnyPdf(), PreviewTestData.OnA4(), PreviewTestData.WithA4Margins(), TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PreviewTestData.A4Margins, document.GetPrinterMargins(0));
	}

	[Theory]
	[InlineData(PageOrientation.Landscape, 4, 1, 2, 3)]
	[InlineData(PageOrientation.ReverseLandscape, 2, 3, 4, 1)]
	[InlineData(PageOrientation.ReversePortrait, 3, 4, 1, 2)]
	public async Task GivenAPageTurnedOnThePaperWhenOpenedThenTheMarginsTurnWithIt(PageOrientation orientation, double top, double right, double bottom, double left)
	{
		// Arrange — the paper's margins are top 1, right 2, bottom 3 and left 4
		PrintPreview preview = new PrintPreview(new QuadrantRasterizer(PreviewTestData.PortraitA4));

		// Act
		using PreviewDocument document = await preview.OpenAsync(PreviewTestData.AnyPdf(), PreviewTestData.OnA4(orientation), PreviewTestData.WithA4Margins(), TestContext.Current.CancellationToken);

		// Assert
		PageMargins? margins = document.GetPrinterMargins(0);
		Assert.Equal((top, right, bottom, left), (margins?.TopMillimeters, margins?.RightMillimeters, margins?.BottomMillimeters, margins?.LeftMillimeters));
	}

	[Fact]
	public async Task GivenABorderlessJobWhenOpenedThenThereAreNoMargins()
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new QuadrantRasterizer(PreviewTestData.PortraitA4));
		PrintOptions options = PreviewTestData.OnA4() with { Borderless = true };

		// Act
		using PreviewDocument document = await preview.OpenAsync(PreviewTestData.AnyPdf(), options, PreviewTestData.WithA4Margins(), TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PageMargins.None, document.GetPrinterMargins(0));
	}

	[Fact]
	public async Task GivenNoMarginsForThePaperWhenOpenedThenTheyAreNotKnown()
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new QuadrantRasterizer(PreviewTestData.PortraitA4));
		PrintOptions options = new PrintOptions { MediaSize = PreviewTestData.Letter };

		// Act
		using PreviewDocument document = await preview.OpenAsync(PreviewTestData.AnyPdf(), options, PreviewTestData.WithA4Margins(), TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(document.GetPrinterMargins(0));
	}

	[Fact]
	public async Task GivenAPrinterWhenOpenedThenItsCapabilitiesGiveThePaperAndMargins()
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new QuadrantRasterizer(PreviewTestData.PortraitA4));
		CapabilitiesPrinter printer = new CapabilitiesPrinter { Capabilities = PreviewTestData.WithA4Margins() };

		// Act
		using PreviewDocument document = await preview.OpenAsync(PreviewTestData.AnyPdf(), printer, PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(1, printer.CapabilityReads);
		Assert.Equal(PreviewTestData.A4, document.Paper);
		Assert.Equal(PreviewTestData.A4Margins, document.GetPrinterMargins(0));
	}

	[Fact]
	public async Task GivenTextWhenOpenedThenItIsLaidOutAsPrintingLaysItOut()
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new PdfiumRasterizer());
		using FileStream file = TestDocuments.Open(TestDocuments.TwoPagesText);
		PrintContent content = PrintContent.FromText(file, Encoding.UTF8);

		// Act
		using PreviewDocument document = await preview.OpenAsync(content, PreviewTestData.OnA4(), null, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(2, document.PageCount);
		Assert.Equal(595.28, document.GetPageSize(1).WidthPoints, 1);
		Assert.Equal(841.89, document.GetPageSize(1).HeightPoints, 1);
		Assert.Contains(document.RenderPage(0, 200).Pixels.ToArray(), value => value < 250);
	}

	[Fact]
	public async Task GivenTextWithACharacterCourierCantShowWhenOpenedThenItFailsAsPrintingDoes()
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new PdfiumRasterizer());
		PrintContent content = PrintContent.FromText("漢字");

		// Act
		Exception? exception = await Record.ExceptionAsync(() => preview.OpenAsync(content, PreviewTestData.OnA4(), null, TestContext.Current.CancellationToken));

		// Assert
		Assert.IsAssignableFrom<NotSupportedException>(exception);
	}

	[Theory]
	[InlineData(TestDocuments.PhotoJpeg)]
	[InlineData(TestDocuments.PhotoPng)]
	public async Task GivenAnImageWhenOpenedThenItIsOnePageOnThePaper(string fileName)
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new PdfiumRasterizer());
		using FileStream file = TestDocuments.Open(fileName);
		PrintContent content = fileName.EndsWith(".png", StringComparison.Ordinal) ? PrintContent.FromPng(file) : PrintContent.FromJpeg(file);

		// Act
		using PreviewDocument document = await preview.OpenAsync(content, PreviewTestData.OnA4(PageOrientation.Portrait), null, TestContext.Current.CancellationToken);

		// Assert
		PageSize page = Assert.Single(Enumerable.Range(0, document.PageCount).Select(document.GetPageSize));
		Assert.Equal(595.28, page.WidthPoints, 1);
		Assert.Equal(841.89, page.HeightPoints, 1);
	}

	[Fact]
	public async Task GivenAPdfThatIsntOneWhenOpenedThenItFailsAsPrintingDoes()
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new PdfiumRasterizer());
		PrintContent content = PrintContent.FromPdf(new MemoryStream("not a PDF"u8.ToArray()));

		// Act
		Exception? exception = await Record.ExceptionAsync(() => preview.OpenAsync(content, PreviewTestData.OnA4(), null, TestContext.Current.CancellationToken));

		// Assert
		Assert.IsType<PrintException>(exception);
	}

	[Fact]
	public async Task GivenAListenerWhenAPreviewIsOpenedThenASpanRecordsItsFormatAndPages()
	{
		// Arrange
		using TelemetryRecorder telemetry = new TelemetryRecorder();
		PrintPreview preview = new PrintPreview(new QuadrantRasterizer(PreviewTestData.PortraitA4, PreviewTestData.PortraitA4));
		using System.Diagnostics.Activity parent = TelemetryRecorder.StartCatalogSpan("test");

		// Act
		using PreviewDocument document = await preview.OpenAsync(PreviewTestData.AnyPdf(), PreviewTestData.OnA4(), null, TestContext.Current.CancellationToken);

		// Assert — this test's span, as others may open previews at the same time
		System.Diagnostics.Activity span = Assert.Single(telemetry.FindSpans(PreviewTelemetry.OpenSpan, PreviewTelemetry.DocumentFormatTag, "pdf"), found => found.ParentId == parent.Id);
		Assert.Equal(2, span.GetTagItem(PreviewTelemetry.PageCountTag));
	}

	[Fact]
	public async Task GivenAListenerWhenAPreviewFailsThenTheSpanRecordsTheErrorsType()
	{
		// Arrange
		using TelemetryRecorder telemetry = new TelemetryRecorder();
		PrintPreview preview = new PrintPreview(new QuadrantRasterizer(PreviewTestData.PortraitA4));
		PrintContent content = PrintContent.FromRaw(new MemoryStream([1, 2, 3]));
		using System.Diagnostics.Activity parent = TelemetryRecorder.StartCatalogSpan("test");

		// Act
		_ = await Record.ExceptionAsync(() => preview.OpenAsync(content, PreviewTestData.OnA4(), null, TestContext.Current.CancellationToken));

		// Assert — this test's span, as others may open previews at the same time
		System.Diagnostics.Activity span = Assert.Single(telemetry.FindSpans(PreviewTelemetry.OpenSpan, PreviewTelemetry.DocumentFormatTag, "raw"), found => found.ParentId == parent.Id);
		Assert.Equal(System.Diagnostics.ActivityStatusCode.Error, span.Status);
		Assert.Equal(typeof(NotSupportedException).FullName, span.GetTagItem(PreviewTelemetry.ErrorTypeTag));
	}
}
