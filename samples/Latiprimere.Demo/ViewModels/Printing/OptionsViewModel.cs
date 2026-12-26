using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// The Print tab's Options column: a control for each of <see cref="PrintOptions"/>' settings, built from the
/// printer's capabilities, each starting at the printer's default so that nothing is set until it is changed. A
/// setting the print system doesn't apply (<see cref="IPrinter.AppliedOptions"/>) is disabled.
/// </summary>
internal sealed partial class OptionsViewModel : ObservableObject
{
	/// <summary>The most copies offered when the printer doesn't say.</summary>
	public const int DefaultMaxCopies = 999;

	/// <summary>The choice for a paper size typed in, rather than listed.</summary>
	public static readonly object CustomSize = new object();

	private const char RangeSeparator = ',';    // Between page ranges, as in "1-3, 7"
	private const char RangeDash = '-';         // Between a range's first and last page

	/// <summary>The common paper sizes, offered when the printer lists none.</summary>
	private static readonly MediaSize[] CommonSizes =
	[
		MediaSize.A4, MediaSize.Letter, MediaSize.A3, MediaSize.A5, MediaSize.A6, MediaSize.Legal, MediaSize.Tabloid,
		MediaSize.Executive, MediaSize.EnvelopeDL, MediaSize.EnvelopeC5, MediaSize.Envelope10, MediaSize.Photo4x6,
		MediaSize.Photo5x7,
	];

	private readonly PrinterCapabilities capabilities; // What the printer can do
	private readonly PrintOptionKinds applied;          // The settings its print system applies
	private readonly IFileDialogs dialogs;              // Asks where to print to a file

