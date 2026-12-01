using System.Text;
using Latiprimere.Ipp.Testing.Fakes;
using Latiprimere.Windows.Gdi;
using Latiprimere.Windows.Interop;
using Latiprimere.Windows.Spooler;
using Latiprimere.Windows.Tests.Builders;
using Latiprimere.Windows.Tests.Fakes;
using Latiprimere.Windows.Tests.PrintTickets;
using Xunit;

namespace Latiprimere.Windows.Tests;

/// <summary>
/// One size's printable area, read from the driver, and borderless jobs through the Print Ticket (ADR 0061).
/// </summary>
public sealed class WindowsPrinterBorderlessTests
{
	private static readonly MediaSize A4 = new MediaSize { Name = "iso_a4_210x297mm", DisplayName = "A4 (asked)", WidthMillimeters = 210, HeightMillimeters = 297 };

	private static readonly PageMargins Office = new PageMargins { TopMillimeters = 3.3, BottomMillimeters = 16, LeftMillimeters = 3.3, RightMillimeters = 3.3 };

	/// <summary>The test Print Capabilities, with <c>psk:PageBorderless</c> offered.</summary>
	private static readonly string BorderlessCapabilities = PrintCapabilitiesDocumentTests.Capabilities.Replace
	(
		"""<psf:Feature name="psk:PageOrientation">""",
		"""<psf:Feature name="psk:PageBorderless"><psf:Option name="psk:None" /><psf:Option name="psk:Borderless" /></psf:Feature><psf:Feature name="psk:PageOrientation">""",
		StringComparison.Ordinal
	);

	[Fact]
	public async Task GivenAListedSizeWhenItsAreaIsReadThenTheDriversMarginsForItsPaperAreGiven()
	{
		// Arrange
		(WindowsPrinter printer, FakeWinSpool _, FakeGdiPrinter gdi) = WindowsPrinterBorderlessTests.CreatePrinter(PrintCapabilitiesDocumentTests.Capabilities);

		// Act
		PrintableArea? area = await printer.GetPrintableAreaAsync(WindowsPrinterBorderlessTests.A4, TestContext.Current.CancellationToken);

		// Assert: A4 is the driver's paper 9, named as the driver names it
		Assert.NotNull(area);
		Assert.Equal(WindowsPrinterBorderlessTests.Office, area.Margins);
		Assert.Equal("A4", area.Size.DisplayName);
		Assert.False(area.CanPrintBorderless);
		Assert.Equal([((short?)9, ((short Width, short Length)?)null)], gdi.MarginReads);
	}

	[Fact]
	public async Task GivenADriverOfferingBorderlessWhenASizesAreaIsReadThenItCanPrintBorderless()
	{
		// Arrange
		(WindowsPrinter printer, FakeWinSpool _, FakeGdiPrinter _) = WindowsPrinterBorderlessTests.CreatePrinter(WindowsPrinterBorderlessTests.BorderlessCapabilities);

		// Act
		PrintableArea? area = await printer.GetPrintableAreaAsync(WindowsPrinterBorderlessTests.A4, TestContext.Current.CancellationToken);

		// Assert
		Assert.True(area?.CanPrintBorderless);
		Assert.Equal(WindowsPrinterBorderlessTests.Office, area?.Margins);
	}

	[Fact]
	public async Task GivenAPaperWithoutMarginsWhenItsAreaIsReadThenItCanPrintBorderlessWhateverThePrintCapabilities()
	{
		// Arrange: as Microsoft Print to PDF, whose Print Capabilities can't even be read here
		(WindowsPrinter printer, FakeWinSpool spool, FakeGdiPrinter gdi) = WindowsPrinterBorderlessTests.CreatePrinter(PrintCapabilitiesDocumentTests.Capabilities);
		gdi.Margins = PageMargins.None;
		spool.PrintTicketFailure = new PrintException("No Print Ticket support.");

		// Act
		PrintableArea? area = await printer.GetPrintableAreaAsync(WindowsPrinterBorderlessTests.A4, TestContext.Current.CancellationToken);

		// Assert
		Assert.True(area?.CanPrintBorderless);
		Assert.Equal(PageMargins.None, area?.Margins);
	}

	[Fact]
	public async Task GivenUnreadablePrintCapabilitiesWhenASizesAreaIsReadThenItIsGivenWithoutBorderless()
	{
		// Arrange
		(WindowsPrinter printer, FakeWinSpool spool, FakeGdiPrinter _) = WindowsPrinterBorderlessTests.CreatePrinter(WindowsPrinterBorderlessTests.BorderlessCapabilities);
		spool.PrintTicketFailure = new PrintException("No Print Ticket support.");

		// Act
		PrintableArea? area = await printer.GetPrintableAreaAsync(WindowsPrinterBorderlessTests.A4, TestContext.Current.CancellationToken);

		// Assert
		Assert.False(area?.CanPrintBorderless);
		Assert.Equal(WindowsPrinterBorderlessTests.Office, area?.Margins);
	}

