using System.Runtime.Versioning;
using Latiprimere.Rendering;
using Latiprimere.Testing.Fakes;
using Latiprimere.Windows.Gdi;
using Latiprimere.Windows.Tests.Fakes;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Latiprimere.Windows.Tests.Gdi;

/// <summary>
/// Tests how <see cref="GdiRasterPrinter"/> chooses between drawing pages as pixels and having the document draw them
/// (<see cref="WindowsPdfRendering"/>, ADR 0071). Nothing is printed.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class GdiRasterPrinterDrawerTests
{
	[Fact]
	public void GivenRasterRenderingWhenDocumentCanDrawThenPagesAreDrawnAsPixels()
	{
		// Arrange
		using FakeDrawingDocument document = new FakeDrawingDocument(1);
		GdiRasterPrinter printer = new GdiRasterPrinter(pdfRendering: WindowsPdfRendering.Raster);

		// Act
		IPdfPageDrawer? drawer = printer.GetDrawer(GdiRasterPrinterDrawerTests.Request(document, new RecordingLogger()));

		// Assert
		Assert.Null(drawer);
	}

	[Fact]
	public void GivenVectorRenderingWhenDocumentCanDrawThenTheDocumentDrawsThePages()
	{
		// Arrange
		using FakeDrawingDocument document = new FakeDrawingDocument(1);
		RecordingLogger logger = new RecordingLogger();
		GdiRasterPrinter printer = new GdiRasterPrinter(pdfRendering: WindowsPdfRendering.Vector);

		// Act
		IPdfPageDrawer? drawer = printer.GetDrawer(GdiRasterPrinterDrawerTests.Request(document, logger));

		// Assert
		Assert.Same(document, drawer);
		Assert.Empty(logger.Entries);
	}

	[Fact]
	public void GivenVectorRenderingWhenDocumentCannotDrawThenPagesAreDrawnAsPixelsAndAWarningIsLoggedOnce()
	{
		// Arrange
		using FakeRasterDocument document = new FakeRasterDocument(1);
		RecordingLogger logger = new RecordingLogger();
		GdiRasterPrinter printer = new GdiRasterPrinter(pdfRendering: WindowsPdfRendering.Vector);

		// Act — two jobs
		IPdfPageDrawer? first = printer.GetDrawer(GdiRasterPrinterDrawerTests.Request(document, logger));
		IPdfPageDrawer? second = printer.GetDrawer(GdiRasterPrinterDrawerTests.Request(document, logger));

		// Assert
		Assert.Null(first);
		Assert.Null(second);
		(LogLevel level, string message, _) = Assert.Single(logger.Entries);
		Assert.Equal(LogLevel.Warning, level);
		Assert.Contains(typeof(FakeRasterDocument).FullName!, message, StringComparison.Ordinal);
	}

	/// <summary>
	/// A request to print the document's pages.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="logger">The logger.</param>
	/// <returns>The request.</returns>
	private static GdiPrintRequest Request(IRasterDocument document, ILogger logger)
	{
		return new GdiPrintRequest
		{
			PrinterName  = "Unused",
			DocumentName = "Latiprimere GDI drawer test",
			Document     = document,
			Options      = PrintOptions.Default,
			Pages        = Enumerable.Range(0, document.PageCount).ToArray(),
			Logger       = logger
		};
	}
}
