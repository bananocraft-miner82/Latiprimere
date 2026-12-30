using System.Globalization;
using System.Xml;
using Latiprimere.Ipp;
using Latiprimere.Ipp.Documents;
using Latiprimere.Ipp.Mapping;
using Latiprimere.Ipp.Raster;
using Latiprimere.Rendering;
using Latiprimere.Windows.DirectIpp;
using Latiprimere.Windows.Gdi;
using Latiprimere.Windows.Interop;
using Latiprimere.Windows.Mapping;
using Latiprimere.Windows.PrintTickets;
using Latiprimere.Windows.Resources;
using Latiprimere.Windows.Spooler;

namespace Latiprimere.Windows;

/// <summary>
/// A printer managed by the Windows spooler.
/// </summary>
/// <remarks>
/// Raw data is sent to the printer unchanged, so <see cref="PrintOptions"/> settings such as duplex, colour and
/// paper size are not applied to it: the data itself controls the output. Copies are made by sending the data again.
/// PDF documents are rasterised (which needs an <see cref="IPdfRasterizer"/>, such as the
/// Latiprimere.Rendering.Pdfium package) and drawn through GDI, with the options applied through the printer driver.
/// A paper size or tray the driver doesn't list is refused, since the driver would print on its default instead.
/// Raw data is refused for drivers known to drop it silently, and PDFs for drivers that print text only (see
/// <see cref="DriverQuirks"/>), unless the PDF goes straight to the queue's IPP printer.
/// With <see cref="WindowsOptions.PrintPdfOverIpp"/> on, a PDF job for a queue whose IPP printer is known and accepts
/// PDF goes straight to the printer instead (ADR 0027).
/// </remarks>
internal sealed class WindowsPrinter : IWindowsPrinter, IPrinterSettingsWindow
{
	/// <summary>
	/// Goes before the IPP <c>job-id</c> in the ID of a job sent straight to the queue's IPP printer, to tell it from
	/// the spooler's job IDs, which are numbers too.
	/// </summary>
	internal const string IppJobIdPrefix = "ipp:";

	private const string SpoolerName = "Windows spooler"; // The print system, as the test page names it

	private const string PageBorderlessFeature = "psk:PageBorderless"; // Print Schema's borderless feature (ADR 0061)
	private const string BorderlessOption = "psk:Borderless";          // And its option to print to the edge

	private readonly WindowsPrintContext context; // Spooler, GDI and rasteriser
	private readonly string printerName;          // The spooler's name for the printer
	private readonly string? driverName;          // The printer's driver, if the spooler reported it
	private readonly string? portName;            // The queue's port, which names the printer's URL for some queues
	private volatile WindowsIppMatch? ippMatch;   // The queue's IPP printer, once known to accept PDF or raster
	private volatile bool ippPrinterRefusesPdf;   // Whether the queue's IPP printer said it takes neither
	private volatile bool ippPrinterNeedsAuthentication; // Whether it asks for authentication it won't be given
	private volatile bool lacksPrintTickets;      // Whether the driver turned out to have no Print Ticket support
	private readonly WindowsSupplyReader supplies; // The queue's supplies, kept for a minute (ADR 0066)

	private static readonly TimeSpan MarginsLifetime = TimeSpan.FromMinutes(5); // How long a paper's margins are kept
	private readonly Lock marginsLock = new Lock();                             // Guards the dictionary below
	private readonly Dictionary<PaperKey, (PageMargins? Margins, long ReadAt)> marginsByPaper = new Dictionary<PaperKey, (PageMargins? Margins, long ReadAt)>(); // The driver's margins for each paper, once read, and when

	/// <summary>
	/// Initialises a new instance of the <see cref="WindowsPrinter"/> class.
	/// </summary>
	/// <param name="context">The spooler, GDI and rasteriser.</param>
	/// <param name="printerName">The spooler's name for the printer.</param>
	/// <param name="driverName">The printer's driver name, or <see langword="null"/> if not known.</param>
	/// <param name="portName">The queue's port name, or <see langword="null"/> if not known.</param>
	/// <param name="info">Information about the printer.</param>
	public WindowsPrinter(WindowsPrintContext context, string printerName, string? driverName, string? portName, PrinterInfo info)
	{
		this.context = context;
		this.printerName = printerName;
		this.driverName = driverName;
		this.portName = portName;
		this.Info = info;
		this.supplies = new WindowsSupplyReader(context, printerName, this.FindIppPrinterToAskAsync);
	}

	/// <inheritdoc/>
	public PrinterInfo Info { get; }

	/// <inheritdoc/>
	/// <remarks>
	/// Every setting but <see cref="PrintOptions.Finishings"/> and <see cref="PrintOptions.OutputBin"/>, which a
	/// driver reaches only through its Print Capabilities: set them with <c>windows:feature:</c> vendor options
	/// (ADR 0056). A job that sets both <see cref="PrintOptions.Quality"/> and <see cref="PrintOptions.Resolution"/>
	/// is sent one of them, as <see cref="WindowsOptions.QualityWithResolution"/> says (ADR 0083).
	/// </remarks>
	public PrintOptionKinds AppliedOptions
	{
		get
		{
			return PrintOptionKinds.JobName
					| PrintOptionKinds.Copies
					| PrintOptionKinds.Duplex
					| PrintOptionKinds.Orientation
					| PrintOptionKinds.MediaSize
					| PrintOptionKinds.ColorMode
					| PrintOptionKinds.Scaling
					| PrintOptionKinds.InputTray
					| PrintOptionKinds.VendorOptions
					| PrintOptionKinds.OutputFile
					| PrintOptionKinds.PageRanges
					| PrintOptionKinds.Collate
					| PrintOptionKinds.Quality
					| PrintOptionKinds.MediaType
					| PrintOptionKinds.Borderless
					| PrintOptionKinds.Hold
					| PrintOptionKinds.Priority
					| PrintOptionKinds.Resolution
					| PrintOptionKinds.PagesPerSheet
					| IppOfficeSettings.AppliedOptions;
		}
	}

	/// <inheritdoc/>
	public string QueueName
	{
		get
		{
			return this.printerName;
		}
	}

	/// <summary>Gets how many papers' margins are kept, so tests can see old ones go.</summary>
	internal int KeptMarginsCount
	{
		get
		{
			lock (this.marginsLock)
			{
				return this.marginsByPaper.Count;
			}
		}
	}

	/// <inheritdoc/>
	public Task<string> GetPrintCapabilitiesAsync(string? printTicket = null, CancellationToken cancellationToken = default)
	{
		// Checked here, so a bad ticket fails before any call to the driver
		byte[][] tickets = printTicket is null ? [] : [WindowsVendorOptions.EncodePrintTicket(printTicket)];

		// The Print Ticket API blocks, so run it off the caller's thread
		return Task.Run
		(
			() => PrintSchemaText.ToText(this.context.Spool.GetPrintCapabilities(this.printerName, baseDevMode: null, tickets)),
			cancellationToken
		);
	}

