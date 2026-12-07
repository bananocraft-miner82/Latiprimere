using System.Runtime.Versioning;
using System.Text;
using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;
using Latiprimere.Testing.Fixtures;
using Latiprimere.Windows.Gdi;
using Latiprimere.Windows.Spooler;
using Latiprimere.Windows.Tests.Fakes;
using Latiprimere.Windows.Tests.Fixtures;
using Xunit;

namespace Latiprimere.Windows.Tests.Gdi;

/// <summary>
/// Drives the real GDI print path into Microsoft Print to PDF, writing to a temporary file. Nothing reaches paper.
/// Skipped where that printer isn't installed. Each test holds a <see cref="PrinterLock"/>, as concurrent jobs from
/// the test processes of the different target frameworks can stall.
/// </summary>
[Trait("Category", "Integration")]
[Trait("OS", "Windows")]
[SupportedOSPlatform("windows")]
public sealed class GdiRasterPrinterTests
{
	private const string PrintToPdf = "Microsoft Print to PDF"; // Virtual printer that writes PDF files

	[Fact]
	public void GivenTwoPageDocumentWhenPrintedToPdfThenWritesFileAndReturnsJobId()
	{
		// Arrange
		Assert.SkipUnless(OperatingSystem.IsWindows(), "GDI is only available on Windows.");

		Assert.SkipWhen
		(
			new WinSpoolApi().GetPrinter(GdiRasterPrinterTests.PrintToPdf) is null,
			"Microsoft Print to PDF is not installed."
		);

		string outputFile = Path.Combine(Path.GetTempPath(), $"latiprimere-test-{Guid.NewGuid():N}.pdf");
		using FakeRasterDocument document = new FakeRasterDocument(2);
		using PrinterLock printerLock = new PrinterLock(PrinterLock.MicrosoftPrintToPdf);

		GdiPrintRequest request = new GdiPrintRequest
		{
			PrinterName  = GdiRasterPrinterTests.PrintToPdf,
			DocumentName = "Latiprimere GDI test",
			OutputFile   = outputFile,
			Document     = document,
			Options      = PrintOptions.Default,
			Pages        = Enumerable.Range(0, document.PageCount).ToArray()
		};

		// Act
		int jobId = new GdiRasterPrinter(maxRenderDpi: 72).PrintRasterDocument
		(
			request,
			TestContext.Current.CancellationToken
		);

		// Assert — the driver finishes writing shortly after the job is spooled
		Assert.True(jobId > 0);
		Assert.True(GdiRasterPrinterTests.WaitForFile(outputFile), "The PDF was not written.");
		File.Delete(outputFile);
	}

	[Fact]
	public void GivenCancelledTokenWhenPrintedThenThrowsAndWritesNothing()
	{
		// Arrange
		Assert.SkipUnless(OperatingSystem.IsWindows(), "GDI is only available on Windows.");

		Assert.SkipWhen
		(
			new WinSpoolApi().GetPrinter(GdiRasterPrinterTests.PrintToPdf) is null,
			"Microsoft Print to PDF is not installed."
		);

		string outputFile = Path.Combine(Path.GetTempPath(), $"latiprimere-test-{Guid.NewGuid():N}.pdf");
		using FakeRasterDocument document = new FakeRasterDocument(1);
		using PrinterLock printerLock = new PrinterLock(PrinterLock.MicrosoftPrintToPdf);

		GdiPrintRequest request = new GdiPrintRequest
		{
			PrinterName  = GdiRasterPrinterTests.PrintToPdf,
			DocumentName = "Latiprimere GDI cancel test",
			OutputFile   = outputFile,
			Document     = document,
			Options      = PrintOptions.Default,
			Pages        = Enumerable.Range(0, document.PageCount).ToArray()
		};

		using CancellationTokenSource cancellation = new CancellationTokenSource();
		cancellation.Cancel();

		// Act
		Action print = () => new GdiRasterPrinter(maxRenderDpi: 72).PrintRasterDocument(request, cancellation.Token);

		// Assert
		Assert.ThrowsAny<OperationCanceledException>(print);
		Assert.False(File.Exists(outputFile));
	}

	[Fact]
	public void GivenVectorRenderingWhenPagesPrintedToPdfThenTheDocumentDrawsEachPageTurnedInPlace()
	{
		// Arrange
		Assert.SkipUnless(OperatingSystem.IsWindows(), "GDI is only available on Windows.");

		Assert.SkipWhen
		(
			new WinSpoolApi().GetPrinter(GdiRasterPrinterTests.PrintToPdf) is null,
			"Microsoft Print to PDF is not installed."
		);

		string outputFile = Path.Combine(Path.GetTempPath(), $"latiprimere-test-{Guid.NewGuid():N}.pdf");
		using FakeDrawingDocument document = new FakeDrawingDocument(2);
		using PrinterLock printerLock = new PrinterLock(PrinterLock.MicrosoftPrintToPdf);

		GdiPrintRequest request = new GdiPrintRequest
		{
			PrinterName  = GdiRasterPrinterTests.PrintToPdf,
			DocumentName = "Latiprimere GDI vector test",
			OutputFile   = outputFile,
			Document     = document,
			Options      = new PrintOptions { Orientation = PageOrientation.ReversePortrait },
			Pages        = [1, 0]
		};

		// Act
		int jobId = new GdiRasterPrinter(pdfRendering: WindowsPdfRendering.Vector).PrintRasterDocument
		(
			request,
			TestContext.Current.CancellationToken
		);

		// Assert — the pages chosen, in order, upside down, each in a rectangle on the sheet; no pixels rendered
		Assert.True(jobId > 0);
		Assert.Equal([1, 0], document.Drawn.Select(page => page.PageIndex));
		Assert.All(document.Drawn, page => Assert.Equal(RasterRotation.Half, page.Rotation));
		Assert.All(document.Drawn, page => Assert.True(page.Width > 0 && page.Height > page.Width));
		Assert.Empty(document.Bands);
		Assert.True(GdiRasterPrinterTests.WaitForFile(outputFile), "The PDF was not written.");
		File.Delete(outputFile);
	}

