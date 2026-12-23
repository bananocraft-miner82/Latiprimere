using System.Globalization;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;
using Latiprimere.Windows;

namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// The Capabilities tab: everything <see cref="IPrinter.GetCapabilitiesAsync"/> reports, a check of any paper size,
/// and on Windows the driver's own documents through <see cref="IWindowsPrinter"/>.
/// </summary>
internal sealed partial class CapabilitiesTabViewModel : PrinterTabViewModel
{
	private const string RangeSeparator = " – "; // Between the smallest and largest of a range

	private readonly IPrinter printer;              // The printer
	private readonly IClipboardWriter clipboard;    // Copies the Windows documents
	private readonly IWindowsPrinter? windows;      // The Windows printer, for a Windows queue only
	private PrinterCapabilities? capabilities;      // What the printer reported, once read

	/// <summary>
	/// Initialises a new instance of the <see cref="CapabilitiesTabViewModel"/> class.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="clipboard">Copies the Windows documents.</param>
	public CapabilitiesTabViewModel(IPrinter printer, IClipboardWriter clipboard)
		: base(DemoStrings.CapabilitiesTabTitle)
	{
		ArgumentNullException.ThrowIfNull(printer);
		ArgumentNullException.ThrowIfNull(clipboard);

		this.printer = printer;
		this.clipboard = clipboard;
		this.windows = printer.GetFeature<IWindowsPrinter>();
		this.SizeToCheck = string.Empty;
		this.Lists = [];
		this.PaperSizes = [];
		this.CustomSizes = [];
		this.VendorOptions = [];
		this.AppliedOptions = [];
		this.MaxCopiesText = DemoStrings.NotReported;
		this.PageRangesText = DemoStrings.NotReported;
		this.HoldingText = DemoStrings.NotReported;
		this.PriorityText = DemoStrings.NotReported;
		this.RestartingText = DemoStrings.NotReported;
	}

	/// <summary>Gets or sets where reading the capabilities has got to.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsLoading))]
	[NotifyCanExecuteChangedFor(nameof(CheckSizeCommand))]
	public partial LoadState CapabilitiesState { get; set; }

	/// <summary>Gets a value indicating whether the capabilities are being read.</summary>
	public bool IsLoading
	{
		get
		{
			return this.CapabilitiesState == LoadState.Loading;
		}
	}

	/// <summary>Gets or sets the simple lists: formats, media types, trays, bins, orientations, duplex, colour, quality, finishings.</summary>
	[ObservableProperty]
	public partial IReadOnlyList<CapabilityListViewModel> Lists { get; set; }

	/// <summary>Gets or sets the paper sizes, with their printable areas.</summary>
	[ObservableProperty]
	public partial IReadOnlyList<PaperSizeRowViewModel> PaperSizes { get; set; }

	/// <summary>Gets or sets the paper size whose printable area is drawn.</summary>
	[ObservableProperty]
	public partial PaperSizeRowViewModel? SelectedPaperSize { get; set; }

	/// <summary>Gets or sets the ranges of custom and roll sizes the printer takes.</summary>
	[ObservableProperty]
	public partial IReadOnlyList<string> CustomSizes { get; set; }

	/// <summary>Gets or sets the vendor options.</summary>
	[ObservableProperty]
	public partial IReadOnlyList<VendorOptionRowViewModel> VendorOptions { get; set; }

	/// <summary>Gets or sets every setting of <see cref="PrintOptions"/>, and whether the print system applies it.</summary>
	[ObservableProperty]
	public partial IReadOnlyList<AppliedOptionViewModel> AppliedOptions { get; set; }

	/// <summary>Gets or sets the most copies a job may ask for.</summary>
	[ObservableProperty]
	public partial string MaxCopiesText { get; set; }

	/// <summary>Gets or sets whether a job may print some pages, not all.</summary>
	[ObservableProperty]
	public partial string PageRangesText { get; set; }

	/// <summary>Gets or sets whether jobs can be held until released (ADR 0077).</summary>
	[ObservableProperty]
	public partial string HoldingText { get; set; }

