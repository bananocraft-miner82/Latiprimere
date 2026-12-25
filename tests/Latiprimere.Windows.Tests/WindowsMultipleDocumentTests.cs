using Latiprimere.Rendering.Pdfium;
using Latiprimere.Testing.Fakes;
using Latiprimere.Testing.Fixtures;
using Latiprimere.Windows.Gdi;
using Latiprimere.Windows.Interop;
using Latiprimere.Windows.Spooler;
using Latiprimere.Windows.Tests.Builders;
using Latiprimere.Windows.Tests.Fakes;
using Xunit;

namespace Latiprimere.Windows.Tests;

/// <summary>
/// Several documents in one job through the Windows spooler: combined into one PDF, printed as one GDI document, so the
/// queue holds one job (ADR 0087).
/// </summary>
public sealed class WindowsMultipleDocumentTests
{
	[Fact]
	public async Task GivenTwoPdfsWhenSubmittedThenOneJobPrintsEveryPage()
	{
		// Arrange
		FakeGdiPrinter gdi = new FakeGdiPrinter { NextJobId = 12 };
		WindowsPrinter printer = WindowsMultipleDocumentTests.CreatePrinter(gdi);
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		IPrintJob job = await printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], new PrintOptions { JobName = "Report" }, TestContext.Current.CancellationToken);

		// Assert
		GdiPrintRequest request = Assert.IsType<GdiPrintRequest>(gdi.LastRequest);
		Assert.Equal("Report", request.DocumentName);
		Assert.Equal(4, gdi.LastPageCount);
		Assert.Equal("12", job.Id);
	}

	[Fact]
	public async Task GivenTwoSidedWhenTwoDocumentsAreSubmittedThenABlankPageMakesTheSecondStartOnANewSheet()
	{
		// Arrange
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		WindowsPrinter printer = WindowsMultipleDocumentTests.CreatePrinter(gdi);
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		await printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], new PrintOptions { Duplex = DuplexMode.LongEdge }, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(5, gdi.LastPageCount);
	}

	[Fact]
	public async Task GivenAQueueThatPrintsTwoSidedByDefaultWhenSidesAreLeftToItThenTheSecondStillStartsOnANewSheet()
	{
		// Arrange
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		WindowsPrinter printer = WindowsMultipleDocumentTests.CreatePrinter(gdi, defaultDuplex: DevModeConstants.DuplexVertical);
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		await printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(5, gdi.LastPageCount);
	}

	[Fact]
	public async Task GivenOneSidedByDefaultWhenSidesAreLeftToTheQueueThenNoBlankPageIsAdded()
	{
		// Arrange
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		WindowsPrinter printer = WindowsMultipleDocumentTests.CreatePrinter(gdi, defaultDuplex: DevModeConstants.DuplexSimplex);
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		await printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(4, gdi.LastPageCount);
	}

	[Fact]
	public async Task GivenTextAndAPdfWhenSubmittedThenTheTextIsLaidOutOnTheDriversPaperAndCombined()
	{
		// Arrange
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		WindowsPrinter printer = WindowsMultipleDocumentTests.CreatePrinter(gdi);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		await printer.SubmitAsync([PrintContent.FromText("Cover sheet"), PrintContent.FromPdf(body)], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert: A4, the driver's default
		Assert.Equal(4, gdi.LastPageCount);
		Rendering.PageSize first = Assert.NotNull(gdi.LastFirstPageSize);
		Assert.Equal(595.3, Math.Min(first.WidthPoints, first.HeightPoints), 0.5);
	}

	[Fact]
	public async Task GivenCopiesWhenTwoDocumentsAreSubmittedThenTheDriverIsAskedForCollatedCopiesOfTheSet()
	{
		// Arrange
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		WindowsPrinter printer = WindowsMultipleDocumentTests.CreatePrinter(gdi);
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		await printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], new PrintOptions { Copies = 2 }, TestContext.Current.CancellationToken);

		// Assert
		GdiPrintRequest request = Assert.IsType<GdiPrintRequest>(gdi.LastRequest);
		Assert.Equal(2, request.Options.Copies);
		Assert.Equal(4, gdi.LastPageCount);
	}

	[Fact]
	public async Task GivenPageRangesWhenTwoDocumentsAreSubmittedThenRefusedBeforeAnythingIsPrinted()
	{
		// Arrange
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		WindowsPrinter printer = WindowsMultipleDocumentTests.CreatePrinter(gdi);
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);
		PrintOptions options = new PrintOptions { PageRanges = [new PageRange(1, 2)] };

		// Act
		Func<Task> submit = () => printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], options, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("PageRanges", exception.Message, StringComparison.Ordinal);
		Assert.Null(gdi.LastRequest);
	}

	[Fact]
	public async Task GivenRawDocumentsWhenSubmittedThenOneRawJobCarriesThemOneAfterAnother()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool { NextJobId = 21 };
		WindowsPrinter printer = WindowsMultipleDocumentTests.CreatePrinter(new FakeGdiPrinter(), spool: spool);

		// Act
		IPrintJob job = await printer.SubmitAsync([PrintContent.FromRaw(new MemoryStream([1, 2])), PrintContent.FromRaw(new MemoryStream([3]))], new PrintOptions { JobName = "Labels", Copies = 2 }, TestContext.Current.CancellationToken);

		// Assert: the set is read again for each copy
		Assert.Equal([1, 2, 3], spool.LastSubmittedBytes);
		Assert.Equal(("Labels", 2), (spool.LastSubmittedDocumentName, spool.LastSubmittedCopies));
		Assert.Equal("21", job.Id);
	}

	[Fact]
	public async Task GivenRawDocumentsThatCantBeReadAgainWhenCopiesAreAskedForThenRefused()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool();
		WindowsPrinter printer = WindowsMultipleDocumentTests.CreatePrinter(new FakeGdiPrinter(), spool: spool);

		// Act
		Func<Task> submit = () => printer.SubmitAsync([PrintContent.FromRaw(new MemoryStream([1])), PrintContent.FromRaw(new ForwardOnlyStream([2]))], new PrintOptions { Copies = 2 }, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Null(spool.LastSubmittedBytes);
	}

	[Fact]
	public async Task GivenRawDataWithAPdfWhenSubmittedThenRefusedBeforeAnythingIsPrinted()
	{
		// Arrange
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		WindowsPrinter printer = WindowsMultipleDocumentTests.CreatePrinter(gdi);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		Func<Task> submit = () => printer.SubmitAsync([PrintContent.FromRaw(new MemoryStream([0x1B])), PrintContent.FromPdf(body)], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Null(gdi.LastRequest);
	}

	[Fact]
	public async Task GivenARasteriserThatCantCombineWhenTwoPdfsAreSubmittedThenRefusedSayingWhatIsNeeded()
	{
		// Arrange
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		WindowsPrinter printer = WindowsMultipleDocumentTests.CreatePrinter(gdi, rasterizer: new FakePdfRasterizer { PageCount = 1 });
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		Func<Task> submit = () => printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("Latiprimere.Rendering.Pdfium", exception.Message, StringComparison.Ordinal);
		Assert.Null(gdi.LastRequest);
	}

	[Fact]
	public async Task GivenAPdfCombinerWhenCapabilitiesAreReadThenSeveralDocumentsCanGoInOneJob()
	{
		// Arrange
		WindowsPrinter withCombiner = WindowsMultipleDocumentTests.CreatePrinter(new FakeGdiPrinter());
		WindowsPrinter without = WindowsMultipleDocumentTests.CreatePrinter(new FakeGdiPrinter(), rasterizer: new FakePdfRasterizer());

		// Act
		PrinterCapabilities combined = await withCombiner.GetCapabilitiesAsync(TestContext.Current.CancellationToken);
		PrinterCapabilities notCombined = await without.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.True(combined.SupportsMultipleDocuments);
		Assert.False(notCombined.SupportsMultipleDocuments);
	}

	/// <summary>
	/// Creates the printer under test, the queue "Office", whose driver has A4 by default and can print two-sided, with
	/// PDFium to combine and render unless another rasteriser is given.
	/// </summary>
	/// <param name="gdi">The GDI printer.</param>
	/// <param name="defaultDuplex">The driver's default sides, or <see langword="null"/> if it gives none.</param>
	/// <param name="rasterizer">The rasteriser, or <see langword="null"/> for PDFium.</param>
	/// <param name="spool">The spooler, or <see langword="null"/> for a new one.</param>
	/// <returns>The printer.</returns>
	private static WindowsPrinter CreatePrinter(FakeGdiPrinter gdi, short? defaultDuplex = null, Rendering.IPdfRasterizer? rasterizer = null, FakeWinSpool? spool = null)
	{
		spool ??= new FakeWinSpool();
		spool.AddPrinter(new WindowsPrinterRecord { Name = "Office" });
		spool.SetCapabilities("Office", new WindowsCapabilitiesRecord
		{
			Papers         = [new WindowsPaperRecord { Id = 9, Name = "A4", WidthTenthsOfMillimetre = 2100, HeightTenthsOfMillimetre = 2970 }],
			DefaultPaperId = 9,
			CanDuplex      = true,
			DefaultDuplex  = defaultDuplex
		});

		WindowsPrintContext context = new WindowsPrintContextBuilder()
			.WithSpool(spool)
			.WithGdi(gdi)
			.WithPdfRasterizer(rasterizer ?? new PdfiumRasterizer())
			.Build();

		return new WindowsPrinter(context, "Office", driverName: null, portName: null, new PrinterInfo { Id = "windows:Office", Name = "Office" });
	}
}
