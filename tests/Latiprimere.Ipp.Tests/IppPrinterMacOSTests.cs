using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using Latiprimere.Ipp.Tests.Fakes;
using Latiprimere.Ipp.Tests.Raster;
using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;
using Latiprimere.Testing.Fixtures;
using SharpIpp.Models.Requests;
using SharpIpp.Protocol.Models;
using IppRange = SharpIpp.Protocol.Models.Range;
using Xunit;

namespace Latiprimere.Ipp.Tests;

/// <summary>
/// PDFs to a Mac's own CUPS, whose filters ignore <c>print-scaling</c> for them, cut off what doesn't fit the paper, and
/// don't turn a page they shrink (ADR 0067).
/// </summary>
public sealed class IppPrinterMacOSTests
{
	private const string FitToPage = "fit-to-page"; // CUPS's own option

	private static readonly Uri PrinterUri = new Uri("ipp://localhost:631/printers/Office"); // Printer under test
	private static readonly byte[] Pdf = [0x25, 0x50, 0x44, 0x46];                          // The document sent
	private static readonly PageSize A4Page = new PageSize(595, 842);

	private static readonly MediaSize A4 = new MediaSize { Name = "iso_a4_210x297mm", DisplayName = "A4", WidthMillimeters = 210, HeightMillimeters = 297 };
	private static readonly MediaSize Photo = new MediaSize { Name = "na_index-4x6_4x6in", DisplayName = "4 x 6 in", WidthMillimeters = 101.6, HeightMillimeters = 152.4 };

	[Theory]
	[InlineData(PageOrientation.PrinterDefault)]
	[InlineData(PageOrientation.Portrait)]
	public async Task GivenPagesThatArentTurnedWhenAPdfIsSubmittedThenAsksForFitToPageAndSendsItUnchanged(PageOrientation orientation)
	{
		// Arrange
		FakeIppClient client = new FakeIppClient();
		ComposingCombiner combiner = new ComposingCombiner(IppPrinterMacOSTests.A4Page);
		IppPrinter printer = IppPrinterMacOSTests.CreatePrinter(client, combiner);

		// Act
		await IppPrinterMacOSTests.SubmitAsync(printer, new PrintOptions { Orientation = orientation, MediaSize = IppPrinterMacOSTests.Photo });

		// Assert — print-scaling does nothing there, so it isn't sent as well
		Assert.True(IppPrinterMacOSTests.AsksForFitToPage(client));
		Assert.Null(client.LastPrintJobRequest?.JobTemplateAttributes?.PrintScaling);
		Assert.Equal(IppPrinterMacOSTests.Pdf, Assert.Single(client.ReceivedDocuments));
		Assert.Null(combiner.Sheets);
	}

	[Fact]
	public async Task GivenAnotherCupsWhenAPdfIsSubmittedThenFitToPageIsntSent()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient();
		IppPrintContext context = new IppPrintContextBuilder().WithClient(client).Build();
		IppPrinter printer = new IppPrinter(context, IppPrinterMacOSTests.PrinterUri, new PrinterInfo { Id = "cups:Office", Name = "Office" });

		// Act
		await IppPrinterMacOSTests.SubmitAsync(printer, PrintOptions.Default);