	/// <summary>
	/// Initialises a new instance of the <see cref="OptionsViewModel"/> class.
	/// </summary>
	/// <param name="capabilities">What the printer can do.</param>
	/// <param name="applied">The settings its print system applies.</param>
	/// <param name="dialogs">Asks where to print to a file.</param>
	public OptionsViewModel(PrinterCapabilities capabilities, PrintOptionKinds applied, IFileDialogs dialogs)
	{
		ArgumentNullException.ThrowIfNull(capabilities);
		ArgumentNullException.ThrowIfNull(dialogs);

		this.capabilities = capabilities;
		this.applied = applied;
		this.dialogs = dialogs;
		this.JobName = string.Empty;
		this.PageRangesText = string.Empty;
		this.Copies = 1;
		this.CustomWidth = 100;
		this.CustomHeight = 150;

		// The lists, each the printer's own or every value Latiprimere knows
		this.PaperSize = new ChoiceOptionViewModel(
			DemoStrings.OptionPaperSize,
			[
				.. ChoiceOptionViewModel.ListedOrKnown(capabilities.MediaSizes, OptionsViewModel.CommonSizes, size => size.DisplayName),
				new OptionChoice(DemoStrings.CustomSizeChoice, OptionsViewModel.CustomSize),
			],
			this.Applies(PrintOptionKinds.MediaSize));
		this.MediaType = new ChoiceOptionViewModel(
			DemoStrings.OptionMediaType,
			capabilities.MediaTypes.Select(type => new OptionChoice(type.Name, type)),
			this.Applies(PrintOptionKinds.MediaType));
		this.InputTray = new ChoiceOptionViewModel(
			DemoStrings.OptionInputTray,
			capabilities.InputTrays.Select(tray => new OptionChoice(tray.Name, tray)),
			this.Applies(PrintOptionKinds.InputTray));
		this.OutputBin = new ChoiceOptionViewModel(
			DemoStrings.OptionOutputBin,
			capabilities.OutputBins.Select(bin => new OptionChoice(bin.Name, bin)),
			this.Applies(PrintOptionKinds.OutputBin));
		this.Duplex = OptionsViewModel.EnumOption(DemoStrings.OptionDuplex, capabilities.DuplexModes, DuplexMode.PrinterDefault, DisplayNames.For, this.Applies(PrintOptionKinds.Duplex));
		this.Orientation = OptionsViewModel.EnumOption(DemoStrings.OptionOrientation, capabilities.Orientations, PageOrientation.PrinterDefault, DisplayNames.For, this.Applies(PrintOptionKinds.Orientation));
		this.ColorMode = OptionsViewModel.EnumOption(DemoStrings.OptionColorMode, capabilities.ColorModes, Latiprimere.ColorMode.PrinterDefault, DisplayNames.For, this.Applies(PrintOptionKinds.ColorMode));
		this.Quality = OptionsViewModel.EnumOption(DemoStrings.OptionQuality, capabilities.PrintQualities, PrintQuality.PrinterDefault, DisplayNames.For, this.Applies(PrintOptionKinds.Quality));
		this.Resolution = new ChoiceOptionViewModel(
			DemoStrings.OptionResolution,
			capabilities.Resolutions.Select(resolution => new OptionChoice(DemoStrings.FormatResolutionChoice(resolution), resolution)),
			this.Applies(PrintOptionKinds.Resolution));
		this.PagesPerSheet = new ChoiceOptionViewModel(
			DemoStrings.OptionPagesPerSheet,
			OptionsViewModel.PagesPerSheetCounts(capabilities).Select(count => new OptionChoice(count.ToString(CultureInfo.CurrentCulture), count)),
			this.Applies(PrintOptionKinds.PagesPerSheet));
		this.Scaling = OptionsViewModel.EnumOption(DemoStrings.OptionScaling, [], ScalingMode.PrinterDefault, DisplayNames.For, this.Applies(PrintOptionKinds.Scaling), markUnlisted: false);
		this.BannerPages = OptionsViewModel.EnumOption(DemoStrings.OptionBannerPages, capabilities.BannerPages, Latiprimere.BannerPages.PrinterDefault, DisplayNames.For, this.Applies(PrintOptionKinds.BannerPages));
		this.OptimizeFor = OptionsViewModel.EnumOption(DemoStrings.OptionOptimizeFor, capabilities.ContentOptimizations, ContentOptimization.PrinterDefault, DisplayNames.For, this.Applies(PrintOptionKinds.OptimizeFor));
		this.MediaTracking = OptionsViewModel.EnumOption(DemoStrings.OptionMediaTracking, capabilities.MediaTrackings, Latiprimere.MediaTracking.PrinterDefault, DisplayNames.For, this.Applies(PrintOptionKinds.MediaTracking));
		this.AccountId = string.Empty;
		this.AccountingUserId = string.Empty;
		this.ReleasePin = string.Empty;
		this.Collate = new ChoiceOptionViewModel(
			DemoStrings.OptionCollate,
			[new OptionChoice(DemoStrings.CollateOn, true), new OptionChoice(DemoStrings.CollateOff, false)],
			this.Applies(PrintOptionKinds.Collate));

		// Finishings as ticks, and vendor options as editors of their kind
		this.Finishings =
		[
			.. ChoiceOptionViewModel.ListedOrKnown(capabilities.Finishings, Enum.GetValues<Finishing>(), DisplayNames.For)
				.Select(choice => new CheckChoiceViewModel(choice.Label, choice.Value!)),
		];
		this.VendorOptions = [.. capabilities.VendorOptions.Select(option => new VendorOptionEditorViewModel(option))];

		// Every change, however deep, reaches the preview
		foreach (INotifyPropertyChanged part in this.Parts())
		{
			part.PropertyChanged += this.OnPartChanged;
		}
	}

	/// <summary>Occurs when anything that changes the options changes, so the preview follows.</summary>
	public event EventHandler? Changed;

	/// <summary>Gets the paper size.</summary>
	public ChoiceOptionViewModel PaperSize { get; }

	/// <summary>Gets the media type.</summary>
	public ChoiceOptionViewModel MediaType { get; }

	/// <summary>Gets the tray.</summary>
	public ChoiceOptionViewModel InputTray { get; }

	/// <summary>Gets the output bin.</summary>
	public ChoiceOptionViewModel OutputBin { get; }

