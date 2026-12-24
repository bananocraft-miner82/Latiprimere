using System.Diagnostics;
using Latiprimere.Resources;
using Latiprimere.Telemetry;

namespace Latiprimere;

/// <summary>
/// The catalog's own printer, around a print system's: one place for what holds for every printer, whichever print
/// system it is from (ADR 0055).
/// </summary>
/// <remarks>
/// It refuses a job that sets a <see cref="PrintOptions"/> setting the print system's printer doesn't apply, wraps
/// the jobs it returns, and records spans and metrics for submissions and capability reads (ADR 0065). Everything
/// else is the print system's printer's.
/// </remarks>
internal sealed class CatalogPrinter : IPrinter
{
	private readonly IPrinter printer;       // The print system's printer
	private readonly string printSystemName; // Its print system, as telemetry names it
	private readonly PrinterInfo info;       // The printer's info, with its print system's name (ADR 0069)

	/// <summary>
	/// Initialises a new instance of the <see cref="CatalogPrinter"/> class.
	/// </summary>
	/// <param name="printer">The print system's printer.</param>
	/// <param name="printSystemName">Its print system's name.</param>
	private CatalogPrinter(IPrinter printer, string printSystemName)
	{
		this.printer = printer;
		this.printSystemName = printSystemName;

		// The info is as read when the printer was looked up, so it is named once, here; the catalog's name replaces
		// any a print system gave, so a print system can't claim to be another
		this.info = printer.Info with { PrintSystemName = printSystemName };
	}

	/// <inheritdoc/>
	/// <remarks>It names the printer's print system, in <see cref="PrinterInfo.PrintSystemName"/>.</remarks>
	public PrinterInfo Info
	{
		get
		{
			return this.info;
		}
	}

	/// <inheritdoc/>
	public PrintOptionKinds AppliedOptions
	{
		get
		{
			return this.printer.AppliedOptions;
		}
	}

	/// <summary>
	/// Wraps a print system's printer, unless it is wrapped already.
	/// </summary>
	/// <param name="printer">The printer, or <see langword="null"/>.</param>
	/// <param name="printSystemName">Its print system's name, as <see cref="IPrintSystem.Name"/> gives it.</param>
	/// <returns>The catalog's printer, or <see langword="null"/> for none.</returns>
	internal static IPrinter? Wrap(IPrinter? printer, string printSystemName)
	{
		return printer is null or CatalogPrinter ? printer : new CatalogPrinter(printer, printSystemName);
	}

	/// <inheritdoc/>
	public Task<IPrintJob> SubmitAsync(PrintContent content, PrintOptions options, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(content);
		ArgumentNullException.ThrowIfNull(options);

		return this.SubmitTrackedAsync
		(
			content.Format,
			options,
			() => this.printer.SubmitAsync(content, options, cancellationToken),
			cancellationToken
		);
	}

	/// <inheritdoc/>
	/// <remarks>Recorded under the first document's format, with the number of documents on the span.</remarks>
	public Task<IPrintJob> SubmitAsync(IReadOnlyList<PrintContent> documents, PrintOptions options, CancellationToken cancellationToken)
	{
		DocumentListChecks.Check(documents, nameof(documents));
		ArgumentNullException.ThrowIfNull(options);

		return this.SubmitTrackedAsync
		(
			documents[0].Format,
			options,
			() => this.printer.SubmitAsync(documents, options, cancellationToken),
			cancellationToken,
			documents.Count
		);
	}

	/// <inheritdoc/>
	/// <remarks>A test page is recorded as the PDF it is.</remarks>
	public Task<IPrintJob> PrintTestPageAsync(PrintOptions options, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(options);

		// A test page is a job like any other, so its settings are held to the same check (ADR 0059)
		return this.SubmitTrackedAsync
		(
			DocumentFormat.Pdf,
			options,
			() => this.printer.PrintTestPageAsync(options, cancellationToken),
			cancellationToken
		);
	}

	/// <inheritdoc/>
	public Task<PrinterDetails> GetDetailsAsync(CancellationToken cancellationToken = default)
	{
		return this.printer.GetDetailsAsync(cancellationToken);
	}

	/// <inheritdoc/>
	public Task<PrintableArea?> GetPrintableAreaAsync(MediaSize size, CancellationToken cancellationToken = default)
	{
		return this.ReadTrackedAsync(() => this.printer.GetPrintableAreaAsync(size, cancellationToken), cancellationToken);
	}

	/// <inheritdoc/>
	public Task IdentifyAsync(string? message = null, CancellationToken cancellationToken = default)
	{
		return this.printer.IdentifyAsync(message, cancellationToken);
	}

