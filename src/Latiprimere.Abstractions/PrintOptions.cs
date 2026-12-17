using System.Collections.ObjectModel;
using Latiprimere.Resources;

namespace Latiprimere;

/// <summary>
/// Describes how a print job should be printed.
/// </summary>
/// <remarks>
/// Settings left at their defaults use the printer's own defaults. Settings the printer does not support are
/// handled by the print system, which may ignore them or reject the job.
/// </remarks>
public sealed record PrintOptions
{
	/// <summary>
	/// The smallest number of copies a job can request.
	/// </summary>
	/// <remarks>
	/// Declared before <see cref="Default"/> because static fields are initialised in declaration order.
	/// </remarks>
	public static readonly int MinimumCopies = 1;

	/// <summary>
	/// The lowest priority a job can have (<see cref="Priority"/>).
	/// </summary>
	public static readonly int MinimumPriority = 1;

	/// <summary>
	/// The highest priority a job can have (<see cref="Priority"/>).
	/// </summary>
	public static readonly int MaximumPriority = 100;

	/// <summary>
	/// The most pages a job can print on each sheet (<see cref="PagesPerSheet"/>).
	/// </summary>
	public static readonly int MaximumPagesPerSheet = 100;

	/// <summary>
	/// The prefixes a <see cref="VendorOptions"/> key may start with, one for each print system that reads them.
	/// </summary>
	private static readonly string[] VendorOptionPrefixes = ["ipp:", "cups:", "windows:"];

