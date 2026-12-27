using Latiprimere.Documents.Commands;
using Latiprimere.Documents.Elements;
using Latiprimere.Ipp.Tests.Documents;
using Latiprimere.Rendering;
using Xunit;

namespace Latiprimere.Documents.Rendering.Tests;

/// <summary>
/// Documents rendered as a printer's dots (ADR 0090, D3): lines, borders and areas on whole dots, colours as black or
/// white, images dithered or not, and pages rendered in bands.
/// </summary>
public sealed class DocumentRasterizerTests
{
	private static readonly Color Grey = Color.FromGray(150);      // Grey text's and lines' ink, but a pale area
	private static readonly Color PaleGrey = Color.FromGray(220);  // Too pale for either

	[Theory]
	[InlineData(203, 815, 607)]
	[InlineData(300, 1205, 898)]
	[InlineData(600, 2409, 1795)]
	public void GivenAPageWhenRenderedThenItIsItsSizeInDots(int dpi, int width, int height)
	{
		// Act
		MonochromeImage upright = Dots.Render(page => page.At(Length.Zero, Length.Zero).Text("A"), dpi);
		MonochromeImage turned = Dots.Render(page => page.At(Length.Zero, Length.Zero).Text("A"), dpi, RasterRotation.Clockwise90);

		// Assert
		Assert.Equal((width, height), (upright.Width, upright.Height));
		Assert.Equal((height, width), (turned.Width, turned.Height));
	}

	[Fact]
	public void GivenEverythingButImagesWhenRenderedThenNoPixelIsGrey()
	{
		// Arrange
		RecordingRasterizer rasterizer = new RecordingRasterizer();
		FontFamily noto = FontFamily.Create("Noto Sans", FontFace.FromFile(Path.Combine(AppContext.BaseDirectory, "Fonts", "NotoSans-Regular.ttf")));
		TextStyle style = TextStyle.Default.WithColor(DocumentRasterizerTests.Grey);

		// Act
		MonochromeImage image = Dots.Render(page => page.At(Dots.Of(3.3), Dots.Of(4.7)).StackVertically(content =>
		{
			content.Text("Six points, underlined", style.WithSize(6).Underline());
			content.Text("Twelve points", style.WithSize(12).WithFamily(FontFamily.Times).Italic());
			content.Text("Noto Sans, made bold", style.WithSize(11).WithFamily(noto).Bold());
			content.Text("Noto Sans, made italic", style.WithSize(9).WithFamily(noto).Italic());
			content.Text("Sixty", style.WithSize(60));
			content.HorizontalLine(Dots.Of(1.4), DocumentRasterizerTests.Grey, LineStyle.Dashed);
			content.Height(Dots.Of(60.3)).Ellipse(DocumentRasterizerTests.Grey, Color.Black, Dots.Of(2.2));
			content.Height(Dots.Of(60.3)).Box(null, DocumentRasterizerTests.Grey, Dots.Of(3), Dots.Of(12.5));
		}), rasterizer: rasterizer);

		// Assert
		Assert.Equal(0, rasterizer.GreyPixels);
		Assert.NotEqual(default, Dots.Ink(image));
	}

	[Fact]
	public void GivenTextWhenRenderedThenGreyIsBlackAndOnlyThePalestIsWhite()
	{
		// Act
		(int Left, int Top, int Width, int Height) black = Dots.Ink(DocumentRasterizerTests.RenderText(Color.Black));
		(int Left, int Top, int Width, int Height) grey = Dots.Ink(DocumentRasterizerTests.RenderText(DocumentRasterizerTests.Grey));
		(int Left, int Top, int Width, int Height) pale = Dots.Ink(DocumentRasterizerTests.RenderText(DocumentRasterizerTests.PaleGrey));

		// Assert
		Assert.NotEqual(default, black);
		Assert.Equal(black, grey);
		Assert.Equal(default, pale);
	}

	[Fact]
	public void GivenAreasWhenRenderedThenPaleOnesAreWhiteAndDarkOnesBlackWithWhiteTextOnThem()
	{
		// Act
		MonochromeImage image = Dots.Render(page =>
		{
			page.At(Dots.Of(10.4), Dots.Of(10.4), Dots.Of(100), Dots.Of(20)).Background(DocumentRasterizerTests.Grey).Spacer(Dots.Of(20));
			page.At(Dots.Of(10.4), Dots.Of(50.4), Dots.Of(100), Dots.Of(20)).Background(Color.FromGray(100)).Spacer(Dots.Of(20));
			page.At(Dots.Of(10), Dots.Of(100), Dots.Of(200), Dots.Of(60)).Background(Color.Black).Text("White", TextStyle.Default.WithSize(14).WithColor(Color.White));
		});

		// Assert
		Assert.Equal(0, Dots.Count(image, 0, 0, image.Width, 50));
		Assert.Equal(100 * 20, Dots.Count(image, 0, 50, image.Width, 40));
		Assert.InRange(Dots.Count(image, 10, 100, 200, 30), 200 * 30 / 2, (200 * 30) - 200);
	}