	/// <summary>Gets one or two sides.</summary>
	public ChoiceOptionViewModel Duplex { get; }

	/// <summary>Gets the orientation.</summary>
	public ChoiceOptionViewModel Orientation { get; }

	/// <summary>Gets the colour mode.</summary>
	public ChoiceOptionViewModel ColorMode { get; }

	/// <summary>Gets the quality.</summary>
	public ChoiceOptionViewModel Quality { get; }

	/// <summary>Gets the banner pages (ADR 0084).</summary>
	public ChoiceOptionViewModel BannerPages { get; }

	/// <summary>Gets what the pages hold, for the printer to render them to suit (ADR 0084).</summary>
	public ChoiceOptionViewModel OptimizeFor { get; }

	/// <summary>Gets how a label printer finds each label (ADR 0084).</summary>
	public ChoiceOptionViewModel MediaTracking { get; }

	/// <summary>Gets a value indicating whether the job can be charged to an account: the print system applies it, and
	/// the printer doesn't say it can't (ADR 0084).</summary>
	public bool AccountIdAllowed
	{
		get
		{
			return this.Applies(PrintOptionKinds.AccountId) && this.capabilities.SupportsAccountId != false;
		}
	}

	/// <summary>Gets or sets the account to charge, or empty for none.</summary>
	[ObservableProperty]
	public partial string AccountId { get; set; }

	/// <summary>Gets a value indicating whether the job can name the person charged (ADR 0084).</summary>
	public bool AccountingUserIdAllowed
	{
		get
		{
			return this.Applies(PrintOptionKinds.AccountingUserId) && this.capabilities.SupportsAccountingUserId != false;
		}
	}

	/// <summary>Gets or sets the person charged, or empty for the one signed in.</summary>
	[ObservableProperty]
	public partial string AccountingUserId { get; set; }

	/// <summary>Gets a value indicating whether the job can wait at the printer for a PIN (ADR 0084).</summary>
	public bool ReleasePinAllowed
	{
		get
		{
			return this.Applies(PrintOptionKinds.ReleasePin) && this.capabilities.MaxReleasePinLength != 0;
		}
	}

	/// <summary>Gets or sets the PIN to enter at the printer, or empty to print at once.</summary>
	[ObservableProperty]
	public partial string ReleasePin { get; set; }

	/// <summary>Gets a value indicating whether the job can be printed as a booklet: the print system applies it, and
	/// the printer doesn't say it can't (ADR 0084).</summary>
	public bool BookletAllowed
	{
		get
		{
			return this.Applies(PrintOptionKinds.Booklet) && this.capabilities.SupportsBooklet != false;
		}
	}

	/// <summary>Gets or sets a value indicating whether to print a booklet.</summary>
	[ObservableProperty]
	public partial bool Booklet { get; set; }

	/// <summary>Gets a value indicating whether a label printer's darkness can be set (ADR 0084).</summary>
	public bool DarknessAllowed
	{
		get
		{
			return this.Applies(PrintOptionKinds.Darkness);
		}
	}

	/// <summary>Gets or sets the darkness, from -100 to 100, or null for the printer's own.</summary>
	[ObservableProperty]
	public partial decimal? Darkness { get; set; }

	/// <summary>Gets a value indicating whether a label printer's speed can be set (ADR 0084).</summary>
	public bool PrintSpeedAllowed
	{
		get
		{
			return this.Applies(PrintOptionKinds.PrintSpeed);
		}
	}

	/// <summary>Gets or sets the speed in millimetres per second, or null for the printer's own.</summary>
	[ObservableProperty]
	public partial decimal? PrintSpeed { get; set; }

	/// <summary>Gets the speeds the printer lists, to show beside the speed, or null when it lists none.</summary>
	public string? PrintSpeedsText
	{
		get
		{
			return this.capabilities.PrintSpeeds.Count == 0
				? null
				: string.Join(", ", this.capabilities.PrintSpeeds.Select(DisplayNames.For));
		}
	}

