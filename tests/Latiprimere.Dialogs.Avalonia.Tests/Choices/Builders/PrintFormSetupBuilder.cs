using Latiprimere.Dialogs.Avalonia.Choices;

namespace Latiprimere.Dialogs.Avalonia.Tests.Choices.Builders;

/// <summary>
/// Builds what a form is made from: by default, a printer that applies every setting and says nothing about itself, a PDF,
/// and an app that wants every setting offered.
/// </summary>
internal sealed class PrintFormSetupBuilder
{
	/// <summary>Every setting there is.</summary>
	public static readonly PrintOptionKinds AllKinds = Enum.GetValues<PrintOptionKinds>().Aggregate((all, kind) => all | kind);

	private string printerId = "ipp:ipp://printer.example/ipp/print";              // A network printer
	private PrinterCapabilities capabilities = new PrinterCapabilities();           // Says nothing
	private PrintOptionKinds applied = PrintFormSetupBuilder.AllKinds;              // Applies everything
	private PrintOptionKinds offered = OptionGroups.All;                            // The app wants everything
	private PrintOptions start = PrintOptions.Default;                              // Nothing set
	private DocumentFormat? format = DocumentFormat.Pdf;                            // An ordinary document

	/// <summary>Gets a printer that has every setting.</summary>
	public static PrinterCapabilities EverythingPrinter
	{
		get
		{
			return new PrinterCapabilities
			{
				MediaSizes = [MediaSize.A4, MediaSize.A5, MediaSize.Letter],
				DefaultMediaSize = MediaSize.A4,
				CustomMediaSizes =
				[
					new MediaSizeRange
					{
						MinWidthMillimeters = 50,
						MaxWidthMillimeters = 216,
						MinHeightMillimeters = 80,
						MaxHeightMillimeters = 356
					}
				],
				DuplexModes = [DuplexMode.OneSided, DuplexMode.LongEdge, DuplexMode.ShortEdge],
				DefaultDuplexMode = DuplexMode.OneSided,
				ColorModes = [ColorMode.Color, ColorMode.Monochrome],
				DefaultColorMode = ColorMode.Color,
				MaxCopies = 99,
				Orientations = [PageOrientation.Portrait, PageOrientation.Landscape],
				InputTrays = [new InputTray { Id = "tray-1", Name = "Tray 1" }, new InputTray { Id = "tray-2", Name = "Tray 2" }],
				PrintableAreas = [PrintFormSetupBuilder.MakeArea(MediaSize.A4, true), PrintFormSetupBuilder.MakeArea(MediaSize.A5, false)],
				MediaTypes = [new MediaType { Id = "stationery", Name = "Plain" }, new MediaType { Id = "labels", Name = "Labels" }],
				PrintQualities = [PrintQuality.Draft, PrintQuality.Normal, PrintQuality.High],
				DefaultPrintQuality = PrintQuality.Normal,
				Resolutions = [PrintResolution.Symmetric(300), PrintResolution.Symmetric(600)],
				DefaultResolution = PrintResolution.Symmetric(600),
				PagesPerSheet = [1, 2, 4],
				Finishings = [Finishing.Staple, Finishing.Punch],
				OutputBins = [new OutputBin { Id = "face-down", Name = "Top" }, new OutputBin { Id = "face-up", Name = "Rear" }],
				SupportsHoldingJobs = true,
				SupportsJobPriority = true,
				MaxReleasePinLength = 4,
				SupportsAccountId = true,
				SupportsAccountingUserId = true,
				BannerPages = [BannerPages.None, BannerPages.Start],
				ContentOptimizations = [ContentOptimization.Text, ContentOptimization.Photo],
				SupportsBooklet = true,
				DarknessLevels = 30,
				PrintSpeeds = [new PrintSpeedRange { MinMillimetersPerSecond = 50, MaxMillimetersPerSecond = 200 }],
				MediaTrackings = [MediaTracking.Gap, MediaTracking.Mark],
				VendorOptions = [PrintFormSetupBuilder.InkOption]
			};
		}
	}