	/// <summary>Gets or sets whether jobs can be given a priority (ADR 0077).</summary>
	[ObservableProperty]
	public partial string PriorityText { get; set; }

	/// <summary>Gets or sets whether jobs can be printed again (ADR 0077).</summary>
	[ObservableProperty]
	public partial string RestartingText { get; set; }

	/// <summary>Gets or sets the size to check: a PWG name, or a width and height in millimetres.</summary>
	[ObservableProperty]
	public partial string SizeToCheck { get; set; }

	/// <summary>Gets or sets what checking the size found, or null before checking.</summary>
	[ObservableProperty]
	public partial string? SizeCheckResult { get; set; }

	/// <summary>Gets a value indicating whether the printer is a Windows queue, with the driver's documents.</summary>
	public bool IsWindows
	{
		get
		{
			return this.windows != null;
		}
	}

	/// <summary>Gets the Windows queue's name, or null.</summary>
	public string? QueueName
	{
		get
		{
			return this.windows?.QueueName;
		}
	}

	/// <summary>Gets or sets the Windows document read, as XML, or null.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(CopyWindowsXmlCommand))]
	public partial string? WindowsXml { get; set; }

	/// <summary>Gets or sets which Windows document is shown, or what went wrong reading it.</summary>
	[ObservableProperty]
	public partial string? WindowsXmlTitle { get; set; }

	/// <inheritdoc/>
	protected override async Task OnActivatedAsync(CancellationToken cancellationToken)
	{
		// Read once: capabilities don't change while the demo runs
		if (this.capabilities != null)
		{
			return;
		}

		this.CapabilitiesState = LoadState.Loading;

		try
		{
			this.capabilities = await this.printer.GetCapabilitiesAsync(cancellationToken);
		}
		catch (PrintException exception)
		{
			this.Error = ErrorPresenter.Describe(exception, this.printer.Info.PrintSystemName);
			this.CapabilitiesState = LoadState.Failed;

			return;
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			this.CapabilitiesState = LoadState.NotLoaded;

			throw;
		}

		this.Show(this.capabilities);
		this.CapabilitiesState = LoadState.Loaded;
	}