	/// <inheritdoc/>
	public Task<string> GetDefaultPrintTicketAsync(CancellationToken cancellationToken = default)
	{
		return Task.Run
		(
			() => PrintSchemaText.ToText(this.context.Spool.GetDefaultPrintTicket(this.printerName)),
			cancellationToken
		);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// What the driver keeps to itself comes back as <c>windows:devmode</c>, in place of the options' own
	/// <c>windows:</c> keys, which it then holds. A job with it always goes through the driver (ADR 0027).
	/// </remarks>
	public Task<PrintOptions?> ShowSettingsAsync(PrintOptions options, nint ownerWindow = 0, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(options);

		WindowsVendorSettings vendorSettings = WindowsVendorOptions.Read(options.VendorOptions);

		return StaThread.RunAsync(() => this.ShowSettings(options, vendorSettings, ownerWindow, cancellationToken), cancellationToken);
	}

	/// <summary>
	/// Shows the driver's settings window, and reads what the user chose. Blocks until it closes.
	/// </summary>
	/// <param name="options">The options to start from.</param>
	/// <param name="vendorSettings">Their <c>windows:</c> vendor options.</param>
	/// <param name="ownerWindow">The window it belongs to, or zero.</param>
	/// <param name="cancellationToken">Closes the window.</param>
	/// <returns>The options to print with, or <see langword="null"/> if the user cancelled.</returns>
	private PrintOptions? ShowSettings
	(
		PrintOptions          options,
		WindowsVendorSettings vendorSettings,
		nint                  ownerWindow,
		CancellationToken     cancellationToken
	)
	{
		// The window starts from the settings a job with these options would have
		PrintOptions shown = this.ChooseQualityOrResolution(BookletRules.WithBookletSides(options));
		PaperChoice paper = this.FindPaperAndBin(shown, vendorSettings.DevMode);
		List<byte[]> tickets = this.CreatePrintTickets(shown, vendorSettings);

		if (shown.Borderless)
		{
			this.AddBorderlessTicket(tickets, shown, vendorSettings, paper);
		}

		GdiJobSettings settings = new GdiJobSettings
		{
			PrinterName  = this.printerName,
			Options      = shown,
			PaperId      = paper.PaperId,
			BinId        = paper.BinId,
			CustomPaper  = paper.CustomPaper,
			MediaTypeId  = paper.MediaTypeId,
			SavedDevMode = vendorSettings.DevMode,
			PrintTickets = tickets
		};

		if (this.context.Gdi.ShowSettings(settings, ownerWindow, cancellationToken) is not DriverSettings chosen)
		{
			return null;
		}

		WindowsCapabilitiesRecord record = this.context.Spool.GetCapabilities(this.printerName, includePrintSchema: false)
			?? throw new PrintException(ExceptionMessages.FormatPrinterNoLongerAvailable(this.printerName));

		return DriverSettingsMapper.AddTo(options, chosen, record);
	}

	/// <inheritdoc/>
	public async Task<IPrintJob> SubmitAsync(PrintContent content, PrintOptions options, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(content);
		ArgumentNullException.ThrowIfNull(options);

		// A booklet is two-sided on the short edge, its copies whole booklets, laid out here on every queue unless its
		// IPP printer makes them; what would undo it is refused first (ADR 0084)
		BookletRules.Check(options, content.Format);
		options = BookletRules.WithBookletSides(options);

		// The spooler finishes writing a file before the job's last call returns, which a held job never does, so the
		// submission would wait for a release the caller couldn't yet ask for (ADR 0077's spike)
		if (options.Hold && options.OutputFile is not null)
		{
			throw new NotSupportedException(ExceptionMessages.HoldNotWithOutputFile);
		}

		// Spooler and GDI calls block, so run them off the caller's thread
		string documentName = options.JobName ?? DisplayStrings.DefaultJobName;
		string? outputFile = options.OutputFile is null ? null : Path.GetFullPath(options.OutputFile);

		// Checked for raw jobs too, which don't use a DEVMODE, so an unsupported key is never ignored
		WindowsVendorSettings vendorSettings = WindowsVendorOptions.Read(options.VendorOptions);

		// Latiprimere places the pages itself, so a driver asked to as well would put sheets on sheets (ADR 0083)
		if (options.PagesPerSheet > 1 && WindowsPrinter.FindPagesPerSheetFeature(vendorSettings) is { } feature)
		{
			throw new ArgumentException(ExceptionMessages.FormatPagesPerSheetWithFeature(feature), nameof(options));
		}

		// A PDF, image or text for a queue in front of an IPP printer may go straight to it (ADR 0027, ADR 0047,
		// ADR 0048)
		string? offIppPrinter = null; // Why the job didn't go to the queue's IPP printer, where that is known

		if (content.Format is DocumentFormat.Pdf || DocumentConverter.CanConvert(content.Format))
		{
			(IPrintJob? ippJob, offIppPrinter) = await this.TrySubmitOverIppAsync(content, options, cancellationToken).ConfigureAwait(false);

			if (ippJob is not null)
			{
				WindowsTelemetry.RecordRoute(WindowsTelemetry.IppRoute);

				return ippJob;
			}
		}

		// The queue ignores ipp: keys, so a job meant to wait for its PIN at the printer would print at once, for
		// anyone to collect: refused instead, whether the PIN is PrintOptions.ReleasePin or the vendor option
		string? pinSetting = IppOfficeSettings.FindPinSetting(options, IppVendorAttributeMapper.NetworkPrefixes);

		// Nor can a queue apply an account, banner pages, what the pages hold or a label printer's settings: only its
		// IPP printer can (D1 of ADR 0084). Where there is one, the refusal says what kept the job off it, as the
		// capabilities said yes (S-01 of the ADR 0084 audit)
		string? setting = WindowsPrinter.FindQueueCantApply(options);

		if (pinSetting is not null || setting is not null)
		{
			string? reason = offIppPrinter ?? await this.ExplainOffIppPrinterAsync(content, options, cancellationToken).ConfigureAwait(false);

			if (pinSetting is not null)
			{
				throw new PrintException(reason is null
					? ExceptionMessages.FormatJobPasswordNeedsIppPrinter(this.printerName, pinSetting)
					: ExceptionMessages.FormatJobPasswordNeedsIppPrinterBecause(this.printerName, pinSetting, reason));
			}

			throw new NotSupportedException(reason is null
				? ExceptionMessages.FormatOfficeSettingNeedsIppPrinter(this.printerName, setting!)
				: ExceptionMessages.FormatOfficeSettingNeedsIppPrinterBecause(this.printerName, setting!, reason));
		}

		// A booklet's sides are printed back to back, so a queue whose driver prints one side would put each on a sheet
		// of its own, which can't be folded. A file holds the sides, to be printed two-sided later, as Microsoft Print
		// to PDF writes them; a queue whose capabilities can't be read fails as it is printed to
		if (options.Booklet && options.OutputFile is null && !await this.CanPrintBookletSidesAsync(cancellationToken).ConfigureAwait(false))
		{
			throw new NotSupportedException(ExceptionMessages.FormatBookletNeedsTwoSidedQueue(this.printerName));
		}

		// A queue that prints directly writes each job to its port as it is submitted, so a held job's last call never
		// returns, as for a file (H-05 of the ADR 0077 audit)
		if (options.Hold && await this.PrintsDirectlyAsync(cancellationToken).ConfigureAwait(false))
		{
			throw new NotSupportedException(ExceptionMessages.FormatHoldNotOnDirectQueue(this.printerName));
		}

		// Raw data's pages can't be seen, so they can't be placed (ADR 0083)
		if (content.Format is DocumentFormat.Raw && options.PagesPerSheet > 1)
		{
			throw new NotSupportedException(ExceptionMessages.PagesPerSheetNotForRawData);
		}

		// The driver keeps quality and resolution in one setting, so it is sent one of them (ADR 0083)
		options = this.ChooseQualityOrResolution(options);

		WindowsTelemetry.RecordRoute(WindowsTelemetry.DriverRoute);

		int jobNumber = content.Format switch
		{
			DocumentFormat.Raw when options.PageRanges.Count > 0 => throw new NotSupportedException(ExceptionMessages.PageRangesNotForRawData),
			DocumentFormat.Raw => await this.SubmitRawAsync(content, options.Copies, documentName, outputFile, WindowsJobStart.From(options), cancellationToken)
											.ConfigureAwait(false),
			DocumentFormat.Pdf => await this.SubmitPdfAsync(content, options, vendorSettings, documentName, outputFile, cancellationToken)
											.ConfigureAwait(false),
			DocumentFormat.Jpeg or DocumentFormat.Png or DocumentFormat.Text => await this.SubmitConvertedAsync(content, options, vendorSettings, documentName, outputFile, cancellationToken)
											.ConfigureAwait(false),
			_ => throw WindowsPrinter.CreateFormatNotSupportedException(content.Format),
		};

		// Everything but raw data goes through Latiprimere's GDI path, whose pages are sides (ADR 0084)
		return new WindowsPrintJob
		(
			this.context.Spool,
			this.printerName,
			this.Info.Id,
			jobNumber,
			this.context.TimeProvider,
			countsSides: content.Format is not DocumentFormat.Raw
		);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// Documents other than raw data are combined into one PDF, with blank pages so each starts on a new sheet, and
	/// printed as that PDF is: one GDI document, so one job in the queue, or one job to the queue's IPP printer. Raw data
	/// goes to the spooler as one raw job (ADR 0087).
	/// </remarks>
	public async Task<IPrintJob> SubmitAsync(IReadOnlyList<PrintContent> documents, PrintOptions options, CancellationToken cancellationToken)
	{
		MultipleDocumentJob.Check(documents, options);

		if (documents.Count == 1)
		{
			return await this.SubmitAsync(documents[0], options, cancellationToken).ConfigureAwait(false);
		}

		if (MultipleDocumentJob.IsRawData(documents))
		{
			return await this.SubmitRawDocumentsAsync(documents, options, cancellationToken).ConfigureAwait(false);
		}

		IPdfCombiner combiner = MultipleDocumentJob.FindCombiner(this.context.PdfRasterizer as IPdfCombiner, this.Info.Id);

		// The driver's capabilities block, so are read off the caller's thread, once, for its sides, paper and margins
		WindowsCapabilitiesRecord? record = await Task.Run(() => this.context.Spool.GetCapabilities(this.printerName, includePrintSchema: false), cancellationToken)
													  .ConfigureAwait(false);

		bool isTwoSided = options.Duplex == DuplexMode.PrinterDefault
			? record?.DefaultDuplex is DevModeConstants.DuplexVertical or DevModeConstants.DuplexHorizontal
			: options.Duplex is DuplexMode.LongEdge or DuplexMode.ShortEdge;

		using MemoryStream combined = await MultipleDocumentJob
			.CombineAsync(documents, combiner, MultipleDocumentJob.ToPageMultiple(options, isTwoSided), (document, token) => this.LayOutAsPdfAsync(document, options, record, token), cancellationToken)
			.ConfigureAwait(false);

		return await this.SubmitAsync(PrintContent.FromPdf(combined), options, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Lays an image or text out as a PDF on the paper it would be printed on alone, for a job of several documents: by its
	/// own shape, as the job's orientation applies to every page of the combined PDF alike (ADR 0087).
	/// </summary>
	/// <param name="document">The image or text.</param>
	/// <param name="options">The job's options.</param>
	/// <param name="record">The driver's capabilities, or <see langword="null"/> if the queue has gone.</param>
	/// <param name="cancellationToken">A token to cancel it.</param>
	/// <returns>The PDF.</returns>
	private Task<MemoryStream> LayOutAsPdfAsync(PrintContent document, PrintOptions options, WindowsCapabilitiesRecord? record, CancellationToken cancellationToken)
	{
		// Refused as a PDF would be, before anything is laid out
		if (DriverQuirks.PrintsTextOnly(this.driverName))
		{
			throw new NotSupportedException(ExceptionMessages.FormatDriverPrintsTextOnly(this.printerName, this.driverName));
		}

		return Task.Run
		(
			() =>
			{
				MediaSize paper = options.MediaSize ?? this.FindDefaultPaper(record);
				(MemoryStream pdf, _) = DocumentConverter.ToPdf(document, paper, options with { Orientation = PageOrientation.PrinterDefault }, this.ReadLayoutMargins(record, paper));

				return pdf;
			},
			cancellationToken
		);
	}

	/// <summary>
	/// Submits several documents of raw data as one raw job, one after another; each copy reads them all again, so
	/// copies are whole sets (ADR 0087).
	/// </summary>
	/// <param name="documents">The documents, every one raw data.</param>
	/// <param name="options">The job's options.</param>
	/// <param name="cancellationToken">A token to cancel the submission.</param>
	/// <returns>The job.</returns>
	private async Task<IPrintJob> SubmitRawDocumentsAsync(IReadOnlyList<PrintContent> documents, PrintOptions options, CancellationToken cancellationToken)
	{
		ConcatenatedStream joined = new ConcatenatedStream(documents.Select(document => document.Content).ToList());

		await using (joined.ConfigureAwait(false))
		{
			return await this.SubmitAsync(PrintContent.FromRaw(joined), options, cancellationToken).ConfigureAwait(false);
		}
	}

	/// <inheritdoc/>
	/// <remarks>
	/// The spooler removes a job once it has printed, unless the printer's "Keep printed documents" setting is on. A
	/// job sent straight to the queue's IPP printer, whose ID starts <c>ipp:</c>, is asked of that printer, which needs
	/// <see cref="WindowsOptions.PrintPdfOverIpp"/> on. A printer that can't be reached, or a WSD queue's printer that
	/// can't be found, throws a <see cref="PrintException"/>: the job may still be there.
	/// </remarks>
	public async Task<IPrintJob?> GetJobAsync(string jobId, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(jobId);

		if (jobId.StartsWith(WindowsPrinter.IppJobIdPrefix, StringComparison.Ordinal))
		{
			IppPrinter? printer = await this.FindIppPrinterForJobAsync(jobId, cancellationToken).ConfigureAwait(false);

			return printer is null
				? null
				: await printer.GetJobAsync(jobId, cancellationToken).ConfigureAwait(false);
		}

		if (!int.TryParse(jobId, NumberStyles.None, CultureInfo.InvariantCulture, out int jobNumber) || jobNumber <= 0)
		{
			return null;
		}

		// Spooler calls block, so run them off the caller's thread
		WindowsJobRecord? job = await Task.Run(() => this.context.Spool.GetJob(this.printerName, jobNumber), cancellationToken)
										  .ConfigureAwait(false);

		return job is null
			? null
			: new WindowsPrintJob(this.context.Spool, this.printerName, this.Info.Id, jobNumber, this.context.TimeProvider);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// <para>
	/// The spooler's jobs, read with <c>EnumJobs</c>. It lists every user's jobs to anyone who can print to the queue,
	/// with their document names, and forgets printed jobs unless the queue keeps printed documents. Only own jobs are
	/// those whose owner is the signed-in user.
	/// </para>
	/// <para>
	/// With <see cref="WindowsOptions.PrintPdfOverIpp"/> on, the queue's IPP printer's jobs are listed too, with IDs
	/// that start <c>ipp:</c>: the PDFs sent to it, and jobs from other computers. Its unfinished jobs come after the
	/// spooler's, which are still to be sent; finished jobs from both are put together, newest submitted first, as the
	/// spooler doesn't say when a job finished. A job being sent from the spooler to the printer may show twice. A
	/// printer that can't be reached is left out, and logged (ADR 0070).
	/// </para>
	/// </remarks>
	public async Task<IReadOnlyList<PrintJobInfo>> GetJobsAsync(PrintJobQuery? query = null, CancellationToken cancellationToken = default)
	{
		query ??= PrintJobQuery.Default;

		// Spooler calls block, so run them off the caller's thread
		IReadOnlyList<WindowsJobRecord> records = await Task
			.Run(() => this.context.Spool.EnumerateJobs(this.printerName, PrintJobQuery.MaximumLimit), cancellationToken)
			.ConfigureAwait(false);

		DateTimeOffset timestamp = this.context.TimeProvider.GetUtcNow();
		string userName = Environment.UserName;

		List<PrintJobInfo> spooled = records
			.Where(record => !query.OnlyOwnJobs || string.Equals(record.UserName, userName, StringComparison.OrdinalIgnoreCase))
			.OrderBy(record => record.Position <= 0 ? int.MaxValue : record.Position)
			.Select(record => WindowsJobListingMapper.ToPrintJobInfo(record, this.Info.Id, timestamp))
			.Where(job => query.IncludeFinished || !job.Status.IsTerminal)
			.ToList();

		IReadOnlyList<PrintJobInfo> sent = await this.ReadIppPrinterJobsAsync(query, cancellationToken).ConfigureAwait(false);

		IEnumerable<PrintJobInfo> unfinished = spooled.Where(job => !job.Status.IsTerminal)
			.Concat(sent.Where(job => !job.Status.IsTerminal));

		IEnumerable<PrintJobInfo> finished = spooled.Where(job => job.Status.IsTerminal)
			.Concat(sent.Where(job => job.Status.IsTerminal))
			.OrderByDescending(job => job.SubmittedAt ?? DateTimeOffset.MinValue);

		return unfinished.Concat(finished).Take(query.Limit).ToList();
	}

	/// <summary>
	/// Lists the jobs of the queue's IPP printer, with <see cref="WindowsOptions.PrintPdfOverIpp"/> on.
	/// </summary>
	/// <param name="query">Which jobs to list.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The printer's jobs, or none when the route is off, the queue has no IPP printer, or it can't be
	/// asked, which is logged.</returns>
	private async Task<IReadOnlyList<PrintJobInfo>> ReadIppPrinterJobsAsync(PrintJobQuery query, CancellationToken cancellationToken)
	{
		IppPrinter? printer = await this.FindIppPrinterToAskAsync(cancellationToken).ConfigureAwait(false);

		if (printer is null)
		{
			return [];
		}

		try
		{
			return await printer.GetJobsAsync(query, cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception)
			when (exception is PrintException or NotSupportedException || IppResponseErrors.IsUnreadableData(exception))
		{
			WindowsLog.IppPrinterJobsUnavailable(this.context.Logger, this.printerName, printer.PrinterUri, exception);

			return [];
		}
	}

	/// <inheritdoc/>
	/// <remarks>
	/// The spooler gives no message, so <see cref="PrinterStatus.StateMessage"/> is <see langword="null"/>; its
	/// status flags are given as IPP reasons, such as <c>paused</c> or <c>media-empty-error</c> (ADR 0049). The
	/// supplies come from the queue's IPP printer, with <see cref="WindowsOptions.PrintPdfOverIpp"/> on, or from its
	/// driver through bidirectional communication, which WSD queues answer; read at most once a minute, and waited for
	/// at most a few seconds, as both may ask the printer (ADR 0066).
	/// </remarks>
	public async Task<PrinterStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		// Spooler calls block, so run them off the caller's thread
		WindowsPrinterRecord printer = await Task.Run(() => this.context.Spool.GetPrinter(this.printerName), cancellationToken).ConfigureAwait(false)
			?? throw new PrintException(ExceptionMessages.FormatPrinterNoLongerAvailable(this.printerName));

		PrinterStatus status = WindowsPrinterStatusMapper.ToPrinterStatus(printer, this.Info.Id, this.context.TimeProvider.GetUtcNow());

		return status with { Supplies = await this.supplies.ReadAsync(cancellationToken).ConfigureAwait(false) };
	}

	/// <inheritdoc/>
	/// <remarks>
	/// The spooler signals each change to the printer, so its state is read when one comes, and at least every 30
	/// seconds, as a driver's own status, such as paper out, may not be signalled (ADR 0049). If the spooler can't
	/// signal, or stops being able to, the state is read every <paramref name="pollInterval"/>. A state that can't be
	/// read is reported as <see cref="PrinterState.Unknown"/>, with why as its message, and the watch goes on.
	/// </remarks>
	public IAsyncEnumerable<PrinterStatus> WatchStatusAsync(TimeSpan pollInterval, CancellationToken cancellationToken = default)
	{
		return WindowsStatusWatch.WatchAsync
		(
			() => this.context.Spool.OpenChangeNotification(this.printerName, WindowsChanges.Printer),
			this.GetStatusAsync,
			StatusChanges.HasChanged,
			static status => false,
			pollInterval,
			exception => PrinterStatusFailure.Create(this.Info.Id, exception, this.context.TimeProvider.GetUtcNow()),
			cancellationToken
		);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// With <see cref="WindowsOptions.PrintPdfOverIpp"/> on, <see cref="PrinterCapabilities.DocumentFormats"/> adds
	/// what the queue's IPP printer can be sent, which needs the printer to be found, as the first PDF job does.
	/// </remarks>
	public async Task<PrinterCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
	{
		// DeviceCapabilities and DocumentProperties block, so run them off the caller's thread
		// A driver without Print Ticket support isn't asked again, so it costs one try and one log entry
		bool includePrintSchema = !this.lacksPrintTickets;
		WindowsCapabilitiesRecord? record = await Task.Run(() => this.context.Spool.GetCapabilities(this.printerName, includePrintSchema), cancellationToken)
													  .ConfigureAwait(false);

		if (record is null)
		{
			string message = ExceptionMessages.FormatPrinterNoLongerAvailable(this.printerName);

			throw new PrintException(message);
		}

		List<DocumentFormat> formats = this.ListDocumentFormats();

		// What the queue's IPP printer takes can go to it straight, whatever the driver can do (ADR 0027)
		WindowsIppMatch? match = await this.FindIppPrinterAsync(PrintOptions.Default, cancellationToken).ConfigureAwait(false);

		if (match is not null)
		{
			formats = formats
				.Union(match.Printer.ListDocumentFormats().Where(format => format != DocumentFormat.Raw))
				.Order()
				.ToList();
		}

		// A queue that prints directly can't hold a job as it is submitted (ADR 0077)
		bool printsDirectly = await this.PrintsDirectlyAsync(cancellationToken).ConfigureAwait(false);

		// A PIN, accounts, banner pages and what the pages hold only the IPP printer applies, to a job that goes to it
		// (D1 of ADR 0084); without one, none of them. Read raw, from the answer its jobs are checked against: the
		// route's query, of typed attributes, can't carry a label printer's settings, nor the printer-type that tells a
		// CUPS server's queue, whose banners are CUPS's (S-03 of the ADR 0084 audit). A printer that can't be asked now
		// gives what the route's query found, and no label settings
		IppOfficeSettings? office = match is null
			? null
			: await match.Printer.TryReadOfficeSettingsAsync(cancellationToken).ConfigureAwait(false) ?? match.Office;

		return IppOfficeSettings.CopyTo(WindowsCapabilitiesMapper.ToCapabilities(record), office) with
		{
			DocumentFormats          = formats,
			VendorOptions            = this.ReadVendorOptions(record),
			SupportsHoldingJobs      = !printsDirectly,
			SupportsBooklet          = record.CanDuplex || match is { TakesPdf: true, MakesBooklets: true },
			SupportsMultipleDocuments = this.context.PdfRasterizer is IPdfCombiner
		};
	}

	/// <summary>
	/// Reads whether the queue prints directly to the printer, rather than spooling each job first.
	/// </summary>
	/// <param name="cancellationToken">A token that can cancel the read.</param>
	/// <returns>Whether it does; <see langword="false"/> for a queue that has gone, which submitting then reports.</returns>
	private async Task<bool> PrintsDirectlyAsync(CancellationToken cancellationToken)
	{
		// Spooler calls block, so run them off the caller's thread
		WindowsPrinterRecord? printer = await Task.Run(() => this.context.Spool.GetPrinter(this.printerName), cancellationToken)
												  .ConfigureAwait(false);

		return printer?.PrintsDirectly == true;
	}

	/// <inheritdoc/>
	/// <remarks>
	/// Read from the driver, one information context for the size, as a job's paper is chosen: a size the driver
	/// lists, or a custom size inside its range. The capabilities don't list them, as reading every paper takes
	/// seconds on some drivers (ADR 0061). Each paper's margins are kept a few minutes, and shared with the layout of
	/// images and text and the check of borderless jobs. A queue whose jobs go to its IPP printer still answers for
	/// its driver.
	/// </remarks>
	public Task<PrintableArea?> GetPrintableAreaAsync(MediaSize size, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(size);

		// The driver's calls block, so run them off the caller's thread
		return Task.Run(() => this.ReadPrintableArea(size), cancellationToken);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// The spooler has none of these, so they come from the queue's IPP printer, with
	/// <see cref="WindowsOptions.PrintPdfOverIpp"/> on. Without it, or when that printer can't be reached, the details
	/// have only the printer's ID (ADR 0059).
	/// </remarks>
	public async Task<PrinterDetails> GetDetailsAsync(CancellationToken cancellationToken = default)
	{
		PrinterDetails none = new PrinterDetails { PrinterId = this.Info.Id };
		IppPrinter? printer = await this.FindIppPrinterToAskAsync(cancellationToken).ConfigureAwait(false);

		if (printer is null)
		{
			return none;
		}

		try
		{
			return await printer.GetDetailsAsync(cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is PrintException || IppResponseErrors.IsUnreadableData(exception))
		{
			WindowsLog.IppPrinterDetailsUnavailable(this.context.Logger, this.printerName, printer.PrinterUri, exception);

			return none;
		}
	}

	/// <inheritdoc/>
	/// <remarks>
	/// The spooler has no such call, so the queue's IPP printer is asked, with
	/// <see cref="WindowsOptions.PrintPdfOverIpp"/> on; otherwise <see cref="NotSupportedException"/> (ADR 0059).
	/// </remarks>
	public async Task IdentifyAsync(string? message = null, CancellationToken cancellationToken = default)
	{
		IppPrinter printer = await this.FindIppPrinterToAskAsync(cancellationToken).ConfigureAwait(false)
			?? throw new NotSupportedException(ExceptionMessages.FormatIdentifyNeedsIppPrinter(this.printerName));

		await printer.IdentifyAsync(message, cancellationToken).ConfigureAwait(false);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// The page is laid out on the job's paper, else the driver's default, and printed as any PDF is: over IPP when the
	/// queue's IPP printer takes it, and otherwise through the driver, which needs a PDF rasteriser (ADR 0059).
	/// </remarks>
	public async Task<IPrintJob> PrintTestPageAsync(PrintOptions options, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(options);

		PrinterCapabilities capabilities = await this.GetCapabilitiesAsync(cancellationToken).ConfigureAwait(false);

		// Reading the driver's default paper blocks, so run it off the caller's thread
		MediaSize paper = options.MediaSize
						  ?? await Task.Run(this.FindDefaultPaper, cancellationToken).ConfigureAwait(false);

		// What the driver says it can print on the paper, which the edge lines check; the page is printed without it
		PrintableArea? area = await this.ReadTestPageAreaAsync(paper, cancellationToken).ConfigureAwait(false);

		TestPageFacts facts = new TestPageFacts
		{
			Printer      = this.Info,
			PrintSystem  = WindowsPrinter.SpoolerName,
			Address      = this.DescribeQueue(),
			Capabilities = capabilities,
			Paper        = paper,
			PaperArea    = area,
			PrintedAt    = this.context.TimeProvider.GetUtcNow()
		};

		using MemoryStream pdf = TestPageWriter.Write(facts);

		PrintOptions pageOptions = options with { JobName = options.JobName ?? TestPageWriter.JobName };

		return await this.SubmitAsync(PrintContent.FromPdf(pdf), pageOptions, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Describes the queue for the test page: its name, driver and port, as far as they are known.
	/// </summary>
	/// <returns>The description, such as <c>queue Office, driver HP Universal, port WSD-1234</c>.</returns>
	internal string DescribeQueue()
	{
		List<string> parts = ["queue " + this.printerName];

		if (this.driverName is not null)
		{
			parts.Add("driver " + this.driverName);
		}

		if (this.portName is not null)
		{
			parts.Add("port " + this.portName);
		}

		return string.Join(", ", parts);
	}

	/// <summary>
	/// Lists the document formats the queue can be sent: raw data, unless its driver drops it, and PDFs, images and
	/// text, which need a PDF rasteriser and a driver that prints more than text, as they are drawn as pictures.
	/// </summary>
	/// <returns>The formats.</returns>
	private List<DocumentFormat> ListDocumentFormats()
	{
		List<DocumentFormat> formats = [];

		if (this.context.PdfRasterizer is not null && !DriverQuirks.PrintsTextOnly(this.driverName))
		{
			formats.Add(DocumentFormat.Pdf);
		}

		if (!DriverQuirks.DropsRawData(this.driverName))
		{
			formats.Add(DocumentFormat.Raw);
		}

		if (formats.Contains(DocumentFormat.Pdf))
		{
			formats.Add(DocumentFormat.Jpeg);
			formats.Add(DocumentFormat.Png);
			formats.Add(DocumentFormat.Text);
		}

		return formats;
	}

	/// <summary>
	/// Lists the driver's Print Capabilities as vendor options. They are an extra: a driver without Print Ticket
	/// support, or with a document that can't be read, lists fewer or none, and that is logged (ADR 0032).
	/// </summary>
	/// <param name="record">The driver's capabilities.</param>
	/// <returns>The vendor options.</returns>
	private IReadOnlyList<VendorOption> ReadVendorOptions(WindowsCapabilitiesRecord record)
	{
		if (record.PrintSchemaFailure is not null)
		{
			this.lacksPrintTickets = record.PrintSchemaFailure is PrintException;
			WindowsLog.PrintCapabilitiesUnavailable(this.context.Logger, this.printerName, record.PrintSchemaFailure);
		}

		try
		{
			return WindowsCapabilitiesMapper.ToVendorOptions(record, withDefaults: true);
		}
		catch (XmlException exception)
		{
			WindowsLog.PrintCapabilitiesUnreadable(this.context.Logger, this.printerName, exception);
		}

		// Perhaps only the default ticket was unreadable: the options can still be listed, without their defaults.
		// A Print Capabilities document that can't be read was logged just now.
		try
		{
			return WindowsCapabilitiesMapper.ToVendorOptions(record, withDefaults: false);
		}
		catch (XmlException)
		{
			return Array.Empty<VendorOption>();
		}
	}

	/// <summary>
	/// Tells whether the queue's driver can print a booklet's sides back to back, or its capabilities can't be read.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>Whether the booklet can go to the driver.</returns>
	private async Task<bool> CanPrintBookletSidesAsync(CancellationToken cancellationToken)
	{
		// DeviceCapabilities blocks, so it runs off the caller's thread
		WindowsCapabilitiesRecord? record = await Task.Run(() => this.context.Spool.GetCapabilities(this.printerName, includePrintSchema: false), cancellationToken)
													  .ConfigureAwait(false);

		return record is not { CanDuplex: false };
	}

	/// <summary>
	/// Finds a setting that only the spooler applies, so a job with it never goes to the queue's IPP printer: printing
	/// to a file, a Windows tray number and a driver's DEVMODE.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <returns>The setting, such as <c>PrintOptions.OutputFile</c> or a <c>windows:</c> key, or
	/// <see langword="null"/> if none is set.</returns>
	private static string? FindSpoolerSetting(PrintOptions options)
	{
		return options switch
		{
			{ OutputFile: not null } => $"{nameof(PrintOptions)}.{nameof(PrintOptions.OutputFile)}",
			{ InputTray: not null }  => $"{nameof(PrintOptions)}.{nameof(PrintOptions.InputTray)}",
			_                        => options.VendorOptions.Keys.FirstOrDefault(key => key.StartsWith(WindowsVendorOptions.Prefix, StringComparison.Ordinal)),
		};
	}

	/// <summary>
	/// Names what <see cref="WindowsIppMatch.FindUnsupported"/> found, as the setting a caller would change.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <param name="unsupported">What it found: a property's name, or an orientation's or colour mode's value.</param>
	/// <returns>The setting, such as <c>PrintOptions.Hold</c> or <c>PrintOptions.ColorMode = Auto</c>.</returns>
	private static string DescribeUnsupported(PrintOptions options, string unsupported)
	{
		return unsupported switch
		{
			nameof(PrintOptions.Hold) or nameof(PrintOptions.Priority) or nameof(PrintOptions.Booklet)
				or nameof(PrintOptions.PagesPerSheet) or nameof(PrintOptions.Resolution) => $"{nameof(PrintOptions)}.{unsupported}",
			_ when unsupported == options.ColorMode.ToString() => $"{nameof(PrintOptions)}.{nameof(PrintOptions.ColorMode)} = {unsupported}",
			_                                                  => $"{nameof(PrintOptions)}.{nameof(PrintOptions.Orientation)} = {unsupported}",
		};
	}

	/// <summary>
	/// Says why a job that only the queue's IPP printer could apply didn't go to it, where that is the job's own data or
	/// settings, and there is such a printer. Asked only as the job is refused, so jobs the spooler prints don't wait
	/// for the printer to be found.
	/// </summary>
	/// <param name="content">The job's data.</param>
	/// <param name="options">The job's options.</param>
	/// <param name="cancellationToken">A token to cancel finding the printer.</param>
	/// <returns>A sentence for the refusal, or <see langword="null"/> where there is no IPP printer, or nothing in the
	/// job kept it off one.</returns>
	private async Task<string?> ExplainOffIppPrinterAsync(PrintContent content, PrintOptions options, CancellationToken cancellationToken)
	{
		string? reason = content.Format is not DocumentFormat.Pdf && !DocumentConverter.CanConvert(content.Format)
			? ExceptionMessages.FormatIppRouteFormatNeedsQueue(content.Format)
			: WindowsPrinter.FindSpoolerSetting(options) is { } setting
				? ExceptionMessages.FormatIppRouteSettingNeedsQueue(setting)
				: null;

		if (reason is null || this.context.IppRoute is null)
		{
			return null;
		}

		return await this.FindIppPrinterAsync(PrintOptions.Default, cancellationToken).ConfigureAwait(false) is null ? null : reason;
	}

	/// <summary>
	/// Finds a setting of ADR 0084 that only an IPP printer applies, other than the PIN, which has its own message.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <returns>The setting's name, such as <c>PrintOptions.AccountId</c>, or <see langword="null"/> if none is set.</returns>
	private static string? FindQueueCantApply(PrintOptions options)
	{
		string? name = options switch
		{
			{ AccountId: not null }                                    => nameof(PrintOptions.AccountId),
			{ AccountingUserId: not null }                             => nameof(PrintOptions.AccountingUserId),
			{ BannerPages: not BannerPages.PrinterDefault }            => nameof(PrintOptions.BannerPages),
			{ OptimizeFor: not ContentOptimization.PrinterDefault }    => nameof(PrintOptions.OptimizeFor),
			{ Darkness: not null }                                     => nameof(PrintOptions.Darkness),
			{ PrintSpeed: not null }                                   => nameof(PrintOptions.PrintSpeed),
			{ MediaTracking: not MediaTracking.PrinterDefault }        => nameof(PrintOptions.MediaTracking),
			_                                                          => null,
		};

		return name is null ? null : $"{nameof(PrintOptions)}.{name}";
	}

	/// <summary>
	/// Sends a PDF straight to the queue's IPP printer, when that is on, known, and suits the job.
	/// </summary>
	/// <param name="content">The PDF.</param>
	/// <param name="options">How to print it.</param>
	/// <param name="cancellationToken">A token to cancel the submission.</param>
	/// <returns>The printer's job, or no job to print through the spooler instead: the job can't go over IPP, or the
	/// printer couldn't be reached before anything was sent. Without a job, why it didn't go, where that was a setting
	/// the printer can't do or a raster job it can't take, as a sentence for a refusal; otherwise
	/// <see langword="null"/>.</returns>
	/// <exception cref="PrintException">The printer refused the job, or the connection failed after it opened.</exception>
	private async Task<(IPrintJob? Job, string? Reason)> TrySubmitOverIppAsync(PrintContent content, PrintOptions options, CancellationToken cancellationToken)
	{
		WindowsIppMatch? match = await this.FindIppPrinterAsync(options, cancellationToken).ConfigureAwait(false);

		if (match is null)
		{
			return (null, null);
		}

		// The queue turns pages, makes them black and white and checks their colour whatever the driver does; a
		// printer that can't do what is asked of it over IPP leaves the job to the queue (ADR 0067)
		if (match.FindUnsupported(options) is { } unsupported)
		{
			WindowsLog.IppPrinterLacksOption(this.context.Logger, this.printerName, match.Printer.PrinterUri, unsupported);

			return (null, ExceptionMessages.FormatIppRouteSettingUnsupported(WindowsPrinter.DescribeUnsupported(options, unsupported)));
		}

		Stream document = content.Content;
		long? documentStart = document.CanSeek ? document.Position : null;

		try
		{
			return (await match.Printer.SubmitAsync(content, options, cancellationToken).ConfigureAwait(false), null);
		}
		catch (PrintException exception)
			when (IppConnectionErrors.IsConnectFailure(exception) || IppConnectionErrors.IsSecureConnectionFailure(exception))
		{
			// Moved or switched off since it was found, or its certificate changed: the next job asks afresh,
			// searching again by UUID, rather than waiting for the same address to fail each time
			this.LogIppPrinterUnavailable(match.Printer.PrinterUri, exception);
			this.ForgetIppPrinter(match);

			if (documentStart is null)
			{
				throw;
			}

			// Nothing reached the printer, so the spooler can hold the job until it is back without printing it twice
			WindowsTelemetry.RecordIppFallback(exception);
			document.Position = documentStart.Value;

			return (null, null);
		}
		catch (NotSupportedException exception)
			when (documentStart is not null
				  && exception is not (TextCharacterNotSupportedException or VendorHoldNotSupportedException or OfficeSettingNotSupportedException))
		{
			// A raster job the printer's attributes don't allow, such as no paper size: nothing was sent, and the
			// driver may still print it (ADR 0036). Text with a character no layout can show isn't one: the driver
			// would refuse it too, so that refusal is the caller's (ADR 0048). Nor is an ipp:job-hold-until the
			// printer can't hold and release: the queue ignores ipp: keys, so it would print the job at once (ADR 0077).
			// Nor a PIN, account or banner the printer won't take, which the queue can't apply either (ADR 0084)
			WindowsLog.RasterNotPossible(this.context.Logger, this.printerName, exception);
			WindowsTelemetry.RecordIppFallback(exception);
			document.Position = documentStart.Value;

			return (null, exception.Message);
		}
	}

	/// <summary>
	/// Finds the queue's IPP printer for a job, asking it once whether it accepts PDF.
	/// </summary>
	/// <param name="options">The job's options; some need the spooler.</param>
	/// <param name="cancellationToken">A token to cancel the question.</param>
	/// <returns>The printer and the UUID it was found by, or <see langword="null"/> if this job goes through the
	/// spooler.</returns>
	private async Task<WindowsIppMatch?> FindIppPrinterAsync(PrintOptions options, CancellationToken cancellationToken)
	{
		WindowsIppRoute? route = this.context.IppRoute;

		if (route is null
			|| WindowsPrinter.FindSpoolerSetting(options) is not null
			|| this.ippPrinterRefusesPdf
			|| this.ippPrinterNeedsAuthentication)
		{
			return null;
		}

		WindowsIppMatch? known = this.ippMatch;

		if (known is not null)
		{
			return known;
		}

		// An exact URI, or a WSD queue's printer found by the UUID its port records (ADR 0036)
		WindowsIppTarget? target = await route
			.FindTargetAsync(this.printerName, this.portName, this.context.Spool, cancellationToken)
			.ConfigureAwait(false);

		if (target is null)
		{
			return null;
		}

		Uri printerUri;
		SharpIpp.Protocol.Models.PrinterDescriptionAttributes? attributes;

		try
		{
			(printerUri, attributes) = await this.ReadIppPrinterAsync(route, target, cancellationToken).ConfigureAwait(false);
		}
		catch (PrintException exception)
		{
			// Unreachable, untrusted or wants a password: the spooler prints this job, and the next one asks again,
			// searching afresh for a printer found by UUID, which may have moved
			this.LogIppPrinterUnavailable(target.PrinterUri, exception);

			if (target.Uuid is not null)
			{
				route.ForgetMatch(target.Uuid);
			}

			return null;
		}

		if (target.Uuid is not null && !WindowsPrinter.IsSamePrinter(target.Uuid, attributes))
		{
			// Gone from where it was found, or another printer answers there now: search again at the next job
			WindowsLog.IppPrinterNotMatched(this.context.Logger, this.printerName, printerUri);
			route.ForgetMatch(target.Uuid);

			return null;
		}

		// Its certificate was trusted and it reported the UUID it was found by: from now on it is reached only over
		// IPPS, unless the application allows plain IPP after IPPS (ADR 0058, amended)
		if (target.Uuid is not null && printerUri.Scheme == "ipps")
		{
			route.RememberReachedOverIpps(target.Uuid);
		}

		// A printer that says it wants a password it won't be sent, or authentication Latiprimere can't give, would
		// refuse the job; the driver prints it instead (ADR 0042). That won't change while this object lives
		PrinterUriRequirements? requirements = attributes is null ? null : PrinterUriRequirementsReader.Read(attributes, printerUri);

		if (requirements is not null
			&& (requirements.AsksForUnsupportedAuthentication || (requirements.AsksForPassword && route.Security.FindCredentialsToSend(printerUri) is null)))
		{
			WindowsLog.IppPrinterNeedsAuthentication(this.context.Logger, this.printerName, printerUri, requirements.Authentication);
			this.ippPrinterNeedsAuthentication = true;

			return null;
		}

		IReadOnlyCollection<string>? formats = attributes is null
			? null
			: IppValueReader.ReadReference(attributes.DocumentFormatSupported)?.Select(format => format.Value).ToList();

		// Whether it can check a job before its upload (ADR 0033)
		IReadOnlyCollection<SharpIpp.Protocol.Models.IppOperation>? operations = attributes is null
			? null
			: IppValueReader.ReadReference(attributes.OperationsSupported);

		string pdf = route.Context.DocumentFormats.GetMimeType(DocumentFormat.Pdf);

		// PDF as it is, or rendered to a raster format the printer takes when there is a rasteriser (ADR 0036)
		bool takesPdf = formats?.Contains(pdf, StringComparer.OrdinalIgnoreCase) == true;
		bool takesRaster = formats is not null
						   && route.Context.PdfRasterizer is not null
						   && RasterJobPlanner.ChooseFormat(formats, route.Context.RasterFormats) is not null;

		if (!takesPdf && !takesRaster)
		{
			// No printer at that URI, or one that takes neither: that won't change while this object lives
			this.ippPrinterRefusesPdf = true;

			return null;
		}

		if (target.Uuid is not null)
		{
			WindowsLog.IppPrinterMatched(this.context.Logger, this.printerName, printerUri);
		}

		// What it lists of the orientations and colour modes the queue offers, as some of those it can't carry out
		// (ADR 0067); its colour modes go to the printer object, so a job asks for them no more
		string[] colorModes = attributes is null
			? []
			: (IppValueReader.ReadReference(attributes.PrintColorModeSupported) ?? []).Select(mode => mode.Value).ToArray();

		WindowsIppMatch match = new WindowsIppMatch
		{
			Printer = new IppPrinter(route.Context, printerUri, this.Info, formats, operations)
			{
				JobIdPrefix         = WindowsPrinter.IppJobIdPrefix,
				UriRequirements     = requirements,
				ColorModesSupported = colorModes.Length > 0 ? colorModes : null
			},
			Uuid         = target.Uuid,
			TakesPdf     = takesPdf,
			TakesRaster  = takesRaster,
			Resolutions  = attributes is null ? [] : IppCapabilitiesMapper.ToResolutions(attributes),
			PagesPerSheet = attributes is null ? [] : IppCapabilitiesMapper.ToPagesPerSheet(attributes),
			Orientations = attributes is null ? [] : IppCapabilitiesMapper.ToCapabilities(attributes).Orientations,
			ColorModes   = colorModes,
			CanHoldJobs  = attributes is not null && IppCapabilitiesMapper.CanHoldJobs(attributes, operations ?? [], needsHoldJob: false),
			HasPriorities = attributes is not null && IppCapabilitiesMapper.HasJobPriorities(attributes),
			Office        = attributes is null ? null : IppOfficeSettings.FromAttributes(attributes, isCups: false),
			MakesBooklets = IppPrinter.ChooseBookletImposition(attributes) is not null
		};

		// The route's own question listed what it holds and orders, so a held or prioritised job asks no more (ADR 0077)
		if (attributes is not null)
		{
			match.Printer.RememberJobControl(attributes);
		}

		this.ippMatch = match;

		return match;
	}

	/// <summary>
	/// Finds the queue's IPP printer to ask about a job sent to it earlier, whether or not it takes PDF now.
	/// </summary>
	/// <param name="jobId">The job's ID, for the message if the printer can't be found.</param>
	/// <param name="cancellationToken">A token to cancel the search.</param>
	/// <returns>The printer, or <see langword="null"/> if no job of this queue can have gone over IPP: the route is
	/// off, or the queue has no IPP printer to send to.</returns>
	/// <exception cref="PrintException">The queue's printer is found by UUID, and the search didn't find it.</exception>
	private async Task<IppPrinter?> FindIppPrinterForJobAsync(string jobId, CancellationToken cancellationToken)
	{
		WindowsIppRoute? route = this.context.IppRoute;

		if (route is null || !route.MayHaveTarget(this.printerName, this.portName, this.context.Spool))
		{
			return null;
		}

		return await this.FindIppPrinterToAskAsync(cancellationToken).ConfigureAwait(false)
			?? throw new PrintException(ExceptionMessages.FormatIppJobPrinterNotFound(jobId, this.printerName));
	}

	/// <summary>
	/// Finds the queue's IPP printer to ask something of, whether or not it takes PDF: about a job sent to it, for its
	/// details, or to identify itself.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the search.</param>
	/// <returns>The printer, or <see langword="null"/> if the route is off, the queue has no IPP printer to ask, or it
	/// wasn't found, as when the search for it by UUID failed, which the route logs.</returns>
	private async Task<IppPrinter?> FindIppPrinterToAskAsync(CancellationToken cancellationToken)
	{
		WindowsIppRoute? route = this.context.IppRoute;

		if (route is null || !route.MayHaveTarget(this.printerName, this.portName, this.context.Spool))
		{
			return null;
		}

		WindowsIppMatch? known = this.ippMatch;

		if (known is not null)
		{
			return known.Printer;
		}

		WindowsIppTarget? target = await route
			.FindTargetAsync(this.printerName, this.portName, this.context.Spool, cancellationToken)
			.ConfigureAwait(false);

		if (target is null)
		{
			return null;
		}

		// Only asked, so it isn't kept for PDF jobs, which check first what the printer takes
		return new IppPrinter(route.Context, target.PrinterUri, this.Info)
		{
			JobIdPrefix = WindowsPrinter.IppJobIdPrefix
		};
	}

	/// <summary>
	/// Forgets the queue's IPP printer, and the route's match for its UUID, so the next PDF job finds it again; unless
	/// another job has found it again already.
	/// </summary>
	/// <param name="failed">The match that couldn't be reached.</param>
	private void ForgetIppPrinter(WindowsIppMatch failed)
	{
		if (Interlocked.CompareExchange(ref this.ippMatch, null, failed) == failed && failed.Uuid is not null)
		{
			this.context.IppRoute?.ForgetMatch(failed.Uuid);
		}
	}

	/// <summary>
	/// Asks the queue's IPP printer what it takes and asks for: at its IPPS address first when the route prefers it,
	/// and at its plain IPP address if the encrypted connection can't be opened (ADR 0037, ADR 0042).
	/// </summary>
	/// <param name="route">The route.</param>
	/// <param name="target">Where the printer is.</param>
	/// <param name="cancellationToken">A token to cancel the question.</param>
	/// <returns>The address that answered, and what the printer reported, or <see langword="null"/> attributes if there
	/// was no printer there.</returns>
	/// <exception cref="PrintException">The printer couldn't be reached, its certificate isn't trusted, or it refused
	/// the question.</exception>
	private async Task<(Uri PrinterUri, SharpIpp.Protocol.Models.PrinterDescriptionAttributes? Attributes)> ReadIppPrinterAsync
	(
		WindowsIppRoute   route,
		WindowsIppTarget  target,
		CancellationToken cancellationToken
	)
	{
		if (target.FallbackUri is not null)
		{
			try
			{
				return (target.PrinterUri, await WindowsPrinter.QueryIppPrinterAsync(route, target.PrinterUri, cancellationToken).ConfigureAwait(false));
			}
			catch (PrintException exception)
				when (IppConnectionErrors.IsSecureConnectionFailure(exception) || IppConnectionErrors.IsConnectFailure(exception))
			{
				// Nothing was sent, so plain IPP may still answer; a refusal by the printer itself is the answer
				WindowsLog.IppSecureAddressUnusable(this.context.Logger, this.printerName, target.PrinterUri, target.FallbackUri, exception);
			}

			return (target.FallbackUri, await WindowsPrinter.QueryIppPrinterAsync(route, target.FallbackUri, cancellationToken).ConfigureAwait(false));
		}

		return (target.PrinterUri, await WindowsPrinter.QueryIppPrinterAsync(route, target.PrinterUri, cancellationToken).ConfigureAwait(false));
	}

	/// <summary>
	/// Asks an IPP printer for what routing a queue's jobs to it needs: the formats and operations it takes, its UUID,
	/// and what it asks for at each of its addresses.
	/// </summary>
	/// <param name="route">The route.</param>
	/// <param name="printerUri">The printer's address.</param>
	/// <param name="cancellationToken">A token to cancel the question.</param>
	/// <returns>Its attributes, or <see langword="null"/> if there was no printer there.</returns>
	/// <exception cref="PrintException">The printer couldn't be reached, or refused the question.</exception>
	private static Task<SharpIpp.Protocol.Models.PrinterDescriptionAttributes?> QueryIppPrinterAsync
	(
		WindowsIppRoute   route,
		Uri               printerUri,
		CancellationToken cancellationToken
	)
	{
		return IppPrinterQueries.GetAttributesAsync
		(
			route.Context,
			printerUri,
			[
				IppRequestedAttributes.DocumentFormatSupported,
				IppRequestedAttributes.OperationsSupported,
				IppRequestedAttributes.PrinterUuid,
				IppRequestedAttributes.PrinterUriSupported,
				IppRequestedAttributes.UriSecuritySupported,
				IppRequestedAttributes.UriAuthenticationSupported,
				IppRequestedAttributes.OrientationRequestedSupported,
				IppRequestedAttributes.PrintColorModeSupported,
				IppRequestedAttributes.JobHoldUntilSupported,
				IppRequestedAttributes.JobPrioritySupported,
				IppRequestedAttributes.PrinterResolutionSupported,
				IppRequestedAttributes.NumberUpSupported,
				IppOfficeSettings.JobPasswordSupported,
				IppOfficeSettings.JobAccountIdSupported,
				IppOfficeSettings.JobAccountingUserIdSupported,
				IppOfficeSettings.JobSheetsSupported,
				IppOfficeSettings.PrintContentOptimizeSupported,
				IppRequestedAttributes.ImpositionTemplateSupported
			],
			cancellationToken
		);
	}

	/// <summary>
	/// Logs why the queue's IPP printer can't take its jobs, which go through the queue instead: an untrusted
	/// certificate at Warning, with the fingerprint to pin, as it won't trust itself; anything else at Information.
	/// </summary>
	/// <param name="printerUri">The printer's address.</param>
	/// <param name="exception">Why.</param>
	private void LogIppPrinterUnavailable(Uri printerUri, PrintException exception)
	{
		if (exception is PrintCertificateException { CertificateFingerprint: { } fingerprint })
		{
			WindowsLog.IppCertificateNotTrusted(this.context.Logger, this.printerName, printerUri, fingerprint, exception);

			return;
		}

		WindowsLog.IppPrinterUnavailable(this.context.Logger, this.printerName, printerUri, exception);
	}

	/// <summary>
	/// Checks that the printer found by a WSD queue's UUID reports that UUID itself as its <c>printer-uuid</c>.
	/// </summary>
	/// <param name="uuid">The normalised UUID the queue's port records.</param>
	/// <param name="attributes">What the printer reported, or <see langword="null"/> if there was no printer there.</param>
	/// <returns>Whether it is the queue's printer; one that doesn't report a UUID isn't trusted.</returns>
	private static bool IsSamePrinter(string uuid, SharpIpp.Protocol.Models.PrinterDescriptionAttributes? attributes)
	{
		string? reported = attributes is null ? null : DnsSdText.NormalizeUuid(IppValueReader.ReadReference(attributes.PrinterUUID));

		return reported == uuid;
	}

	/// <summary>
	/// Creates the exception for a document format this printer can't take.
	/// </summary>
	/// <param name="format">The format.</param>
	/// <returns>The exception.</returns>
	private static NotSupportedException CreateFormatNotSupportedException(DocumentFormat format)
	{
		string message = ExceptionMessages.FormatDocumentFormatNotSupported(format);

		return new NotSupportedException(message);
	}

	/// <summary>
	/// Sends raw data to the spooler unchanged, unless the printer's driver is known to drop it.
	/// </summary>
	/// <param name="content">The raw data.</param>
	/// <param name="copies">The number of copies; the data is sent once for each.</param>
	/// <param name="documentName">The name shown in the print queue.</param>
	/// <param name="outputFile">A file to print to instead of the device, or <see langword="null"/>.</param>
	/// <param name="start">Whether the job is held, and its priority (ADR 0077).</param>
	/// <param name="cancellationToken">A token to abandon the submission; while data is being sent, the job is
	/// then removed from the queue.</param>
	/// <returns>The spooler's job ID.</returns>
	/// <exception cref="NotSupportedException">The printer's driver drops raw data without reporting an error, or
	/// more than one copy was asked for from a stream that can't seek.</exception>
	private Task<int> SubmitRawAsync
	(
		PrintContent      content,
		int               copies,
		string            documentName,
		string?           outputFile,
		WindowsJobStart   start,
		CancellationToken cancellationToken
	)
	{
		// Such a driver would report the job finished with nothing printed, so refuse before anything is queued
		if (DriverQuirks.DropsRawData(this.driverName))
		{
			string message = ExceptionMessages.FormatDriverDropsRawData(this.printerName, this.driverName);

			throw new NotSupportedException(message);
		}

		// RAW data bypasses the driver, so each copy is sent again from the start of the data
		if (copies > 1 && !content.Content.CanSeek)
		{
			string message = ExceptionMessages.FormatRawCopiesNeedSeekableStream(copies);

			throw new NotSupportedException(message);
		}

		// Spooler calls block, so run them off the caller's thread
		return Task.Run
		(
			() => this.context.Spool.SubmitRawJob
			(
				this.printerName,
				documentName,
				content.Content,
				copies,
				outputFile,
				start,
				cancellationToken
			),
			cancellationToken
		);
	}

	/// <summary>
	/// Rasterises a PDF and prints it through GDI.
	/// </summary>
	/// <param name="content">The PDF.</param>
	/// <param name="options">How to print it.</param>
	/// <param name="vendorSettings">A DEVMODE from <c>windows:devmode</c> to start from instead of the driver's
	/// defaults, and a Print Ticket from <c>windows:print-ticket</c> to merge onto it; either may be
	/// absent.</param>
	/// <param name="documentName">The name shown in the print queue.</param>
	/// <param name="outputFile">A file to print to instead of the device, or <see langword="null"/>.</param>
	/// <param name="cancellationToken">A token to abandon spooling.</param>
	/// <returns>The spooler's job ID.</returns>
	/// <exception cref="NotSupportedException">The driver prints text only, no PDF rasteriser is registered, or the
	/// driver doesn't list the chosen paper size or tray.</exception>
	private Task<int> SubmitPdfAsync
	(
		PrintContent          content,
		PrintOptions          options,
		WindowsVendorSettings vendorSettings,
		string                documentName,
		string?               outputFile,
		CancellationToken     cancellationToken
	)
	{
		// The driver would take the page images and then stop the queue with an error, so refuse before rendering
		if (DriverQuirks.PrintsTextOnly(this.driverName))
		{
			string message = ExceptionMessages.FormatDriverPrintsTextOnly(this.printerName, this.driverName);

			throw new NotSupportedException(message);
		}

		IPdfRasterizer rasterizer = this.context.PdfRasterizer
										?? throw new NotSupportedException(ExceptionMessages.PdfNeedsRasterizer);

		// A booklet's sides are the paper as it is fed, its pages turned on it as the spread is read, so neither the
		// driver's page nor a side is turned again, as on IPP and in the preview (ADR 0084)
		if (options.Booklet)
		{
			options = options with { Orientation = PageOrientation.PrinterDefault };
		}

		return Task.Run
		(
			() =>
			{
				// Before the document is opened, so a size or tray the driver lacks fails without rendering anything
				PaperChoice paper = this.FindPaperAndBin(options, vendorSettings.DevMode);

				// Also before, so a feature or option the printer lacks fails without rendering anything
				List<byte[]> tickets = this.CreatePrintTickets(options, vendorSettings);

				// And borderless printing, which a driver offers only through its Print Capabilities (ADR 0061)
				if (options.Borderless)
				{
					this.AddBorderlessTicket(tickets, options, vendorSettings, paper);
				}

				using IRasterDocument document = rasterizer.Open(content.Content, new PdfOpenOptions { Password = content.Password });

				// Only the pages chosen; ranges that leave none fail before anything is spooled (ADR 0056)
				IReadOnlyList<int> pages = Latiprimere.Ipp.Documents.PageSelection.Select(options.PageRanges, document.PageCount);

				GdiPrintRequest request = new GdiPrintRequest
				{
					PrinterName  = this.printerName,
					DocumentName = documentName,
					OutputFile   = outputFile,
					Document     = document,
					Options      = options,
					PaperId      = paper.PaperId,
					BinId        = paper.BinId,
					CustomPaper  = paper.CustomPaper,
					MediaTypeId  = paper.MediaTypeId,
					Pages        = pages,
					SavedDevMode = vendorSettings.DevMode,
					PrintTickets = tickets,
					Logger       = this.context.Logger
				};

				return this.context.Gdi.PrintRasterDocument(request, cancellationToken);
			},
			cancellationToken
		);
	}

	/// <summary>
	/// Lays an image or text out on the job's paper as a PDF, then prints that as PDFs are (ADR 0047, ADR 0048). The
	/// paper is the job's, or the driver's default. An image's page is landscape when it is wider than tall, unless
	/// the job says otherwise; text's pages are landscape when the job says so. The job is printed in the pages'
	/// orientation, so the driver's paper matches them.
	/// </summary>
	/// <param name="content">The JPEG, PNG or text.</param>
	/// <param name="options">How to print it.</param>
	/// <param name="vendorSettings">The job's <c>windows:</c> vendor options.</param>
	/// <param name="documentName">The name shown in the print queue.</param>
	/// <param name="outputFile">A file to print to instead of the device, or <see langword="null"/>.</param>
	/// <param name="cancellationToken">A token to abandon spooling.</param>
	/// <returns>The spooler's job ID.</returns>
	/// <exception cref="NotSupportedException">No PDF rasteriser is registered, text has a character that can't be
	/// shown, or the job can't be printed as a PDF.</exception>
	/// <exception cref="PrintException">An image can't be read.</exception>
	private async Task<int> SubmitConvertedAsync
	(
		PrintContent          content,
		PrintOptions          options,
		WindowsVendorSettings vendorSettings,
		string                documentName,
		string?               outputFile,
		CancellationToken     cancellationToken
	)
	{
		// Refused as a PDF would be, before anything is read or laid out
		if (DriverQuirks.PrintsTextOnly(this.driverName))
		{
			string message = ExceptionMessages.FormatDriverPrintsTextOnly(this.printerName, this.driverName);

			throw new NotSupportedException(message);
		}

		if (this.context.PdfRasterizer is null)
		{
			throw new NotSupportedException(ExceptionMessages.ImageNeedsRasterizer);
		}

		// Reading the driver's default paper and the document both block, so run them off the caller's thread
		(MemoryStream pdf, bool landscape) = await Task.Run
		(
			() =>
			{
				// The driver's capabilities are read once, for both the default paper and the margins
				MediaSize? paper = options.MediaSize;
				WindowsCapabilitiesRecord? record = null;

				if (paper is null)
				{
					record = this.context.Spool.GetCapabilities(this.printerName, includePrintSchema: false);
					paper = this.FindDefaultPaper(record);
				}

				// Laid out in the forward orientation and turned as a PDF's pages are, so a reverse orientation is the
				// other way from the driver's own landscape, whichever way that turns (ADR 0067)
				PrintOptions layoutOptions = options with { Orientation = PageTurns.ToForward(options.Orientation) };

				return DocumentConverter.ToPdf(content, paper, layoutOptions, this.ReadLayoutMargins(record, paper));
			},
			cancellationToken
		).ConfigureAwait(false);

		using (pdf)
		{
			PrintOptions pdfOptions = options with
			{
				Orientation = PageTurns.ToOrientation(landscape, PageTurns.IsReverse(options.Orientation)),
				Scaling     = ScalingMode.PrinterDefault
			};

			return await this
				.SubmitPdfAsync(PrintContent.FromPdf(pdf), pdfOptions, vendorSettings, documentName, outputFile, cancellationToken)
				.ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Reads the test page's paper's printable area, as far as the driver gives it.
	/// </summary>
	/// <param name="paper">The paper.</param>
	/// <param name="cancellationToken">A token to cancel the read.</param>
	/// <returns>The area, or <see langword="null"/> if the driver couldn't be asked, which is logged.</returns>
	private async Task<PrintableArea?> ReadTestPageAreaAsync(MediaSize paper, CancellationToken cancellationToken)
	{
		try
		{
			return await this.GetPrintableAreaAsync(paper, cancellationToken).ConfigureAwait(false);
		}
		catch (PrintException exception)
		{
			WindowsLog.LayoutMarginsUnavailable(this.context.Logger, this.printerName, exception);

			return null;
		}
	}

	/// <summary>
	/// Reads one size's printable area from the driver.
	/// </summary>
	/// <param name="size">The size.</param>
	/// <returns>The area, or <see langword="null"/> if the driver doesn't take the size or its margins can't be
	/// read.</returns>
	/// <exception cref="PrintException">The printer can no longer be found, or its driver couldn't be asked.</exception>
	private PrintableArea? ReadPrintableArea(MediaSize size)
	{
		WindowsCapabilitiesRecord record = this.context.Spool.GetCapabilities(this.printerName, includePrintSchema: false)
			?? throw new PrintException(ExceptionMessages.FormatPrinterNoLongerAvailable(this.printerName));

		(PageMargins? margins, bool isListed) = this.ReadMargins(record, size);

		if (margins is null)
		{
			return null;
		}

		bool borderless = margins == PageMargins.None || this.ReadBorderlessCapabilities(null, []) is not null;

		// The size as the driver lists it, with its own display name, where it does
		MediaSize listed = !isListed
			? size
			: WindowsCapabilitiesMapper.ToCapabilities(record).MediaSizes.FirstOrDefault(paper => string.Equals(paper.Name, size.Name, StringComparison.Ordinal)) ?? size;

		return new PrintableArea { Size = listed, Margins = margins, CanPrintBorderless = borderless };
	}

	/// <summary>
	/// Reads one size's margins from the driver, its paper chosen as a job's is.
	/// </summary>
	/// <param name="record">The driver's capabilities.</param>
	/// <param name="size">The size.</param>
	/// <returns>The margins, or <see langword="null"/> if the driver doesn't take the size, gave no information
	/// context for it, or gave margins that leave no room on the paper, which is logged; and whether the driver lists
	/// the size, rather than taking it as a custom one.</returns>
	/// <exception cref="PrintException">The driver couldn't be asked.</exception>
	private (PageMargins? Margins, bool IsListed) ReadMargins(WindowsCapabilitiesRecord record, MediaSize size)
	{
		short? paperId = WindowsCapabilitiesMapper.FindPaperId(record, size.Name);
		(short Width, short Length)? customPaper = null;

		if (paperId is null)
		{
			if (WindowsCapabilitiesMapper.ToCustomRange(record)?.Contains(size) != true)
			{
				return (null, false);
			}

			customPaper = ((short)Math.Round(size.WidthMillimeters * 10), (short)Math.Round(size.HeightMillimeters * 10));
		}

		PageMargins? margins = this.ReadDriverMargins(paperId, customPaper);

		if (margins is null)
		{
			WindowsLog.PrintableAreaUnreadable(this.context.Logger, this.printerName, size.Name);
		}
		else if (!PrinterMarginsLayout.LeavesRoom(margins, size))
		{
			// Margins wider than the paper would lay text out a character a page: the size is taken not to say
			WindowsLog.ImplausibleMargins(this.context.Logger, this.printerName, size.Name);
			margins = null;
		}

		return (margins, paperId is not null);
	}

	/// <summary>
	/// Reads one paper's margins from the driver, through an information context, or as read in the last few
	/// minutes: opening one takes up to half a second on some drivers (ADR 0061).
	/// </summary>
	/// <param name="paperId">The driver's paper, or <see langword="null"/> for a custom one.</param>
	/// <param name="customPaper">A custom paper's size, in tenths of a millimetre, or <see langword="null"/>.</param>
	/// <returns>The margins, or <see langword="null"/> if the driver gave no information context.</returns>
	/// <exception cref="PrintException">The driver couldn't be asked.</exception>
	private PageMargins? ReadDriverMargins(short? paperId, (short Width, short Length)? customPaper)
	{
		PaperKey key = new PaperKey(paperId, customPaper);

		lock (this.marginsLock)
		{
			if (this.marginsByPaper.TryGetValue(key, out (PageMargins? Margins, long ReadAt) kept)
				&& this.context.TimeProvider.GetElapsedTime(kept.ReadAt) < WindowsPrinter.MarginsLifetime)
			{
				return kept.Margins;
			}
		}

		PageMargins? margins = this.context.Gdi.ReadMargins(this.printerName, paperId, customPaper);

		lock (this.marginsLock)
		{
			// Papers not asked about for a while go, so custom sizes don't gather for as long as the printer is kept
			this.RemoveExpiredMargins();
			this.marginsByPaper[key] = (margins, this.context.TimeProvider.GetTimestamp());
		}

		return margins;
	}

	/// <summary>
	/// Removes the margins kept for longer than their lifetime. The caller holds the margins lock.
	/// </summary>
	private void RemoveExpiredMargins()
	{
		// A dictionary may have entries removed while it is enumerated, though not added
		foreach (KeyValuePair<PaperKey, (PageMargins? Margins, long ReadAt)> kept in this.marginsByPaper)
		{
			if (this.context.TimeProvider.GetElapsedTime(kept.Value.ReadAt) >= WindowsPrinter.MarginsLifetime)
			{
				this.marginsByPaper.Remove(kept.Key);
			}
		}
	}

	/// <summary>
	/// Reads the margins an image or text laid out here keeps clear, as far as the driver gives them (ADR 0061).
	/// </summary>
	/// <param name="record">The driver's capabilities, if already read; or <see langword="null"/> to read them.</param>
	/// <param name="paper">The paper the document goes on.</param>
	/// <returns>The margins, or <see langword="null"/> if the driver gives none or couldn't be asked, which is
	/// logged: the layout keeps its own then, as before.</returns>
	private PageMargins? ReadLayoutMargins(WindowsCapabilitiesRecord? record, MediaSize paper)
	{
		try
		{
			record ??= this.context.Spool.GetCapabilities(this.printerName, includePrintSchema: false);

			return record is null ? null : this.ReadMargins(record, paper).Margins;
		}
		catch (PrintException exception)
		{
			WindowsLog.LayoutMarginsUnavailable(this.context.Logger, this.printerName, exception);

			return null;
		}
	}

	/// <summary>
	/// Finds the paper an image or text goes on when the job chooses none: the driver's default, or, if it gives none, A4 or
	/// US Letter as the region uses.
	/// </summary>
	/// <returns>The paper.</returns>
	/// <exception cref="PrintException">The printer can no longer be found.</exception>
	private MediaSize FindDefaultPaper()
	{
		return this.FindDefaultPaper(this.context.Spool.GetCapabilities(this.printerName, includePrintSchema: false));
	}

	/// <summary>
	/// Finds the paper an image or text goes on when the job chooses none, from capabilities already read.
	/// </summary>
	/// <param name="record">The driver's capabilities, or <see langword="null"/> if the printer is gone.</param>
	/// <returns>The paper.</returns>
	/// <exception cref="PrintException">The printer can no longer be found.</exception>
	private MediaSize FindDefaultPaper(WindowsCapabilitiesRecord? record)
	{
		if (record is null)
		{
			throw new PrintException(ExceptionMessages.FormatPrinterNoLongerAvailable(this.printerName));
		}

		return WindowsCapabilitiesMapper.ToCapabilities(record).DefaultMediaSize
			?? (RegionInfo.CurrentRegion.IsMetric ? MediaSize.A4 : MediaSize.Letter);
	}

	/// <summary>
	/// Adds the Print Ticket that asks the driver to print to the edge, where its Print Capabilities offer
	/// <c>psk:PageBorderless</c>; a paper the driver prints to the edge anyway needs none (ADR 0061).
	/// </summary>
	/// <param name="tickets">The job's tickets so far, to which it is added last.</param>
	/// <param name="options">The job's options.</param>
	/// <param name="vendorSettings">The job's <c>windows:</c> vendor options.</param>
	/// <param name="paper">The paper chosen for the job.</param>
	/// <exception cref="NotSupportedException">The driver offers no borderless printing, and keeps margins on the
	/// paper.</exception>
	/// <exception cref="PrintException">The driver's Print Capabilities couldn't be read.</exception>
	private void AddBorderlessTicket(List<byte[]> tickets, PrintOptions options, WindowsVendorSettings vendorSettings, PaperChoice paper)
	{
		PrintCapabilitiesDocument? document = this.ReadBorderlessCapabilities(vendorSettings.DevMode, tickets);

		if (document is not null)
		{
			// Checked as a vendor option is, but for the typed option's own sake, which mustn't refuse itself
			Dictionary<string, string> feature = new Dictionary<string, string>(StringComparer.Ordinal)
			{
				[PrintCapabilitiesDocument.FeaturePrefix + WindowsPrinter.PageBorderlessFeature] = WindowsPrinter.BorderlessOption
			};

			tickets.Add(document.CreateTicket(this.printerName, feature, options with { Borderless = false })!);

			return;
		}

		PageMargins? margins = this.ReadDriverMargins(paper.PaperId, paper.CustomPaper);

		if (margins is not null && margins != PageMargins.None)
		{
			MediaSize size = options.MediaSize ?? this.FindDefaultPaper();
			string message = ExceptionMessages.FormatBorderlessNotSupported(this.printerName, size.DisplayName, size.Name);

			throw new NotSupportedException(message);
		}
	}

	/// <summary>
	/// Reads the driver's Print Capabilities, if they offer borderless printing.
	/// </summary>
	/// <param name="devMode">A saved DEVMODE to start from, or <see langword="null"/> for the driver's defaults.</param>
	/// <param name="tickets">Print Tickets merged onto it.</param>
	/// <returns>The document, or <see langword="null"/> if it doesn't offer <c>psk:PageBorderless</c>, or a driver
	/// without Print Ticket support has none, which is logged.</returns>
	private PrintCapabilitiesDocument? ReadBorderlessCapabilities(byte[]? devMode, List<byte[]> tickets)
	{
		try
		{
			PrintCapabilitiesDocument document = this.ReadPrintCapabilities(devMode, tickets);

			return document.HasOption(WindowsPrinter.PageBorderlessFeature, WindowsPrinter.BorderlessOption) ? document : null;
		}
		catch (PrintException exception)
		{
			WindowsLog.BorderlessCapabilitiesUnavailable(this.context.Logger, this.printerName, exception);

			return null;
		}
	}

	/// <summary>
	/// Reads the driver's Print Capabilities for the settings a job starts from.
	/// </summary>
	/// <param name="devMode">A saved DEVMODE to start from, or <see langword="null"/> for the driver's defaults.</param>
	/// <param name="tickets">Print Tickets merged onto it.</param>
	/// <returns>The document.</returns>
	/// <exception cref="PrintException">They couldn't be read.</exception>
	private PrintCapabilitiesDocument ReadPrintCapabilities(byte[]? devMode, List<byte[]> tickets)
	{
		byte[] capabilities = this.context.Spool.GetPrintCapabilities(this.printerName, devMode, tickets.ToArray());

		try
		{
			return PrintCapabilitiesDocument.Parse(capabilities);
		}
		catch (XmlException exception)
		{
			string message = ExceptionMessages.FormatPrintCapabilitiesUnreadable(this.printerName, exception.Message);

			throw new PrintException(message, exception);
		}
	}

	/// <summary>
	/// Lists the Print Tickets a PDF job merges onto its DEVMODE: the one from <c>windows:print-ticket</c>, then one
	/// made from the <c>windows:feature:</c> and <c>windows:parameter:</c> keys, checked against the driver's Print
	/// Capabilities for the job's starting DEVMODE and the settings the first ticket chooses (ADR 0032).
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <param name="vendorSettings">The job's <c>windows:</c> vendor options.</param>
	/// <returns>The tickets, in the order they are merged; empty if there are none.</returns>
	/// <exception cref="ArgumentException">A feature, parameter or option isn't one the printer offers, or a typed
	/// option sets it.</exception>
	/// <exception cref="PrintException">The driver's Print Capabilities couldn't be read.</exception>
	private List<byte[]> CreatePrintTickets(PrintOptions options, WindowsVendorSettings vendorSettings)
	{
		List<byte[]> tickets = [];

		if (vendorSettings.PrintTicket is not null)
		{
			tickets.Add(vendorSettings.PrintTicket);
		}

		if (vendorSettings.Features.Count == 0)
		{
			return tickets;
		}

		// For the settings the job starts from, so an option a saved DEVMODE rules in or out is judged as printed
		PrintCapabilitiesDocument document = this.ReadPrintCapabilities(vendorSettings.DevMode, tickets);

		byte[]? featureTicket = document.CreateTicket(this.printerName, vendorSettings.Features, options);

		if (featureTicket is not null)
		{
			tickets.Add(featureTicket);
		}

		return tickets;
	}

	/// <summary>
	/// Finds the driver's numbers for the chosen paper size, tray and paper type. The driver's lists are only read
	/// when one is chosen.
	/// </summary>
	/// <param name="options">The print options.</param>
	/// <param name="savedDevMode">The job's <c>windows:devmode</c>, whose paper is kept if it has the chosen size, or
	/// <see langword="null"/>.</param>
	/// <returns>The driver's numbers, each <see langword="null"/> when not chosen; a size the driver doesn't list but
	/// takes as a custom size comes as its dimensions instead.</returns>
	/// <exception cref="NotSupportedException">The driver doesn't list the chosen size, tray or type, nor take the
	/// size as a custom one.</exception>
	/// <exception cref="PrintException">The printer can no longer be found.</exception>
	private PaperChoice FindPaperAndBin(PrintOptions options, byte[]? savedDevMode)
	{
		if (options.MediaSize is null && options.InputTray is null && options.MediaType is null && options.Resolution is null)
		{
			return new PaperChoice(null, null, null, null);
		}

		// Only the papers and trays are needed, so no Print Ticket session
		WindowsCapabilitiesRecord record = this.context.Spool.GetCapabilities(this.printerName, includePrintSchema: false)
			?? throw new PrintException(ExceptionMessages.FormatPrinterNoLongerAvailable(this.printerName));

		short? paperId = null;
		short? binId = null;
		(short Width, short Length)? customPaper = null;
		uint? mediaTypeId = null;

		if (options.MediaSize is not null)
		{
			paperId = WindowsCapabilitiesMapper.FindPaperId(record, options.MediaSize.Name, WindowsVendorOptions.ReadPaperId(savedDevMode));

			// A size the driver doesn't list may still be one it takes as a custom size (ADR 0056)
			if (paperId is null && WindowsCapabilitiesMapper.ToCustomRange(record)?.Contains(options.MediaSize) == true)
			{
				customPaper = ((short)Math.Round(options.MediaSize.WidthMillimeters * 10), (short)Math.Round(options.MediaSize.HeightMillimeters * 10));
			}
			else if (paperId is null)
			{
				throw new NotSupportedException
				(
					ExceptionMessages.FormatMediaSizeNotListed(this.printerName, options.MediaSize.DisplayName, options.MediaSize.Name)
				);
			}
		}

		if (options.MediaType is not null)
		{
			mediaTypeId = WindowsCapabilitiesMapper.FindMediaTypeId(record, options.MediaType.Id)
				?? throw new NotSupportedException
				(
					ExceptionMessages.FormatMediaTypeNotListed(this.printerName, options.MediaType.Name, options.MediaType.Id)
				);
		}

		// A resolution the driver doesn't list would be changed by it without a word; one that lists none is left to
		// decide (ADR 0083)
		if (options.Resolution is PrintResolution resolution
			&& record.Resolutions.Count > 0
			&& !record.Resolutions.Contains((resolution.Across, resolution.Down)))
		{
			string listed = string.Join(", ", WindowsCapabilitiesMapper.ToResolutions(record));

			throw new NotSupportedException(ExceptionMessages.FormatResolutionNotListed(this.printerName, resolution, listed));
		}

		if (options.InputTray is not null)
		{
			binId = WindowsCapabilitiesMapper.FindBinId(record, options.InputTray.Id)
				?? throw new NotSupportedException
				(
					ExceptionMessages.FormatInputTrayNotListed(this.printerName, options.InputTray.Name, options.InputTray.Id)
				);
		}

		return new PaperChoice(paperId, binId, customPaper, mediaTypeId);
	}

	/// <summary>
	/// Leaves out quality or resolution when a job sets both, as <see cref="WindowsOptions.QualityWithResolution"/>
	/// says, and logs the one left out: the driver keeps them in one setting (ADR 0083).
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <returns>The options with one of them left out, or as they were.</returns>
	private PrintOptions ChooseQualityOrResolution(PrintOptions options)
	{
		if (options.Resolution is not PrintResolution resolution || options.Quality == PrintQuality.PrinterDefault)
		{
			return options;
		}

		if (this.context.QualityWithResolution == WindowsQualityWithResolution.Quality)
		{
			WindowsLog.ResolutionNotSent(this.context.Logger, this.printerName, resolution, options.Quality);

			return options with { Resolution = null };
		}

		WindowsLog.QualityNotSent(this.context.Logger, this.printerName, options.Quality, resolution);

		return options with { Quality = PrintQuality.PrinterDefault };
	}

	/// <summary>
	/// Finds a <c>windows:feature:</c> vendor option that asks the driver to put several pages on each sheet: the
	/// Print Schema's <c>DocumentNUp</c> or <c>JobNUpAllDocumentsContiguously</c>.
	/// </summary>
	/// <param name="vendorSettings">The job's <c>windows:</c> vendor options.</param>
	/// <returns>The key, or <see langword="null"/> if there is none.</returns>
	internal static string? FindPagesPerSheetFeature(WindowsVendorSettings vendorSettings)
	{
		return vendorSettings.Features.Keys
			.Where(key => key.StartsWith(PrintCapabilitiesDocument.FeaturePrefix, StringComparison.Ordinal))
			.Where(key => key[(key.LastIndexOf(':') + 1)..] is "DocumentNUp" or "JobNUpAllDocumentsContiguously")
			.Order(StringComparer.Ordinal)
			.FirstOrDefault();
	}

	/// <summary>
	/// The driver's numbers for a job's paper.
	/// </summary>
	/// <param name="PaperId">The DMPAPER_* size, or <see langword="null"/>.</param>
	/// <param name="BinId">The DMBIN_* tray, or <see langword="null"/>.</param>
	/// <param name="CustomPaper">A custom size in tenths of a millimetre, or <see langword="null"/>.</param>
	/// <param name="MediaTypeId">The DMMEDIA_* type, or <see langword="null"/>.</param>
	private readonly record struct PaperChoice(short? PaperId, short? BinId, (short Width, short Length)? CustomPaper, uint? MediaTypeId);

	/// <summary>
	/// A paper as the driver is asked for its margins: everything <see cref="IGdiPrinter.ReadMargins"/> reads.
	/// </summary>
	/// <param name="PaperId">The driver's paper, or <see langword="null"/> for a custom one.</param>
	/// <param name="CustomPaper">A custom paper's size, in tenths of a millimetre, or <see langword="null"/>.</param>
	private readonly record struct PaperKey(short? PaperId, (short Width, short Length)? CustomPaper);
}