	/// <summary>Gets a setting of the printer's own, with two choices.</summary>
	public static VendorOption InkOption
	{
		get
		{
			return new VendorOption
			{
				Key = "ipp:ink-saving",
				DisplayName = "Ink saving",
				Choices =
				[
					new VendorOptionChoice { Value = "on", DisplayName = "On" },
					new VendorOptionChoice { Value = "off", DisplayName = "Off" }
				],
				DefaultValue = "off"
			};
		}
	}

	/// <summary>Gets options that set everything the dialog can offer, all of which <see cref="EverythingPrinter"/> takes.</summary>
	/// <remarks>All but a booklet, which excludes some of the others.</remarks>
	public static PrintOptions EverythingSet
	{
		get
		{
			return new PrintOptions
			{
				JobName = "Invoice",
				Copies = 3,
				Collate = false,
				PageRanges = [new PageRange(1, 3), new PageRange(7, int.MaxValue)],
				MediaSize = MediaSize.A4,
				Orientation = PageOrientation.Landscape,
				ColorMode = ColorMode.Monochrome,
				Duplex = DuplexMode.LongEdge,
				InputTray = new InputTray { Id = "tray-2", Name = "Tray 2" },
				MediaType = new MediaType { Id = "labels", Name = "Labels" },
				Quality = PrintQuality.High,
				Resolution = PrintResolution.Symmetric(300),
				PagesPerSheet = 4,
				Borderless = true,
				Scaling = ScalingMode.Fill,
				Finishings = [Finishing.Punch],
				OutputBin = new OutputBin { Id = "face-up", Name = "Rear" },
				ReleasePin = "1234",
				AccountId = "Sales",
				AccountingUserId = "sam",
				BannerPages = BannerPages.Start,
				OptimizeFor = ContentOptimization.Photo,
				Hold = true,
				Priority = 70,
				Darkness = 20,
				PrintSpeed = 101.6,
				MediaTracking = MediaTracking.Mark,
				VendorOptions = new Dictionary<string, string> { ["ipp:ink-saving"] = "on", ["cups:unlisted"] = "kept" }
			};
		}
	}

	/// <summary>Makes a paper's printable area.</summary>
	public static PrintableArea MakeArea(MediaSize size, bool canPrintBorderless)
	{
		return new PrintableArea
		{
			Size = size,
			Margins = new PageMargins { TopMillimeters = 3, RightMillimeters = 3, BottomMillimeters = 3, LeftMillimeters = 3 },
			CanPrintBorderless = canPrintBorderless
		};
	}

	/// <summary>Sets the printer's ID.</summary>
	public PrintFormSetupBuilder WithPrinterId(string id)
	{
		this.printerId = id;

		return this;
	}

	/// <summary>Sets what the printer can do.</summary>
	public PrintFormSetupBuilder WithCapabilities(PrinterCapabilities capabilities)
	{
		this.capabilities = capabilities;

		return this;
	}

	/// <summary>Sets the settings the print system applies.</summary>
	public PrintFormSetupBuilder WithApplied(PrintOptionKinds kinds)
	{
		this.applied = kinds;

		return this;
	}

	/// <summary>Sets the settings the app wants offered.</summary>
	public PrintFormSetupBuilder WithOffered(PrintOptionKinds kinds)
	{
		this.offered = kinds;

		return this;
	}

	/// <summary>Sets the values to start from.</summary>
	public PrintFormSetupBuilder WithStart(PrintOptions options)
	{
		this.start = options;

		return this;
	}

	/// <summary>Sets the document's format.</summary>
	public PrintFormSetupBuilder WithFormat(DocumentFormat? format)
	{
		this.format = format;

		return this;
	}

	/// <summary>Builds the setup.</summary>
	public PrintFormSetup Build()
	{
		return new PrintFormSetup
		{
			PrinterId = this.printerId,
			Capabilities = this.capabilities,
			Applied = this.applied,
			Offered = this.offered,
			Start = this.start,
			Format = this.format
		};
	}

	/// <summary>Makes the form.</summary>
	public PrintForm BuildForm()
	{
		return new PrintForm(this.Build());
	}
}
