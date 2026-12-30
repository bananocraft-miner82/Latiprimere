using System.Text;
using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;
using Latiprimere.Testing.Fakes;
using Latiprimere.Testing.Fixtures;
using Xunit;

namespace Latiprimere.Preview.Tests;

/// <summary>
/// The PDF that Save with selected print settings saves, drawn beside the preview it must look like (ADR 0098).
/// </summary>
public sealed class PrintPreviewPdfTests
{
	private const int Block = 10;           // Pixels along the squares compared, as edges may be a pixel apart
	private const int Tolerance = 30;       // How far a square's average may differ, of 255: a row of its pixels, black for white

	/// <summary>Gets the settings, each alone and several together, and the pages each gives a PDF of three pages.</summary>
	public static TheoryData<PrintOptions, int> Settings
	{
		get
		{
			PrintOptions a4 = PreviewTestData.OnA4();
			PageRange last = new PageRange(2, 3);

			return new TheoryData<PrintOptions, int>
			{
				{ a4, 3 },
				{ a4 with { MediaSize = PreviewTestData.Letter }, 3 },
				{ a4 with { Orientation = PageOrientation.Landscape }, 3 },
				{ a4 with { Orientation = PageOrientation.ReversePortrait }, 3 },
				{ a4 with { PageRanges = [last] }, 2 },
				{ a4 with { ColorMode = ColorMode.Monochrome }, 3 },
				{ a4 with { PagesPerSheet = 2 }, 2 },
				{ a4 with { PagesPerSheet = 4 }, 1 },
				{ a4 with { PagesPerSheet = 2, Orientation = PageOrientation.Landscape }, 2 },
				{ a4 with { PagesPerSheet = 2, Orientation = PageOrientation.ReversePortrait }, 2 },
				{ a4 with { PagesPerSheet = 4, Orientation = PageOrientation.ReversePortrait }, 1 },
				{ a4 with { Booklet = true }, 2 },
				{ a4 with { Borderless = true }, 3 },
				{ a4 with { PagesPerSheet = 2, PageRanges = [last], ColorMode = ColorMode.Monochrome }, 1 },
				{ a4 with { Booklet = true, PageRanges = [last], ColorMode = ColorMode.Monochrome }, 2 }
			};
		}
	}

