using Latiprimere.Ipp;
using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using Latiprimere.Windows.DirectIpp;
using Latiprimere.Windows.Spooler;
using Latiprimere.Windows.Tests.Builders;
using Latiprimere.Windows.Tests.Fakes;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.Windows.Tests.DirectIpp;

/// <summary>
/// A PIN, accounting, banner pages and what the pages hold on a Windows queue: applied only when the job goes to the
/// queue's IPP printer, and refused otherwise, as the queue can't apply them (D1 of ADR 0084).
/// </summary>
public sealed class WindowsPrinterOfficeSettingsTests : IDisposable
{
	private const string PrinterName = "Office";                                          // The queue's name
	private const string PortName = "http://printer.local:631/ipp/print";                  // A queue added by URL
	private static readonly Uri PrinterUri = new Uri("ipp://printer.local:631/ipp/print"); // Its IPP printer

	private readonly FakeIppClient client = new FakeIppClient { PrintJobId = 77 }; // The printer, over IPP
	private readonly FakeGdiPrinter gdi = new FakeGdiPrinter { NextJobId = 5 };   // The spooler's PDF path
	private readonly FakePdfRasterizer rasterizer = new FakePdfRasterizer();     // Opened only on the spooler path
	private readonly WindowsIppRoute route;                                        // The route under test

	/// <summary>
	/// Initialises a new instance of the <see cref="WindowsPrinterOfficeSettingsTests"/> class.
	/// </summary>
	public WindowsPrinterOfficeSettingsTests()
	{
		this.route = new WindowsIppRoute(new IppPrintContextBuilder().WithClient(this.client).WithDocumentFormats(IppDocumentFormats.Standard).Build(), []);
	}

	[Fact]
	public async Task GivenAnIppPrinterThatTakesAccountsWhenAPdfIsSubmittedThenTheyGoOverIpp()
	{
		// Arrange
		this.AddPrinter(takesAccounts: true);
		WindowsPrinter printer = this.CreatePrinter();
		PrintOptions options = new PrintOptions { AccountId = "sales", BannerPages = BannerPages.Start, OptimizeFor = ContentOptimization.Text };

		// Act
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(WindowsPrinterOfficeSettingsTests.CreatePdf()), options, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("ipp:77", job.Id);
		IReadOnlyList<IppAttribute> sent = this.client.LastVendorAttributes!.Job;
		Assert.Contains(sent, attribute => attribute.Name == "job-account-id" && (string)attribute.Value == "sales");
		Assert.Contains(sent, attribute => attribute.Name == "job-sheets" && (string)attribute.Value == "job-start-sheet");
		Assert.Contains(sent, attribute => attribute.Name == "print-content-optimize" && (string)attribute.Value == "text");
		Assert.Null(this.gdi.LastRequest);
	}

	[Fact]
	public async Task GivenAnIppPrinterThatTakesNoAccountWhenAPdfIsSubmittedThenItsRefusalReachesTheCallerRatherThanTheQueue()
	{
		// Arrange — the queue can't charge an account either, so the job mustn't go to it
		this.AddPrinter(takesAccounts: false);
		WindowsPrinter printer = this.CreatePrinter();

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(WindowsPrinterOfficeSettingsTests.CreatePdf()), new PrintOptions { AccountId = "sales" }, TestContext.Current.CancellationToken);