	/// <summary>Gets the resolution (ADR 0083).</summary>
	public ChoiceOptionViewModel Resolution { get; }

	/// <summary>Gets the pages on each sheet (ADR 0083).</summary>
	public ChoiceOptionViewModel PagesPerSheet { get; }

	/// <summary>Gets how an image is sized.</summary>
	public ChoiceOptionViewModel Scaling { get; }

	/// <summary>Gets whether copies are collated.</summary>
	public ChoiceOptionViewModel Collate { get; }

	/// <summary>Gets the finishings, as ticks.</summary>
	public IReadOnlyList<CheckChoiceViewModel> Finishings { get; }

	/// <summary>Gets the vendor options' editors.</summary>
	public IReadOnlyList<VendorOptionEditorViewModel> VendorOptions { get; }

	/// <summary>Gets a value indicating whether the print system applies the job's name.</summary>
	public bool JobNameApplied
	{
		get
		{
			return this.Applies(PrintOptionKinds.JobName);
		}
	}

	/// <summary>Gets a value indicating whether the print system applies copies.</summary>
	public bool CopiesApplied
	{
		get
		{
			return this.Applies(PrintOptionKinds.Copies);
		}
	}

	/// <summary>Gets a value indicating whether the print system applies finishings.</summary>
	public bool FinishingsApplied
	{
		get
		{
			return this.Applies(PrintOptionKinds.Finishings);
		}
	}

	/// <summary>Gets a value indicating whether the print system applies vendor options.</summary>
	public bool VendorOptionsApplied
	{
		get
		{
			return this.Applies(PrintOptionKinds.VendorOptions);
		}
	}

	/// <summary>Gets a value indicating whether the print system prints to a file.</summary>
	public bool OutputFileApplied
	{
		get
		{
			return this.Applies(PrintOptionKinds.OutputFile);
		}
	}

	/// <summary>Gets the most copies the printer takes.</summary>
	public decimal MaxCopies
	{
		get
		{
			return this.capabilities.MaxCopies ?? OptionsViewModel.DefaultMaxCopies;
		}
	}

	/// <summary>Gets or sets the job's name, or empty for the document's.</summary>
	[ObservableProperty]
	public partial string JobName { get; set; }

	/// <summary>Gets or sets the number of copies.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CollateEnabled))]
	public partial decimal? Copies { get; set; }

	/// <summary>Gets a value indicating whether collating can be chosen: with more than one copy.</summary>
	public bool CollateEnabled
	{
		get
		{
			return this.Collate.IsApplied && this.Copies > 1;
		}
	}

	/// <summary>Gets or sets the pages to print, as typed, such as <c>1-3, 7</c>; empty for all.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(PageRangesError))]
	public partial string PageRangesText { get; set; }

	/// <summary>Gets or sets a value indicating whether the document is raw data, whose pages can't be chosen.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(PageRangesEnabled))]
	public partial bool IsRaw { get; set; }

	/// <summary>Gets or sets a value indicating whether the document is an image, which the scaling applies to.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(ScalingEnabled))]
	public partial bool IsImage { get; set; }

	/// <summary>Gets a value indicating whether pages can be chosen.</summary>
	public bool PageRangesEnabled
	{
		get
		{
			return this.Applies(PrintOptionKinds.PageRanges) && !this.IsRaw;
		}
	}

	/// <summary>Gets a value indicating whether the scaling can be chosen.</summary>
	public bool ScalingEnabled
	{
		get
		{
			return this.Scaling.IsApplied && this.IsImage;
		}
	}

	/// <summary>Gets what is wrong with the pages typed, or null.</summary>
	public string? PageRangesError
	{
		get
		{
			return OptionsViewModel.ParsePageRanges(this.PageRangesText).Error;
		}
	}

	/// <summary>Gets a value indicating whether a size is typed in, rather than chosen from the list.</summary>
	public bool IsCustomSize
	{
		get
		{
			return ReferenceEquals(this.PaperSize.Value, OptionsViewModel.CustomSize);
		}
	}

