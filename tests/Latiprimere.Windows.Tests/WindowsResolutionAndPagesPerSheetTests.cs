using System.Runtime.Versioning;
using Latiprimere.Ipp;
using Latiprimere.Ipp.Raster;
using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using Latiprimere.Rendering;
using Latiprimere.Testing.Fakes;
using Latiprimere.Windows.DirectIpp;
using Latiprimere.Windows.Gdi;
using Latiprimere.Windows.Interop;
using Latiprimere.Windows.Mapping;
using Latiprimere.Windows.Spooler;
using Latiprimere.Windows.Tests.Builders;
using Latiprimere.Windows.Tests.Fakes;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Latiprimere.Windows.Tests;

/// <summary>
/// Resolution and pages per sheet on Windows: the DEVMODE, the driver's list, quality with resolution, the render cap,
/// sheets placed on the GDI path, and the IPP route (ADR 0083).
/// </summary>
public sealed class WindowsResolutionAndPagesPerSheetTests : IDisposable
{
	private readonly FakeIppClient client = new FakeIppClient(); // Never asked

	[Fact]
	public void GivenAResolutionWhenApplyThenSetsDmPrintQualityAndDmYResolution()
	{
		// Arrange
		DevMode devMode = new DevMode();

		// Act
		DevModeEditor.Apply(ref devMode, new PrintOptions { Resolution = new PrintResolution(600, 1200) }, paperId: null, binId: null, isFirstPageLandscape: false);

		// Assert
		Assert.Equal((600, 1200), ((int)devMode.PrintQuality, (int)devMode.YResolution));
		uint fields = DevModeConstants.FieldPrintQuality | DevModeConstants.FieldYResolution;
		Assert.Equal(fields, devMode.Fields & fields);
	}

	[Fact]
	public void GivenNoResolutionWhenApplyThenLeavesDmYResolutionAlone()
	{
		// Arrange
		DevMode devMode = new DevMode { YResolution = 300 };

		// Act
		DevModeEditor.Apply(ref devMode, PrintOptions.Default, paperId: null, binId: null, isFirstPageLandscape: false);

		// Assert
		Assert.Equal(300, devMode.YResolution);
		Assert.Equal(0u, devMode.Fields & DevModeConstants.FieldYResolution);
	}

	[Fact]
	[SupportedOSPlatform("windows")] // Skipped elsewhere
	public void GivenDcEnumResolutionsValuesWhenCombinedThenPairsAcrossAndDownLeavingOutEmptiesAndRepeats()
	{
		// Arrange
		Assert.SkipUnless(OperatingSystem.IsWindows(), "The spooler reader is Windows only.");
		int[] values = [600, 600, 0, 300, 1200, 600, 600, 600, 300];

		// Act
		List<(int Across, int Down)> resolutions = WindowsCapabilityReader.CombineResolutions(values);

		// Assert — the last value has no pair
		Assert.Equal([(600, 600), (1200, 600)], resolutions);
	}

	[Fact]
	public void GivenADriversResolutionsWhenToCapabilitiesThenListsThemCoarsestFirstWithItsDefaultAndAnyCountPerSheet()
	{
		// Arrange
		WindowsCapabilitiesRecord record = new WindowsCapabilitiesRecord
		{
			Resolutions       = [(1200, 1200), (300, 300), (600, 600), (600, 1200)],
			DefaultResolution = (600, 600)
		};

		// Act
		PrinterCapabilities capabilities = WindowsCapabilitiesMapper.ToCapabilities(record);

		// Assert
		Assert.Equal(["300", "600", "600x1200", "1200"], capabilities.Resolutions.Select(resolution => resolution.ToString()));
		Assert.Equal(PrintResolution.Symmetric(600), capabilities.DefaultResolution);
		Assert.Empty(capabilities.PagesPerSheet);
		Assert.Equal(PrintOptions.MaximumPagesPerSheet, capabilities.MaxPagesPerSheet);
	}

	[Fact]
	public void GivenAWindowsPrinterWhenAppliedOptionsReadThenIncludesResolutionAndPagesPerSheet()
	{
		// Arrange
		WindowsPrinter printer = WindowsResolutionAndPagesPerSheetTests.CreatePrinter(new WindowsPrintContextBuilder());

		// Act
		PrintOptionKinds applied = printer.AppliedOptions;

		// Assert
		Assert.True(applied.HasFlag(PrintOptionKinds.Resolution));
		Assert.True(applied.HasFlag(PrintOptionKinds.PagesPerSheet));
	}

