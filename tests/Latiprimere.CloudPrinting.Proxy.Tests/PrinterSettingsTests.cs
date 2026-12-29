using Latiprimere.CloudPrinting.Proxy.Tests.Fakes;
using Latiprimere.CloudPrinting.Server.Tests.Fakes;
using Latiprimere.Ipp.Raw;
using Latiprimere.Outbox.Tests.Fakes;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.CloudPrinting.Proxy.Tests;

/// <summary>
/// Tests for what a printer in the office can do reaching the cloud, and a job's settings coming back unchanged.
/// </summary>
public sealed class PrinterSettingsTests : IDisposable
{
	private static readonly PageMargins Margins = new PageMargins { TopMillimeters = 4.23, BottomMillimeters = 4.23, LeftMillimeters = 3, RightMillimeters = 3 };

	private static readonly PrinterCapabilities Everything = new PrinterCapabilities
	{
		DocumentFormats      = [DocumentFormat.Pdf, DocumentFormat.Jpeg, DocumentFormat.Png, DocumentFormat.Text],
		MediaSizes           = [MediaSize.A4, MediaSize.Photo4x6],
		DefaultMediaSize     = MediaSize.A4,
		CustomMediaSizes     = [new MediaSizeRange { MinWidthMillimeters = 50, MaxWidthMillimeters = 216, MinHeightMillimeters = 80, MaxHeightMillimeters = 356 }],
		PrintableAreas       =
		[
			new PrintableArea { Size = MediaSize.A4, Margins = PrinterSettingsTests.Margins },
			new PrintableArea { Size = MediaSize.Photo4x6, Margins = PrinterSettingsTests.Margins, CanPrintBorderless = true }
		],
		DuplexModes          = [DuplexMode.OneSided, DuplexMode.LongEdge, DuplexMode.ShortEdge],
		DefaultDuplexMode    = DuplexMode.LongEdge,
		ColorModes           = [ColorMode.Color, ColorMode.Monochrome],
		DefaultColorMode     = ColorMode.Color,
		MaxCopies            = 50,
		Orientations         = [PageOrientation.Portrait, PageOrientation.Landscape],
		InputTrays           = [new InputTray { Id = "tray-2", Name = "Tray 2" }, new InputTray { Id = "15", Name = "Lade één" }, new InputTray { Id = "16", Name = "Lade één" }],
		MediaTypes           = [new MediaType { Id = "photographic-glossy", Name = "Glossy" }],
		PrintQualities       = [PrintQuality.Draft, PrintQuality.High],
		DefaultPrintQuality  = PrintQuality.Draft,
		Resolutions          = [PrintResolution.Symmetric(300), new PrintResolution(1200, 600)],
		DefaultResolution    = PrintResolution.Symmetric(300),
		PagesPerSheet        = [1, 2, 4],
		Finishings           = [Finishing.Staple, Finishing.PunchDualLeft],
		OutputBins           = [new OutputBin { Id = "face-down", Name = "Face down" }],
		SupportsPageRanges   = true,
		BannerPages          = [BannerPages.None, BannerPages.Start],
		ContentOptimizations = [ContentOptimization.Text, ContentOptimization.Photo],
		DarknessLevels       = 30,
		PrintSpeeds          = [new PrintSpeedRange { MinMillimetersPerSecond = 50.8, MaxMillimetersPerSecond = 152.4 }],
		MediaTrackings       = [MediaTracking.Gap, MediaTracking.Mark],
		VendorOptions        =
		[
			new VendorOption
			{
				Key          = "ipp:x-toner-save",
				DisplayName  = "Save toner",
				Choices      = [new VendorOptionChoice { Value = "on", DisplayName = "On" }, new VendorOptionChoice { Value = "off", DisplayName = "Off" }],
				DefaultValue = "off"
			},
			new VendorOption { Key = "cups:InputSlot", DisplayName = "Tray", Choices = [new VendorOptionChoice { Value = "a", DisplayName = "A" }] }
		]
	};

	private readonly TemporaryFolder cloud = new TemporaryFolder();   // The cloud end's folder
	private readonly ProxyTestOffice office = new ProxyTestOffice();  // The office

	[Fact]
	public async Task GivenAPrinterWithManySettingsWhenSharedThenTheCloudShowsTheSame()
	{
		// Arrange
		this.office.Printer.Capabilities = PrinterSettingsTests.Everything;
		this.office.Printer.Supplies = [new PrinterSupply { Name = "Black", Type = "toner", Level = 40, Colors = ["#000000"] }];
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);