	/// <summary>
	/// The empty vendor options every new instance starts with. Declared before <see cref="Default"/>, which uses it.
	/// </summary>
	private static readonly IReadOnlyDictionary<string, string> NoVendorOptions =
		new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(StringComparer.Ordinal));

	/// <summary>
	/// The options used when a caller specifies none: one copy, and the printer's defaults for everything else.
	/// </summary>
	public static readonly PrintOptions Default = new PrintOptions();

	private int copies = PrintOptions.MinimumCopies;                                          // Number of copies to print
	private IReadOnlyList<PageRange> pageRanges = Array.Empty<PageRange>();                   // Pages to print; empty for all
	private IReadOnlyList<Finishing> finishings = Array.Empty<Finishing>();                   // Staples, holes and folds
	private IReadOnlyDictionary<string, string> vendorOptions = PrintOptions.NoVendorOptions; // Settings for one print system
	private int? priority;                                                                    // 1 to 100, or the print system's default
	private PrintResolution? resolution;                                                      // Dots per inch, or the printer's default
	private int pagesPerSheet = 1;                                                            // Pages placed on each sheet

	/// <summary>
	/// Gets the name shown for the job in print queues, or <see langword="null"/> to let the print system choose.
	/// </summary>
	public string? JobName { get; init; }

	/// <summary>
	/// Gets the number of copies to print. Defaults to one.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">The value is less than <see cref="MinimumCopies"/>.</exception>
	public int Copies
	{
		get
		{
			return this.copies;
		}

		init
		{
			// A job must produce at least one copy
			ArgumentOutOfRangeException.ThrowIfLessThan(value, PrintOptions.MinimumCopies, nameof(PrintOptions.Copies));
			this.copies = value;
		}
	}

	/// <summary>
	/// Gets the pages to print, counted from 1, in order and without overlapping; empty, the default, for all of them.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Where Latiprimere renders the pages, as on the Windows spooler and for raster, it renders only these. A
	/// printer or CUPS queue sent a PDF as it is is asked for them, with IPP's <c>page-ranges</c>. Text and images
	/// count the pages Latiprimere lays out. Pages past the end of the document are left out; ranges that leave no
	/// pages at all fail the job with <see cref="ArgumentException"/> where Latiprimere renders it.
	/// </para>
	/// <para>
	/// Raw data's pages can't be seen, so a raw job with page ranges is refused with
	/// <see cref="NotSupportedException"/>. The list is copied when set, and record equality compares it by reference.
	/// </para>
	/// </remarks>
	/// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The ranges are out of order or overlap, such as 3-5 then 4.</exception>
	public IReadOnlyList<PageRange> PageRanges
	{
		get
		{
			return this.pageRanges;
		}

		init
		{
			ArgumentNullException.ThrowIfNull(value, nameof(PrintOptions.PageRanges));
			PageRange[] copy = value.ToArray();
			PageRange.Validate(copy, nameof(PrintOptions.PageRanges));
			this.pageRanges = Array.AsReadOnly(copy);
		}
	}

	/// <summary>
	/// Gets whether copies are collated, each copy whole before the next (1, 2, 3, 1, 2, 3), or not, each page's
	/// copies together (1, 1, 2, 2, 3, 3); or <see langword="null"/>, the default, for the printer's default.
	/// </summary>
	/// <remarks>
	/// It matters only with more than one <see cref="Copies"/>. The Windows spooler collates unless this is
	/// <see langword="false"/>.
	/// </remarks>
	public bool? Collate { get; init; }

	/// <summary>
	/// Gets the print quality: draft, normal or high.
	/// </summary>
	public PrintQuality Quality { get; init; } = PrintQuality.PrinterDefault;

	/// <summary>
	/// Gets what to do to the printed sheets, such as staple them; empty, the default, for the printer's default,
	/// which is usually nothing.
	/// </summary>
	/// <remarks>
	/// Use the printer's <see cref="PrinterCapabilities.Finishings"/>. The Windows spooler doesn't apply them yet:
	/// a Windows printer refuses a job that sets them with <see cref="NotSupportedException"/>, and its driver's
	/// stapling is reached with a <c>windows:feature:</c> vendor option. The list is copied when set, without
	/// repeats, and record equality compares it by reference.
	/// </remarks>
	/// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
	public IReadOnlyList<Finishing> Finishings
	{
		get
		{
			return this.finishings;
		}

		init
		{
			ArgumentNullException.ThrowIfNull(value, nameof(PrintOptions.Finishings));
			this.finishings = Array.AsReadOnly(value.Distinct().ToArray());
		}
	}

	/// <summary>
	/// Gets where to deliver the printed sheets, or <see langword="null"/> for the printer's default.
	/// </summary>
	/// <remarks>
	/// Use one of the printer's <see cref="PrinterCapabilities.OutputBins"/>. The Windows spooler doesn't apply it
	/// yet: a Windows printer refuses a job that sets it with <see cref="NotSupportedException"/>.
	/// </remarks>
	public OutputBin? OutputBin { get; init; }

	/// <summary>
	/// Gets the kind of paper to print on, such as labels or photo paper, or <see langword="null"/> for the
	/// printer's default.
	/// </summary>
	/// <remarks>
	/// Use one of the printer's <see cref="PrinterCapabilities.MediaTypes"/>, matched by <see cref="MediaType.Id"/>.
	/// The Windows spooler refuses a type the printer's driver doesn't list with <see cref="NotSupportedException"/>.
	/// </remarks>
	public MediaType? MediaType { get; init; }

	/// <summary>
	/// Gets a value indicating whether to print to the edge of the paper, with no margins. <see langword="false"/> by
	/// default.
	/// </summary>
	/// <remarks>
	/// It applies to the paper the job prints on: <see cref="MediaSize"/>, or the printer's default. Check
	/// <see cref="PrintableArea.CanPrintBorderless"/> first, through <see cref="IPrinter.GetPrintableAreaAsync"/>: a
	/// printer that says it can't print the size to the edge refuses the job with
	/// <see cref="NotSupportedException"/>, before anything is sent. One that doesn't say is sent the job, and decides.
	/// </remarks>
	public bool Borderless { get; init; }

	/// <summary>
	/// Gets a value indicating whether the job is held when it's submitted, so it isn't printed until
	/// <see cref="IPrintJob.ReleaseAsync"/> is called. <see langword="false"/> by default.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Check <see cref="PrinterCapabilities.SupportsHoldingJobs"/> first. CUPS queues and the Windows spooler hold
	/// jobs; many network printers don't. A printer that can't hold the job, or couldn't release it once held, refuses
	/// it with <see cref="NotSupportedException"/> before anything is sent, rather than printing it at once. The
	/// Windows spooler refuses a held job with an <see cref="OutputFile"/>, or for a queue set to print directly to the
	/// printer, as it would wait to finish writing either before the job could be released.
	/// </para>
	/// <para>
	/// A held job stays in the queue until something releases or cancels it, even after the application that
	/// submitted it has stopped: find it again with <see cref="IPrinter.GetJobsAsync"/>. To hold a job until a time
	/// of day on a CUPS queue or network printer, use the <c>ipp:job-hold-until</c> vendor option instead. It too is
	/// refused with <see cref="NotSupportedException"/>, before anything is sent, where the printer doesn't list its
	/// value, or where the value is <c>indefinite</c> and the printer can't release the job.
	/// </para>
	/// </remarks>
	public bool Hold { get; init; }

	/// <summary>
	/// Gets the job's priority, from <see cref="MinimumPriority"/> (1, the lowest) to <see cref="MaximumPriority"/>
	/// (100, the highest), or <see langword="null"/>, the default, for the print system's default.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Jobs of a higher priority print before those of a lower one that are still waiting. The defaults differ: IPP
	/// printers and CUPS usually give jobs 50, while a Windows queue gives them its default priority, usually 1, so
	/// on Windows any priority puts a job ahead of those that set none. The spooler's priorities run from 1 to 99,
	/// so 100 is set as 99.
	/// </para>
	/// <para>
	/// Check <see cref="PrinterCapabilities.SupportsJobPriority"/> first: a printer that has no priorities refuses
	/// the job with <see cref="NotSupportedException"/>. Change it later with <see cref="IPrintJob.SetPriorityAsync"/>.
	/// </para>
	/// </remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value is outside 1 to 100.</exception>
	public int? Priority
	{
		get
		{
			return this.priority;
		}

		init
		{
			if (value is { } given)
			{
				PrintOptions.ValidatePriority(given, nameof(PrintOptions.Priority));
			}

			this.priority = value;
		}
	}

	/// <summary>
	/// Gets the resolution to print at, or <see langword="null"/>, the default, for the printer's default.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Use one of the printer's <see cref="PrinterCapabilities.Resolutions"/>. A printer that lists resolutions refuses
	/// one it doesn't list with <see cref="NotSupportedException"/>, before anything is sent. Where Latiprimere renders
	/// the pages, a resolution above the print system's render limit, such as <c>MaxRenderDpi</c>, is refused the
	/// same way rather than printed lower.
	/// </para>
	/// <para>
	/// The Windows spooler keeps quality and resolution in one setting of the driver, so a job that sets both sends
	/// the resolution and not <see cref="Quality"/>, unless the Windows print system's options say otherwise.
	/// </para>
	/// </remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value is <c>default</c>, which has no dots.</exception>
	public PrintResolution? Resolution
	{
		get
		{
			return this.resolution;
		}

		init
		{
			if (value is { } given && (given.Across < 1 || given.Down < 1))
			{
				throw new ArgumentOutOfRangeException(nameof(PrintOptions.Resolution), given, null);
			}

			this.resolution = value;
		}
	}

	/// <summary>
	/// Gets how many pages to print on each side of a sheet, from 1, the default, to
	/// <see cref="MaximumPagesPerSheet"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The pages are placed left to right, then top to bottom, in the grid that gives them the most room, turned a
	/// quarter where that fits them better: two side by side on a portrait sheet, four in two rows of two, and so on
	/// for any count. Where Latiprimere renders the pages, as on the Windows spooler and for raster, it places them
	/// itself. A printer or CUPS queue sent a PDF as it is is asked to place them, with IPP's <c>number-up</c>, when
	/// it lists the count in <see cref="PrinterCapabilities.PagesPerSheet"/>; otherwise Latiprimere renders the PDF
	/// and places them, where it can, or refuses the job with <see cref="NotSupportedException"/>.
	/// </para>
	/// <para>
	/// <see cref="PageRanges"/> choose the pages before they are placed, and <see cref="Duplex"/> and
	/// <see cref="Copies"/> count sheets. Raw data's pages can't be seen, so a raw job with more than one page per
	/// sheet is refused with <see cref="NotSupportedException"/>.
	/// </para>
	/// </remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value is outside 1 to
	/// <see cref="MaximumPagesPerSheet"/>.</exception>
	public int PagesPerSheet
	{
		get
		{
			return this.pagesPerSheet;
		}

		init
		{
			ArgumentOutOfRangeException.ThrowIfLessThan(value, 1, nameof(PrintOptions.PagesPerSheet));
			ArgumentOutOfRangeException.ThrowIfGreaterThan(value, PrintOptions.MaximumPagesPerSheet, nameof(PrintOptions.PagesPerSheet));
			this.pagesPerSheet = value;
		}
	}

	/// <summary>
	/// Gets whether to print on one or both sides of the paper.
	/// </summary>
	public DuplexMode Duplex { get; init; } = DuplexMode.PrinterDefault;

	/// <summary>
	/// Gets the orientation in which to print pages.
	/// </summary>
	public PageOrientation Orientation { get; init; } = PageOrientation.PrinterDefault;

	/// <summary>
	/// Gets the paper size to print on, or <see langword="null"/> to use the printer's default.
	/// </summary>
	/// <remarks>
	/// Use one of the printer's <see cref="PrinterCapabilities.MediaSizes"/>, or a size made with
	/// <see cref="MediaSize.Custom"/> inside one of its <see cref="PrinterCapabilities.CustomMediaSizes"/>. Listed
	/// sizes are matched by <see cref="MediaSize.Name"/> only. The Windows spooler refuses a size the printer's driver
	/// neither lists nor takes as a custom size with <see cref="NotSupportedException"/>; IPP printers and CUPS decide
	/// for themselves, and may print on another size.
	/// </remarks>
	public MediaSize? MediaSize { get; init; }

	/// <summary>
	/// Gets whether to print in colour or monochrome.
	/// </summary>
	public ColorMode ColorMode { get; init; } = ColorMode.PrinterDefault;

	/// <summary>
	/// Gets how an image is sized on the paper: by default, shrunk to fit if it is larger, otherwise at its own size.
	/// </summary>
	/// <remarks>
	/// It applies to images, from <see cref="PrintContent.FromJpeg"/> and <see cref="PrintContent.FromPng"/>, and is
	/// ignored for other documents.
	/// </remarks>
	public ScalingMode Scaling { get; init; } = ScalingMode.PrinterDefault;

	/// <summary>
	/// Gets the paper source to print from, or <see langword="null"/> to use the printer's default.
	/// </summary>
	/// <remarks>
	/// Use one of the printer's <see cref="PrinterCapabilities.InputTrays"/>: tray IDs only mean something to the
	/// printer that reported them. Trays are matched by <see cref="InputTray.Id"/>. The Windows spooler refuses a tray
	/// the printer's driver doesn't list with <see cref="NotSupportedException"/>.
	/// </remarks>
	public InputTray? InputTray { get; init; }

	/// <summary>
	/// Gets settings for one print system only, which the other options don't cover, such as print quality,
	/// stapling or a driver's own settings. Empty by default.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Each key starts with the print system that reads it, and each print system ignores the others' keys:
	/// </para>
	/// <list type="bullet">
	/// <item><description>
	/// <c>ipp:</c>, read by CUPS and by network printers: an IPP attribute, such as <c>ipp:print-quality</c> =
	/// <c>5</c>. Values separated by commas are several values. Integers, <c>true</c> and <c>false</c>, keywords
	/// and names are recognised; collections such as <c>media-col</c> are not. Digits with a leading zero, such as
	/// <c>0012</c>, are a name, not an integer. A prefix gives a value's type where it would be read as another:
	/// <c>integer:</c>, <c>enum:</c>, <c>boolean:</c>, <c>keyword:</c>, <c>name:</c>, <c>text:</c> or
	/// <c>octetString:</c>, as in <c>ipp:job-password</c> = <c>octetString:1234</c>. A job password goes only over
	/// an encrypted connection, or CUPS's local socket; over plain IPP the job is refused unless the print system's
	/// options allow it.
	/// </description></item>
	/// <item><description>
	/// <c>cups:</c>, read by CUPS only, and sent the same way: a CUPS option, such as <c>cups:fit-to-page</c> =
	/// <c>true</c>.
	/// </description></item>
	/// <item><description>
	/// <c>windows:devmode</c>, read by the Windows spooler: a DEVMODE saved from the same printer's driver, encoded
	/// in base64, used for PDF jobs instead of the driver's defaults.
	/// </description></item>
	/// <item><description>
	/// <c>windows:print-ticket</c>, read by the Windows spooler: a Print Ticket in XML, which the printer's driver
	/// merges onto the driver's defaults, or onto <c>windows:devmode</c>, for PDF jobs. It reaches the driver's own
	/// features as well as the Print Schema's. Other <c>windows:</c> keys are refused with
	/// <see cref="NotSupportedException"/>.
	/// </description></item>
	/// </list>
	/// <para>
	/// These settings aren't portable between print systems, or often between printers: use the typed options
	/// where they exist. A key that sets something a typed option already sends, such as <c>ipp:copies</c> with
	/// <see cref="Copies"/>, is refused when the job is submitted. The dictionary is copied when set, and record
	/// equality compares it by reference.
	/// </para>
	/// </remarks>
	/// <exception cref="ArgumentNullException">The value, or one of its values, is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">A key doesn't start with <c>ipp:</c>, <c>cups:</c> or <c>windows:</c>
	/// followed by a name.</exception>
	public IReadOnlyDictionary<string, string> VendorOptions
	{
		get
		{
			return this.vendorOptions;
		}

		init
		{
			ArgumentNullException.ThrowIfNull(value, nameof(PrintOptions.VendorOptions));
			Dictionary<string, string> copy = new Dictionary<string, string>(StringComparer.Ordinal);

			foreach (KeyValuePair<string, string> option in value)
			{
				// A mistyped prefix would otherwise be ignored by every print system without a word
				bool hasPrefix = PrintOptions.VendorOptionPrefixes.Any
				(
					prefix => option.Key.Length > prefix.Length && option.Key.StartsWith(prefix, StringComparison.Ordinal)
				);

				if (!hasPrefix)
				{
					string message = ExceptionMessages.FormatVendorOptionKeyInvalid(option.Key);

					throw new ArgumentException(message, nameof(PrintOptions.VendorOptions));
				}

				ArgumentNullException.ThrowIfNull(option.Value, nameof(PrintOptions.VendorOptions));
				copy.Add(option.Key, option.Value);
			}

			this.vendorOptions = new ReadOnlyDictionary<string, string>(copy);
		}
	}

	/// <summary>
	/// Gets a file to print to instead of the printer's device, or <see langword="null"/> to print normally.
	/// </summary>
	/// <remarks>
	/// Supported by the Windows spooler, where it is required for virtual printers such as Microsoft Print to PDF
	/// in applications without a user interface. Print systems that can't print to a file throw
	/// <see cref="NotSupportedException"/> when this is set, rather than ignoring it.
	/// </remarks>
	public string? OutputFile { get; init; }

	/// <summary>
	/// Checks that a priority is from <see cref="MinimumPriority"/> to <see cref="MaximumPriority"/>.
	/// </summary>
	/// <param name="priority">The priority.</param>
	/// <param name="paramName">The name of the parameter or property it came from.</param>
	/// <exception cref="ArgumentOutOfRangeException">It isn't.</exception>
	internal static void ValidatePriority(int priority, string paramName)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(priority, PrintOptions.MinimumPriority, paramName);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(priority, PrintOptions.MaximumPriority, paramName);
	}
}