	/// <summary>Gets or sets a typed size's width in millimetres.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CustomSizeWarning))]
	public partial decimal? CustomWidth { get; set; }

	/// <summary>Gets or sets a typed size's height in millimetres.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CustomSizeWarning))]
	public partial decimal? CustomHeight { get; set; }

	/// <summary>Gets a warning when no custom range of the printer takes the size typed, or null.</summary>
	public string? CustomSizeWarning
	{
		get
		{
			if (!this.IsCustomSize || this.TypedSize() is not MediaSize size)
			{
				return null;
			}

			IReadOnlyList<MediaSizeRange> ranges = this.capabilities.CustomMediaSizes;

			return ranges.Count == 0 ? DemoStrings.CustomSizeNoRanges
				: ranges.Any(range => range.Contains(size)) ? null
				: DemoStrings.CustomSizeOutsideRanges;
		}
	}

	/// <summary>
	/// Gets the printer's capabilities for the preview, with <see cref="Area"/> first among their printable areas, as
	/// the preview finds the paper's margins there.
	/// </summary>
	public PrinterCapabilities PreviewCapabilities
	{
		get
		{
			return this.Area is PrintableArea area
				? this.capabilities with { PrintableAreas = [area, .. this.capabilities.PrintableAreas] }
				: this.capabilities;
		}
	}