		// Act
		IPrinter printer = await host.Catalog.GetPrinterAsync("cloud:amsterdam/labels", TestContext.Current.CancellationToken);
		PrinterCapabilities shown = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);
		PrinterStatus status = await printer.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		PrinterCapabilities sent = PrinterSettingsTests.Everything;
		Assert.Equal("Example LaserPrinter 9", printer.Info.MakeAndModel);
		Assert.Equal("First floor", printer.Info.Location);
		Assert.Equal(sent.DocumentFormats, shown.DocumentFormats);
		Assert.Equal(sent.MediaSizes, shown.MediaSizes);
		Assert.Equal(sent.DefaultMediaSize, shown.DefaultMediaSize);
		Assert.Equal(sent.CustomMediaSizes, shown.CustomMediaSizes);
		Assert.Equal(sent.PrintableAreas, shown.PrintableAreas);
		Assert.Equal(sent.DuplexModes, shown.DuplexModes);
		Assert.Equal(sent.DefaultDuplexMode, shown.DefaultDuplexMode);
		Assert.Equal(sent.ColorModes.Order(), shown.ColorModes.Order());
		Assert.Equal(sent.DefaultColorMode, shown.DefaultColorMode);
		Assert.Equal(sent.MaxCopies, shown.MaxCopies);
		Assert.Equal(sent.Orientations, shown.Orientations);
		Assert.Equal(["tray-2", "lade-een", "lade-een-16"], shown.InputTrays.Select(tray => tray.Id));
		Assert.Equal(sent.MediaTypes.Select(type => type.Id), shown.MediaTypes.Select(type => type.Id));
		Assert.Equal(sent.PrintQualities, shown.PrintQualities);
		Assert.Equal(sent.DefaultPrintQuality, shown.DefaultPrintQuality);
		Assert.Equal(sent.Resolutions, shown.Resolutions);
		Assert.Equal(sent.DefaultResolution, shown.DefaultResolution);
		Assert.Equal(sent.PagesPerSheet, shown.PagesPerSheet);
		Assert.Equal(sent.Finishings, shown.Finishings);
		Assert.Equal(sent.OutputBins.Select(bin => bin.Id), shown.OutputBins.Select(bin => bin.Id));
		Assert.Equal(sent.SupportsPageRanges, shown.SupportsPageRanges);
		Assert.Equal(sent.BannerPages, shown.BannerPages);
		Assert.Equal(sent.ContentOptimizations, shown.ContentOptimizations);
		Assert.Equal(sent.DarknessLevels, shown.DarknessLevels);
		Assert.Equal(sent.PrintSpeeds, shown.PrintSpeeds);
		Assert.Equal(sent.MediaTrackings, shown.MediaTrackings);

		VendorOption saving = Assert.Single(shown.VendorOptions, option => option.Key == "ipp:x-toner-save");
		Assert.Equal(["on", "off"], saving.Choices.Select(choice => choice.Value));
		Assert.Equal("off", saving.DefaultValue);
		Assert.DoesNotContain(shown.VendorOptions, option => option.Key.Contains("InputSlot", StringComparison.Ordinal));

		Assert.NotEqual(true, shown.SupportsHoldingJobs);
		Assert.NotEqual(true, shown.SupportsJobPriority);
		Assert.Null(shown.MaxReleasePinLength);
		Assert.Equal(40, Assert.Single(status.Supplies).Level);
	}

	[Fact]
	public async Task GivenAJobWithManySettingsWhenPrintedThenTheOfficesPrinterGetsTheSame()
	{
		// Arrange
		this.office.Printer.Capabilities = PrinterSettingsTests.Everything;
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);

		PrintOptions[] asked =
		[
			new PrintOptions(),
			new PrintOptions
			{
				JobName       = "Bon één",
				Copies        = 3,
				Collate       = true,
				PageRanges    = [new PageRange(1, 2), new PageRange(5, 5)],
				Quality       = PrintQuality.High,
				Finishings    = [Finishing.Staple, Finishing.PunchDualLeft],
				OutputBin     = new OutputBin { Id = "face-down", Name = "Face down" },
				MediaType     = new MediaType { Id = "photographic-glossy", Name = "Glossy" },
				MediaSize     = MediaSize.A4,
				InputTray     = new InputTray { Id = "16", Name = "Lade één" },
				Resolution    = new PrintResolution(1200, 600),
				PagesPerSheet = 2,
				BannerPages   = BannerPages.Start,
				OptimizeFor   = ContentOptimization.Photo,
				Darkness      = -20,
				PrintSpeed    = 101.6,
				MediaTracking = MediaTracking.Mark,
				Duplex        = DuplexMode.ShortEdge,
				Orientation   = PageOrientation.Landscape,
				ColorMode     = ColorMode.Monochrome,
				VendorOptions = new Dictionary<string, string> { ["ipp:x-toner-save"] = "on" }
			},
			new PrintOptions { MediaSize = MediaSize.Photo4x6, Borderless = true },
			new PrintOptions { MediaSize = MediaSize.Custom(100, 150), Collate = false, Copies = 2 }
		];

		// Act
		foreach (PrintOptions options in asked)
		{
			// The cloud knows the tray by the name it was given there
			InputTray? tray = options.InputTray is null ? null : new InputTray { Id = "lade-een-16", Name = "Lade een 16" };
			IPrintJob job = await host.PrintAsync(options: options with { InputTray = tray }, cancellationToken: TestContext.Current.CancellationToken);
			await Eventually.StandsAsync(job, PrintJobState.Completed);
		}

		// Assert
		PrintOptions[] got = this.office.Printer.Printed.Select(printed => printed.Options).ToArray();
		Assert.Equal(asked.Length, got.Length);

		foreach ((PrintOptions wanted, PrintOptions gotten) in asked.Zip(got))
		{
			Assert.Equivalent(wanted with { JobName = gotten.JobName }, gotten, strict: true);
		}

		Assert.Equal("Bon één", got[1].JobName);
	}

	[Fact]
	public async Task GivenAClientThatSaysThePrintersOwnMarginsWhenItPrintsThenTheOfficePrintsIt()
	{
		// Arrange: as CUPS does with a driver of its own
		this.office.Printer.Capabilities = PrinterSettingsTests.Everything;
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		PrintClient client = host.ConnectClient("shop", "amsterdam");

		IppAttributeSet settings = new IppAttributeSet()
			.Add(Tag.Integer, "copies", 2)
			.Add
			(
				"media-col",
				new IppAttributeSet()
					.Add("media-size", new IppAttributeSet().Add(Tag.Integer, "x-dimension", 21000).Add(Tag.Integer, "y-dimension", 29700))
					.Add(Tag.Keyword, "media-source", "tray-2")
					.Add(Tag.Integer, "media-top-margin", 423)
					.Add(Tag.Integer, "media-bottom-margin", 423)
					.Add(Tag.Integer, "media-left-margin", 300)
					.Add(Tag.Integer, "media-right-margin", 299)
			);

		// Act
		OfficeAnswer answer = await client.PrintAsync(job: settings, cancellationToken: TestContext.Current.CancellationToken);
		await Eventually.TrueAsync(() => !this.office.Printer.Printed.IsEmpty, "the job was printed");

		// Assert
		Assert.Equal(IppStatusCode.SuccessfulOk, answer.Status);
		PrintOptions options = Assert.Single(this.office.Printer.Printed).Options;
		Assert.Equal(2, options.Copies);
		Assert.Equal(MediaSize.A4, options.MediaSize);
		Assert.Equal("tray-2", options.InputTray?.Id);
		Assert.False(options.Borderless);
	}

	[Fact]
	public async Task GivenAPrinterThatLosesASettingWhenDescribedAgainThenTheCloudNoLongerShowsIt()
	{
		// Arrange
		this.office.Printer.Capabilities = PrinterSettingsTests.Everything;
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		IPrinter printer;

		await using (CloudPrintProxy first = await this.office.StartAsync(host))
		{
			await Eventually.StandsAsync(first, SharedPrinterState.Connected);
			printer = await host.Catalog.GetPrinterAsync("cloud:amsterdam/labels", TestContext.Current.CancellationToken);
			Assert.NotEmpty((await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken)).Finishings);
		}

		// Act: it changes while the proxy is stopped, and then again while it runs
		this.office.Printer.Capabilities = PrinterSettingsTests.Everything with { Finishings = [] };
		await using CloudPrintProxy proxy = await this.office.StartAsync(host, timings: ProxyTestOffice.Timings with { DescribeInterval = TimeSpan.Zero });
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		PrinterCapabilities restarted = await PrinterSettingsTests.ReadAsync(host);
		this.office.Printer.Capabilities = PrinterSettingsTests.Everything with { Finishings = [], MediaTypes = [] };
		await Eventually.TrueAsync(async () => (await PrinterSettingsTests.ReadAsync(host)).MediaTypes.Count == 0, "the kinds of paper to go");

		// Assert
		Assert.Empty(restarted.Finishings);
		Assert.NotEmpty(restarted.MediaTypes);
		Assert.Equal(PrinterSettingsTests.Everything.MediaSizes, (await PrinterSettingsTests.ReadAsync(host)).MediaSizes);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.office.Dispose();
		this.cloud.Dispose();
	}

	private static async Task<PrinterCapabilities> ReadAsync(CloudTestHost host)
	{
		// Looked up again, as a printer may remember what it can do
		IPrinter printer = await host.Catalog.GetPrinterAsync("cloud:amsterdam/labels", TestContext.Current.CancellationToken);

		return await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);
	}
}