	[Fact]
	public async Task GivenACustomSizeInsideTheDriversRangeWhenItsAreaIsReadThenItIsReadAsACustomPaper()
	{
		// Arrange
		(WindowsPrinter printer, FakeWinSpool _, FakeGdiPrinter gdi) = WindowsPrinterBorderlessTests.CreatePrinter(PrintCapabilitiesDocumentTests.Capabilities);
		MediaSize label = MediaSize.Custom(100, 150);

		// Act
		PrintableArea? area = await printer.GetPrintableAreaAsync(label, TestContext.Current.CancellationToken);

		// Assert
		Assert.Same(label, area?.Size);
		Assert.Equal([((short?)null, ((short Width, short Length)?)((short)1000, (short)1500))], gdi.MarginReads);
	}

	[Fact]
	public async Task GivenASizeTheDriverDoesntTakeWhenItsAreaIsReadThenItIsNullAndTheDriverIsntAsked()
	{
		// Arrange: past the custom range
		(WindowsPrinter printer, FakeWinSpool _, FakeGdiPrinter gdi) = WindowsPrinterBorderlessTests.CreatePrinter(PrintCapabilitiesDocumentTests.Capabilities);

		// Act
		PrintableArea? area = await printer.GetPrintableAreaAsync(MediaSize.Custom(900, 1200), TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(area);
		Assert.Empty(gdi.MarginReads);
	}

	[Fact]
	public async Task GivenADriverOfferingBorderlessWhenAPdfIsPrintedBorderlessThenItsTicketIsMergedLast()
	{
		// Arrange
		(WindowsPrinter printer, FakeWinSpool _, FakeGdiPrinter gdi) = WindowsPrinterBorderlessTests.CreatePrinter(WindowsPrinterBorderlessTests.BorderlessCapabilities);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);

		PrintOptions options = new PrintOptions
		{
			MediaSize     = WindowsPrinterBorderlessTests.A4,
			Borderless    = true,
			VendorOptions = new Dictionary<string, string> { ["windows:feature:psk:PageOutputQuality"] = "psk:High" }
		};

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(document), options, TestContext.Current.CancellationToken);

		// Assert
		GdiPrintRequest request = Assert.IsType<GdiPrintRequest>(gdi.LastRequest);
		Assert.Equal(2, request.PrintTickets.Count);
		Assert.Contains("psk:High", Encoding.UTF8.GetString(request.PrintTickets[0]), StringComparison.Ordinal);
		string borderless = Encoding.UTF8.GetString(request.PrintTickets[1]);
		Assert.Contains("psk:PageBorderless", borderless, StringComparison.Ordinal);
		Assert.Contains("psk:Borderless", borderless, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenADriverWithoutBorderlessAndAPaperWithMarginsWhenPrintedBorderlessThenThrowsNotSupportedBeforePrinting()
	{
		// Arrange
		(WindowsPrinter printer, FakeWinSpool _, FakeGdiPrinter gdi) = WindowsPrinterBorderlessTests.CreatePrinter(PrintCapabilitiesDocumentTests.Capabilities);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);
		PrintOptions options = new PrintOptions { MediaSize = WindowsPrinterBorderlessTests.A4, Borderless = true };

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(document), options, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("iso_a4_210x297mm", exception.Message, StringComparison.Ordinal);
		Assert.Null(gdi.LastRequest);
	}