	[Fact]
	public async Task GivenQualityAndResolutionByDefaultWhenPdfSubmittedThenTheDriverIsSentTheResolutionAndTheQualityLogged()
	{
		// Arrange
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		RecordingLogger logger = new RecordingLogger();
		WindowsPrinter printer = WindowsResolutionAndPagesPerSheetTests.CreatePrinter(new WindowsPrintContextBuilder().WithSpool(WindowsResolutionAndPagesPerSheetTests.ListingSpool()).WithGdi(gdi).WithPdfRasterizer(new FakePdfRasterizer()).WithLogger(logger));
		using MemoryStream document = WindowsResolutionAndPagesPerSheetTests.Pdf();
		PrintOptions options = new PrintOptions { Quality = PrintQuality.High, Resolution = PrintResolution.Symmetric(600) };

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(document), options, TestContext.Current.CancellationToken);

		// Assert
		PrintOptions sent = Assert.IsType<GdiPrintRequest>(gdi.LastRequest).Options;
		Assert.Equal((PrintQuality.PrinterDefault, PrintResolution.Symmetric(600)), (sent.Quality, sent.Resolution));
		(LogLevel level, string message, _) = Assert.Single(logger.Entries);
		Assert.Equal(LogLevel.Information, level);
		Assert.Contains("only the resolution is sent", message, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenQualityAndResolutionWithQualityChosenWhenPdfSubmittedThenTheDriverIsSentTheQuality()
	{
		// Arrange
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		RecordingLogger logger = new RecordingLogger();
		WindowsPrintContextBuilder builder = new WindowsPrintContextBuilder()
			.WithSpool(WindowsResolutionAndPagesPerSheetTests.ListingSpool())
			.WithGdi(gdi)
			.WithPdfRasterizer(new FakePdfRasterizer())
			.WithLogger(logger)
			.WithQualityWithResolution(WindowsQualityWithResolution.Quality);

		WindowsPrinter printer = WindowsResolutionAndPagesPerSheetTests.CreatePrinter(builder);
		using MemoryStream document = WindowsResolutionAndPagesPerSheetTests.Pdf();
		PrintOptions options = new PrintOptions { Quality = PrintQuality.High, Resolution = PrintResolution.Symmetric(600) };

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(document), options, TestContext.Current.CancellationToken);

		// Assert
		PrintOptions sent = Assert.IsType<GdiPrintRequest>(gdi.LastRequest).Options;
		Assert.Equal((PrintQuality.High, (PrintResolution?)null), (sent.Quality, sent.Resolution));
		Assert.Contains("only the quality is sent", Assert.Single(logger.Entries).Message, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenOnlyAResolutionWhenPdfSubmittedThenItIsSentWithNothingLogged()
	{
		// Arrange
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		RecordingLogger logger = new RecordingLogger();
		WindowsPrintContextBuilder builder = new WindowsPrintContextBuilder()
			.WithSpool(WindowsResolutionAndPagesPerSheetTests.ListingSpool())
			.WithGdi(gdi)
			.WithPdfRasterizer(new FakePdfRasterizer())
			.WithLogger(logger)
			.WithQualityWithResolution(WindowsQualityWithResolution.Quality);

		WindowsPrinter printer = WindowsResolutionAndPagesPerSheetTests.CreatePrinter(builder);
		using MemoryStream document = WindowsResolutionAndPagesPerSheetTests.Pdf();

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(document), new PrintOptions { Resolution = PrintResolution.Symmetric(300) }, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrintResolution.Symmetric(300), Assert.IsType<GdiPrintRequest>(gdi.LastRequest).Options.Resolution);
		Assert.Empty(logger.Entries);
	}

	[Theory]
	[InlineData(600, true)]
	[InlineData(1200, false)]
	public async Task GivenADriverListingResolutionsWhenPdfSubmittedThenOnlyThoseListedArePrinted(int dpi, bool printed)
	{
		// Arrange (provided by InlineData above)
		FakeWinSpool spool = new FakeWinSpool();
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		WindowsPrinter printer = WindowsResolutionAndPagesPerSheetTests.CreatePrinter(new WindowsPrintContextBuilder().WithSpool(spool).WithGdi(gdi).WithPdfRasterizer(new FakePdfRasterizer()));
		spool.SetCapabilities("Office", new WindowsCapabilitiesRecord { Resolutions = [(300, 300), (600, 600)] });
		using MemoryStream document = WindowsResolutionAndPagesPerSheetTests.Pdf();

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(document), new PrintOptions { Resolution = PrintResolution.Symmetric(dpi) }, TestContext.Current.CancellationToken);

		// Assert
		if (printed)
		{
			await submit();
			Assert.NotNull(gdi.LastRequest);
		}
		else
		{
			NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
			Assert.Contains("300, 600", exception.Message, StringComparison.Ordinal);
			Assert.Null(gdi.LastRequest);
		}
	}