	/// <inheritdoc/>
	public async Task<IPrintJob?> GetJobAsync(string jobId, CancellationToken cancellationToken = default)
	{
		IPrintJob? job = await this.printer.GetJobAsync(jobId, cancellationToken).ConfigureAwait(false);

		// Not counted when it finishes: it may be looked up again and again, as a web app following a job by its ID
		// does, and it was counted when it was submitted here, if it was
		return job is null ? null : CatalogPrintJob.Wrap(job, this.printSystemName, isCountedWhenFinished: false);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// Forwarded in a span, <c>latiprimere.printer.get_jobs</c>, which records how many jobs were listed, never their
	/// names or users. The jobs are descriptions, not jobs, so none is counted in the job metrics (ADR 0070).
	/// </remarks>
	public async Task<IReadOnlyList<PrintJobInfo>> GetJobsAsync(PrintJobQuery? query = null, CancellationToken cancellationToken = default)
	{
		using Activity? activity = CatalogTelemetry.StartSpan(CatalogTelemetry.GetJobsSpan, this.printSystemName, this.printer.Info.Id);

		try
		{
			IReadOnlyList<PrintJobInfo> jobs = await this.printer.GetJobsAsync(query ?? PrintJobQuery.Default, cancellationToken).ConfigureAwait(false);
			activity?.SetTag(CatalogTelemetry.JobCountTag, jobs.Count);

			return jobs;
		}
		catch (Exception exception)
		{
			// Recorded and thrown on as it was
			CatalogTelemetry.RecordException(activity, exception, cancellationToken);

			throw;
		}
	}

	/// <inheritdoc/>
	public Task<PrinterCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
	{
		return this.ReadTrackedAsync(() => this.printer.GetCapabilitiesAsync(cancellationToken), cancellationToken);
	}

	/// <inheritdoc/>
	public Task<PrinterStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		return this.printer.GetStatusAsync(cancellationToken);
	}

	/// <inheritdoc/>
	public IAsyncEnumerable<PrinterStatus> WatchStatusAsync(TimeSpan pollInterval, CancellationToken cancellationToken = default)
	{
		return this.printer.WatchStatusAsync(pollInterval, cancellationToken);
	}

	/// <inheritdoc/>
	public T? GetFeature<T>()
		where T : class
	{
		// This one for IPrinter itself, so the checks here are never skipped; the print system's for its own interfaces
		return this as T ?? this.printer.GetFeature<T>();
	}

	/// <summary>
	/// Gets the settings a job sets to other than their defaults.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <returns>Those settings.</returns>
	internal static PrintOptionKinds GetSetOptions(PrintOptions options)
	{
		PrintOptions defaults = PrintOptions.Default;
		PrintOptionKinds set = PrintOptionKinds.None;

		set |= options.JobName is not null ? PrintOptionKinds.JobName : PrintOptionKinds.None;
		set |= options.Copies != defaults.Copies ? PrintOptionKinds.Copies : PrintOptionKinds.None;
		set |= options.Duplex != defaults.Duplex ? PrintOptionKinds.Duplex : PrintOptionKinds.None;
		set |= options.Orientation != defaults.Orientation ? PrintOptionKinds.Orientation : PrintOptionKinds.None;
		set |= options.MediaSize is not null ? PrintOptionKinds.MediaSize : PrintOptionKinds.None;
		set |= options.ColorMode != defaults.ColorMode ? PrintOptionKinds.ColorMode : PrintOptionKinds.None;
		set |= options.Scaling != defaults.Scaling ? PrintOptionKinds.Scaling : PrintOptionKinds.None;
		set |= options.InputTray is not null ? PrintOptionKinds.InputTray : PrintOptionKinds.None;
		set |= options.VendorOptions.Count > 0 ? PrintOptionKinds.VendorOptions : PrintOptionKinds.None;
		set |= options.OutputFile is not null ? PrintOptionKinds.OutputFile : PrintOptionKinds.None;
		set |= options.PageRanges.Count > 0 ? PrintOptionKinds.PageRanges : PrintOptionKinds.None;
		set |= options.Collate is not null ? PrintOptionKinds.Collate : PrintOptionKinds.None;
		set |= options.Quality != defaults.Quality ? PrintOptionKinds.Quality : PrintOptionKinds.None;
		set |= options.Finishings.Count > 0 ? PrintOptionKinds.Finishings : PrintOptionKinds.None;
		set |= options.OutputBin is not null ? PrintOptionKinds.OutputBin : PrintOptionKinds.None;
		set |= options.MediaType is not null ? PrintOptionKinds.MediaType : PrintOptionKinds.None;
		set |= options.Borderless ? PrintOptionKinds.Borderless : PrintOptionKinds.None;
		set |= options.Hold ? PrintOptionKinds.Hold : PrintOptionKinds.None;
		set |= options.Priority is not null ? PrintOptionKinds.Priority : PrintOptionKinds.None;
		set |= options.Resolution is not null ? PrintOptionKinds.Resolution : PrintOptionKinds.None;
		set |= options.PagesPerSheet != defaults.PagesPerSheet ? PrintOptionKinds.PagesPerSheet : PrintOptionKinds.None;
		set |= options.ReleasePin is not null ? PrintOptionKinds.ReleasePin : PrintOptionKinds.None;
		set |= options.AccountId is not null ? PrintOptionKinds.AccountId : PrintOptionKinds.None;
		set |= options.AccountingUserId is not null ? PrintOptionKinds.AccountingUserId : PrintOptionKinds.None;
		set |= options.BannerPages != defaults.BannerPages ? PrintOptionKinds.BannerPages : PrintOptionKinds.None;
		set |= options.OptimizeFor != defaults.OptimizeFor ? PrintOptionKinds.OptimizeFor : PrintOptionKinds.None;
		set |= options.Booklet != defaults.Booklet ? PrintOptionKinds.Booklet : PrintOptionKinds.None;
		set |= options.Darkness != defaults.Darkness ? PrintOptionKinds.Darkness : PrintOptionKinds.None;
		set |= options.PrintSpeed != defaults.PrintSpeed ? PrintOptionKinds.PrintSpeed : PrintOptionKinds.None;
		set |= options.MediaTracking != defaults.MediaTracking ? PrintOptionKinds.MediaTracking : PrintOptionKinds.None;

		return set;
	}