	[Fact]
	public async Task GivenAPaperWithoutMarginsWhenPrintedBorderlessThenItPrintsWithNoTicketOfItsOwn()
	{
		// Arrange
		(WindowsPrinter printer, FakeWinSpool _, FakeGdiPrinter gdi) = WindowsPrinterBorderlessTests.CreatePrinter(PrintCapabilitiesDocumentTests.Capabilities);
		gdi.Margins = PageMargins.None;
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);
		PrintOptions options = new PrintOptions { MediaSize = WindowsPrinterBorderlessTests.A4, Borderless = true };

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(document), options, TestContext.Current.CancellationToken);

		// Assert
		GdiPrintRequest request = Assert.IsType<GdiPrintRequest>(gdi.LastRequest);
		Assert.Empty(request.PrintTickets);
	}

	[Fact]
	public async Task GivenBorderlessAndItsFeatureKeyWhenPrintedThenThrowsArgumentExceptionAsForAnyTypedOptionSetTwice()
	{
		// Arrange
		(WindowsPrinter printer, FakeWinSpool _, FakeGdiPrinter gdi) = WindowsPrinterBorderlessTests.CreatePrinter(WindowsPrinterBorderlessTests.BorderlessCapabilities);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);

		PrintOptions options = new PrintOptions
		{
			Borderless    = true,
			VendorOptions = new Dictionary<string, string> { ["windows:feature:psk:PageBorderless"] = "psk:Borderless" }
		};

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(document), options, TestContext.Current.CancellationToken);

		// Assert
		ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(submit);
		Assert.Contains("Borderless", exception.Message, StringComparison.Ordinal);
		Assert.Null(gdi.LastRequest);
	}

	[Fact]
	public async Task GivenADriverOfferingBorderlessWhenCapabilitiesAreReadThenItIsntAVendorOptionAndNoAreasAreListed()
	{
		// Arrange
		(WindowsPrinter printer, FakeWinSpool _, FakeGdiPrinter gdi) = WindowsPrinterBorderlessTests.CreatePrinter(WindowsPrinterBorderlessTests.BorderlessCapabilities);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert: the typed option covers it, and the driver isn't asked for every paper's margins
		Assert.DoesNotContain(capabilities.VendorOptions, option => option.Key == "windows:feature:psk:PageBorderless");
		Assert.Contains(capabilities.VendorOptions, option => option.Key == "windows:feature:psk:PageOutputQuality");
		Assert.Empty(capabilities.PrintableAreas);
		Assert.Empty(gdi.MarginReads);
		Assert.True(printer.AppliedOptions.HasFlag(PrintOptionKinds.Borderless));
	}

	[Fact]
	public async Task GivenASizesAreaReadTwiceWithinMinutesWhenReadThenTheDriverIsAskedOnce()
	{
		// Arrange: a minute between readings
		(WindowsPrinter printer, FakeWinSpool _, FakeGdiPrinter gdi) = WindowsPrinterBorderlessTests.CreatePrinter
		(
			PrintCapabilitiesDocumentTests.Capabilities,
			new SteppingTimeProvider(TimeSpan.FromMinutes(1))
		);

		// Act
		PrintableArea? first = await printer.GetPrintableAreaAsync(WindowsPrinterBorderlessTests.A4, TestContext.Current.CancellationToken);
		PrintableArea? second = await printer.GetPrintableAreaAsync(WindowsPrinterBorderlessTests.A4, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(first, second);
		Assert.Single(gdi.MarginReads);
	}

	[Fact]
	public async Task GivenASizesAreaReadAgainAfterMinutesWhenReadThenTheDriverIsAskedAgain()
	{
		// Arrange: six minutes between readings, past the five they are kept
		(WindowsPrinter printer, FakeWinSpool _, FakeGdiPrinter gdi) = WindowsPrinterBorderlessTests.CreatePrinter
		(
			PrintCapabilitiesDocumentTests.Capabilities,
			new SteppingTimeProvider(TimeSpan.FromMinutes(6))
		);

		// Act
		await printer.GetPrintableAreaAsync(WindowsPrinterBorderlessTests.A4, TestContext.Current.CancellationToken);
		await printer.GetPrintableAreaAsync(WindowsPrinterBorderlessTests.A4, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(2, gdi.MarginReads.Count);
	}

	[Fact]
	public async Task GivenTwoTextJobsOnOnePaperWhenPrintedThenTheDriverIsAskedForItsMarginsOnce()
	{
		// Arrange
		(WindowsPrinter printer, FakeWinSpool _, FakeGdiPrinter gdi) = WindowsPrinterBorderlessTests.CreatePrinter(PrintCapabilitiesDocumentTests.Capabilities);
		PrintOptions options = new PrintOptions { MediaSize = WindowsPrinterBorderlessTests.A4 };

		// Act
		await printer.SubmitAsync(PrintContent.FromText("one"), options, TestContext.Current.CancellationToken);
		await printer.SubmitAsync(PrintContent.FromText("two"), options, TestContext.Current.CancellationToken);

		// Assert
		Assert.Single(gdi.MarginReads);
	}

	[Fact]
	public async Task GivenMarginsKeptPastTheirLifetimeWhenAnotherPapersAreReadThenTheOldOnesGo()
	{
		// Arrange — two custom sizes read, then six minutes pass
		ManualTimeProvider clock = new ManualTimeProvider();
		(WindowsPrinter printer, FakeWinSpool _, FakeGdiPrinter _) = WindowsPrinterBorderlessTests.CreatePrinter(PrintCapabilitiesDocumentTests.Capabilities, clock);
		await printer.GetPrintableAreaAsync(MediaSize.Custom(100, 150), TestContext.Current.CancellationToken);
		await printer.GetPrintableAreaAsync(MediaSize.Custom(100, 160), TestContext.Current.CancellationToken);
		clock.Advance(TimeSpan.FromMinutes(6));

		// Act
		await printer.GetPrintableAreaAsync(MediaSize.Custom(100, 170), TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(1, printer.KeptMarginsCount);
	}

	[Fact]
	public async Task GivenMarginsWithinTheirLifetimeWhenAnotherPapersAreReadThenTheyAreKept()
	{
		// Arrange — one custom size read, then four minutes pass
		ManualTimeProvider clock = new ManualTimeProvider();
		(WindowsPrinter printer, FakeWinSpool _, FakeGdiPrinter gdi) = WindowsPrinterBorderlessTests.CreatePrinter(PrintCapabilitiesDocumentTests.Capabilities, clock);
		await printer.GetPrintableAreaAsync(MediaSize.Custom(100, 150), TestContext.Current.CancellationToken);
		clock.Advance(TimeSpan.FromMinutes(4));

		// Act
		await printer.GetPrintableAreaAsync(MediaSize.Custom(100, 170), TestContext.Current.CancellationToken);
		await printer.GetPrintableAreaAsync(MediaSize.Custom(100, 150), TestContext.Current.CancellationToken);

		// Assert — the first is still kept, so it isn't read again
		Assert.Equal(2, printer.KeptMarginsCount);
		Assert.Equal(2, gdi.MarginReads.Count);
	}

	[Fact]
	public async Task GivenMarginsWiderThanThePaperWhenASizesAreaIsReadThenItIsNull()
	{
		// Arrange: 120 mm a side on A4, 210 mm wide
		(WindowsPrinter printer, FakeWinSpool _, FakeGdiPrinter gdi) = WindowsPrinterBorderlessTests.CreatePrinter(PrintCapabilitiesDocumentTests.Capabilities);
		gdi.Margins = new PageMargins { TopMillimeters = 3, BottomMillimeters = 3, LeftMillimeters = 120, RightMillimeters = 120 };

		// Act
		PrintableArea? area = await printer.GetPrintableAreaAsync(WindowsPrinterBorderlessTests.A4, TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(area);
	}

	/// <summary>
	/// Makes the printer under test, whose driver lists Letter and A4, takes custom sizes from 50 by 50 to 330 by
	/// 1,000 mm, as it lists the user-defined paper, and has the Print Capabilities given.
	/// </summary>
	/// <param name="printCapabilities">The Print Capabilities.</param>
	/// <param name="timeProvider">The clock, or <see langword="null"/> for the system's.</param>
	/// <returns>The printer, its spooler and its GDI.</returns>
	private static (WindowsPrinter Printer, FakeWinSpool Spool, FakeGdiPrinter Gdi) CreatePrinter(string printCapabilities, TimeProvider? timeProvider = null)
	{
		byte[] capabilities = Encoding.UTF8.GetBytes(printCapabilities);
		FakeWinSpool spool = new FakeWinSpool { PrintCapabilities = capabilities };

		spool.SetCapabilities
		(
			"Office",
			new WindowsCapabilitiesRecord
			{
				Papers =
				[
					new WindowsPaperRecord { Id = 1, Name = "Letter", WidthTenthsOfMillimetre = 2159, HeightTenthsOfMillimetre = 2794 },
					new WindowsPaperRecord { Id = 9, Name = "A4", WidthTenthsOfMillimetre = 2100, HeightTenthsOfMillimetre = 2970 },
					new WindowsPaperRecord { Id = DevModeConstants.PaperUser, Name = "Custom", WidthTenthsOfMillimetre = 2100, HeightTenthsOfMillimetre = 2970 },
				],
				MinExtent         = (500, 500),
				MaxExtent         = (3300, 10000),
				PrintCapabilities = capabilities
			}
		);

		spool.AddPrinter(new WindowsPrinterRecord { Name = "Office" });
		FakeGdiPrinter gdi = new FakeGdiPrinter();
		WindowsPrintContext context = new WindowsPrintContextBuilder()
			.WithSpool(spool)
			.WithGdi(gdi)
			.WithPdfRasterizer(new FakePdfRasterizer())
			.WithTimeProvider(timeProvider ?? TimeProvider.System)
			.Build();
		PrinterInfo info = new PrinterInfo { Id = "windows:Office", Name = "Office" };

		return (new WindowsPrinter(context, "Office", driverName: null, portName: null, info), spool, gdi);
	}
}
