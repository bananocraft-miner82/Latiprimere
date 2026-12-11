using System.Text;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.ViewModels.Printing;
using Latiprimere.Preview;
using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Printing;

public sealed class PreviewViewModelTests
{
	[Fact]
	public async Task GivenAPdfWhenShownThenRendersItsFirstPageWithLatiprimeresRasteriser()
	{
		// Arrange
		FakeRasterizer rasterizer = new FakeRasterizer();
		using PreviewViewModel preview = new PreviewViewModel(() => rasterizer);

		// Act
		await preview.ShowAsync(PreviewViewModelTests.Pdf(ColorMode.Color), TestContext.Current.CancellationToken);

		// Assert: the page's content rendered, and the whole page drawn 32-bit
		PreviewPicture picture = preview.Picture!;

		Assert.All(rasterizer.Rendered, rendered => Assert.Equal(0, rendered.Page));
		Assert.NotEmpty(rasterizer.Rendered);
		Assert.Equal(2, preview.PageCount);
		Assert.Equal("Page 1 of 2", preview.PageText);
		Assert.Equal(PreviewViewModel.RenderWidth, picture.PixelWidth);
		Assert.Equal(picture.PixelWidth * picture.PixelHeight * 4, picture.Pixels!.Length);
		Assert.Null(preview.Note);
	}

	[Fact]
	public async Task GivenMonochromeWhenAPdfIsShownThenItIsRenderedInGreyAndDrawnGrey()
	{
		// Arrange
		FakeRasterizer rasterizer = new FakeRasterizer();
		using PreviewViewModel preview = new PreviewViewModel(() => rasterizer);

		// Act
		await preview.ShowAsync(PreviewViewModelTests.Pdf(ColorMode.Monochrome), TestContext.Current.CancellationToken);

		// Assert: rendered as Gray8, each pixel widened to blue, green and red alike
		byte[] pixels = preview.Picture!.Pixels!;

		Assert.All(rasterizer.Rendered, rendered => Assert.Equal(RasterPixelFormat.Gray8, rendered.Band.PixelFormat));
		Assert.True(PreviewViewModelTests.IsGrey(pixels));
		Assert.Contains(FakeRasterizer.Grey, pixels);
	}

	[Fact]
	public async Task GivenBlackAndWhiteOnlyWhenAPdfIsShownThenItIsRenderedWithoutSmoothingAndThresholded()
	{
		// Arrange
		FakeRasterizer rasterizer = new FakeRasterizer();
		using PreviewViewModel preview = new PreviewViewModel(() => rasterizer);

		// Act
		await preview.ShowAsync(PreviewViewModelTests.Pdf(ColorMode.BiLevel), TestContext.Current.CancellationToken);

		// Assert
		RasterRenderOptions options = rasterizer.Rendered[0].Options!;

		Assert.False(options.SmoothText);
		Assert.False(options.SmoothLines);
		Assert.False(options.SmoothImages);
		Assert.All(preview.Picture!.Pixels!, value => Assert.True(value is 0 or 255));
	}