		// Assert — the IPP printer's message, naming its address
		NotSupportedException exception = await Assert.ThrowsAnyAsync<NotSupportedException>(submit);
		Assert.Contains("printer.local", exception.Message, StringComparison.Ordinal);
		Assert.Contains("AccountId", exception.Message, StringComparison.Ordinal);
		Assert.Null(this.client.LastPrintJobRequest);
		Assert.Null(this.gdi.LastRequest);
	}

	[Theory]
	[InlineData("AccountId")]
	[InlineData("AccountingUserId")]
	[InlineData("BannerPages")]
	[InlineData("OptimizeFor")]
	[InlineData("Darkness")]
	[InlineData("PrintSpeed")]
	[InlineData("MediaTracking")]
	public async Task GivenNoIppPrinterWhenASettingOnlyItAppliesIsSetThenRefusedRatherThanPrintedByTheQueue(string setting)
	{
		// Arrange — no route, so the queue would print it, ignoring the setting
		WindowsPrinter printer = this.CreatePrinter(withRoute: false);

		PrintOptions options = setting switch
		{
			"AccountId"        => new PrintOptions { AccountId = "sales" },
			"AccountingUserId" => new PrintOptions { AccountingUserId = "pat" },
			"BannerPages"      => new PrintOptions { BannerPages = BannerPages.None },
			"Darkness"         => new PrintOptions { Darkness = 10 },
			"PrintSpeed"       => new PrintOptions { PrintSpeed = 101.6 },
			"MediaTracking"    => new PrintOptions { MediaTracking = MediaTracking.Gap },
			_                  => new PrintOptions { OptimizeFor = ContentOptimization.Photo },
		};

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(WindowsPrinterOfficeSettingsTests.CreatePdf()), options, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("PrintOptions." + setting, exception.Message, StringComparison.Ordinal);
		Assert.Contains("'Office'", exception.Message, StringComparison.Ordinal);
		Assert.Null(this.gdi.LastRequest);
	}

	[Theory]
	[InlineData("Hold", "PrintOptions.Hold")]
	[InlineData("Priority", "PrintOptions.Priority")]
	[InlineData("Booklet", "PrintOptions.Booklet")]
	[InlineData("PagesPerSheet", "PrintOptions.PagesPerSheet")]
	[InlineData("ColorMode", "PrintOptions.ColorMode = Auto")]
	[InlineData("InputTray", "PrintOptions.InputTray")]
	[InlineData("OutputFile", "PrintOptions.OutputFile")]
	[InlineData("VendorOption", "windows:feature:psk:PageOutputQuality")]
	[InlineData("Raw", "Raw")]
	public async Task GivenAnIppPrinterThatTakesAccountsWhenTheJobSetsWhatKeepsItOffThenTheRefusalNamesWhat(string other, string named)
	{
		// Arrange — the printer takes the account, and SupportsAccountId says so, but the job also needs what only the
		// queue gives, or what the printer can't do (S-01 of the ADR 0084 audit)
		this.AddPrinter(takesAccounts: true);
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetCapabilities(WindowsPrinterOfficeSettingsTests.PrinterName, new WindowsCapabilitiesRecord { CanDuplex = true });
		WindowsPrinter printer = this.CreatePrinter(spool: spool);
		PrintOptions account = new PrintOptions { AccountId = "sales" };

		PrintOptions options = other switch
		{
			"Hold"          => account with { Hold = true },
			"Priority"      => account with { Priority = 80 },
			"Booklet"       => account with { Booklet = true },
			"PagesPerSheet" => account with { PagesPerSheet = 2 },
			"ColorMode"     => account with { ColorMode = ColorMode.Auto },
			"InputTray"     => account with { InputTray = new InputTray { Id = "1", Name = "Tray 1" } },
			"OutputFile"    => account with { OutputFile = "out.pdf" },
			"VendorOption"  => account with { VendorOptions = new Dictionary<string, string> { ["windows:feature:psk:PageOutputQuality"] = "psk:High" } },
			_               => account,
		};

		PrintContent content = other == "Raw"
			? PrintContent.FromRaw(new MemoryStream([0x1B, 0x40]))
			: PrintContent.FromPdf(WindowsPrinterOfficeSettingsTests.CreatePdf());

		// Act
		Func<Task> submit = () => printer.SubmitAsync(content, options, TestContext.Current.CancellationToken);

		// Assert — it says why, rather than to turn on what is on and reach what can be reached
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("PrintOptions.AccountId", exception.Message, StringComparison.Ordinal);
		Assert.Contains(named, exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("PrintPdfOverIpp", exception.Message, StringComparison.Ordinal);
		Assert.Null(this.gdi.LastRequest);
	}

	[Fact]
	public async Task GivenAnIppPrinterWhenAPinIsSetWithAHoldItCantDoThenTheRefusalNamesTheHold()
	{
		// Arrange
		this.AddPrinter(takesAccounts: true);
		WindowsPrinter printer = this.CreatePrinter();
		PrintOptions options = new PrintOptions { ReleasePin = "1234", Hold = true };

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(WindowsPrinterOfficeSettingsTests.CreatePdf()), options, TestContext.Current.CancellationToken);

		// Assert
		PrintException exception = await Assert.ThrowsAsync<PrintException>(submit);
		Assert.Contains("PrintOptions.ReleasePin", exception.Message, StringComparison.Ordinal);
		Assert.Contains("PrintOptions.Hold", exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("1234", exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("PrintPdfOverIpp", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenAnIppPrinterThatCantTakeTheJobAsRasterWhenAnAccountIsSetThenTheRefusalGivesItsReason()
	{
		// Arrange — text is sent as raster, which needs a paper size, and the printer lists no default
		this.AddPrinter(takesAccounts: true);
		WindowsPrinter printer = this.CreatePrinter();
		PrintOptions options = new PrintOptions { AccountId = "sales" };

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromText("Hello"), options, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("PrintOptions.AccountId", exception.Message, StringComparison.Ordinal);
		Assert.Contains("PrintOptions.MediaSize", exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("PrintPdfOverIpp", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenNoIppPrinterWhenAnAccountIsSetWithAHoldThenTheRefusalStillSaysHowToReachOne()
	{
		// Arrange — nothing kept the job off a printer there is none of
		WindowsPrinter printer = this.CreatePrinter(withRoute: false);
		PrintOptions options = new PrintOptions { AccountId = "sales", Hold = true };

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(WindowsPrinterOfficeSettingsTests.CreatePdf()), options, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("PrintPdfOverIpp", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenNoIppPrinterWhenAPinIsSetThenRefusedAsTheVendorOptionIs()
	{
		// Arrange
		WindowsPrinter printer = this.CreatePrinter(withRoute: false);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(WindowsPrinterOfficeSettingsTests.CreatePdf()), new PrintOptions { ReleasePin = "4711" }, TestContext.Current.CancellationToken);

		// Assert
		PrintException exception = await Assert.ThrowsAsync<PrintException>(submit);
		Assert.Contains("PrintOptions.ReleasePin", exception.Message, StringComparison.Ordinal);
		Assert.Contains("for anyone to collect", exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("4711", exception.Message, StringComparison.Ordinal);
		Assert.Null(this.gdi.LastRequest);
	}

	[Fact]
	public async Task GivenAnIppPrinterOverPlainIppWhenAPinIsSetThenRefusedRatherThanLeftToTheQueue()
	{
		// Arrange — it takes a PIN, but plain IPP would show it to anyone watching (D2)
		this.AddPrinter(takesAccounts: true);
		WindowsPrinter printer = this.CreatePrinter();

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(WindowsPrinterOfficeSettingsTests.CreatePdf()), new PrintOptions { ReleasePin = "4711" }, TestContext.Current.CancellationToken);

		// Assert
		PrintException exception = await Assert.ThrowsAsync<PrintException>(submit);
		Assert.Contains("AllowJobPasswordOverPlainIpp", exception.Message, StringComparison.Ordinal);
		Assert.Null(this.client.LastPrintJobRequest);
		Assert.Null(this.gdi.LastRequest);
	}

	[Fact]
	public async Task GivenAnIppPrinterWhenCapabilitiesAreReadThenTheseSettingsAreItsOwn()
	{
		// Arrange
		this.AddPrinter(takesAccounts: true);
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetCapabilities(WindowsPrinterOfficeSettingsTests.PrinterName, new WindowsCapabilitiesRecord());
		WindowsPrinter printer = this.CreatePrinter(spool: spool);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert — the label settings read raw, which the route's typed query can't carry
		Assert.Equal(60, capabilities.DarknessLevels);
		Assert.Equal([new PrintSpeedRange { MinMillimetersPerSecond = 25.4, MaxMillimetersPerSecond = 304.8 }], capabilities.PrintSpeeds);
		Assert.Equal([MediaTracking.Gap, MediaTracking.Mark], capabilities.MediaTrackings);
		Assert.Equal(8, capabilities.MaxReleasePinLength);
		Assert.True(capabilities.SupportsAccountId);
		Assert.True(capabilities.SupportsAccountingUserId);
		Assert.Equal([BannerPages.None, BannerPages.Start], capabilities.BannerPages);
		Assert.Equal([ContentOptimization.Text, ContentOptimization.Photo], capabilities.ContentOptimizations);
	}

	[Fact]
	public async Task GivenAQueueInFrontOfACupsServerWhenItsCapabilitiesAreReadThenEveryBannerItPrintsIsListed()
	{
		// Arrange — the queue's IPP printer is a CUPS queue, known by its printer-type (S-03 of the ADR 0084 audit)
		this.AddCupsPrinter();
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetCapabilities(WindowsPrinterOfficeSettingsTests.PrinterName, new WindowsCapabilitiesRecord());
		WindowsPrinter printer = this.CreatePrinter(spool: spool);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([BannerPages.None, BannerPages.Start, BannerPages.End, BannerPages.Both], capabilities.BannerPages);
	}

	[Fact]
	public async Task GivenAQueueInFrontOfACupsServerWhenAnEndBannerIsAskedForThenCupsNamesGoOverIpp()
	{
		// Arrange
		this.AddCupsPrinter();
		WindowsPrinter printer = this.CreatePrinter();

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(WindowsPrinterOfficeSettingsTests.CreatePdf()), new PrintOptions { BannerPages = BannerPages.End }, TestContext.Current.CancellationToken);

		// Assert
		IppAttribute[] sheets = this.client.LastVendorAttributes!.Job.Where(attribute => attribute.Name == "job-sheets").ToArray();
		Assert.Equal(["none", "standard"], sheets.Select(attribute => (string)attribute.Value));
		Assert.All(sheets, attribute => Assert.Equal(Tag.NameWithoutLanguage, attribute.Tag));
		Assert.Null(this.gdi.LastRequest);
	}

	[Fact]
	public async Task GivenNoIppPrinterWhenCapabilitiesAreReadThenNoneOfTheseSettingsAreListed()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetCapabilities(WindowsPrinterOfficeSettingsTests.PrinterName, new WindowsCapabilitiesRecord());
		WindowsPrinter printer = this.CreatePrinter(withRoute: false, spool: spool);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert — the queue says for certain it can't charge accounts
		Assert.Null(capabilities.MaxReleasePinLength);
		Assert.False(capabilities.SupportsAccountId);
		Assert.False(capabilities.SupportsAccountingUserId);
		Assert.Empty(capabilities.BannerPages);
		Assert.Empty(capabilities.ContentOptimizations);
		Assert.Null(capabilities.DarknessLevels);
		Assert.Empty(capabilities.PrintSpeeds);
		Assert.Empty(capabilities.MediaTrackings);
	}

	[Fact]
	public async Task GivenAnIppPrinterThatTakesLabelSettingsWhenAPdfIsSubmittedThenTheyGoOverIpp()
	{
		// Arrange
		this.AddPrinter(takesAccounts: false);
		WindowsPrinter printer = this.CreatePrinter();
		PrintOptions options = new PrintOptions { Darkness = 15, PrintSpeed = 76.2, MediaTracking = MediaTracking.Mark };

		// Act
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(WindowsPrinterOfficeSettingsTests.CreatePdf()), options, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("ipp:77", job.Id);
		IppVendorAttributes sent = this.client.LastVendorAttributes!;
		Assert.Contains(sent.Job, attribute => attribute.Name == "print-darkness" && (int)attribute.Value == 15);
		Assert.Contains(sent.Job, attribute => attribute.Name == "print-speed" && (int)attribute.Value == 7620);
		Assert.Contains(sent.MediaColMembers, attribute => (attribute.Value as string) == "mark");
		Assert.Null(this.gdi.LastRequest);
	}

	[Fact]
	public async Task GivenAnIppPrinterThatCantFindWebsWhenAPdfAsksForWebTrackingThenItsRefusalReachesTheCaller()
	{
		// Arrange — the queue can't track labels either, so the job mustn't go to it
		this.AddPrinter(takesAccounts: false);
		WindowsPrinter printer = this.CreatePrinter();

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(WindowsPrinterOfficeSettingsTests.CreatePdf()), new PrintOptions { MediaTracking = MediaTracking.Web }, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAnyAsync<NotSupportedException>(submit);
		Assert.Contains("printer.local", exception.Message, StringComparison.Ordinal);
		Assert.Null(this.client.LastPrintJobRequest);
		Assert.Null(this.gdi.LastRequest);
	}

	[Fact]
	public void GivenAnyQueueWhenItsAppliedOptionsAreReadThenTheyIncludeTheLabelSettings()
	{
		// Arrange
		WindowsPrinter printer = this.CreatePrinter(withRoute: false);

		// Act
		PrintOptionKinds applied = printer.AppliedOptions;

		// Assert — applied through the IPP printer, and refused without one
		PrintOptionKinds label = PrintOptionKinds.Darkness | PrintOptionKinds.PrintSpeed | PrintOptionKinds.MediaTracking;
		Assert.Equal(label, applied & label);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.route.Dispose();
	}

	/// <summary>
	/// Creates a small stand-in PDF.
	/// </summary>
	/// <returns>The stream, at its start.</returns>
	private static MemoryStream CreatePdf()
	{
		return new MemoryStream([0x25, 0x50, 0x44, 0x46, 0x2D]);
	}

	/// <summary>
	/// Adds the queue's IPP printer, taking PDF, a PIN of up to 8 digits, a start banner, and text and photo
	/// optimisation, as both its typed and its raw attributes say; and, in its raw attributes only, as SharpIppNext
	/// models none of them, 60 darkness steps, one to twelve inches a second, and gap and mark tracking.
	/// </summary>
	/// <param name="takesAccounts">Whether it takes an account and the person charged.</param>
	private void AddPrinter(bool takesAccounts)
	{
		PrinterDescriptionAttributes attributes = new PrinterAttributesBuilder().WithDocumentFormats("application/pdf").Build();
		attributes.JobPasswordSupported = new IppValue<int>(8);
		attributes.JobAccountIdSupported = new IppValue<bool>(takesAccounts);
		attributes.JobAccountingUserIdSupported = new IppValue<bool>(takesAccounts);
		attributes.JobSheetsSupported = new IppValue<JobSheets[]>([new JobSheets("none"), new JobSheets("job-start-sheet")]);
		attributes.PrintContentOptimizeSupported = new IppValue<PrintContentOptimize[]>([new PrintContentOptimize("text"), new PrintContentOptimize("photo")]);
		this.client.AddPrinter(WindowsPrinterOfficeSettingsTests.PrinterUri, attributes);

		this.client.SetAttributeList
		(
			WindowsPrinterOfficeSettingsTests.PrinterUri,
			[
				new IppAttribute(Tag.Integer, "job-password-supported", 8),
				new IppAttribute(Tag.Boolean, "job-account-id-supported", takesAccounts),
				new IppAttribute(Tag.Boolean, "job-accounting-user-id-supported", takesAccounts),
				new IppAttribute(Tag.Keyword, "job-sheets-supported", "none"),
				new IppAttribute(Tag.Keyword, "job-sheets-supported", "job-start-sheet"),
				new IppAttribute(Tag.Keyword, "print-content-optimize-supported", "text"),
				new IppAttribute(Tag.Keyword, "print-content-optimize-supported", "photo"),
				new IppAttribute(Tag.Integer, "print-darkness-supported", 60),
				new IppAttribute(Tag.RangeOfInteger, "print-speed-supported", new SharpIpp.Protocol.Models.Range(2540, 30480)),
				new IppAttribute(Tag.Keyword, "media-tracking-supported", "gap"),
				new IppAttribute(Tag.Keyword, "media-tracking-supported", "mark"),
			]
		);
	}

	/// <summary>
	/// Adds the queue's IPP printer as a CUPS queue: taking PDF, listing CUPS's banner names, and its printer-type,
	/// which SharpIppNext reads only raw.
	/// </summary>
	private void AddCupsPrinter()
	{
		PrinterDescriptionAttributes attributes = new PrinterAttributesBuilder().WithDocumentFormats("application/pdf").Build();
		attributes.JobSheetsSupported = new IppValue<JobSheets[]>([new JobSheets("none"), new JobSheets("standard")]);
		this.client.AddPrinter(WindowsPrinterOfficeSettingsTests.PrinterUri, attributes);

		this.client.SetAttributeList
		(
			WindowsPrinterOfficeSettingsTests.PrinterUri,
			[
				new IppAttribute(Tag.NameWithoutLanguage, "job-sheets-supported", "none"),
				new IppAttribute(Tag.NameWithoutLanguage, "job-sheets-supported", "standard"),
				new IppAttribute(Tag.Enum, "printer-type", 8581196),
			]
		);
	}

	/// <summary>
	/// Creates the queue under test.
	/// </summary>
	/// <param name="withRoute">Whether its jobs may go to its IPP printer.</param>
	/// <param name="spool">The spooler, if not a new fake.</param>
	/// <returns>The printer.</returns>
	private WindowsPrinter CreatePrinter(bool withRoute = true, FakeWinSpool? spool = null)
	{
		WindowsPrintContextBuilder builder = new WindowsPrintContextBuilder()
			.WithSpool(spool ?? new FakeWinSpool())
			.WithGdi(this.gdi)
			.WithPdfRasterizer(this.rasterizer);

		if (withRoute)
		{
			builder.WithIppRoute(this.route);
		}

		PrinterInfo info = new PrinterInfo { Id = "windows:" + WindowsPrinterOfficeSettingsTests.PrinterName, Name = WindowsPrinterOfficeSettingsTests.PrinterName };

		return new WindowsPrinter(builder.Build(), WindowsPrinterOfficeSettingsTests.PrinterName, null, WindowsPrinterOfficeSettingsTests.PortName, info);
	}
}
