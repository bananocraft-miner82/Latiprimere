using System.Runtime.Versioning;
using Latiprimere.Ipp;
using Latiprimere.Ipp.Raster;
using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using Latiprimere.Rendering;
using Latiprimere.Windows.DirectIpp;
using Latiprimere.Windows.Gdi;
using Latiprimere.Windows.Interop;
using Latiprimere.Windows.Mapping;
using Latiprimere.Windows.Spooler;
using Latiprimere.Windows.Tests.Builders;
using Latiprimere.Windows.Tests.Fakes;
using Xunit;

namespace Latiprimere.Windows.Tests;

/// <summary>
/// Booklets on Windows: laid out on the GDI path of every queue, two-sided on the short edge, and sent to the queue's
/// IPP printer only when it makes them itself (D1 of ADR 0084).
/// </summary>
public sealed class WindowsBookletTests : IDisposable
{
	private readonly FakeIppClient client = new FakeIppClient(); // Never asked

	[Fact]
	public async Task GivenABookletWhenAPdfIsSubmittedThenGdiIsGivenItTwoSidedOnTheShortEdgeCollated()
	{
		// Arrange
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		WindowsPrinter printer = WindowsBookletTests.CreatePrinter(new WindowsPrintContextBuilder().WithGdi(gdi).WithPdfRasterizer(new FakePdfRasterizer()));

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(WindowsBookletTests.Pdf()), new PrintOptions { Booklet = true }, TestContext.Current.CancellationToken);

