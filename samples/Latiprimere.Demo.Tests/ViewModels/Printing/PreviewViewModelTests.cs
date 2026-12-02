using System.Text;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.ViewModels.Printing;
using Latiprimere.Rendering;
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

		// Assert
		(int page, RasterBand band, _) = Assert.Single(rasterizer.Rendered);

		Assert.Equal(0, page);
		Assert.Equal(PreviewViewModel.RenderWidth, band.PageWidth);
		Assert.Equal(RasterPixelFormat.Bgra32, band.PixelFormat);
		Assert.Equal(2, preview.PageCount);
		Assert.Equal("Page 1 of 2", preview.PageText);
		Assert.Equal(PreviewViewModel.RenderWidth * band.PageHeight * 4, preview.Picture!.Pixels!.Length);
	}

	[Fact]
	public async Task GivenMonochromeWhenAPdfIsShownThenItIsRenderedInGrey()
	{
		// Arrange
		FakeRasterizer rasterizer = new FakeRasterizer();
		using PreviewViewModel preview = new PreviewViewModel(() => rasterizer);

		// Act
		await preview.ShowAsync(PreviewViewModelTests.Pdf(ColorMode.Monochrome), TestContext.Current.CancellationToken);

		// Assert: rendered as Gray8, drawn as grey pixels
		Assert.Equal(RasterPixelFormat.Gray8, rasterizer.Rendered[0].Band.PixelFormat);
		Assert.Equal(FakeRasterizer.Grey, preview.Picture!.Pixels![0]);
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
		Assert.Equal(255, preview.Picture!.Pixels![0]);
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
	}

	[Fact]
	public async Task GivenNoPdfiumWhenAPdfIsShownThenSaysItIsNeeded()
	{
		// Arrange
		using PreviewViewModel preview = new PreviewViewModel(() => null);

		// Act
		await preview.ShowAsync(PreviewViewModelTests.Pdf(ColorMode.Color), TestContext.Current.CancellationToken);

		// Assert
		Assert.Contains("PDFium", preview.Message, StringComparison.Ordinal);
		Assert.NotNull(preview.Picture);
		Assert.Null(preview.Picture.Pixels);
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
	public async Task GivenLandscapeWhenAPdfIsShownThenThePaperLiesLandscape()
	{
		// Arrange
		using PreviewViewModel preview = new PreviewViewModel(() => new FakeRasterizer());

		// Act
		await preview.ShowAsync(PreviewViewModelTests.Pdf(ColorMode.Color) with { Orientation = PageOrientation.Landscape }, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(297, preview.Picture!.PaperWidth, 1);
		Assert.Equal(210, preview.Picture.PaperHeight, 1);
	}

	[Theory]
	[InlineData(ScalingMode.PrinterDefault, 96 * 0.2646, 0)]
	[InlineData(ScalingMode.Fit, 0, 5)]
	public async Task GivenAnImageWhenShownThenItIsPlacedAsTheScalingSays(ScalingMode scaling, double expectedWidth, double expectedLeft)
	{
		// Arrange — a 96-pixel square PNG: at its own size an inch wide, else fitted inside the 5 mm margin
		using PreviewViewModel preview = new PreviewViewModel(() => null);
		byte[] png = PreviewViewModelTests.PngHeader(96, 96);
		PreviewRequest request = new PreviewRequest
		{
			Kind = ContentKind.Png,
			Open = () => new MemoryStream(png),
			Paper = MediaSize.A4,
			Scaling = scaling,
		};

		// Act
		await preview.ShowAsync(request, TestContext.Current.CancellationToken);

		// Assert
		PreviewPicture picture = preview.Picture!;

		if (scaling == ScalingMode.Fit)
		{
			Assert.Equal(expectedLeft, picture.ContentX, 1);
			Assert.Equal(200, picture.ContentWidth, 1);
		}
		else
		{
			Assert.Equal(expectedWidth, picture.ContentWidth, 1);
		}

		Assert.Equal(png, picture.Image);
		Assert.NotNull(preview.Note);
	}

	[Fact]
	public async Task GivenTextWhenShownThenItIsLaidOutInPages()
	{
		// Arrange
		using PreviewViewModel preview = new PreviewViewModel(() => null);
		PreviewRequest request = new PreviewRequest
		{
			Kind = ContentKind.Text,
			Text = "First page\fSecond page",
			Paper = MediaSize.A4,
		};

		// Act
		await preview.ShowAsync(request, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(2, preview.PageCount);
		Assert.Equal(["First page"], preview.Picture!.Lines);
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

	private static byte[] PngHeader(int width, int height)
	{
		byte[] png = new byte[24];

		new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(png, 0);
		System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(16), width);
		System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(20), height);

		return png;
	}
}