	/// <summary>
	/// Fills the tab from the capabilities.
	/// </summary>
	/// <param name="read">The capabilities.</param>
	private void Show(PrinterCapabilities read)
	{
		this.Lists =
		[
			CapabilitiesTabViewModel.NamedList(DemoStrings.CapabilityFormats, read.DocumentFormats, DisplayNames.For, null),
			CapabilitiesTabViewModel.NamedList(DemoStrings.CapabilityColorModes, read.ColorModes, DisplayNames.For, read.DefaultColorMode),
			CapabilitiesTabViewModel.NamedList(DemoStrings.CapabilityDuplexModes, read.DuplexModes, DisplayNames.For, read.DefaultDuplexMode),
			CapabilitiesTabViewModel.NamedList(DemoStrings.CapabilityQualities, read.PrintQualities, DisplayNames.For, read.DefaultPrintQuality),
			new CapabilityListViewModel(
				DemoStrings.CapabilityResolutions,
				[
					.. read.Resolutions.Select(resolution => resolution == read.DefaultResolution
						? DemoStrings.FormatDefaultMarked(DemoStrings.FormatResolutionChoice(resolution))
						: DemoStrings.FormatResolutionChoice(resolution)),
				]),
			new CapabilityListViewModel(
				DemoStrings.CapabilityPagesPerSheet,
				[
					.. read.PagesPerSheet.Select(count => count.ToString(CultureInfo.CurrentCulture)),
					.. read.MaxPagesPerSheet is int maximum ? [DemoStrings.FormatPagesPerSheetUpTo(maximum)] : Array.Empty<string>(),
				]),
			CapabilitiesTabViewModel.NamedList(DemoStrings.CapabilityOrientations, read.Orientations, DisplayNames.For, null),
			CapabilitiesTabViewModel.NamedList(DemoStrings.CapabilityFinishings, read.Finishings, DisplayNames.For, null),
			new CapabilityListViewModel(DemoStrings.CapabilityMediaTypes, [.. read.MediaTypes.Select(type => DemoStrings.FormatNamedId(type.Name, type.Id))]),
			new CapabilityListViewModel(DemoStrings.CapabilityInputTrays, [.. read.InputTrays.Select(tray => DemoStrings.FormatNamedId(tray.Name, tray.Id))]),
			new CapabilityListViewModel(DemoStrings.CapabilityOutputBins, [.. read.OutputBins.Select(bin => DemoStrings.FormatNamedId(bin.Name, bin.Id))]),

			// Booklets, office and label settings (ADR 0084)
			new CapabilityListViewModel(DemoStrings.CapabilityBooklet, read.SupportsBooklet is bool booklet ? [DisplayNames.ForYesNo(booklet)] : []),
			new CapabilityListViewModel(
				DemoStrings.CapabilityReleasePin,
				read.MaxReleasePinLength is int pin ? [DemoStrings.FormatReleasePinUpTo(pin.ToString(CultureInfo.CurrentCulture))] : []),
			new CapabilityListViewModel(DemoStrings.CapabilityAccountId, read.SupportsAccountId is bool account ? [DisplayNames.ForYesNo(account)] : []),
			new CapabilityListViewModel(DemoStrings.CapabilityAccountingUserId, read.SupportsAccountingUserId is bool person ? [DisplayNames.ForYesNo(person)] : []),
			CapabilitiesTabViewModel.NamedList(DemoStrings.CapabilityBannerPages, read.BannerPages, DisplayNames.For, null),
			CapabilitiesTabViewModel.NamedList(DemoStrings.CapabilityOptimizeFor, read.ContentOptimizations, DisplayNames.For, null),
			new CapabilityListViewModel(
				DemoStrings.CapabilityDarkness,
				read.DarknessLevels is int levels ? [DemoStrings.FormatDarknessLevels(levels.ToString(CultureInfo.CurrentCulture))] : []),
			new CapabilityListViewModel(DemoStrings.CapabilityPrintSpeeds, [.. read.PrintSpeeds.Select(DisplayNames.For)]),
			CapabilitiesTabViewModel.NamedList(DemoStrings.CapabilityMediaTracking, read.MediaTrackings, DisplayNames.For, null),
		];

		this.PaperSizes =
		[
			.. read.MediaSizes.Select(size => new PaperSizeRowViewModel(size, read.FindPrintableArea(size), size == read.DefaultMediaSize)),
		];

		this.SelectedPaperSize = this.PaperSizes.FirstOrDefault(row => row.IsDefault) ?? (this.PaperSizes.Count > 0 ? this.PaperSizes[0] : null);

		this.CustomSizes = [.. read.CustomMediaSizes.Select(CapabilitiesTabViewModel.DescribeRange)];
		this.VendorOptions = [.. read.VendorOptions.Select(option => new VendorOptionRowViewModel(option))];

		// Every setting there is, ticked where the print system applies it
		PrintOptionKinds applied = this.printer.AppliedOptions;

		this.AppliedOptions =
		[
			.. Enum.GetValues<PrintOptionKinds>()
				.Where(kind => kind != PrintOptionKinds.None)
				.Select(kind => new AppliedOptionViewModel(DisplayNames.For(kind), applied.HasFlag(kind))),
		];

		this.MaxCopiesText = read.MaxCopies?.ToString(CultureInfo.CurrentCulture) ?? DemoStrings.NotReported;
		this.PageRangesText = DisplayNames.ForYesNo(read.SupportsPageRanges);
		this.HoldingText = DisplayNames.ForYesNo(read.SupportsHoldingJobs);
		this.PriorityText = DisplayNames.ForYesNo(read.SupportsJobPriority);
		this.RestartingText = DisplayNames.ForYesNo(read.SupportsRestartingJobs);
	}

	/// <summary>Gets the work of asking the printer for the chosen size's printable area, which the tests wait for.</summary>
	public Task PrintableAreaTask { get; private set; } = Task.CompletedTask;

