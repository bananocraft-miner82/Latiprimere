using System.Collections.ObjectModel;
using System.Text;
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
	/// The longest <see cref="ReleasePin"/>, <see cref="AccountId"/> or <see cref="AccountingUserId"/>, in bytes of
	/// UTF-8, as IPP allows.
	/// </summary>
	public static readonly int MaximumJobTextLength = 255;

	/// <summary>
	/// The lightest a job can ask a label printer to print (<see cref="Darkness"/>).
	/// </summary>
	public static readonly int MinimumDarkness = -100;

	/// <summary>
	/// The darkest a job can ask a label printer to print (<see cref="Darkness"/>).
	/// </summary>
	public static readonly int MaximumDarkness = 100;

	/// <summary>
	/// The slowest print speed a job can ask for, in millimetres per second (<see cref="PrintSpeed"/>): a hundredth,
	/// as IPP sends it.
	/// </summary>
	public static readonly double MinimumPrintSpeed = 0.01;

	/// <summary>
	/// The fastest print speed a job can ask for, in millimetres per second (<see cref="PrintSpeed"/>): ten metres a
	/// second, far beyond any printer.
	/// </summary>
	public static readonly double MaximumPrintSpeed = 10_000;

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
	private string? releasePin;                                                               // Entered at the printer to release the job
	private string? accountId;                                                                // Charged for the job
	private string? accountingUserId;                                                         // The person charged for the job
	private PrintQuality quality = PrintQuality.PrinterDefault;                               // Draft, normal or high
	private DuplexMode duplex = DuplexMode.PrinterDefault;                                    // One- or two-sided
	private PageOrientation orientation = PageOrientation.PrinterDefault;                     // Which way up the page is
	private ColorMode colorMode = ColorMode.PrinterDefault;                                   // Colour, monochrome or bi-level
	private ScalingMode scaling = ScalingMode.PrinterDefault;                                 // How the page fits the paper
	private BannerPages bannerPages = BannerPages.PrinterDefault;                             // Sheets before or after the job
	private ContentOptimization optimizeFor = ContentOptimization.PrinterDefault;             // What the pages hold
	private MediaTracking mediaTracking = MediaTracking.PrinterDefault;                       // How each label is found
	private int? darkness;                                                                    // -100 to 100, or the printer's setting
	private double? printSpeed;                                                               // Millimetres per second, or the printer's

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
	/// <exception cref="ArgumentOutOfRangeException">The value isn't one <see cref="PrintQuality"/> defines.</exception>
	public PrintQuality Quality
	{
		get
		{
			return this.quality;
		}

		init
		{
			this.quality = PrintOptions.ValidateDefined(value, nameof(PrintOptions.Quality));
		}
	}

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
	/// <exception cref="ArgumentOutOfRangeException">The value holds one <see cref="Finishing"/> doesn't
	/// define.</exception>
	public IReadOnlyList<Finishing> Finishings
	{
		get
		{
			return this.finishings;
		}

		init
		{
			ArgumentNullException.ThrowIfNull(value, nameof(PrintOptions.Finishings));
			Finishing[] distinct = value.Distinct().ToArray();

			foreach (Finishing finishing in distinct)
			{
				PrintOptions.ValidateDefined(finishing, nameof(PrintOptions.Finishings));
			}

			this.finishings = Array.AsReadOnly(distinct);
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
	/// Gets the PIN that releases the job at the printer, or <see langword="null"/>, the default, to print it at once.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The job waits at the printer until someone enters this PIN on its panel, so a confidential document isn't left
	/// in the tray (IPP's <c>job-password</c>, PWG 5100.11). Check <see cref="PrinterCapabilities.MaxReleasePinLength"/>
	/// first: a printer that takes no PIN, or a shorter one, refuses the job with <see cref="NotSupportedException"/>
	/// before anything is sent, and one whose PIN takes only digits refuses other characters with
	/// <see cref="ArgumentException"/>, so the job never prints for anyone to collect, or waits for a PIN no one can
	/// type.
	/// </para>
	/// <para>
	/// The PIN goes only over an encrypted connection, or CUPS's local socket, unless the print system's options allow
	/// plain IPP. A Windows queue applies it only through its IPP printer, and refuses the job with
	/// <see cref="PrintException"/> otherwise. It is written as <c>(set)</c> by <see cref="ToString"/>, and never logged.
	/// </para>
	/// </remarks>
	/// <exception cref="ArgumentException">The value is empty, longer than <see cref="MaximumJobTextLength"/> bytes of
	/// UTF-8, or holds a control character, such as a NUL, a tab or a line break.</exception>
	public string? ReleasePin
	{
		get
		{
			return this.releasePin;
		}

		init
		{
			PrintOptions.ValidateJobText(value, nameof(PrintOptions.ReleasePin));
			this.releasePin = value;
		}
	}

	/// <summary>
	/// Gets the account or department the job is charged to, or <see langword="null"/>, the default, for none.
	/// </summary>
	/// <remarks>
	/// IPP's <c>job-account-id</c>. Check <see cref="PrinterCapabilities.SupportsAccountId"/> first: a printer that
	/// doesn't take one refuses the job with <see cref="NotSupportedException"/> before anything is sent, rather than
	/// printing it charged to no one. A Windows queue applies it only through its IPP printer.
	/// </remarks>
	/// <exception cref="ArgumentException">The value is empty, longer than <see cref="MaximumJobTextLength"/> bytes of
	/// UTF-8, or holds a control character, such as a NUL, a tab or a line break.</exception>
	public string? AccountId
	{
		get
		{
			return this.accountId;
		}

		init
		{
			PrintOptions.ValidateJobText(value, nameof(PrintOptions.AccountId));
			this.accountId = value;
		}
	}

	/// <summary>
	/// Gets the person the job is charged to, when not the one submitting it, or <see langword="null"/>, the default,
	/// for the one submitting it.
	/// </summary>
	/// <remarks>
	/// IPP's <c>job-accounting-user-id</c>, as when a service prints for its users. Check
	/// <see cref="PrinterCapabilities.SupportsAccountingUserId"/> first: a printer that doesn't take one refuses the job
	/// with <see cref="NotSupportedException"/> before anything is sent. A Windows queue applies it only through its IPP
	/// printer.
	/// </remarks>
	/// <exception cref="ArgumentException">The value is empty, longer than <see cref="MaximumJobTextLength"/> bytes of
	/// UTF-8, or holds a control character, such as a NUL, a tab or a line break.</exception>
	public string? AccountingUserId
	{
		get
		{
			return this.accountingUserId;
		}

		init
		{
			PrintOptions.ValidateJobText(value, nameof(PrintOptions.AccountingUserId));
			this.accountingUserId = value;
		}
	}

	/// <summary>
	/// Gets the banner pages to print with the job, sheets that name it and who sent it, so jobs are easy to tell apart
	/// in a shared tray.
	/// </summary>
	/// <remarks>
	/// Use one of the printer's <see cref="PrinterCapabilities.BannerPages"/>: a printer that doesn't list it refuses
	/// the job with <see cref="NotSupportedException"/> before anything is sent. The printer makes the pages, so
	/// a preview doesn't show them. A Windows queue applies them only through its IPP printer.
	/// </remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value isn't one <see cref="Latiprimere.BannerPages"/>
	/// defines.</exception>
	public BannerPages BannerPages
	{
		get
		{
			return this.bannerPages;
		}

		init
		{
			this.bannerPages = PrintOptions.ValidateDefined(value, nameof(PrintOptions.BannerPages));
		}
	}

	/// <summary>
	/// Gets what the job's pages hold, such as text or photographs, so the printer renders them to suit.
	/// </summary>
	/// <remarks>
	/// Use one of the printer's <see cref="PrinterCapabilities.ContentOptimizations"/>: a printer that doesn't list it
	/// refuses the job with <see cref="NotSupportedException"/> before anything is sent. A Windows queue applies it
	/// only through its IPP printer.
	/// </remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value isn't one <see cref="ContentOptimization"/>
	/// defines.</exception>
	public ContentOptimization OptimizeFor
	{
		get
		{
			return this.optimizeFor;
		}

		init
		{
			this.optimizeFor = PrintOptions.ValidateDefined(value, nameof(PrintOptions.OptimizeFor));
		}
	}

	/// <summary>
	/// Gets whether to print the job as a booklet: two pages on each side of a sheet, two-sided on the short edge, in
	/// the order that makes a booklet when the sheets are folded in half and stacked.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The pages, after <see cref="PageRanges"/>, are padded with blank pages to a multiple of four. A printer that makes
	/// booklets itself is asked to; otherwise Latiprimere lays them out wherever it can place pages on sheets, as for
	/// <see cref="PagesPerSheet"/>, for a printer that prints two-sided on the short edge. A printer it can do neither
	/// for refuses the job with <see cref="NotSupportedException"/> before anything is sent
	/// (<see cref="PrinterCapabilities.SupportsBooklet"/>); on Windows a one-sided queue still takes a booklet written to
	/// <see cref="OutputFile"/>.
	/// </para>
	/// <para>
	/// It can't be combined with <see cref="PagesPerSheet"/> above 1, a <see cref="Duplex"/> other than
	/// <see cref="DuplexMode.PrinterDefault"/> or <see cref="DuplexMode.ShortEdge"/>, or a <see cref="Collate"/> of
	/// <see langword="false"/>, as copies are whole booklets: a job that does is refused with
	/// <see cref="ArgumentException"/>. Folding and stapling are finishings to add, such as a booklet maker's.
	/// </para>
	/// <para>
	/// A booklet Latiprimere lays out is printed on the paper as it is fed, so its sides aren't turned for
	/// <see cref="Orientation"/>; a text job's pages are still laid out in it.
	/// </para>
	/// </remarks>
	public bool Booklet { get; init; }

	/// <summary>
	/// Gets how much lighter or darker a label printer prints than it is set to, from
	/// <see cref="MinimumDarkness"/> (-100, the lightest) to <see cref="MaximumDarkness"/> (100, the darkest), 0 as it
	/// is set; or <see langword="null"/>, the default, to leave it as it is set.
	/// </summary>
	/// <remarks>
	/// IPP's <c>print-darkness</c>. A printer with fewer steps (<see cref="PrinterCapabilities.DarknessLevels"/>) uses
	/// the nearest. A printer that doesn't list it refuses the job with <see cref="NotSupportedException"/> before
	/// anything is sent, and a Windows queue applies it only through its IPP printer. Raw data, such as ZPL, sets its
	/// own darkness and isn't changed.
	/// </remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value is outside -100 to 100.</exception>
	public int? Darkness
	{
		get
		{
			return this.darkness;
		}

		init
		{
			if (value is { } given)
			{
				ArgumentOutOfRangeException.ThrowIfLessThan(given, PrintOptions.MinimumDarkness, nameof(PrintOptions.Darkness));
				ArgumentOutOfRangeException.ThrowIfGreaterThan(given, PrintOptions.MaximumDarkness, nameof(PrintOptions.Darkness));
			}

			this.darkness = value;
		}
	}

	/// <summary>
	/// Gets how fast a label or receipt printer moves the media as it prints, in millimetres per second; or
	/// <see langword="null"/>, the default, for the printer's own speed.
	/// </summary>
	/// <remarks>
	/// IPP's <c>print-speed</c>, sent in hundredths of a millimetre per second. Slower usually prints sharper. Use a
	/// speed inside one of the printer's <see cref="PrinterCapabilities.PrintSpeeds"/>: a printer that doesn't list it
	/// refuses the job with <see cref="NotSupportedException"/> before anything is sent, and a Windows queue applies
	/// it only through its IPP printer.
	/// </remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value is below <see cref="MinimumPrintSpeed"/>, above
	/// <see cref="MaximumPrintSpeed"/>, or not a number.</exception>
	public double? PrintSpeed
	{
		get
		{
			return this.printSpeed;
		}

		init
		{
			if (value is { } given && !(given >= PrintOptions.MinimumPrintSpeed && given <= PrintOptions.MaximumPrintSpeed))
			{
				throw new ArgumentOutOfRangeException(nameof(PrintOptions.PrintSpeed), given, ExceptionMessages.FormatPrintSpeedOutOfRange(PrintOptions.MinimumPrintSpeed, PrintOptions.MaximumPrintSpeed));
			}

			this.printSpeed = value;
		}
	}

	/// <summary>
	/// Gets how a label printer finds where each label starts: the gap between labels, a black mark, or none for
	/// continuous media.
	/// </summary>
	/// <remarks>
	/// IPP's <c>media-tracking</c>, sent in <c>media-col</c> with the paper size, tray and type. Use one of the
	/// printer's <see cref="PrinterCapabilities.MediaTrackings"/>: a printer that doesn't list it refuses the job with
	/// <see cref="NotSupportedException"/> before anything is sent, and a Windows queue applies it only through its IPP
	/// printer.
	/// </remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value isn't one <see cref="Latiprimere.MediaTracking"/>
	/// defines.</exception>
	public MediaTracking MediaTracking
	{
		get
		{
			return this.mediaTracking;
		}

		init
		{
			this.mediaTracking = PrintOptions.ValidateDefined(value, nameof(PrintOptions.MediaTracking));
		}
	}

	/// <summary>
	/// Gets whether to print on one or both sides of the paper.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">The value isn't one <see cref="DuplexMode"/> defines.</exception>
	public DuplexMode Duplex
	{
		get
		{
			return this.duplex;
		}

		init
		{
			this.duplex = PrintOptions.ValidateDefined(value, nameof(PrintOptions.Duplex));
		}
	}

	/// <summary>
	/// Gets the orientation in which to print pages.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">The value isn't one <see cref="PageOrientation"/> defines.</exception>
	public PageOrientation Orientation
	{
		get
		{
			return this.orientation;
		}

		init
		{
			this.orientation = PrintOptions.ValidateDefined(value, nameof(PrintOptions.Orientation));
		}
	}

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
	/// <exception cref="ArgumentOutOfRangeException">The value isn't one <see cref="Latiprimere.ColorMode"/> defines.</exception>
	public ColorMode ColorMode
	{
		get
		{
			return this.colorMode;
		}

		init
		{
			this.colorMode = PrintOptions.ValidateDefined(value, nameof(PrintOptions.ColorMode));
		}
	}

	/// <summary>
	/// Gets how an image is sized on the paper: by default, shrunk to fit if it is larger, otherwise at its own size.
	/// </summary>
	/// <remarks>
	/// It applies to images, from <see cref="PrintContent.FromJpeg"/> and <see cref="PrintContent.FromPng"/>, and is
	/// ignored for other documents.
	/// </remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value isn't one <see cref="ScalingMode"/> defines.</exception>
	public ScalingMode Scaling
	{
		get
		{
			return this.scaling;
		}

		init
		{
			this.scaling = PrintOptions.ValidateDefined(value, nameof(PrintOptions.Scaling));
		}
	}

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
	/// Checks that a setting's value is one its enum defines, as a cast integer would reach the printer as a setting no
	/// printer lists, or none at all.
	/// </summary>
	/// <typeparam name="T">The enum.</typeparam>
	/// <param name="value">The value.</param>
	/// <param name="paramName">The name of the property it came from.</param>
	/// <returns>The value.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The enum doesn't define it.</exception>
	private static T ValidateDefined<T>(T value, string paramName)
		where T : struct, Enum
	{
		return Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(paramName, value, null);
	}

	/// <summary>
	/// Checks that text sent with a job, such as a PIN, is either absent or something IPP can carry.
	/// </summary>
	/// <param name="value">The text, or <see langword="null"/>.</param>
	/// <param name="paramName">The name of the property it came from.</param>
	/// <exception cref="ArgumentException">It is empty, longer than <see cref="MaximumJobTextLength"/> bytes of
	/// UTF-8, or holds a control character.</exception>
	private static void ValidateJobText(string? value, string paramName)
	{
		if (value is null)
		{
			return;
		}

		if (value.Length == 0)
		{
			throw new ArgumentException(ExceptionMessages.FormatJobTextEmpty(paramName), paramName);
		}

		if (Encoding.UTF8.GetByteCount(value) > PrintOptions.MaximumJobTextLength)
		{
			throw new ArgumentException(ExceptionMessages.FormatJobTextTooLong(paramName, PrintOptions.MaximumJobTextLength), paramName);
		}

		// No panel can type a NUL or a tab, so a PIN with one would keep its job waiting for good, and a line break or
		// escape sequence in an account would reach the printer's logs and pages. The text isn't repeated: it may be a
		// PIN
		if (value.Any(char.IsControl))
		{
			throw new ArgumentException(ExceptionMessages.FormatJobTextControlCharacter(paramName), paramName);
		}
	}

	/// <summary>
	/// Writes the options for <see cref="ToString"/>, as the compiler would, but with <see cref="ReleasePin"/> written
	/// as <c>(set)</c>, so a PIN never reaches a log through it.
	/// </summary>
	/// <param name="builder">The text being built.</param>
	/// <returns><see langword="true"/>, as there is always something to write.</returns>
	private bool PrintMembers(StringBuilder builder)
	{
		builder.Append("JobName = ").Append(this.JobName);
		builder.Append(", Copies = ").Append(this.Copies);
		builder.Append(", PageRanges = ").Append(this.PageRanges);
		builder.Append(", Collate = ").Append(this.Collate);
		builder.Append(", Quality = ").Append(this.Quality);
		builder.Append(", Finishings = ").Append(this.Finishings);
		builder.Append(", OutputBin = ").Append(this.OutputBin);
		builder.Append(", MediaType = ").Append(this.MediaType);
		builder.Append(", Borderless = ").Append(this.Borderless);
		builder.Append(", Hold = ").Append(this.Hold);
		builder.Append(", Priority = ").Append(this.Priority);
		builder.Append(", Resolution = ").Append(this.Resolution);
		builder.Append(", PagesPerSheet = ").Append(this.PagesPerSheet);
		builder.Append(", ReleasePin = ").Append(this.ReleasePin is null ? string.Empty : "(set)");
		builder.Append(", AccountId = ").Append(this.AccountId);
		builder.Append(", AccountingUserId = ").Append(this.AccountingUserId);
		builder.Append(", BannerPages = ").Append(this.BannerPages);
		builder.Append(", OptimizeFor = ").Append(this.OptimizeFor);
		builder.Append(", Booklet = ").Append(this.Booklet);
		builder.Append(", Darkness = ").Append(this.Darkness);
		builder.Append(", PrintSpeed = ").Append(this.PrintSpeed);
		builder.Append(", MediaTracking = ").Append(this.MediaTracking);
		builder.Append(", Duplex = ").Append(this.Duplex);
		builder.Append(", Orientation = ").Append(this.Orientation);
		builder.Append(", MediaSize = ").Append(this.MediaSize);
		builder.Append(", ColorMode = ").Append(this.ColorMode);
		builder.Append(", Scaling = ").Append(this.Scaling);
		builder.Append(", InputTray = ").Append(this.InputTray);
		builder.Append(", VendorOptions = ").Append(this.VendorOptions);
		builder.Append(", OutputFile = ").Append(this.OutputFile);

		return true;
	}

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