	[Theory]
	[InlineData(ColorMode.Color, false)]
	[InlineData(ColorMode.Monochrome, true)]
	[InlineData(ColorMode.BiLevel, true)]
	public void GivenVectorRenderingWhenPagesPrintedToPdfThenBlackAndWhiteJobsAreDrawnInGrey(ColorMode colorMode, bool grayscale)
	{
		// Arrange — grey before the driver sees it, as for pixels, since drivers may ignore the DEVMODE's colour
		Assert.SkipUnless(OperatingSystem.IsWindows(), "GDI is only available on Windows.");

		Assert.SkipWhen
		(
			new WinSpoolApi().GetPrinter(GdiRasterPrinterTests.PrintToPdf) is null,
			"Microsoft Print to PDF is not installed."
		);

		string outputFile = Path.Combine(Path.GetTempPath(), $"latiprimere-test-{Guid.NewGuid():N}.pdf");
		using FakeDrawingDocument document = new FakeDrawingDocument(1);
		using PrinterLock printerLock = new PrinterLock(PrinterLock.MicrosoftPrintToPdf);

		GdiPrintRequest request = new GdiPrintRequest
		{
			PrinterName  = GdiRasterPrinterTests.PrintToPdf,
			DocumentName = "Latiprimere GDI vector grey test",
			OutputFile   = outputFile,
			Document     = document,
			Options      = new PrintOptions { ColorMode = colorMode },
			Pages        = [0]
		};

		// Act
		new GdiRasterPrinter(pdfRendering: WindowsPdfRendering.Vector).PrintRasterDocument(request, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(grayscale, Assert.Single(document.Drawn).Grayscale);
		Assert.True(GdiRasterPrinterTests.WaitForFile(outputFile), "The PDF was not written.");
		File.Delete(outputFile);
	}

	[Theory]
	[InlineData(WindowsPdfRendering.Raster, true)]
	[InlineData(WindowsPdfRendering.Vector, false)]
	public void GivenLineArtWhenPrintedToPdfThenOnlyRasterRenderingSavesAPicture(WindowsPdfRendering rendering, bool hasPicture)
	{
		// Arrange — rendering is the route, and hasPicture whether the PDF saved holds an image (provided by
		// InlineData above)
		Assert.SkipUnless(OperatingSystem.IsWindows(), "GDI is only available on Windows.");

		Assert.SkipWhen
		(
			new WinSpoolApi().GetPrinter(GdiRasterPrinterTests.PrintToPdf) is null,
			"Microsoft Print to PDF is not installed."
		);

		string outputFile = Path.Combine(Path.GetTempPath(), $"latiprimere-test-{Guid.NewGuid():N}.pdf");
		using FileStream content = TestDocuments.Open(TestDocuments.LineArt);
		using IRasterDocument document = new PdfiumRasterizer().Open(content);
		using PrinterLock printerLock = new PrinterLock(PrinterLock.MicrosoftPrintToPdf);

		GdiPrintRequest request = new GdiPrintRequest
		{
			PrinterName  = GdiRasterPrinterTests.PrintToPdf,
			DocumentName = "Latiprimere GDI line art test",
			OutputFile   = outputFile,
			Document     = document,
			Options      = PrintOptions.Default,
			Pages        = [0]
		};

		// Act
		new GdiRasterPrinter(maxRenderDpi: 150, pdfRendering: rendering).PrintRasterDocument(request, TestContext.Current.CancellationToken);

		// Assert — Microsoft Print to PDF saves pixels as an image, and the drawing as paths
		Assert.True(GdiRasterPrinterTests.WaitForCompleteFile(outputFile), "The PDF was not written.");
		string saved = Encoding.Latin1.GetString(File.ReadAllBytes(outputFile));
		File.Delete(outputFile);
		Assert.Equal(hasPicture, saved.Contains("/Subtype /Image", StringComparison.Ordinal) || saved.Contains("/Subtype/Image", StringComparison.Ordinal));
	}

	/// <summary>
	/// Waits up to 30 seconds for a file to appear with content and stop growing, as a driver writes it in parts.
	/// </summary>
	/// <param name="path">The file path.</param>
	/// <returns>Whether the file appeared and stopped growing.</returns>
	private static bool WaitForCompleteFile(string path)
	{
		DateTime deadline = DateTime.UtcNow.AddSeconds(30);
		long size = -1;

		while (DateTime.UtcNow < deadline)
		{
			long now = File.Exists(path) ? new FileInfo(path).Length : -1;

			if (now > 0 && now == size)
			{
				return true;
			}

			size = now;
			Thread.Sleep(500);
		}

		return false;
	}

	/// <summary>
	/// Waits up to 30 seconds for a file to appear with content; alone, Microsoft Print to PDF takes a second or two.
	/// </summary>
	/// <param name="path">The file path.</param>
	/// <returns>Whether the file appeared.</returns>
	private static bool WaitForFile(string path)
	{
		DateTime deadline = DateTime.UtcNow.AddSeconds(30);

		while (DateTime.UtcNow < deadline)
		{
			if (File.Exists(path) && new FileInfo(path).Length > 0)
			{
				return true;
			}

			Thread.Sleep(100);
		}

		return false;
	}
}