	/// <summary>
	/// Asks the printer where it can print on the size chosen, when the capabilities don't say, as a Windows queue's
	/// don't: its driver answers for one size at a time.
	/// </summary>
	/// <param name="value">The size chosen.</param>
	partial void OnSelectedPaperSizeChanged(PaperSizeRowViewModel? value)
	{
		if (value != null && !value.AreaAsked)
		{
			this.PrintableAreaTask = this.AskPrintableAreaAsync(value);
		}
	}

	/// <summary>
	/// Asks the printer for one size's printable area, once, and shows it in the size's row.
	/// </summary>
	/// <param name="row">The size's row.</param>
	/// <returns>A task that completes once the printer has answered.</returns>
	private async Task AskPrintableAreaAsync(PaperSizeRowViewModel row)
	{
		CancellationToken cancellationToken = this.ActiveToken;

		row.AreaAsked = true;

		try
		{
			row.Area = await this.printer.GetPrintableAreaAsync(row.Size, cancellationToken);
		}
		catch (PrintException)
		{
			// The row keeps saying the printer doesn't report it
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// The tab closed: ask again next time the size is chosen
			row.AreaAsked = false;
		}
	}

	/// <summary>
	/// Checks a size the user typed: which custom ranges take it, and where on it the printer can print.
	/// </summary>
	/// <returns>A task that completes once the printer has answered.</returns>
	[RelayCommand(CanExecute = nameof(CanCheckSize))]
	private async Task CheckSizeAsync()
	{
		CancellationToken cancellationToken = this.ActiveToken;
		MediaSize? size = CapabilitiesTabViewModel.ParseSize(this.SizeToCheck);

		if (size == null)
		{
			this.SizeCheckResult = DemoStrings.SizeCheckNotASize;

			return;
		}

		List<string> lines = [DemoStrings.FormatSizeCheckSize(size.DisplayName, DisplayNames.Size(size.WidthMillimeters, size.HeightMillimeters))];

		// The ranges for custom and roll paper that take it
		IReadOnlyList<MediaSizeRange> ranges = this.capabilities?.CustomMediaSizes ?? [];

		if (ranges.Count > 0)
		{
			int taking = ranges.Count(range => range.Contains(size));

			lines.Add(DemoStrings.FormatSizeCheckRanges(taking, ranges.Count));
		}

		// Where the printer can print on it: the only source for a Windows queue's sizes
		try
		{
			PrintableArea? area = await this.printer.GetPrintableAreaAsync(size, cancellationToken);

			lines.Add(area == null
				? DemoStrings.SizeCheckNoArea
				: DemoStrings.FormatSizeCheckArea(DisplayNames.Margins(area.Margins), DisplayNames.ForYesNo(area.CanPrintBorderless)));
		}
		catch (PrintException exception)
		{
			lines.Add(ErrorPresenter.Describe(exception).Message);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			return;
		}

		this.SizeCheckResult = string.Join(Environment.NewLine, lines);
	}

	/// <summary>
	/// Says whether a size can be checked: once the capabilities are read, so the custom ranges are known.
	/// </summary>
	/// <returns>Whether it can.</returns>
	private bool CanCheckSize()
	{
		return this.CapabilitiesState == LoadState.Loaded;
	}

	/// <summary>
	/// Reads the Windows driver's Print Capabilities.
	/// </summary>
	/// <returns>A task that completes once they are read.</returns>
	[RelayCommand]
	private Task LoadPrintCapabilitiesAsync()
	{
		return this.LoadWindowsXmlAsync(
			DemoStrings.WindowsPrintCapabilities,
			windows => windows.GetPrintCapabilitiesAsync(null, this.ActiveToken));
	}

	/// <summary>
	/// Reads the Windows driver's default Print Ticket.
	/// </summary>
	/// <returns>A task that completes once it is read.</returns>
	[RelayCommand]
	private Task LoadDefaultPrintTicketAsync()
	{
		return this.LoadWindowsXmlAsync(
			DemoStrings.WindowsDefaultPrintTicket,
			windows => windows.GetDefaultPrintTicketAsync(this.ActiveToken));
	}

	/// <summary>
	/// Copies the Windows document shown.
	/// </summary>
	/// <returns>A task that completes once it is copied.</returns>
	[RelayCommand(CanExecute = nameof(HasWindowsXml))]
	private Task CopyWindowsXmlAsync()
	{
		return this.WindowsXml == null ? Task.CompletedTask : this.clipboard.SetTextAsync(this.WindowsXml);
	}