	[Fact]
	public async Task GivenADriverListingNoResolutionsWhenPdfSubmittedThenTheResolutionIsSent()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool();
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		WindowsPrinter printer = WindowsResolutionAndPagesPerSheetTests.CreatePrinter(new WindowsPrintContextBuilder().WithSpool(spool).WithGdi(gdi).WithPdfRasterizer(new FakePdfRasterizer()));
		spool.SetCapabilities("Office", new WindowsCapabilitiesRecord());
		using MemoryStream document = WindowsResolutionAndPagesPerSheetTests.Pdf();

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(document), new PrintOptions { Resolution = PrintResolution.Symmetric(720) }, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrintResolution.Symmetric(720), Assert.IsType<GdiPrintRequest>(gdi.LastRequest).Options.Resolution);
	}

	[Fact]
	public async Task GivenPagesPerSheetWhenRawDataSubmittedThenNotSupportedBeforeAnythingIsSpooled()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool();
		WindowsPrinter printer = WindowsResolutionAndPagesPerSheetTests.CreatePrinter(new WindowsPrintContextBuilder().WithSpool(spool));
		using MemoryStream document = new MemoryStream("ZPL"u8.ToArray());

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromRaw(document), new PrintOptions { PagesPerSheet = 2 }, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Null(spool.LastSubmittedBytes);
	}

	[Theory]
	[InlineData("windows:feature:psk:DocumentNUp")]
	[InlineData("windows:feature:psk:JobNUpAllDocumentsContiguously")]
	public async Task GivenPagesPerSheetWithTheDriversOwnWhenSubmittedThenRefusedNamingTheKey(string key)
	{
		// Arrange (provided by InlineData above)
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		WindowsPrinter printer = WindowsResolutionAndPagesPerSheetTests.CreatePrinter(new WindowsPrintContextBuilder().WithGdi(gdi).WithPdfRasterizer(new FakePdfRasterizer()));
		using MemoryStream document = WindowsResolutionAndPagesPerSheetTests.Pdf();
		PrintOptions options = new PrintOptions
		{
			PagesPerSheet = 2,
			VendorOptions = new Dictionary<string, string> { [key] = "psk:PagesPerSheet=2" }
		};

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(document), options, TestContext.Current.CancellationToken);

		// Assert
		ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(submit);
		Assert.Contains(key, exception.Message, StringComparison.Ordinal);
		Assert.Null(gdi.LastRequest);
	}

	[Fact]
	public async Task GivenPagesPerSheetWhenPdfSubmittedThenGdiIsGivenThePagesForItToPlace()
	{
		// Arrange
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		WindowsPrinter printer = WindowsResolutionAndPagesPerSheetTests.CreatePrinter(new WindowsPrintContextBuilder().WithGdi(gdi).WithPdfRasterizer(new FakePdfRasterizer()));
		using MemoryStream document = WindowsResolutionAndPagesPerSheetTests.Pdf();

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(document), new PrintOptions { PagesPerSheet = 4 }, TestContext.Current.CancellationToken);

		// Assert — the sheets are made once the driver's paper is known
		Assert.Equal(4, Assert.IsType<GdiPrintRequest>(gdi.LastRequest).Options.PagesPerSheet);
	}

	[Fact]
	[SupportedOSPlatform("windows")] // Skipped elsewhere
	public void GivenFivePagesFourPerSheetWhenSheetsArePlacedThenGdiPrintsTwoSheetsOfThePaper()
	{
		// Arrange — A4 at 600 dpi
		Assert.SkipUnless(OperatingSystem.IsWindows(), "GDI is Windows only.");
		using FakeRasterDocument document = new FakeRasterDocument(5);
		GdiPrintRequest request = WindowsResolutionAndPagesPerSheetTests.Request(document, new PrintOptions { PagesPerSheet = 4 });
		DeviceGeometry area = new DeviceGeometry(600, 600, 4960, 7016, 100, 100);

		// Act
		GdiPrintRequest placed = GdiRasterPrinter.PlaceSheets(request, area);

		// Assert
		Assert.IsAssignableFrom<SheetDocument>(placed.Document);
		Assert.Equal([0, 1], placed.Pages);
		PageSize sheet = placed.Document.GetPageSize(0);
		Assert.Equal((595.2, 841.92), (Math.Round(sheet.WidthPoints, 2), Math.Round(sheet.HeightPoints, 2)));
	}

	[Fact]
	[SupportedOSPlatform("windows")] // Skipped elsewhere
	public void GivenOnePagePerSheetWhenSheetsArePlacedThenTheRequestIsAsItWas()
	{
		// Arrange
		Assert.SkipUnless(OperatingSystem.IsWindows(), "GDI is Windows only.");
		using FakeRasterDocument document = new FakeRasterDocument(3);
		GdiPrintRequest request = WindowsResolutionAndPagesPerSheetTests.Request(document, PrintOptions.Default);

		// Act
		GdiPrintRequest placed = GdiRasterPrinter.PlaceSheets(request, new DeviceGeometry(600, 600, 4960, 7016, 0, 0));

		// Assert
		Assert.Same(request, placed);
	}

	[Fact]
	[SupportedOSPlatform("windows")] // Skipped elsewhere
	public void GivenAResolutionAboveTheCapWhenRenderedAsPixelsThenNotSupported()
	{
		// Arrange
		Assert.SkipUnless(OperatingSystem.IsWindows(), "GDI is Windows only.");
		using FakeRasterDocument document = new FakeRasterDocument(1);
		GdiRasterPrinter printer = new GdiRasterPrinter(maxRenderDpi: 300);
		GdiPrintRequest request = WindowsResolutionAndPagesPerSheetTests.Request(document, new PrintOptions { Resolution = PrintResolution.Symmetric(600) });

		// Act
		Action check = () => printer.CheckRenderLimit(request);

		// Assert
		NotSupportedException exception = Assert.Throws<NotSupportedException>(check);
		Assert.Contains("MaxRenderDpi", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(300, WindowsPdfRendering.Raster)]
	[InlineData(600, WindowsPdfRendering.Vector)]
	[SupportedOSPlatform("windows")] // Skipped elsewhere
	public void GivenAResolutionTheCapDoesNotLimitWhenCheckedThenAllowed(int dpi, WindowsPdfRendering rendering)
	{
		// Arrange — the driver draws vectors itself (provided by InlineData above)
		Assert.SkipUnless(OperatingSystem.IsWindows(), "GDI is Windows only.");
		using FakeDrawingDocument document = new FakeDrawingDocument(1);
		GdiRasterPrinter printer = new GdiRasterPrinter(maxRenderDpi: 300, pdfRendering: rendering);
		GdiPrintRequest request = WindowsResolutionAndPagesPerSheetTests.Request(document, new PrintOptions { Resolution = PrintResolution.Symmetric(dpi) });

		// Act
		Exception? exception = Record.Exception(() => printer.CheckRenderLimit(request));

		// Assert
		Assert.Null(exception);
	}

	[Theory]
	[InlineData(true, false, new[] { 2, 4 }, 4, null)]
	[InlineData(true, false, new[] { 2, 4 }, 3, "PagesPerSheet")]
	[InlineData(true, true, new[] { 2, 4 }, 3, null)]
	[InlineData(false, true, new int[0], 6, null)]
	[InlineData(false, false, new int[0], 1, null)]
	public void GivenWhatThePrinterPlacesWhenPagesPerSheetCheckedThenTheQueuePlacesWhatNeitherCan
	(
		bool    takesPdf,
		bool    takesRaster,
		int[]   placed,
		int     pagesPerSheet,
		string? expected
	)
	{
		// Arrange — IppPrinter places pages it renders (provided by InlineData above)
		WindowsIppMatch match = this.Match(takesPdf, takesRaster, placed, []);

		// Act
		string? unsupported = match.FindUnsupported(new PrintOptions { PagesPerSheet = pagesPerSheet });

		// Assert
		Assert.Equal(expected, unsupported);
	}

	[Theory]
	[InlineData(true, false, new[] { 300, 600 }, 600, 1, null)]
	[InlineData(true, false, new[] { 300, 600 }, 1200, 1, "Resolution")]
	[InlineData(true, false, new int[0], 1200, 1, null)]
	[InlineData(false, true, new[] { 300, 600 }, 600, 1, "Resolution")]
	[InlineData(true, true, new[] { 300, 600 }, 600, 3, "Resolution")]
	public void GivenWhatThePrinterListsWhenAResolutionIsCheckedThenOnlyAPdfSentAsItIsTakesIt
	(
		bool    takesPdf,
		bool    takesRaster,
		int[]   resolutions,
		int     dpi,
		int     pagesPerSheet,
		string? expected
	)
	{
		// Arrange — a raster format's resolutions aren't known to the route (provided by InlineData above)
		WindowsIppMatch match = this.Match(takesPdf, takesRaster, [2, 4], resolutions.Select(PrintResolution.Symmetric).ToArray());

		// Act
		string? unsupported = match.FindUnsupported(new PrintOptions { Resolution = PrintResolution.Symmetric(dpi), PagesPerSheet = pagesPerSheet });

		// Assert
		Assert.Equal(expected, unsupported);
	}

	[Fact]
	public void GivenNewWindowsOptionsWhenReadThenResolutionWinsOverQuality()
	{
		// Arrange
		WindowsOptions options = new WindowsOptions();

		// Act
		WindowsQualityWithResolution choice = options.QualityWithResolution;

		// Assert
		Assert.Equal(WindowsQualityWithResolution.Resolution, choice);
	}

	[Fact]
	public void GivenAnUndefinedChoiceWhenSetThenRefused()
	{
		// Arrange
		WindowsOptions options = new WindowsOptions();

		// Act
		Action set = () => options.QualityWithResolution = (WindowsQualityWithResolution)7;

		// Assert
		Assert.Throws<ArgumentOutOfRangeException>(set);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.client.Dispose();
	}

	/// <summary>
	/// Makes a queue's IPP printer as the route found it.
	/// </summary>
	/// <param name="takesPdf">Whether it takes PDF.</param>
	/// <param name="takesRaster">Whether it takes a raster format Latiprimere renders to.</param>
	/// <param name="pagesPerSheet">The counts it places itself.</param>
	/// <param name="resolutions">The resolutions it lists.</param>
	/// <returns>The match.</returns>
	private WindowsIppMatch Match(bool takesPdf, bool takesRaster, int[] pagesPerSheet, PrintResolution[] resolutions)
	{
		return new WindowsIppMatch
		{
			Printer       = new IppPrinter(new IppPrintContextBuilder().WithClient(this.client).Build(), new Uri("ipp://printer.local/ipp/print"), new PrinterInfo { Id = "windows:Office", Name = "Office" }),
			TakesPdf      = takesPdf,
			TakesRaster   = takesRaster,
			PagesPerSheet = pagesPerSheet,
			Resolutions   = resolutions,
			ColorModes    = ["monochrome", "color"]
		};
	}

	/// <summary>
	/// A request to print every page of a document.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="options">How to print it.</param>
	/// <returns>The request.</returns>
	private static GdiPrintRequest Request(IRasterDocument document, PrintOptions options)
	{
		return new GdiPrintRequest
		{
			PrinterName  = "Unused",
			DocumentName = "Latiprimere sheets test",
			Document     = document,
			Options      = options,
			Pages        = Enumerable.Range(0, document.PageCount).ToArray()
		};
	}

	/// <summary>
	/// A spooler whose Office driver lists 300 and 600 dpi.
	/// </summary>
	/// <returns>The spooler.</returns>
	private static FakeWinSpool ListingSpool()
	{
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetCapabilities("Office", new WindowsCapabilitiesRecord { Resolutions = [(300, 300), (600, 600)] });

		return spool;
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