	[Theory]
	[MemberData(nameof(PrintPreviewPdfTests.Settings), DisableDiscoveryEnumeration = true)]
	public async Task GivenSettingsWhenAPdfIsMadeThenItsPagesAreThoseThatPrintAsThePreviewShowsThem(PrintOptions options, int expectedPages)
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new PdfiumRasterizer());
		byte[] document = PrintPreviewPdfTests.Read(TestDocuments.ThreePages);

		// Act
		using MemoryStream pdf = await preview.MakePdfAsync(PrintContent.FromPdf(new MemoryStream(document)), options, PreviewTestData.WithA4Margins(), TestContext.Current.CancellationToken);

		// Assert
		using PreviewDocument shown = await preview.OpenAsync(PrintContent.FromPdf(new MemoryStream(document)), options, PreviewTestData.WithA4Margins(), TestContext.Current.CancellationToken);
		Assert.Equal(expectedPages, PrintPreviewPdfTests.CompareWithPreview(pdf, shown));
	}

	[Theory]
	[InlineData(TestDocuments.PhotoPng, ScalingMode.Fit)]
	[InlineData(TestDocuments.PhotoPng, ScalingMode.Fill)]
	[InlineData(TestDocuments.PhotoJpeg, ScalingMode.None)]
	[InlineData(TestDocuments.TwoPagesText, ScalingMode.PrinterDefault)]
	public async Task GivenAnImageOrTextWhenAPdfIsMadeThenItIsLaidOutAsThePreviewShowsIt(string fileName, ScalingMode scaling)
	{
		// Arrange: in grey, with two to a sheet for the text
		PrintPreview preview = new PrintPreview(new PdfiumRasterizer());
		byte[] document = PrintPreviewPdfTests.Read(fileName);
		PrintOptions options = PreviewTestData.OnA4() with { Scaling = scaling, ColorMode = ColorMode.Monochrome, PagesPerSheet = fileName == TestDocuments.TwoPagesText ? 2 : 1 };

		PrintContent open()
		{
			MemoryStream stream = new MemoryStream(document);

			return fileName switch
			{
				TestDocuments.PhotoPng  => PrintContent.FromPng(stream),
				TestDocuments.PhotoJpeg => PrintContent.FromJpeg(stream),
				_                       => PrintContent.FromText(stream, Encoding.UTF8)
			};
		}

		// Act
		using MemoryStream pdf = await preview.MakePdfAsync(open(), options, PreviewTestData.WithA4Margins(), TestContext.Current.CancellationToken);

		// Assert
		using PreviewDocument shown = await preview.OpenAsync(open(), options, PreviewTestData.WithA4Margins(), TestContext.Current.CancellationToken);
		Assert.Equal(1, PrintPreviewPdfTests.CompareWithPreview(pdf, shown));
	}

	[Fact]
	public async Task GivenTwoPagesPerSheetOnPortraitPaperWhenAPdfIsMadeThenItIsLandscapeWithItsPagesUpright()
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new PdfiumRasterizer());
		using FileStream document = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		using MemoryStream pdf = await preview.MakePdfAsync(PrintContent.FromPdf(document), PreviewTestData.OnA4() with { PagesPerSheet = 2 }, null, TestContext.Current.CancellationToken);

		// Assert
		using IRasterDocument made = new PdfiumRasterizer().Open(pdf);
		Assert.All(Enumerable.Range(0, made.PageCount), page => Assert.True(made.GetPageSize(page).IsLandscape));
	}

	[Theory]
	[InlineData(RasterRotation.Clockwise90, 300, 200, 20, 90, 50, 100)]
	[InlineData(RasterRotation.Counterclockwise90, 300, 200, 230, 10, 50, 100)]
	[InlineData(RasterRotation.Half, 200, 300, 90, 230, 100, 50)]
	[InlineData(RasterRotation.None, 200, 300, 10, 20, 100, 50)]
	public void GivenASheetWhosePagesAreTurnedWhenTurnedThenTheyAreUprightWhereTheyWere(RasterRotation rotation, double sheetWidth, double sheetHeight, double x, double y, double width, double height)
	{
		// Arrange
		PdfSheet sheet = new PdfSheet { Size = new PageSize(200, 300), Placements = [new PdfPlacement(4, 10, 20, 100, 50, rotation)] };

		// Act
		PdfSheet turned = UprightSheet.Turn(sheet);

		// Assert
		Assert.Equal(new PageSize(sheetWidth, sheetHeight), turned.Size);
		Assert.Equal(new PdfPlacement(4, x, y, width, height), Assert.Single(turned.Placements));
	}

	[Fact]
	public void GivenASheetWhosePagesAreTurnedDifferentlyWhenTurnedThenItIsAsItWas()
	{
		// Arrange
		PdfPlacement[] placements = [new PdfPlacement(0, 10, 20, 100, 50, RasterRotation.Clockwise90), new PdfPlacement(1, 10, 90, 50, 100)];
		PdfSheet sheet = new PdfSheet { Size = new PageSize(200, 300), Placements = placements };

		// Act
		PdfSheet turned = UprightSheet.Turn(sheet);

		// Assert
		Assert.Same(sheet, turned);
	}

	[Fact]
	public async Task GivenBlackAndWhiteWhenAPdfIsMadeThenItIsGrey()
	{
		// Arrange: a printer without colour, asked for its default, with a coloured photo
		PrintPreview preview = new PrintPreview(new PdfiumRasterizer());
		using FileStream photo = TestDocuments.Open(TestDocuments.PhotoPng);
		PrinterCapabilities capabilities = PreviewTestData.WithA4Margins() with { ColorModes = [ColorMode.BiLevel] };

		// Act
		using MemoryStream pdf = await preview.MakePdfAsync(PrintContent.FromPng(photo), PrintOptions.Default, capabilities, TestContext.Current.CancellationToken);

		// Assert: no pixel is coloured, and there are shades between black and white
		using IRasterDocument document = new PdfiumRasterizer().Open(pdf);
		byte[] pixels = PrintPreviewPdfTests.Render(document, 0, RasterPixelFormat.Bgra32);
		Assert.All(pixels.Chunk(4), pixel => Assert.InRange(pixel.Take(3).Max() - pixel.Take(3).Min(), 0, 2));
		Assert.True(pixels.Distinct().Count() > 20);
	}

	[Fact]
	public async Task GivenADocumentThatCanBeReadOnceWhenAPdfIsMadeWithItsPasswordThenItIsReadOnce()
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new PdfiumRasterizer());
		using ForwardOnlyStream stream = new ForwardOnlyStream(PrintPreviewPdfTests.Read(TestDocuments.LineArtWithPassword));

		// Act
		using MemoryStream pdf = await preview.MakePdfAsync(PrintContent.FromPdf(stream, TestDocuments.LineArtPassword), PreviewTestData.OnA4(), null, TestContext.Current.CancellationToken);

		// Assert
		using IRasterDocument document = new PdfiumRasterizer().Open(pdf);
		Assert.Equal(1, document.PageCount);
	}

	[Fact]
	public async Task GivenWhatCannotPrintWhenAPdfIsMadeThenItFailsAsThePreviewDoes()
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new PdfiumRasterizer());
		byte[] document = PrintPreviewPdfTests.Read(TestDocuments.ThreePages);

		Task make(PrintContent content, PrintOptions options, CancellationToken cancellationToken)
		{
			return preview.MakePdfAsync(content, options, null, cancellationToken);
		}

		PrintContent pdf()
		{
			return PrintContent.FromPdf(new MemoryStream(document));
		}

		CancellationToken token = TestContext.Current.CancellationToken;

		// Act and assert
		await Assert.ThrowsAsync<NotSupportedException>(() => make(PrintContent.FromRaw(new MemoryStream([1])), PreviewTestData.OnA4(), token));
		await Assert.ThrowsAsync<ArgumentException>(() => make(pdf(), PrintOptions.Default, token));
		await Assert.ThrowsAsync<ArgumentException>(() => make(pdf(), PreviewTestData.OnA4() with { PageRanges = [new PageRange(8, 9)] }, token));
		await Assert.ThrowsAsync<PrintException>(() => make(PreviewTestData.AnyPdf(), PreviewTestData.OnA4(), token));
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => make(pdf(), PreviewTestData.OnA4(), new CancellationToken(canceled: true)));
	}

	[Fact]
	public async Task GivenARasterizerThatCannotPlacePagesWhenAskedThenItSaysSo()
	{
		// Arrange
		PrintPreview preview = new PrintPreview(new QuadrantRasterizer(PreviewTestData.PortraitA4));

		// Act
		Exception? refused = await Record.ExceptionAsync(() => preview.MakePdfAsync(PreviewTestData.AnyPdf(), PreviewTestData.OnA4(), null, TestContext.Current.CancellationToken));

		// Assert
		Assert.False(preview.CanMakePdf);
		Assert.IsType<InvalidOperationException>(refused);
		Assert.True(new PrintPreview(new PdfiumRasterizer()).CanMakePdf);
	}

	/// <summary>
	/// Compares each page of a PDF with the pages of a preview that print, in order. The PDF's are turned back if the
	/// preview's lie on their side.
	/// </summary>
	/// <param name="pdf">The PDF.</param>
	/// <param name="shown">The preview.</param>
	/// <returns>How many pages there are.</returns>
	private static int CompareWithPreview(Stream pdf, PreviewDocument shown)
	{
		using IRasterDocument document = new PdfiumRasterizer().Open(pdf);
		int[] printed = [.. Enumerable.Range(0, shown.PageCount).Where(shown.IsPrinted)];
		Assert.Equal(printed.Length, document.PageCount);

		for (int page = 0; page < printed.Length; page++)
		{
			PageSize asPrinted = shown.GetPageSize(printed[page]);
			PageSize asSaved = document.GetPageSize(page);
			RasterRotation[] turns = [.. shown.GetSheet(printed[page]).Placements.Select(placement => placement.Rotation).Distinct()];
			RasterRotation turn = Assert.Single(turns);
			bool isOnItsSide = turn is RasterRotation.Clockwise90 or RasterRotation.Counterclockwise90;
			Assert.Equal(asPrinted.WidthPoints, isOnItsSide ? asSaved.HeightPoints : asSaved.WidthPoints, 0.01);
			Assert.Equal(asPrinted.HeightPoints, isOnItsSide ? asSaved.WidthPoints : asSaved.HeightPoints, 0.01);

			// The preview of a grey job is grey in colour too, so a file that isn't differs
			byte[] expected = PrintPreviewPdfTests.Render(shown, printed[page], RasterPixelFormat.Bgra32);
			byte[] actual = PrintPreviewPdfTests.Render(document, page, RasterPixelFormat.Bgra32, turn);
			int width = (int)asPrinted.WidthPoints;
			Assert.Contains(expected, value => value < 200);
			Assert.InRange(PrintPreviewPdfTests.FindLargestDifference(expected, actual, width), 0, PrintPreviewPdfTests.Tolerance);
		}

		return printed.Length;
	}

	/// <summary>
	/// Finds how far the averages of any square of two pictures differ, in any colour.
	/// </summary>
	/// <param name="expected">One.</param>
	/// <param name="actual">The other.</param>
	/// <param name="width">Their width.</param>
	/// <returns>The largest difference.</returns>
	private static double FindLargestDifference(byte[] expected, byte[] actual, int width)
	{
		Assert.Equal(expected.Length, actual.Length);
		int height = expected.Length / 4 / width;
		double largest = 0;

		for (int top = 0; top + PrintPreviewPdfTests.Block <= height; top += PrintPreviewPdfTests.Block)
		{
			for (int left = 0; left + PrintPreviewPdfTests.Block <= width; left += PrintPreviewPdfTests.Block)
			{
				for (int channel = 0; channel < 3; channel++)
				{
					int sum = 0;

					for (int index = 0; index < PrintPreviewPdfTests.Block * PrintPreviewPdfTests.Block; index++)
					{
						int at = ((((top + (index / PrintPreviewPdfTests.Block)) * width) + left + (index % PrintPreviewPdfTests.Block)) * 4) + channel;
						sum += expected[at] - actual[at];
					}

					largest = Math.Max(largest, Math.Abs((double)sum / (PrintPreviewPdfTests.Block * PrintPreviewPdfTests.Block)));
				}
			}
		}

		return largest;
	}

	/// <summary>
	/// Renders a page, a pixel to a point.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="page">The page.</param>
	/// <param name="format">The pixels' format.</param>
	/// <param name="turn">How far to turn it.</param>
	/// <returns>The pixels.</returns>
	private static byte[] Render(IRasterDocument document, int page, RasterPixelFormat format, RasterRotation turn = RasterRotation.None)
	{
		PageSize size = document.GetPageSize(page);
		bool isOnItsSide = turn is RasterRotation.Clockwise90 or RasterRotation.Counterclockwise90;
		int width = (int)(isOnItsSide ? size.HeightPoints : size.WidthPoints);
		int height = (int)(isOnItsSide ? size.WidthPoints : size.HeightPoints);
		RasterBand band = RasterBand.Create(width, height, 0, height, format) with { Rotation = turn };
		byte[] pixels = new byte[band.ByteCount];
		document.RenderBand(page, band, pixels);

		return pixels;
	}

	/// <summary>
	/// Reads a test document.
	/// </summary>
	/// <param name="fileName">Its name.</param>
	/// <returns>What is in it.</returns>
	private static byte[] Read(string fileName)
	{
		using FileStream file = TestDocuments.Open(fileName);
		using MemoryStream copy = new MemoryStream();
		file.CopyTo(copy);

		return copy.ToArray();
	}
}