	/// <summary>
	/// Says whether there is a Windows document to copy.
	/// </summary>
	/// <returns>Whether there is.</returns>
	private bool HasWindowsXml()
	{
		return this.WindowsXml != null;
	}

	/// <summary>
	/// Reads one of the Windows driver's documents and shows it.
	/// </summary>
	/// <param name="title">Which document it is.</param>
	/// <param name="read">Reads it.</param>
	/// <returns>A task that completes once it is shown.</returns>
	private async Task LoadWindowsXmlAsync(string title, Func<IWindowsPrinter, Task<string>> read)
	{
		if (this.windows == null)
		{
			return;
		}

		CancellationToken cancellationToken = this.ActiveToken;

		this.WindowsXml = null;
		this.WindowsXmlTitle = title;

		try
		{
			this.WindowsXml = await read(this.windows);
		}
		catch (PrintException exception)
		{
			this.WindowsXmlTitle = ErrorPresenter.Describe(exception).Message;
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// The tab closed
		}
	}

	/// <summary>
	/// Reads a size the user typed: <c>100 x 150</c> (millimetres, with <c>x</c> or <c>×</c>) as a custom size, or else
	/// a PWG name such as <c>iso_a5_148x210mm</c>.
	/// </summary>
	/// <param name="text">What was typed.</param>
	/// <returns>The size, or null when it is neither.</returns>
	internal static MediaSize? ParseSize(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		Match match = CapabilitiesTabViewModel.CustomSizePattern().Match(text);

		if (match.Success
			&& double.TryParse(match.Groups["width"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double width)
			&& double.TryParse(match.Groups["height"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double height))
		{
			try
			{
				return MediaSize.Custom(width, height);
			}
			catch (ArgumentException)
			{
				// Zero, negative or too big
				return null;
			}
		}

		return string.IsNullOrWhiteSpace(text) ? null : MediaSize.FromPwgName(text.Trim());
	}

	/// <summary>
	/// Names a list's entries, marking the printer's default.
	/// </summary>
	/// <typeparam name="T">The kind of entry.</typeparam>
	/// <param name="title">What the list is.</param>
	/// <param name="values">The entries.</param>
	/// <param name="name">Names an entry.</param>
	/// <param name="defaultValue">The printer's default, or null when it has none or doesn't say.</param>
	/// <returns>The list.</returns>
	private static CapabilityListViewModel NamedList<T>(string title, IReadOnlyList<T> values, Func<T, string> name, T? defaultValue)
		where T : struct, Enum
	{
		return new CapabilityListViewModel(
			title,
			[
				.. values.Select(value => defaultValue.HasValue && value.Equals(defaultValue.Value)
					? DemoStrings.FormatDefaultMarked(name(value))
					: name(value)),
			]);
	}

	/// <summary>
	/// Describes a range of custom or roll sizes.
	/// </summary>
	/// <param name="range">The range.</param>
	/// <returns>Its limits, in words.</returns>
	private static string DescribeRange(MediaSizeRange range)
	{
		string widths = DisplayNames.Millimetres(range.MinWidthMillimeters) + CapabilitiesTabViewModel.RangeSeparator + DisplayNames.Millimetres(range.MaxWidthMillimeters);
		string heights = DisplayNames.Millimetres(range.MinHeightMillimeters) + CapabilitiesTabViewModel.RangeSeparator + DisplayNames.Millimetres(range.MaxHeightMillimeters);

		return range.IsRoll
			? DemoStrings.FormatCustomSizeRoll(widths, heights)
			: DemoStrings.FormatCustomSizeSheet(widths, heights);
	}

	/// <summary>Matches a width and height in millimetres, such as <c>100 x 150</c> or <c>100×150mm</c>.</summary>
	/// <returns>The pattern.</returns>
	[GeneratedRegex(@"^\s*(?<width>\d+(\.\d+)?)\s*[x×]\s*(?<height>\d+(\.\d+)?)\s*(mm)?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex CustomSizePattern();
}