		// Assert — the sides are laid out once the driver's paper is known
		PrintOptions sent = Assert.IsType<GdiPrintRequest>(gdi.LastRequest).Options;
		Assert.True(sent.Booklet);
		Assert.Equal(DuplexMode.ShortEdge, sent.Duplex);
		Assert.True(sent.Collate);
	}

	[Theory]
	[InlineData(PageOrientation.Portrait)]
	[InlineData(PageOrientation.Landscape)]
	[InlineData(PageOrientation.ReversePortrait)]
	[InlineData(PageOrientation.ReverseLandscape)]
	public async Task GivenABookletWithAnOrientationWhenAPdfIsSubmittedThenGdiIsGivenItUnturned(PageOrientation orientation)
	{
		// Arrange — a booklet's sides are the paper as it is fed, as on IPP and in the preview, so the DEVMODE isn't
		// turned nor the sides upside down (ADR 0084 review) (provided by InlineData above)
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		WindowsPrinter printer = WindowsBookletTests.CreatePrinter(new WindowsPrintContextBuilder().WithGdi(gdi).WithPdfRasterizer(new FakePdfRasterizer()));

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(WindowsBookletTests.Pdf()), new PrintOptions { Booklet = true, Orientation = orientation }, TestContext.Current.CancellationToken);

		// Assert
		PrintOptions sent = Assert.IsType<GdiPrintRequest>(gdi.LastRequest).Options;
		Assert.Equal(PageOrientation.PrinterDefault, sent.Orientation);
	}

	[Fact]
	public void GivenABookletsShortEdgeSidesWhenTheDevModeIsMadeThenDmDuplexIsHorizontal()
	{
		// Arrange
		DevMode devMode = new DevMode();
		PrintOptions options = BookletRules.WithBookletSides(new PrintOptions { Booklet = true });

		// Act
		DevModeEditor.Apply(ref devMode, options, paperId: null, binId: null, isFirstPageLandscape: false);

		// Assert
		Assert.Equal(DevModeConstants.DuplexHorizontal, devMode.Duplex);
	}

	[Theory]
	[InlineData("LongEdge")]
	[InlineData("PagesPerSheet")]
	public async Task GivenABookletWithASettingThatWouldUndoItWhenSubmittedThenArgumentExceptionBeforeAnythingIsPrinted(string setting)
	{
		// Arrange
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		WindowsPrinter printer = WindowsBookletTests.CreatePrinter(new WindowsPrintContextBuilder().WithGdi(gdi).WithPdfRasterizer(new FakePdfRasterizer()));

		PrintOptions options = setting == "LongEdge"
			? new PrintOptions { Booklet = true, Duplex = DuplexMode.LongEdge }
			: new PrintOptions { Booklet = true, PagesPerSheet = 2 };

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(WindowsBookletTests.Pdf()), options, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<ArgumentException>(submit);
		Assert.Null(gdi.LastRequest);
	}

	[Fact]
	public async Task GivenABookletWhenRawDataIsSubmittedThenNotSupportedBeforeAnythingIsSpooled()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool();
		WindowsPrinter printer = WindowsBookletTests.CreatePrinter(new WindowsPrintContextBuilder().WithSpool(spool));
		using MemoryStream document = new MemoryStream("ZPL"u8.ToArray());

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromRaw(document), new PrintOptions { Booklet = true }, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Null(spool.LastSubmittedBytes);
	}

	[Fact]
	[SupportedOSPlatform("windows")] // Skipped elsewhere
	public void GivenFivePagesWhenABookletIsLaidOutThenGdiPrintsFourSidesOfThePaper()
	{
		// Arrange — A4 at 600 dpi; five pages padded to eight
		Assert.SkipUnless(OperatingSystem.IsWindows(), "GDI is Windows only.");
		using FakeRasterDocument document = new FakeRasterDocument(5);
		GdiPrintRequest request = WindowsBookletTests.Request(document, new PrintOptions { Booklet = true });
		DeviceGeometry area = new DeviceGeometry(600, 600, 4960, 7016, 100, 100);

		// Act
		GdiPrintRequest placed = GdiRasterPrinter.PlaceSheets(request, area);

		// Assert
		Assert.IsAssignableFrom<SheetDocument>(placed.Document);
		Assert.Equal([0, 1, 2, 3], placed.Pages);
		PageSize side = placed.Document.GetPageSize(0);
		Assert.Equal((595.2, 841.92), (Math.Round(side.WidthPoints, 2), Math.Round(side.HeightPoints, 2)));
	}

	[Theory]
	[InlineData(true, true, null)]          // It makes them: the route takes the job
	[InlineData(true, false, "Booklet")]    // It doesn't: the GDI path lays it out
	[InlineData(false, true, "Booklet")]    // It makes them, but not from a PDF sent as it is
	public void GivenTheQueuesIppPrinterWhenABookletIsAskedForThenOnlyOneThatMakesThemTakesIt(bool takesPdf, bool makesBooklets, string? unsupported)
	{
		// Arrange
		WindowsIppMatch match = new WindowsIppMatch
		{
			Printer       = new IppPrinter(new IppPrintContextBuilder().WithClient(this.client).Build(), new Uri("ipp://printer.local/ipp/print"), new PrinterInfo { Id = "windows:Office", Name = "Office" }),
			TakesPdf      = takesPdf,
			TakesRaster   = true,
			MakesBooklets = makesBooklets,
			ColorModes    = ["monochrome", "color"]
		};

		// Act
		string? found = match.FindUnsupported(BookletRules.WithBookletSides(new PrintOptions { Booklet = true }));

		// Assert
		Assert.Equal(unsupported, found);
	}

	[Theory]
	[InlineData(true, true)]
	[InlineData(false, false)] // Its sides would come out on sheets of their own, which can't be folded
	public void GivenADriverWhenCapabilitiesAreMappedThenBookletsAreSupportedWhereItPrintsTwoSided(bool canDuplex, bool expected)
	{
		// Arrange
		WindowsCapabilitiesRecord record = new WindowsCapabilitiesRecord { CanDuplex = canDuplex };

		// Act
		PrinterCapabilities capabilities = WindowsCapabilitiesMapper.ToCapabilities(record);

		// Assert
		Assert.Equal(expected, capabilities.SupportsBooklet);
	}

	[Fact]
	public async Task GivenAOneSidedQueueWhenABookletIsSubmittedThenNotSupportedBeforeTheDriverIsGivenIt()
	{
		// Arrange
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetCapabilities("Office", new WindowsCapabilitiesRecord { CanDuplex = false });
		WindowsPrinter printer = WindowsBookletTests.CreatePrinter(new WindowsPrintContextBuilder().WithSpool(spool).WithGdi(gdi).WithPdfRasterizer(new FakePdfRasterizer()));

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(WindowsBookletTests.Pdf()), new PrintOptions { Booklet = true }, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("two-sided", exception.Message, StringComparison.Ordinal);
		Assert.Contains("Office", exception.Message, StringComparison.Ordinal);
		Assert.Null(gdi.LastRequest);
	}

	[Fact]
	public async Task GivenAOneSidedQueueWhenABookletIsWrittenToAFileThenTheDriverIsGivenItsSides()
	{
		// Arrange: a file holds the sides, to be printed two-sided later, as Microsoft Print to PDF writes them
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetCapabilities("Office", new WindowsCapabilitiesRecord { CanDuplex = false });
		WindowsPrinter printer = WindowsBookletTests.CreatePrinter(new WindowsPrintContextBuilder().WithSpool(spool).WithGdi(gdi).WithPdfRasterizer(new FakePdfRasterizer()));
		const string outputFile = "booklet.pdf";

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(WindowsBookletTests.Pdf()), new PrintOptions { Booklet = true, OutputFile = outputFile }, TestContext.Current.CancellationToken);

		// Assert
		Assert.True(Assert.IsType<GdiPrintRequest>(gdi.LastRequest).Options.Booklet);
	}

	[Fact]
	public void GivenAnyQueueWhenItsAppliedOptionsAreReadThenTheyIncludeBooklet()
	{
		// Arrange
		WindowsPrinter printer = WindowsBookletTests.CreatePrinter(new WindowsPrintContextBuilder());

		// Act
		PrintOptionKinds applied = printer.AppliedOptions;

		// Assert
		Assert.True(applied.HasFlag(PrintOptionKinds.Booklet), applied.ToString());
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.client.Dispose();
	}

	/// <summary>
	/// A request to print every page of a document.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="options">How to print it.</param>
	/// <returns>The request.</returns>
	private static GdiPrintRequest Request(FakeRasterDocument document, PrintOptions options)
	{
		return new GdiPrintRequest
		{
			PrinterName  = "Unused",
			DocumentName = "Latiprimere booklet test",
			Document     = document,
			Options      = options,
			Pages        = Enumerable.Range(0, document.PageCount).ToArray()
		};
	}

	/// <summary>
	/// The start of a PDF, which the fake rasteriser opens.
	/// </summary>
	/// <returns>The stream.</returns>
	private static MemoryStream Pdf()
	{
		return new MemoryStream(new byte[] { 0x25, 0x50, 0x44, 0x46 });
	}

	/// <summary>
	/// Makes the Office printer on a context.
	/// </summary>
	/// <param name="contextBuilder">The context.</param>
	/// <returns>The printer.</returns>
	private static WindowsPrinter CreatePrinter(WindowsPrintContextBuilder contextBuilder)
	{
		WindowsPrintContext context = contextBuilder.Build();

		if (context.Spool is FakeWinSpool fakeSpool)
		{
			fakeSpool.AddPrinter(new WindowsPrinterRecord { Name = "Office" });
		}

		PrinterInfo info = new PrinterInfo { Id = "windows:Office", Name = "Office" };

		return new WindowsPrinter(context, "Office", driverName: null, portName: null, info);
	}
}