		// Assert
		Assert.False(IppPrinterMacOSTests.AsksForFitToPage(client));
	}

	[Theory]
	[InlineData("ipp:print-scaling", "none")]
	[InlineData("cups:fit-to-page", "false")]
	[InlineData("cups:scaling", "50")]
	[InlineData("ipp:orientation-requested", "4")]
	[InlineData("cups:landscape", "true")]
	[InlineData("ipp:number-up", "2")]
	public async Task GivenTheCallersOwnOptionWhenAPdfIsSubmittedThenOnlyTheirsIsSent(string key, string value)
	{
		// Arrange
		FakeIppClient client = new FakeIppClient();
		IppPrinter printer = IppPrinterMacOSTests.CreatePrinter(client, new ComposingCombiner(IppPrinterMacOSTests.A4Page));

		// Act
		await IppPrinterMacOSTests.SubmitAsync(printer, new PrintOptions { VendorOptions = new Dictionary<string, string> { [key] = value } });

		// Assert — fit-to-page would undo their size, or their turn
		IppAttribute attribute = Assert.Single(Assert.IsType<IppVendorAttributes>(client.LastVendorAttributes).Job);
		Assert.Equal(key[(key.IndexOf(':', StringComparison.Ordinal) + 1)..], attribute.Name);
		Assert.False(IppPrinterMacOSTests.AsksForFitToPage(client));
	}

	[Fact]
	public async Task GivenSeveralPagesPerSheetWhenALandscapePdfIsSubmittedThenCupsPlacesAndTurnsThem()
	{
		// Arrange — it shrinks the pages it places itself
		FakeIppClient client = new FakeIppClient();
		client.AddPrinter(IppPrinterMacOSTests.PrinterUri, new PrinterDescriptionAttributes { NumberUpSupported = new IppValue<IppRange[]>([new IppRange(2, 2)]) });
		ComposingCombiner combiner = new ComposingCombiner(IppPrinterMacOSTests.A4Page);
		IppPrinter printer = IppPrinterMacOSTests.CreatePrinter(client, combiner);

		// Act
		await IppPrinterMacOSTests.SubmitAsync(printer, new PrintOptions { PagesPerSheet = 2, Orientation = PageOrientation.Landscape });

		// Assert
		Assert.Null(combiner.Sheets);
		Assert.False(IppPrinterMacOSTests.AsksForFitToPage(client));
		Assert.Equal(Orientation.Landscape, client.LastPrintJobRequest?.JobTemplateAttributes?.OrientationRequested?.Value);
	}

	[Theory]
	[InlineData(PageOrientation.Landscape, RasterRotation.Counterclockwise90)]
	[InlineData(PageOrientation.ReverseLandscape, RasterRotation.Clockwise90)]
	[InlineData(PageOrientation.ReversePortrait, RasterRotation.Half)]
	public async Task GivenAnOrientationWhenAPdfIsSubmittedThenItsPagesAreTurnedAndShrunkHere(PageOrientation orientation, RasterRotation expected)
	{
		// Arrange — a page of the paper's shape, and one larger that is landscape already
		FakeIppClient client = new FakeIppClient();
		ComposingCombiner combiner = new ComposingCombiner(IppPrinterMacOSTests.A4Page, new PageSize(1191, 842));
		IppPrinter printer = IppPrinterMacOSTests.CreatePrinter(client, combiner);

		// Act
		await IppPrinterMacOSTests.SubmitAsync(printer, new PrintOptions { Orientation = orientation, MediaSize = IppPrinterMacOSTests.A4 });

		// Assert — each on a sheet as the paper is fed, whole, so CUPS isn't asked to turn it again
		Assert.Equal(IppPrinterMacOSTests.Pdf, combiner.Document);
		IReadOnlyList<PdfSheet> sheets = Assert.IsAssignableFrom<IReadOnlyList<PdfSheet>>(combiner.Sheets);
		Assert.Equal(2, sheets.Count);

		Assert.All(sheets, (sheet, index) =>
		{
			PdfPlacement placement = Assert.Single(sheet.Placements);
			Assert.Equal(index, placement.PageIndex);
			Assert.Equal((595.28, 841.89), (Math.Round(sheet.Size.WidthPoints, 2), Math.Round(sheet.Size.HeightPoints, 2)));
			Assert.InRange(placement.X, 0, sheet.Size.WidthPoints);
			Assert.InRange(placement.Y, 0, sheet.Size.HeightPoints);
			Assert.InRange(placement.X + placement.Width, 0, sheet.Size.WidthPoints + 0.01);
			Assert.InRange(placement.Y + placement.Height, 0, sheet.Size.HeightPoints + 0.01);
		});

		Assert.Equal(expected, sheets[0].Placements[0].Rotation);
		Assert.Equal(ComposingCombiner.Composed, Assert.Single(client.ReceivedDocuments));
		Assert.Null(client.LastPrintJobRequest?.JobTemplateAttributes?.OrientationRequested);
		Assert.True(IppPrinterMacOSTests.AsksForFitToPage(client));
	}

	[Fact]
	public async Task GivenNoPaperSizeWhenALandscapePdfIsSubmittedThenThePrintersDefaultPaperIsUsed()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient();
		client.AddPrinter(IppPrinterMacOSTests.PrinterUri, new PrinterDescriptionAttributes());
		client.SetAttributeList(IppPrinterMacOSTests.PrinterUri, RasterJobPlannerTests.PwgAttributes("sgray_8"));
		ComposingCombiner combiner = new ComposingCombiner(IppPrinterMacOSTests.A4Page);
		IppPrinter printer = IppPrinterMacOSTests.CreatePrinter(client, combiner);

		// Act
		await IppPrinterMacOSTests.SubmitAsync(printer, new PrintOptions { Orientation = PageOrientation.Landscape });

		// Assert — A4
		Assert.Equal(595.28, Assert.Single(combiner.Sheets!).Size.WidthPoints, 2);
	}

	[Fact]
	public async Task GivenAPdfThatCantBeTurnedHereWhenSubmittedThenItGoesAsItIsForCupsToTurn()
	{
		// Arrange — as a protected one can't
		FakeIppClient client = new FakeIppClient();
		ComposingCombiner combiner = new ComposingCombiner(IppPrinterMacOSTests.A4Page) { Failure = new PrintException("Protected.") };
		IppPrinter printer = IppPrinterMacOSTests.CreatePrinter(client, combiner);

		// Act
		await IppPrinterMacOSTests.SubmitAsync(printer, new PrintOptions { Orientation = PageOrientation.Landscape, MediaSize = IppPrinterMacOSTests.A4 });

		// Assert — the whole document, though its stream was read, and without fit-to-page, which would lose the turn
		Assert.NotNull(combiner.Document);
		IppPrinterMacOSTests.AssertLeftToCups(client);
	}

	[Fact]
	public async Task GivenNoPdfiumWhenALandscapePdfIsSubmittedThenItGoesAsItIsForCupsToTurn()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient();
		IppPrinter printer = IppPrinterMacOSTests.CreatePrinter(client, combiner: null);

		// Act
		await IppPrinterMacOSTests.SubmitAsync(printer, new PrintOptions { Orientation = PageOrientation.Landscape, MediaSize = IppPrinterMacOSTests.A4 });

		// Assert
		IppPrinterMacOSTests.AssertLeftToCups(client);
	}

	[Fact]
	public async Task GivenARealPdfWhenSubmittedLandscapeThenEveryPageSentIsPaperSizedWithAllOfItsInk()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient();
		PdfiumRasterizer pdfium = new PdfiumRasterizer();
		IppPrinter printer = IppPrinterMacOSTests.CreatePrinter(client, pdfium);
		using FileStream file = TestDocuments.Open(TestDocuments.MixedOnePage);

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(file), new PrintOptions { Orientation = PageOrientation.Landscape, MediaSize = IppPrinterMacOSTests.A4 }, TestContext.Current.CancellationToken);

		// Assert
		using FileStream again = TestDocuments.Open(TestDocuments.MixedOnePage);
		using IRasterDocument original = pdfium.Open(again);
		using IRasterDocument sent = pdfium.Open(new MemoryStream(Assert.Single(client.ReceivedDocuments)));
		Assert.Equal(1, sent.PageCount);
		Assert.Equal(595.28, sent.GetPageSize(0).WidthPoints, 1);
		Assert.Equal(841.89, sent.GetPageSize(0).HeightPoints, 1);

		// Turned a quarter and shrunk by the paper's proportions, so its ink's box is too
		(double width, double height) = IppPrinterMacOSTests.MeasureInk(original);
		(double turnedWidth, double turnedHeight) = IppPrinterMacOSTests.MeasureInk(sent);
		double scale = 210.0 / 297.0;
		Assert.Equal(height * scale, turnedWidth, 2.0);
		Assert.Equal(width * scale, turnedHeight, 2.0);
	}

	/// <summary>
	/// Measures the box around everything on a document's first page.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>Its width and height in points.</returns>
	private static (double Width, double Height) MeasureInk(IRasterDocument document)
	{
		PageSize size = document.GetPageSize(0);
		int width = (int)Math.Round(size.WidthPoints);
		int height = (int)Math.Round(size.HeightPoints);
		RasterBand band = RasterBand.Create(width, height, 0, height, RasterPixelFormat.Gray8);
		byte[] pixels = new byte[band.ByteCount];
		document.RenderBand(0, band, pixels);
		int left = width, right = 0, top = height, bottom = 0;

		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				if (pixels[(y * band.Stride) + x] < 250)
				{
					(left, right) = (Math.Min(left, x), Math.Max(right, x + 1));
					(top, bottom) = (Math.Min(top, y), Math.Max(bottom, y + 1));
				}
			}
		}

		return (right - left, bottom - top);
	}

	/// <summary>
	/// Checks that the document went unchanged, with its orientation for CUPS to turn it by.
	/// </summary>
	/// <param name="client">The client it was sent with.</param>
	private static void AssertLeftToCups(FakeIppClient client)
	{
		PrintJobRequest request = Assert.IsType<PrintJobRequest>(client.LastPrintJobRequest);
		Assert.Equal(IppPrinterMacOSTests.Pdf, Assert.Single(client.ReceivedDocuments));
		Assert.Equal(Orientation.Landscape, request.JobTemplateAttributes?.OrientationRequested?.Value);
		Assert.False(IppPrinterMacOSTests.AsksForFitToPage(client));
	}

	/// <summary>
	/// Finds whether the last job asked for <c>fit-to-page</c>.
	/// </summary>
	/// <param name="client">The client it was sent with.</param>
	/// <returns>Whether it did.</returns>
	private static bool AsksForFitToPage(FakeIppClient client)
	{
		return client.LastVendorAttributes?.Job.Any(attribute => attribute is { Name: IppPrinterMacOSTests.FitToPage, Tag: Tag.Boolean, Value: true }) == true;
	}

	/// <summary>
	/// Submits the document.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="options">How to print it.</param>
	/// <returns>A task that completes when it is sent.</returns>
	private static async Task SubmitAsync(IppPrinter printer, PrintOptions options)
	{
		using MemoryStream document = new MemoryStream(IppPrinterMacOSTests.Pdf);
		await printer.SubmitAsync(PrintContent.FromPdf(document), options, TestContext.Current.CancellationToken);
	}

	/// <summary>
	/// Creates a queue of a Mac's own CUPS.
	/// </summary>
	/// <param name="client">The client.</param>
	/// <param name="combiner">What CUPS is given to work on PDFs with, or <see langword="null"/>.</param>
	/// <returns>The printer.</returns>
	private static IppPrinter CreatePrinter(FakeIppClient client, IPdfCombiner? combiner)
	{
		IppPrintContextBuilder builder = new IppPrintContextBuilder().WithClient(client).WithMacOSFilters();

		if (combiner is not null)
		{
			builder.WithPdfCombiner(combiner);
		}

		return new IppPrinter(builder.Build(), IppPrinterMacOSTests.PrinterUri, new PrinterInfo { Id = "cups:Office", Name = "Office" });
	}
}
