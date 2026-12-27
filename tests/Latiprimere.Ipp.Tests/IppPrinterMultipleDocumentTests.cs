using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using Latiprimere.Ipp.Tests.Documents;
using Latiprimere.Ipp.Tests.Raster;
using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;
using Latiprimere.Testing.Fixtures;
using Latiprimere.Testing.Raster;
using SharpIpp.Models.Requests;
using SharpIpp.Protocol.Models;
using Xunit;
using IppRange = SharpIpp.Protocol.Models.Range;

namespace Latiprimere.Ipp.Tests;

/// <summary>
/// Several documents in one job to IPP printers and CUPS: combined here into one PDF, which goes as any PDF does, so the
/// printer makes copies of the set and staples it together (ADR 0087).
/// </summary>
public sealed class IppPrinterMultipleDocumentTests
{
	private static readonly Uri PrinterUri = new Uri("ipp://192.168.1.20:631/ipp/print"); // Printer under test

	[Fact]
	public async Task GivenAPrinterTakingPdfWhenTwoPdfsAreSubmittedThenOnePrintJobCarriesOnePdfWithEveryPage()
	{
		// Arrange
		FakeIppClient client = IppPrinterMultipleDocumentTests.CreateClient();
		IppPrinter printer = IppPrinterMultipleDocumentTests.CreatePrinter(client, ["application/pdf"]);
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		IPrintJob job = await printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		PrintJobRequest request = Assert.IsType<PrintJobRequest>(client.LastPrintJobRequest);
		Assert.Equal("application/pdf", request.OperationAttributes?.DocumentFormat?.Value.Value);
		Assert.Equal(4, IppPrinterMultipleDocumentTests.CountPages(Assert.Single(client.ReceivedDocuments)));
		Assert.Equal("ipp:x", job.PrinterId);
	}