	[Theory]
	[InlineData(0.1, 1)]
	[InlineData(1.4, 1)]
	[InlineData(1.5, 2)]
	[InlineData(3.0, 3)]
	public void GivenALineAnywhereWhenRenderedThenItIsWholeDotsThickAtLeastOne(double thickness, int expected)
	{
		for (double offset = 0; offset < 1; offset += 0.13)
		{
			// Act
			MonochromeImage across = Dots.Render(page => page.At(Dots.Of(20 + offset), Dots.Of(30 + offset), Dots.Of(100), Dots.Of(10)).HorizontalLine(Dots.Of(thickness), DocumentRasterizerTests.Grey));
			MonochromeImage down = Dots.Render(page => page.At(Dots.Of(20 + offset), Dots.Of(30 + offset), Dots.Of(10), Dots.Of(100)).VerticalLine(Dots.Of(thickness), DocumentRasterizerTests.Grey));

			// Assert
			Assert.Equal((100, expected), (Dots.Ink(across).Width, Dots.Ink(across).Height));
			Assert.Equal(100 * expected, Dots.Count(across, 0, 0, across.Width, across.Height));
			Assert.Equal((expected, 100), (Dots.Ink(down).Width, Dots.Ink(down).Height));
			Assert.Equal(100 * expected, Dots.Count(down, 0, 0, down.Width, down.Height));
		}
	}

	[Theory]
	[InlineData(LineStyle.Dashed, 6)]
	[InlineData(LineStyle.Dotted, 2)]
	public void GivenADashedLineWhenRenderedThenItsDashesAndSpacesAreWholeDots(LineStyle style, int dash)
	{
		// Act — two dots thick
		MonochromeImage image = Dots.Render(page => page.At(Dots.Of(20.3), Dots.Of(30.3), Dots.Of(96), Dots.Of(10)).HorizontalLine(Dots.Of(2), Color.Black, style));

		// Assert
		(int left, int top, _, int height) = Dots.Ink(image);
		Assert.Equal((20, 30, 2), (left, top, height));

		for (int x = 0; x < 96; x++)
		{
			Assert.Equal(x / dash % 2 == 0, image.IsBlack(left + x, top));
			Assert.Equal(x / dash % 2 == 0, image.IsBlack(left + x, top + 1));
		}
	}

	[Theory]
	[InlineData(0.2, 1)]
	[InlineData(1.5, 2)]
	[InlineData(3.0, 3)]
	public void GivenABorderAnywhereWhenRenderedThenItsSidesAreAsThickAsEachOther(double thickness, int expected)
	{
		for (double offset = 0; offset < 1; offset += 0.13)
		{
			// Act
			MonochromeImage image = Dots.Render(page => page.At(Dots.Of(20 + offset), Dots.Of(30 + offset), Dots.Of(100), Dots.Of(50)).Border(Dots.Of(thickness), DocumentRasterizerTests.Grey).Spacer(Dots.Of(50 - (2 * thickness))));

			// Assert — counted through the middle of each side
			(int left, int top, int width, int height) = Dots.Ink(image);
			Assert.Equal(expected, Dots.Count(image, left, top + (height / 2), width / 2, 1));
			Assert.Equal(expected, Dots.Count(image, left + (width / 2), top + (height / 2), width - (width / 2), 1));
			Assert.Equal(expected, Dots.Count(image, left + (width / 2), top, 1, height / 2));
			Assert.Equal(expected, Dots.Count(image, left + (width / 2), top + (height / 2), 1, height - (height / 2)));
		}
	}

	[Theory]
	[InlineData(0)]
	[InlineData(12)]
	public void GivenABoxWhenRenderedThenItsEdgesAndOutlineAreWholeDots(double radius)
	{
		for (double offset = 0; offset < 1; offset += 0.13)
		{
			// Act
			MonochromeImage image = Dots.Render(page => page.At(Dots.Of(20 + offset), Dots.Of(30 + offset), Dots.Of(100), Dots.Of(50)).Box(null, Color.Black, Dots.Of(3), Dots.Of(radius)));

			// Assert
			(int left, int top, int width, int height) = Dots.Ink(image);
			Assert.Equal((100, 50), (width, height));
			Assert.Equal(6, Dots.Count(image, left, top + 25, 100, 1));
			Assert.Equal(6, Dots.Count(image, left + 50, top, 1, 50));
			Assert.Equal(radius == 0, image.IsBlack(left, top));
		}
	}