	[Fact]
	public async Task GivenAPasswordWhenAPdfIsShownThenItIsOpenedWithIt()
	{
		// Arrange
		FakeRasterizer rasterizer = new FakeRasterizer();
		using PreviewViewModel preview = new PreviewViewModel(() => rasterizer);

		// Act
		await preview.ShowAsync(PreviewViewModelTests.Pdf(ColorMode.Color) with { Password = "1234" }, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("1234", Assert.Single(rasterizer.Opened)!.Password);
	}

	[Fact]
	public async Task GivenAWrongPasswordWhenAPdfIsShownThenSaysWhy()
	{
		// Arrange
		FakeRasterizer rasterizer = new FakeRasterizer { OpenFailure = new PrintException("The PDF's password is wrong.") };
		using PreviewViewModel preview = new PreviewViewModel(() => rasterizer);

		// Act
		await preview.ShowAsync(PreviewViewModelTests.Pdf(ColorMode.Color), TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("The PDF's password is wrong.", preview.Message);
		Assert.Empty(rasterizer.Rendered);
		Assert.Null(preview.Picture);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenNoPdfiumWhenADocumentIsShownThenSaysItIsNeeded(bool isText)
	{
		// Arrange: text is laid out as a PDF, as it prints, so it needs the renderer too
		using PreviewViewModel preview = new PreviewViewModel(() => null);
		PreviewRequest request = PreviewViewModelTests.Pdf(ColorMode.Color) with { Kind = isText ? ContentKind.Text : ContentKind.Pdf, Text = "Hello" };

		// Act
		await preview.ShowAsync(request, TestContext.Current.CancellationToken);

		// Assert
		Assert.Contains("PDFium", preview.Message, StringComparison.Ordinal);
		Assert.Null(preview.Picture);
		Assert.Equal(0, preview.PageCount);
	}

	[Fact]
	public async Task GivenPageRangesWhenAPageOutsideThemIsShownThenItIsDimmed()
	{
		// Arrange
		FakeRasterizer rasterizer = new FakeRasterizer();
		using PreviewViewModel preview = new PreviewViewModel(() => rasterizer);

		await preview.ShowAsync(PreviewViewModelTests.Pdf(ColorMode.Color) with { PageRanges = [new PageRange(2, 2)] }, TestContext.Current.CancellationToken);

		bool firstDimmed = preview.Picture!.Dimmed;

		// Act
		await preview.NextPageCommand.ExecuteAsync(null);

		// Assert
		Assert.True(firstDimmed);
		Assert.False(preview.Picture!.Dimmed);
		Assert.Equal(1, rasterizer.Rendered[^1].Page);
		Assert.False(preview.NextPageCommand.CanExecute(null));
	}

	[Fact]
	public async Task GivenLandscapeWhenAPdfIsShownThenThePaperIsShownLandscape()
	{
		// Arrange
		using PreviewViewModel preview = new PreviewViewModel(() => new FakeRasterizer());

		// Act
		await preview.ShowAsync(PreviewViewModelTests.Pdf(ColorMode.Color) with { Orientation = PageOrientation.Landscape }, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(297, preview.Picture!.PaperWidth, 1);
		Assert.Equal(210, preview.Picture.PaperHeight, 1);
	}

	[Fact]
	public async Task GivenThePrintersMarginsWhenAPdfIsShownThenTheyAreShownTurnedWithThePage()
	{
		// Arrange: top 1, right 2, bottom 3 and left 4 mm on portrait A4
		PrinterCapabilities capabilities = new PrinterCapabilities
		{
			PrintableAreas = [new PrintableArea { Size = MediaSize.A4, Margins = new PageMargins { TopMillimeters = 1, RightMillimeters = 2, BottomMillimeters = 3, LeftMillimeters = 4 } }]
		};

		using PreviewViewModel preview = new PreviewViewModel(() => new FakeRasterizer());
		PreviewRequest request = PreviewViewModelTests.Pdf(ColorMode.Color) with { Capabilities = capabilities, Orientation = PageOrientation.Landscape };

		// Act
		await preview.ShowAsync(request, TestContext.Current.CancellationToken);

		// Assert: a landscape page lies a quarter turn anticlockwise on the paper, so read upright, the paper's left
		// edge is at the top
		PageMargins margins = preview.Picture!.Margins!;

		Assert.Equal(4, margins.TopMillimeters);
		Assert.Equal(1, margins.RightMillimeters);
		Assert.Equal(2, margins.BottomMillimeters);
		Assert.Equal(3, margins.LeftMillimeters);
	}

	[Fact]
	public async Task GivenAnImageWhenShownThenItIsLaidOutAsItPrints()
	{
		// Arrange: a PNG made by a preview of text, so it is one, laid out with Latiprimere's own PDFium
		PdfiumRasterizer pdfium = new PdfiumRasterizer();
		byte[] png = await PreviewViewModelTests.MakePngAsync(pdfium);
		using PreviewViewModel preview = new PreviewViewModel(() => pdfium);
		PreviewRequest request = new PreviewRequest { Kind = ContentKind.Png, Open = () => new MemoryStream(png), Paper = MediaSize.A4 };

		// Act
		await preview.ShowAsync(request, TestContext.Current.CancellationToken);

		// Assert: one page, upright on A4, with ink on it, and nothing said about its being close
		PreviewPicture picture = preview.Picture!;

		Assert.Null(preview.Message);
		Assert.Null(preview.Note);
		Assert.Equal(1, preview.PageCount);
		Assert.Equal(210, picture.PaperWidth, 1);
		Assert.Contains(picture.Pixels!, value => value < 128);
	}

	[Fact]
	public async Task GivenTextWhenShownThenItIsLaidOutInPagesAsItPrints()
	{
		// Arrange
		using PreviewViewModel preview = new PreviewViewModel(() => new PdfiumRasterizer());

		PreviewRequest request = new PreviewRequest
		{
			Kind = ContentKind.Text,
			Text = "First page\fSecond page",
			Paper = MediaSize.A4,
		};

		// Act
		await preview.ShowAsync(request, TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(preview.Message);
		Assert.Equal(2, preview.PageCount);
		Assert.Contains(preview.Picture!.Pixels!, value => value < 128);
	}

	[Fact]
	public async Task GivenRawDataWhenShownThenItIsTextWithItsControlBytesInAngleBrackets()
	{
		// Arrange
		using PreviewViewModel preview = new PreviewViewModel(() => null);
		byte[] raw = Encoding.ASCII.GetBytes("\u001B@Hello\r\n");
		PreviewRequest request = new PreviewRequest { Kind = ContentKind.Raw, Open = () => new MemoryStream(raw) };

		// Act
		await preview.ShowAsync(request, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("<1B>@Hello\n", preview.RawText);
		Assert.NotNull(preview.Note);
	}

	private static PreviewRequest Pdf(ColorMode colorMode)
	{
		return new PreviewRequest
		{
			Kind = ContentKind.Pdf,
			Open = () => new MemoryStream(Encoding.ASCII.GetBytes("%PDF-1.7")),
			Paper = MediaSize.A4,
			ColorMode = colorMode,
		};
	}

	private static bool IsGrey(byte[] bgra)
	{
		for (int pixel = 0; pixel < bgra.Length; pixel += 4)
		{
			if (bgra[pixel] != bgra[pixel + 1] || bgra[pixel] != bgra[pixel + 2] || bgra[pixel + 3] != 255)
			{
				return false;
			}
		}

		return true;
	}

	private static async Task<byte[]> MakePngAsync(PdfiumRasterizer pdfium)
	{
		PrintOptions options = new PrintOptions { MediaSize = MediaSize.A6 };
		using PreviewDocument document = await new PrintPreview(pdfium).OpenAsync(PrintContent.FromText("Latiprimere\nLatiprimere"), options, null, TestContext.Current.CancellationToken);

		return document.RenderPage(0, 300).ToPng();
	}
}