	/// <summary>
	/// Submits a job in a span, recording how long it took and whether it failed. A setting the print system's printer
	/// doesn't apply fails it as any other failure does; the caller's cancellation isn't a failure, and isn't measured.
	/// </summary>
	/// <param name="format">The document's format.</param>
	/// <param name="options">The job's options, checked first.</param>
	/// <param name="submitAsync">Submits it to the print system's printer.</param>
	/// <param name="cancellationToken">The caller's token, to tell its cancellation from a failure.</param>
	/// <param name="documentCount">The number of documents in the job.</param>
	/// <returns>The catalog's job, counted once when its final state is seen.</returns>
	private async Task<IPrintJob> SubmitTrackedAsync
	(
		DocumentFormat        format,
		PrintOptions          options,
		Func<Task<IPrintJob>> submitAsync,
		CancellationToken     cancellationToken,
		int                   documentCount = 1
	)
	{
		using Activity? activity = CatalogTelemetry.StartSpan(CatalogTelemetry.SubmitSpan, this.printSystemName, this.printer.Info.Id);
		activity?.SetTag(CatalogTelemetry.DocumentFormatTag, CatalogTelemetry.ToTagValue(format));

		if (documentCount > 1)
		{
			activity?.SetTag(CatalogTelemetry.DocumentCountTag, documentCount);
		}

		long startTimestamp = Stopwatch.GetTimestamp();

		try
		{
			this.ThrowIfNotApplied(options);

			IPrintJob job = await submitAsync().ConfigureAwait(false);
			activity?.SetTag(CatalogTelemetry.JobIdTag, job.Id);
			CatalogTelemetry.RecordSubmission(startTimestamp, this.printSystemName, format, null);

			return CatalogPrintJob.Wrap(job, this.printSystemName, isCountedWhenFinished: true);
		}
		catch (Exception exception)
		{
			// Recorded and thrown on as it was
			CatalogTelemetry.RecordException(activity, exception, cancellationToken);

			if (!CatalogTelemetry.IsCanceledByCaller(exception, cancellationToken))
			{
				CatalogTelemetry.RecordSubmission(startTimestamp, this.printSystemName, format, exception);
			}

			throw;
		}
	}

	/// <summary>
	/// Reads the printer's capabilities, or one size's printable area, in a span.
	/// </summary>
	/// <typeparam name="T">What is read.</typeparam>
	/// <param name="readAsync">Reads it from the print system's printer.</param>
	/// <param name="cancellationToken">The caller's token, to tell its cancellation from a failure.</param>
	/// <returns>What was read.</returns>
	private async Task<T> ReadTrackedAsync<T>(Func<Task<T>> readAsync, CancellationToken cancellationToken)
	{
		using Activity? activity = CatalogTelemetry.StartSpan(CatalogTelemetry.GetCapabilitiesSpan, this.printSystemName, this.printer.Info.Id);

		try
		{
			return await readAsync().ConfigureAwait(false);
		}
		catch (Exception exception)
		{
			// Recorded and thrown on as it was
			CatalogTelemetry.RecordException(activity, exception, cancellationToken);

			throw;
		}
	}

	/// <summary>
	/// Refuses a job that sets a <see cref="PrintOptions"/> setting the print system's printer doesn't apply, before
	/// anything is sent: the setting would be dropped without a word.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <exception cref="NotSupportedException">It sets one.</exception>
	private void ThrowIfNotApplied(PrintOptions options)
	{
		PrintOptionKinds notApplied = CatalogPrinter.GetSetOptions(options) & ~this.printer.AppliedOptions;

		if (notApplied != PrintOptionKinds.None)
		{
			string message = ExceptionMessages.FormatOptionsNotApplied(this.printer.Info.Id, notApplied);

			throw new NotSupportedException(message);
		}
	}
}
