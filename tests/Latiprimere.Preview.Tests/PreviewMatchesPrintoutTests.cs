using System.Text;
using Latiprimere.Ipp.Documents;
using Latiprimere.Ipp.Raster;
using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;
using Latiprimere.Testing.Fixtures;
using Latiprimere.Testing.Raster;
using Xunit;

namespace Latiprimere.Preview.Tests;

/// <summary>
/// The preview against the printout: real PDFs, images and text, rendered by PDFium, previewed at a printer's
/// resolution and compared pixel for pixel with the PWG raster direct IPP sends for the same job, turned as the
/// printer receives it (ADR 0074, D10).
/// </summary>
public sealed class PreviewMatchesPrintoutTests
{
	private const int Dpi = 100; // Fine enough to show every placement, quick enough for every orientation

	public static TheoryData<string, PageOrientation, int> Jobs { get; } = new TheoryData<string, PageOrientation, int>
	{
		{ TestDocuments.ThreePages, PageOrientation.PrinterDefault, (int)ColorMode.Monochrome },
		{ TestDocuments.MixedOnePage, PageOrientation.Landscape, (int)ColorMode.Monochrome },
		{ TestDocuments.MixedOnePage, PageOrientation.ReverseLandscape, (int)ColorMode.Monochrome },
		{ TestDocuments.ThreePages, PageOrientation.ReversePortrait, (int)ColorMode.Monochrome },
		{ TestDocuments.MixedOnePage, PageOrientation.PrinterDefault, (int)ColorMode.Color },
		{ TestDocuments.LineArt, PageOrientation.PrinterDefault, (int)ColorMode.BiLevel },
		{ TestDocuments.TwoPagesText, PageOrientation.PrinterDefault, (int)ColorMode.Monochrome },
		{ TestDocuments.TwoPagesText, PageOrientation.Landscape, (int)ColorMode.Monochrome },
		{ TestDocuments.TwoPagesText, PageOrientation.ReverseLandscape, (int)ColorMode.Monochrome },
		{ TestDocuments.PhotoPng, PageOrientation.PrinterDefault, (int)ColorMode.Color },
		{ TestDocuments.PhotoJpeg, PageOrientation.Portrait, (int)ColorMode.Monochrome },
		{ TestDocuments.PhotoJpeg, PageOrientation.ReversePortrait, (int)ColorMode.Monochrome },
	};

	[Theory]
	[MemberData(nameof(Jobs))]
	public async Task GivenAJobWhenPreviewedAtThePrintersResolutionThenEveryPixelIsThePrintout(string fileName, PageOrientation orientation, int colorMode)
	{
		// Arrange
		PrintOptions options = new PrintOptions { MediaSize = PreviewTestData.A4, Orientation = orientation, ColorMode = (ColorMode)colorMode };

		// Act and assert
		await PreviewMatchesPrintoutTests.AssertPreviewIsPrintoutAsync(fileName, options);
	}

	[Theory]
	[InlineData(TestDocuments.ThreePages, 2, PageOrientation.PrinterDefault)]
	[InlineData(TestDocuments.ThreePages, 4, PageOrientation.Landscape)]
	[InlineData(TestDocuments.ThreePages, 3, PageOrientation.ReversePortrait)]
	[InlineData(TestDocuments.TwoPagesText, 2, PageOrientation.Landscape)]
	public async Task GivenPagesPerSheetWhenPreviewedAtThePrintersResolutionThenEveryPixelIsThePrintout(string fileName, int pagesPerSheet, PageOrientation orientation)
	{
		// Arrange — the sheets as Latiprimere places them for raster (ADR 0083) (provided by InlineData above)
		PrintOptions options = new PrintOptions { MediaSize = PreviewTestData.A4, Orientation = orientation, ColorMode = ColorMode.Monochrome, PagesPerSheet = pagesPerSheet };

		// Act and assert
		await PreviewMatchesPrintoutTests.AssertPreviewIsPrintoutAsync(fileName, options);
	}

	[Theory]
	[InlineData(TestDocuments.ThreePages)]
	[InlineData(TestDocuments.TwoPagesText)]
	public async Task GivenABookletWhenPreviewedAtThePrintersResolutionThenEveryPixelIsThePrintout(string fileName)
	{
		// Arrange — the sides as Latiprimere lays them out for raster (ADR 0084) (provided by InlineData above)
		PrintOptions options = new PrintOptions { MediaSize = PreviewTestData.A4, ColorMode = ColorMode.Monochrome, Booklet = true };

		// Act and assert
		await PreviewMatchesPrintoutTests.AssertPreviewIsPrintoutAsync(fileName, options);
	}

	/// <summary>
	/// Previews a job, and checks each page against its printout as PWG raster, pixel for pixel.
	/// </summary>
	/// <param name="fileName">The document.</param>
	/// <param name="options">The job's options.</param>
	/// <returns>A task that completes when checked.</returns>
	private static async Task AssertPreviewIsPrintoutAsync(string fileName, PrintOptions options)
	{
		PageOrientation orientation = options.Orientation;
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		RasterDocument printout = PreviewMatchesPrintoutTests.Print(rasterizer, fileName, options);
		PrintPreview preview = new PrintPreview(rasterizer);

		using PreviewDocument document = await preview.OpenAsync(PreviewMatchesPrintoutTests.Open(fileName), options, null, TestContext.Current.CancellationToken);

		Assert.Equal(printout.Pages.Count, document.PageCount);

		for (int pageIndex = 0; pageIndex < document.PageCount; pageIndex++)
		{
			RasterPage printed = printout.Pages[pageIndex];
			RasterRotation turn = PreviewMatchesPrintoutTests.TurnAsPrinted(document.GetPageSize(pageIndex).IsLandscape, orientation);
			RasterBand band = RasterBand.Create(printed.Width, printed.Height, 0, printed.Height, document.PixelFormat) with { Rotation = turn };
			byte[] pixels = new byte[band.ByteCount];
			document.RenderBand(pageIndex, band, pixels);

			Assert.InRange(printed.GetInk(), 0.001, 0.95);
			PreviewMatchesPrintoutTests.AssertSamePixels(printed, pixels, band);
		}
	}