	/// <summary>
	/// Gets or sets where on the paper the job goes the printer can print, as the Print tab reads it for
	/// <see cref="EffectivePaperSize"/>; null when the printer doesn't say.
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(BorderlessAllowed))]
	public partial PrintableArea? Area { get; set; }

	/// <summary>Gets a value indicating whether borderless can be chosen: the printer says it can print the paper to the edge.</summary>
	public bool BorderlessAllowed
	{
		get
		{
			return this.Applies(PrintOptionKinds.Borderless) && this.Area?.CanPrintBorderless == true;
		}
	}

	/// <summary>Gets or sets a value indicating whether to print to the edge.</summary>
	[ObservableProperty]
	public partial bool Borderless { get; set; }

	/// <summary>Gets a value indicating whether the job can be sent held: the print system applies it, and the printer
	/// doesn't say it can't hold jobs (ADR 0077).</summary>
	public bool HoldAllowed
	{
		get
		{
			return this.Applies(PrintOptionKinds.Hold) && this.capabilities.SupportsHoldingJobs != false;
		}
	}

	/// <summary>Gets or sets a value indicating whether to send the job held, until it's released on the Jobs page.</summary>
	[ObservableProperty]
	public partial bool Hold { get; set; }

	/// <summary>Gets a value indicating whether the job can be given a priority: the print system applies it, and the
	/// printer doesn't say it has none (ADR 0077).</summary>
	public bool PriorityAllowed
	{
		get
		{
			return this.Applies(PrintOptionKinds.Priority) && this.capabilities.SupportsJobPriority != false;
		}
	}

	/// <summary>Gets or sets the job's priority, from 1 to 100, or null for the print system's default.</summary>
	[ObservableProperty]
	public partial decimal? Priority { get; set; }

	/// <summary>Gets or sets the file to print to, or null to print on paper.</summary>
	[ObservableProperty]
	public partial string? OutputFile { get; set; }

	/// <summary>Gets the paper the job goes on: the size chosen or typed, else the printer's default, else null.</summary>
	public MediaSize? EffectivePaperSize
	{
		get
		{
			return this.IsCustomSize ? this.TypedSize() : this.PaperSize.Value as MediaSize ?? this.capabilities.DefaultMediaSize;
		}
	}

	/// <summary>Gets the orientation chosen.</summary>
	public PageOrientation SelectedOrientation
	{
		get
		{
			return this.Orientation.Value as PageOrientation? ?? PageOrientation.PrinterDefault;
		}
	}

	/// <summary>Gets the colour mode chosen, or the printer's default colour mode when none is.</summary>
	public ColorMode SelectedColorMode
	{
		get
		{
			return this.ColorMode.Value as ColorMode? ?? this.capabilities.DefaultColorMode ?? Latiprimere.ColorMode.PrinterDefault;
		}
	}

	/// <summary>Gets the scaling chosen.</summary>
	public ScalingMode SelectedScaling
	{
		get
		{
			return this.ScalingEnabled ? this.Scaling.Value as ScalingMode? ?? ScalingMode.PrinterDefault : ScalingMode.PrinterDefault;
		}
	}

	/// <summary>
	/// Reads pages typed as people write them: <c>3</c>, <c>1-3</c> and <c>5-</c> (to the end), separated by commas,
	/// in order and not overlapping, as <see cref="PrintOptions.PageRanges"/> takes them.
	/// </summary>
	/// <param name="text">What was typed.</param>
	/// <returns>The ranges, empty for all pages, or what is wrong.</returns>
	public static (IReadOnlyList<PageRange> Ranges, string? Error) ParsePageRanges(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		List<PageRange> ranges = [];

		foreach (string part in text.Split(OptionsViewModel.RangeSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			if (OptionsViewModel.TryParseRange(part) is not PageRange range)
			{
				return ([], DemoStrings.FormatPageRangeInvalid(part));
			}

			// In order and without overlapping, as printers require
			if (ranges.Count > 0 && range.First <= ranges[^1].Last)
			{
				return ([], DemoStrings.FormatPageRangeOrder(part));
			}

			ranges.Add(range);
		}

		return (ranges, null);
	}

	/// <summary>
	/// Builds the job's options from the form. Only what was changed from the printer's default is set, and only
	/// settings the print system applies.
	/// </summary>
	/// <param name="contentName">The document's name, the job's name when none is typed.</param>
	/// <returns>The options, or what is wrong with the form.</returns>
	public OptionsBuildResult Build(string contentName)
	{
		// Pages, a typed size and vendor options are read first, as each can be wrong
		(IReadOnlyList<PageRange> ranges, string? rangeError) = this.PageRangesEnabled
			? OptionsViewModel.ParsePageRanges(this.PageRangesText)
			: ([], null);

		if (rangeError != null)
		{
			return new OptionsBuildResult(null, rangeError);
		}

		MediaSize? size = this.IsCustomSize ? this.TypedSize() : this.PaperSize.Value as MediaSize;

		if (this.IsCustomSize && size == null)
		{
			return new OptionsBuildResult(null, DemoStrings.CustomSizeInvalid);
		}

		Dictionary<string, string> vendor = [];

		if (this.VendorOptionsApplied)
		{
			foreach (VendorOptionEditorViewModel editor in this.VendorOptions)
			{
				if (editor.GetValue() is string value)
				{
					vendor[editor.Option.Key] = value;
				}
			}
		}

		string? jobName = this.JobNameApplied
			? (this.JobName.Length > 0 ? this.JobName : contentName.Length > 0 ? contentName : null)
			: null;

		// PrintOptions checks what it is given, and says what is wrong with it
		try
		{
			PrintOptions options = new PrintOptions
			{
				JobName = jobName,
				Copies = this.CopiesApplied ? WholeNumbers.ToWhole(this.Copies ?? 1) : 1,
				Collate = this.CollateEnabled ? this.Collate.Value as bool? : null,
				PageRanges = ranges,
				MediaSize = this.PaperSize.IsApplied ? size : null,
				MediaType = this.MediaType.Value as MediaType,
				InputTray = this.InputTray.Value as InputTray,
				OutputBin = this.OutputBin.Value as OutputBin,
				Duplex = this.Duplex.Value as DuplexMode? ?? DuplexMode.PrinterDefault,
				Orientation = this.SelectedOrientation,
				ColorMode = this.ColorMode.Value as ColorMode? ?? Latiprimere.ColorMode.PrinterDefault,
				Quality = this.Quality.Value as PrintQuality? ?? PrintQuality.PrinterDefault,
				Resolution = this.Resolution.Value as PrintResolution?,
				PagesPerSheet = this.PagesPerSheet.Value as int? ?? 1,
				Scaling = this.SelectedScaling,
				Finishings = this.FinishingsApplied
					? [.. this.Finishings.Where(finishing => finishing.IsChecked).Select(finishing => (Finishing)finishing.Value)]
					: [],
				Borderless = this.BorderlessAllowed && this.Borderless,
				Hold = this.HoldAllowed && this.Hold,
				AccountId = this.AccountIdAllowed && this.AccountId.Length > 0 ? this.AccountId : null,
				AccountingUserId = this.AccountingUserIdAllowed && this.AccountingUserId.Length > 0 ? this.AccountingUserId : null,
				ReleasePin = this.ReleasePinAllowed && this.ReleasePin.Length > 0 ? this.ReleasePin : null,
				BannerPages = this.BannerPages.Value as BannerPages? ?? Latiprimere.BannerPages.PrinterDefault,
				OptimizeFor = this.OptimizeFor.Value as ContentOptimization? ?? ContentOptimization.PrinterDefault,
				Booklet = this.BookletAllowed && this.Booklet,
				Darkness = this.DarknessAllowed && this.Darkness is decimal darkness ? WholeNumbers.ToWhole(darkness) : null,
				PrintSpeed = this.PrintSpeedAllowed && this.PrintSpeed is decimal speed ? (double)speed : null,
				MediaTracking = this.MediaTracking.Value as MediaTracking? ?? Latiprimere.MediaTracking.PrinterDefault,
				Priority = this.PriorityAllowed && this.Priority is decimal priority ? WholeNumbers.ToWhole(priority) : null,
				VendorOptions = vendor,
				OutputFile = this.OutputFileApplied ? this.OutputFile : null,
			};

			return new OptionsBuildResult(options, null);
		}
		catch (ArgumentException exception)
		{
			return new OptionsBuildResult(null, exception.Message);
		}
	}

	/// <summary>
	/// Tells the preview the options changed.
	/// </summary>
	/// <param name="e">The property that changed.</param>
	protected override void OnPropertyChanged(PropertyChangedEventArgs e)
	{
		base.OnPropertyChanged(e);

		if (e.PropertyName is nameof(this.CustomWidth) or nameof(this.CustomHeight))
		{
			base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(this.EffectivePaperSize)));
		}

		this.Changed?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Asks where to print to a file.
	/// </summary>
	/// <returns>A task that completes once the user has chosen, or cancelled.</returns>
	[RelayCommand]
	private async Task PickOutputFileAsync()
	{
		string? path = await this.dialogs.PickOutputFileAsync(DemoStrings.OutputFileSuggestedName);

		if (path != null)
		{
			this.OutputFile = path;
		}
	}

	/// <summary>
	/// Goes back to printing on paper.
	/// </summary>
	[RelayCommand]
	private void ClearOutputFile()
	{
		this.OutputFile = null;
	}

	/// <summary>
	/// Makes an option chosen from an enum's values: the printer's own, or every value but the printer's default.
	/// </summary>
	/// <typeparam name="T">The enum.</typeparam>
	/// <param name="title">The option's name.</param>
	/// <param name="listed">What the printer lists.</param>
	/// <param name="printerDefault">The value meaning the printer's default, offered once as the first choice.</param>
	/// <param name="name">Names a value.</param>
	/// <param name="isApplied">Whether the print system applies the option.</param>
	/// <param name="markUnlisted">Whether values offered without the printer listing them are marked so.</param>
	/// <returns>The option.</returns>
	private static ChoiceOptionViewModel EnumOption<T>(
		string title,
		IReadOnlyList<T> listed,
		T printerDefault,
		Func<T, string> name,
		bool isApplied,
		bool markUnlisted = true)
		where T : struct, Enum
	{
		IEnumerable<T> known = Enum.GetValues<T>().Where(value => !value.Equals(printerDefault));
		IEnumerable<OptionChoice> choices = markUnlisted
			? ChoiceOptionViewModel.ListedOrKnown(listed.Where(value => !value.Equals(printerDefault)).ToList(), known, name)
			: known.Select(value => new OptionChoice(name(value), value));

		return new ChoiceOptionViewModel(title, choices, isApplied);
	}

	/// <summary>
	/// Reads one range: <c>3</c>, <c>1-3</c>, or <c>5-</c> for page 5 to the end.
	/// </summary>
	/// <param name="part">The range, as typed.</param>
	/// <returns>The range, or null when it isn't one.</returns>
	private static PageRange? TryParseRange(string part)
	{
		string[] ends = part.Split(OptionsViewModel.RangeDash, StringSplitOptions.TrimEntries);

		if (ends.Length is < 1 or > 2 || !int.TryParse(ends[0], NumberStyles.None, CultureInfo.InvariantCulture, out int first))
		{
			return null;
		}

		// One page, a range, or an open range to the end
		int last = first;

		if (ends.Length == 2)
		{
			if (ends[1].Length == 0)
			{
				last = int.MaxValue;
			}
			else if (!int.TryParse(ends[1], NumberStyles.None, CultureInfo.InvariantCulture, out last))
			{
				return null;
			}
		}

		return first >= 1 && last >= first ? new PageRange(first, last) : null;
	}

	/// <summary>
	/// Says whether the print system applies a setting.
	/// </summary>
	/// <param name="kind">The setting.</param>
	/// <returns>Whether it does.</returns>
	private bool Applies(PrintOptionKinds kind)
	{
		return this.applied.HasFlag(kind);
	}

	/// <summary>
	/// Makes the size typed in, if it is one.
	/// </summary>
	/// <returns>The size, or null when the width or height isn't a size.</returns>
	private MediaSize? TypedSize()
	{
		if (this.CustomWidth is not decimal width || this.CustomHeight is not decimal height || width <= 0 || height <= 0)
		{
			return null;
		}

		try
		{
			return MediaSize.Custom((double)width, (double)height);
		}
		catch (ArgumentException)
		{
			return null;
		}
	}

	/// <summary>
	/// Gives the parts of the form whose changes the preview follows.
	/// </summary>
	/// <returns>The parts.</returns>
	private IEnumerable<INotifyPropertyChanged> Parts()
	{
		return
		[
			this.PaperSize, this.MediaType, this.InputTray, this.OutputBin, this.Duplex, this.Orientation, this.ColorMode,
			this.Quality, this.Resolution, this.PagesPerSheet, this.Scaling, this.Collate, this.BannerPages, this.OptimizeFor,
			this.MediaTracking, .. this.Finishings, .. this.VendorOptions,
		];
	}

	/// <summary>
	/// Gives the counts of pages on each sheet to offer: those the printer places, and the usual ones up to the most
	/// Latiprimere places, as any count to it works (ADR 0083).
	/// </summary>
	/// <param name="capabilities">The printer's capabilities.</param>
	/// <returns>The counts above one, smallest first.</returns>
	internal static IEnumerable<int> PagesPerSheetCounts(PrinterCapabilities capabilities)
	{
		int[] usual = [2, 4, 6, 9, 16];
		IEnumerable<int> placed = capabilities.MaxPagesPerSheet is int maximum ? usual.Where(count => count <= maximum) : [];

		return capabilities.PagesPerSheet.Concat(placed).Where(count => count > 1).Distinct().Order();
	}

	/// <summary>
	/// Passes on a change in one of the parts, noting that the paper or typed size may have changed.
	/// </summary>
	/// <param name="sender">The part.</param>
	/// <param name="e">What changed.</param>
	private void OnPartChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (ReferenceEquals(sender, this.PaperSize))
		{
			this.OnPropertyChanged(nameof(this.IsCustomSize));
			this.OnPropertyChanged(nameof(this.CustomSizeWarning));
			this.OnPropertyChanged(nameof(this.EffectivePaperSize));
		}

		this.Changed?.Invoke(this, EventArgs.Empty);
	}
}