	[Fact]
	public async Task GivenTwoSidedWhenTwoDocumentsAreSubmittedThenABlankPageMakesTheSecondStartOnANewSheet()
	{
		// Arrange
		FakeIppClient client = IppPrinterMultipleDocumentTests.CreateClient();
		IppPrinter printer = IppPrinterMultipleDocumentTests.CreatePrinter(client, ["application/pdf"]);
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		await printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], new PrintOptions { Duplex = DuplexMode.LongEdge }, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(5, IppPrinterMultipleDocumentTests.CountPages(Assert.Single(client.ReceivedDocuments)));
		Assert.Equal(Sides.TwoSidedLongEdge, client.LastPrintJobRequest?.JobTemplateAttributes?.Sides?.Value);
	}

	[Fact]
	public async Task GivenAPrinterThatPrintsTwoSidedByDefaultWhenSidesAreLeftToItThenTheSecondStillStartsOnANewSheet()
	{
		// Arrange
		List<IppAttribute> attributes = IppPrinterMultipleDocumentTests.Attributes();
		attributes.Add(new IppAttribute(Tag.Keyword, "sides-default", "two-sided-long-edge"));
		FakeIppClient client = IppPrinterMultipleDocumentTests.CreateClient(attributes);
		IppPrinter printer = IppPrinterMultipleDocumentTests.CreatePrinter(client, ["application/pdf"]);
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		await printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(5, IppPrinterMultipleDocumentTests.CountPages(Assert.Single(client.ReceivedDocuments)));
	}

	[Fact]
	public async Task GivenTwoPagesASheetAndTwoSidedWhenTwoDocumentsAreSubmittedThenTheFirstIsMadeUpToAWholeSheet()
	{
		// Arrange: a printer that places pages itself, as CUPS does
		PrinterDescriptionAttributes description = new PrinterDescriptionAttributes
		{
			NumberUpSupported = new IppValue<IppRange[]>([new IppRange(1, 1), new IppRange(2, 2)])
		};

		FakeIppClient client = IppPrinterMultipleDocumentTests.CreateClient(description: description);
		IppPrinter printer = IppPrinterMultipleDocumentTests.CreatePrinter(client, ["application/pdf"]);
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);
		PrintOptions options = new PrintOptions { Duplex = DuplexMode.LongEdge, PagesPerSheet = 2 };

		// Act
		await printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], options, TestContext.Current.CancellationToken);

		// Assert: the cover and three blanks fill a sheet's two sides, then the body
		Assert.Equal(7, IppPrinterMultipleDocumentTests.CountPages(Assert.Single(client.ReceivedDocuments)));
	}

	[Fact]
	public async Task GivenAJpegAndAPdfWhenSubmittedThenTheJpegIsLaidOutAsAPageOnTheDefaultPaperAndCombined()
	{
		// Arrange
		FakeIppClient client = IppPrinterMultipleDocumentTests.CreateClient();
		IppPrinter printer = IppPrinterMultipleDocumentTests.CreatePrinter(client, ["application/pdf", "image/jpeg"]);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		await printer.SubmitAsync([PrintContent.FromJpeg(new MemoryStream(ImageTestData.QuadrantsJpeg())), PrintContent.FromPdf(body)], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert: the photo's page is A4, the printer's default
		byte[] sent = Assert.Single(client.ReceivedDocuments);
		using IRasterDocument document = new PdfiumRasterizer().Open(new MemoryStream(sent));
		Assert.Equal(4, document.PageCount);
		PageSize first = document.GetPageSize(0);
		Assert.Equal(595.3, Math.Min(first.WidthPoints, first.HeightPoints), 0.5);
		Assert.Equal("application/pdf", client.LastPrintJobRequest?.OperationAttributes?.DocumentFormat?.Value.Value);
	}

	[Fact]
	public async Task GivenTextAndAPdfForCupsWhenSubmittedThenTheTextIsLaidOutHereAndCombined()
	{
		// Arrange: CUPS would lay text out itself, but not in the same document as the PDF
		FakeIppClient client = IppPrinterMultipleDocumentTests.CreateClient();
		IppPrinter printer = IppPrinterMultipleDocumentTests.CreatePrinter(client, ["application/pdf", "text/plain"]);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		await printer.SubmitAsync([PrintContent.FromText("Cover sheet"), PrintContent.FromPdf(body)], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(4, IppPrinterMultipleDocumentTests.CountPages(Assert.Single(client.ReceivedDocuments)));
		Assert.Equal("application/pdf", client.LastPrintJobRequest?.OperationAttributes?.DocumentFormat?.Value.Value);
	}

	[Fact]
	public async Task GivenCopiesWhenTwoDocumentsAreSubmittedThenThePrinterIsAskedForCopiesOfTheWholeSet()
	{
		// Arrange
		FakeIppClient client = IppPrinterMultipleDocumentTests.CreateClient();
		IppPrinter printer = IppPrinterMultipleDocumentTests.CreatePrinter(client, ["application/pdf"]);
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		await printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], new PrintOptions { Copies = 3 }, TestContext.Current.CancellationToken);

		// Assert: one document, so the printer's copies are copies of the set
		Assert.Single(client.ReceivedDocuments);
		Assert.Equal(3, client.LastPrintJobRequest?.JobTemplateAttributes?.Copies?.Value);
	}

	[Fact]
	public async Task GivenARasterPrinterWhenTwoPdfsAreSubmittedThenTheCombinedPdfIsRenderedAsOneRasterDocument()
	{
		// Arrange: a PWG raster printer that takes no PDF
		FakeIppClient client = IppPrinterMultipleDocumentTests.CreateClient();
		IppPrinter printer = IppPrinterMultipleDocumentTests.CreatePrinter(client, ["image/pwg-raster"]);
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		await printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("image/pwg-raster", client.LastPrintJobRequest?.OperationAttributes?.DocumentFormat?.Value.Value);
		Assert.Equal(4, RasterDocumentReader.Read(Assert.Single(client.ReceivedDocuments)).Pages.Count);
	}

	[Fact]
	public async Task GivenOneDocumentInAListWhenSubmittedThenItIsSentAsItIs()
	{
		// Arrange
		FakeIppClient client = IppPrinterMultipleDocumentTests.CreateClient();
		IppPrinter printer = IppPrinterMultipleDocumentTests.CreatePrinter(client, ["application/pdf"]);
		byte[] pdf;

		using (FileStream file = TestDocuments.Open(TestDocuments.ThreePages))
		using (MemoryStream copy = new MemoryStream())
		{
			file.CopyTo(copy);
			pdf = copy.ToArray();
		}

		// Act
		await printer.SubmitAsync([PrintContent.FromPdf(new MemoryStream(pdf))], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(pdf, Assert.Single(client.ReceivedDocuments));
	}

	[Fact]
	public async Task GivenPageRangesWhenTwoDocumentsAreSubmittedThenRefusedBeforeAnythingIsSent()
	{
		// Arrange
		FakeIppClient client = IppPrinterMultipleDocumentTests.CreateClient();
		IppPrinter printer = IppPrinterMultipleDocumentTests.CreatePrinter(client, ["application/pdf"]);
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);
		PrintOptions options = new PrintOptions { PageRanges = [new PageRange(1, 2)] };

		// Act
		Func<Task> submit = () => printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], options, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("PageRanges", exception.Message, StringComparison.Ordinal);
		Assert.Empty(client.ReceivedDocuments);
	}

	[Fact]
	public async Task GivenABookletWhenTwoDocumentsAreSubmittedThenRefusedBeforeAnythingIsSent()
	{
		// Arrange
		FakeIppClient client = IppPrinterMultipleDocumentTests.CreateClient();
		IppPrinter printer = IppPrinterMultipleDocumentTests.CreatePrinter(client, ["application/pdf"]);
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		Func<Task> submit = () => printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], new PrintOptions { Booklet = true }, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("Booklet", exception.Message, StringComparison.Ordinal);
		Assert.Empty(client.ReceivedDocuments);
	}

	[Fact]
	public async Task GivenUncollatedCopiesWhenTwoDocumentsAreSubmittedThenRefusedBeforeAnythingIsSent()
	{
		// Arrange
		FakeIppClient client = IppPrinterMultipleDocumentTests.CreateClient();
		IppPrinter printer = IppPrinterMultipleDocumentTests.CreatePrinter(client, ["application/pdf"]);
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		Func<Task> submit = () => printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], new PrintOptions { Copies = 2, Collate = false }, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("Collate", exception.Message, StringComparison.Ordinal);
		Assert.Empty(client.ReceivedDocuments);
	}

	[Fact]
	public async Task GivenRawDocumentsWhenSubmittedThenOneJobCarriesThemOneAfterAnother()
	{
		// Arrange: as a raw queue's backend is given a job's documents (ADR 0087's spike)
		FakeIppClient client = IppPrinterMultipleDocumentTests.CreateClient();
		IppPrinter printer = IppPrinterMultipleDocumentTests.CreatePrinter(client, ["application/octet-stream"]);

		// Act
		await printer.SubmitAsync([PrintContent.FromRaw(new MemoryStream([1, 2])), PrintContent.FromRaw(new MemoryStream([3, 4, 5]))], new PrintOptions { Copies = 2 }, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([1, 2, 3, 4, 5], Assert.Single(client.ReceivedDocuments));
		Assert.Equal("application/octet-stream", client.LastPrintJobRequest?.OperationAttributes?.DocumentFormat?.Value.Value);
		Assert.Equal(2, client.LastPrintJobRequest?.JobTemplateAttributes?.Copies?.Value);
	}

	[Fact]
	public async Task GivenRawDocumentsWhenSubmittedThenNoCombinerIsNeeded()
	{
		// Arrange
		FakeIppClient client = IppPrinterMultipleDocumentTests.CreateClient();
		IppPrinter printer = IppPrinterMultipleDocumentTests.CreatePrinter(client, ["application/octet-stream"], new QuadrantRasterizer(pageCount: 1));

		// Act
		await printer.SubmitAsync([PrintContent.FromRaw(new MemoryStream([1])), PrintContent.FromRaw(new MemoryStream([2]))], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([1, 2], Assert.Single(client.ReceivedDocuments));
	}

	[Fact]
	public async Task GivenRawDataWithAPdfWhenSubmittedThenRefusedBeforeAnythingIsSent()
	{
		// Arrange
		FakeIppClient client = IppPrinterMultipleDocumentTests.CreateClient();
		IppPrinter printer = IppPrinterMultipleDocumentTests.CreatePrinter(client, ["application/pdf", "application/octet-stream"]);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		Func<Task> submit = () => printer.SubmitAsync([PrintContent.FromRaw(new MemoryStream([0x1B])), PrintContent.FromPdf(body)], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Empty(client.ReceivedDocuments);
	}

	[Fact]
	public async Task GivenNoPdfCombinerWhenTwoPdfsAreSubmittedThenRefusedSayingWhatIsNeeded()
	{
		// Arrange: a rasteriser that can't combine
		FakeIppClient client = IppPrinterMultipleDocumentTests.CreateClient();
		IppPrinter printer = IppPrinterMultipleDocumentTests.CreatePrinter(client, ["application/pdf"], new QuadrantRasterizer(pageCount: 1));
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		Func<Task> submit = () => printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("Latiprimere.Rendering.Pdfium", exception.Message, StringComparison.Ordinal);
		Assert.Empty(client.ReceivedDocuments);
	}

	[Fact]
	public async Task GivenACombinerButNoRasteriserAsCupsHasWhenTwoPdfsAreSubmittedThenOnePdfIsSent()
	{
		// Arrange: CUPS renders for itself, so it has no rasteriser, but combines as any print system does
		FakeIppClient client = IppPrinterMultipleDocumentTests.CreateClient();
		IppPrintContext context = new IppPrintContextBuilder()
			.WithClient(client)
			.WithDocumentFormats(IppDocumentFormats.Cups)
			.WithPdfCombiner(new PdfiumRasterizer())
			.Build();
		IppPrinter printer = new IppPrinter(context, IppPrinterMultipleDocumentTests.PrinterUri, new PrinterInfo { Id = "cups:x", Name = "x" }, ["application/pdf"]);
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);

		// Act
		await printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], PrintOptions.Default, TestContext.Current.CancellationToken);
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(4, IppPrinterMultipleDocumentTests.CountPages(Assert.Single(client.ReceivedDocuments)));
		Assert.True(capabilities.SupportsMultipleDocuments);
	}

	[Fact]
	public async Task GivenAPdfCombinerWhenCapabilitiesAreReadThenSeveralDocumentsCanGoInOneJob()
	{
		// Arrange
		FakeIppClient client = IppPrinterMultipleDocumentTests.CreateClient();
		IppPrinter withCombiner = IppPrinterMultipleDocumentTests.CreatePrinter(client, ["application/pdf"]);
		IppPrinter without = IppPrinterMultipleDocumentTests.CreatePrinter(client, ["application/pdf"], new QuadrantRasterizer(pageCount: 1));

		// Act
		PrinterCapabilities combined = await withCombiner.GetCapabilitiesAsync(TestContext.Current.CancellationToken);
		PrinterCapabilities notCombined = await without.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.True(combined.SupportsMultipleDocuments);
		Assert.False(notCombined.SupportsMultipleDocuments);
	}

	/// <summary>
	/// Gives the attributes of a printer that takes PWG raster and has A4 by default, for tests to add to.
	/// </summary>
	/// <returns>The attributes.</returns>
	private static List<IppAttribute> Attributes()
	{
		return RasterJobPlannerTests.PwgAttributes("sgray_8", "srgb_8");
	}

	/// <summary>
	/// Creates a client with the printer under test.
	/// </summary>
	/// <param name="attributes">Its attributes, or <see langword="null"/> for <see cref="Attributes"/>.</param>
	/// <param name="description">Its description attributes, or <see langword="null"/> for none.</param>
	/// <returns>The client.</returns>
	private static FakeIppClient CreateClient(IReadOnlyList<IppAttribute>? attributes = null, PrinterDescriptionAttributes? description = null)
	{
		FakeIppClient client = new FakeIppClient();

		client.AddPrinter(IppPrinterMultipleDocumentTests.PrinterUri, description ?? new PrinterDescriptionAttributes());
		client.SetAttributeList(IppPrinterMultipleDocumentTests.PrinterUri, attributes ?? IppPrinterMultipleDocumentTests.Attributes());

		return client;
	}

	/// <summary>
	/// Creates the printer under test, as direct IPP does, with PDFium to combine and render documents unless another
	/// rasteriser is given.
	/// </summary>
	/// <param name="client">The client.</param>
	/// <param name="formats">The formats the printer takes.</param>
	/// <param name="rasterizer">The PDF rasteriser, or <see langword="null"/> for PDFium.</param>
	/// <returns>The printer.</returns>
	private static IppPrinter CreatePrinter(FakeIppClient client, string[] formats, IPdfRasterizer? rasterizer = null)
	{
		IppPrintContextBuilder builder = new IppPrintContextBuilder()
			.WithClient(client)
			.WithDocumentFormats(IppDocumentFormats.Standard)
			.WithPdfRasterizer(rasterizer ?? new PdfiumRasterizer());

		return new IppPrinter(builder.Build(), IppPrinterMultipleDocumentTests.PrinterUri, new PrinterInfo { Id = "ipp:x", Name = "x" }, formats);
	}

	/// <summary>
	/// Counts a PDF's pages.
	/// </summary>
	/// <param name="pdf">The PDF.</param>
	/// <returns>The number of pages.</returns>
	private static int CountPages(byte[] pdf)
	{
		using IRasterDocument document = new PdfiumRasterizer().Open(new MemoryStream(pdf));

		return document.PageCount;
	}
}