	/// <summary>
	/// Prints a job as direct IPP does to a printer that takes only PWG raster: a PDF as it is, an image or text laid
	/// out as a PDF first, then encoded.
	/// </summary>
	/// <param name="rasterizer">The rasteriser.</param>
	/// <param name="fileName">The test document.</param>
	/// <param name="options">The job's options.</param>
	/// <returns>The raster document, read back.</returns>
	private static RasterDocument Print(PdfiumRasterizer rasterizer, string fileName, PrintOptions options)
	{
		PrintContent content = PreviewMatchesPrintoutTests.Open(fileName);
		bool isPdf = content.Format == DocumentFormat.Pdf;
		(Stream pdf, bool landscape) = isPdf ? (content.Content, false) : DocumentConverter.ToPdf(content, PreviewTestData.A4, options);

		// Sheets of an image or text take its laid-out page's orientation, as IppPrinter sends it (ADR 0083)
		PageOrientation laidOut = options.PagesPerSheet > 1 ? PageTurns.ToOrientation(landscape, PageTurns.IsReverse(options.Orientation)) : PageOrientation.PrinterDefault;

		using (pdf)
		using (IRasterDocument document = rasterizer.Open(pdf))
		using (MemoryStream output = new MemoryStream())
		{
			RasterSettings settings = new RasterSettings
			{
				Format      = RasterFormat.PwgRaster,
				ColorSpace  = options.ColorMode == ColorMode.Color ? RasterColorSpace.Srgb8 : RasterColorSpace.Gray8,
				IsBiLevel   = options.ColorMode == ColorMode.BiLevel,
				Dpi         = PreviewMatchesPrintoutTests.Dpi,
				Media       = PreviewTestData.A4,
				Orientation = isPdf ? options.Orientation : laidOut,
				PagesPerSheet = options.PagesPerSheet,
				Booklet       = options.Booklet
			};

			RasterDocumentEncoder.Encode(document, settings, output, TestContext.Current.CancellationToken);

			return RasterDocumentReader.Read(output.ToArray());
		}
	}

	/// <summary>
	/// Opens a test document as content.
	/// </summary>
	/// <param name="fileName">The document.</param>
	/// <returns>The content, which owns the file.</returns>
	private static PrintContent Open(string fileName)
	{
		FileStream file = TestDocuments.Open(fileName);

		return Path.GetExtension(fileName) switch
		{
			".pdf" => PrintContent.FromPdf(file),
			".png" => PrintContent.FromPng(file),
			".jpg" => PrintContent.FromJpeg(file),
			_      => PrintContent.FromText(file, Encoding.UTF8),
		};
	}

	/// <summary>
	/// Works out how a page shown upright is turned on portrait paper as it prints: landscape a quarter anticlockwise,
	/// reverse landscape a quarter clockwise, reverse portrait upside down.
	/// </summary>
	/// <param name="isLandscape">Whether the page is shown landscape.</param>
	/// <param name="orientation">The job's orientation.</param>
	/// <returns>The turn.</returns>
	private static RasterRotation TurnAsPrinted(bool isLandscape, PageOrientation orientation)
	{
		bool reversed = orientation is PageOrientation.ReverseLandscape or PageOrientation.ReversePortrait;

		return (isLandscape, reversed) switch
		{
			(true, false)  => RasterRotation.Counterclockwise90,
			(true, true)   => RasterRotation.Clockwise90,
			(false, true)  => RasterRotation.Half,
			_              => RasterRotation.None,
		};
	}

	/// <summary>
	/// Checks every pixel of a printed page against the preview's.
	/// </summary>
	/// <param name="printed">The printed page.</param>
	/// <param name="pixels">The preview's pixels.</param>
	/// <param name="band">The preview's band.</param>
	private static void AssertSamePixels(RasterPage printed, byte[] pixels, RasterBand band)
	{
		Assert.Equal((printed.Width, printed.Height), (band.PageWidth, band.PageHeight));
		int differences = 0;
		(int X, int Y)? first = null;

		for (int y = 0; y < printed.Height; y++)
		{
			byte[] line = printed.Lines[y];

			for (int x = 0; x < printed.Width; x++)
			{
				int at = (y * band.Stride) + (x * band.BytesPerPixel);
				bool same = band.PixelFormat == RasterPixelFormat.Gray8
					? line[x] == pixels[at]
					: line[x * 3] == pixels[at + 2] && line[(x * 3) + 1] == pixels[at + 1] && line[(x * 3) + 2] == pixels[at];

				if (!same)
				{
					differences++;
					first ??= (x, y);
				}
			}
		}

		Assert.True(differences == 0, $"{differences} pixels differ, the first at {first}.");
	}
}