	[Fact]
	public void GivenAGreyImageWhenRenderedThenItIsDitheredOrThresholdedAsAsked()
	{
		// Arrange — a quarter black
		byte[] png = PngTestEncoder.Encode(8, 8, 0, 8, (x, y) => [191]);
		Action<AbsoluteBuilder> build = page => page.At(Dots.Of(16), Dots.Of(16), Dots.Of(80), Dots.Of(80)).Image(DocumentImage.FromBytes(png));

		// Act
		MonochromeImage dithered = Dots.Render(build);
		MonochromeImage thresholded = Dots.Render(build, options: new DocumentRasterOptions { ImageConversion = MonochromeConversion.Threshold });

		// Assert
		Assert.Equal(0.25, Dots.Count(dithered, 24, 24, 64, 64) / (64.0 * 64), 0.02);
		Assert.Equal(default, Dots.Ink(thresholded));
	}

	[Fact]
	public void GivenAPageOfSeveralBandsWhenRenderedThenItsLinesAndDitherCarryOnAcrossThem()
	{
		// Arrange — 8.6 million dots; a line down the page, and a mid grey beside it
		RecordingRasterizer rasterizer = new RecordingRasterizer();
		byte[] png = PngTestEncoder.Encode(1, 1, 0, 8, (x, y) => [128]);
		Document document = Document.Create(PageSettings.For(MediaSize.Custom(101.6, 152.4)).WithMargins(Length.Zero), builder => builder.Content(content => content.Absolute(page =>
		{
			page.At(Dots.Of(10, 600), Length.Zero, Dots.Of(2, 600), Length.FromInches(6)).VerticalLine(Dots.Of(2, 600));
			page.At(Dots.Of(80, 600), Length.Zero, Dots.Of(80, 600), Length.FromInches(6)).Image(DocumentImage.FromBytes(png), ImageFit.Stretch);
		})));

		// Act
		MonochromeImage image = Assert.Single(DocumentRasterizer.Render(DocumentRasterizer.LayOut(document, 600), rasterizer, RasterRotation.None, DocumentRasterOptions.Default));

		// Assert
		Assert.True(rasterizer.Bands.Count > 1);
		Assert.Equal((2400, 3600), (image.Width, image.Height));
		Assert.Equal(2 * 3600, Dots.Count(image, 0, 0, 70, 3600));

		for (int y = 8; y < 3592; y++)
		{
			for (int x = 88; x < 152; x++)
			{
				Assert.Equal(image.IsBlack(x, 8 + (y % 8)), image.IsBlack(x, y));
			}
		}
	}

	[Fact]
	public void GivenSeveralPagesWhenRenderedThenEachIsRenderedAsItIsAskedForAndThePdfClosed()
	{
		// Arrange
		RecordingRasterizer rasterizer = new RecordingRasterizer();
		Document document = Document.Create(PageSettings.For(MediaSize.Custom(50, 30)).WithMargins(Length.Zero), builder => builder.Content(content =>
		{
			content.Text("One");
			content.PageBreak();
			content.Text("Two");
			content.PageBreak();
			content.Text("Three");
		}));

		// Act and Assert
		using (IEnumerator<MonochromeImage> pages = DocumentRasterizer.Render(DocumentRasterizer.LayOut(document, 203), rasterizer, RasterRotation.None, DocumentRasterOptions.Default).GetEnumerator())
		{
			Assert.True(pages.MoveNext());
			Assert.Single(rasterizer.Bands);
			Assert.Equal(1, rasterizer.Open);
		}

		Assert.Equal(0, rasterizer.Open);
		Assert.Equal(3, DocumentRasterizer.Render(DocumentRasterizer.LayOut(document, 203), rasterizer, RasterRotation.None, DocumentRasterOptions.Default).Count());
	}

	[Fact]
	public void GivenAPageOfTooManyDotsWhenRenderedThenItIsRefusedBeforeAnythingIsRendered()
	{
		// Arrange
		RecordingRasterizer rasterizer = new RecordingRasterizer();
		Document document = Document.Create(PageSettings.For(MediaSize.A4), builder => builder.Content(content => content.Text("A")));

		// Act and Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(() => DocumentRasterizer.Render(DocumentRasterizer.LayOut(document, 1200), rasterizer, RasterRotation.None, DocumentRasterOptions.Default).Count());
		Assert.Contains("1200 dpi", exception.Message, StringComparison.Ordinal);
		Assert.Empty(rasterizer.Bands);
	}

	/// <summary>
	/// Renders a word in a colour.
	/// </summary>
	private static MonochromeImage RenderText(Color color)
	{
		return Dots.Render(page => page.At(Dots.Of(20), Dots.Of(20)).Text("Colour", TextStyle.Default.WithSize(12).WithColor(color)));
	}
}
