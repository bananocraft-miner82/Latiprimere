using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Latiprimere.Telemetry;

/// <summary>
/// The catalog's spans and metrics, under <see cref="LatiprimereTelemetry.Name"/> (ADR 0065): one span for each
/// operation an application starts, and the job and catalog instruments. Nothing is recorded until something listens.
/// </summary>
/// <remarks>
/// A document, a job's name, its output file, a password, credentials and vendor option values are never recorded:
/// only the print system, the printer's and job's IDs, the document's format, and the kind of failure. A failure is
/// recorded by its exception's type alone, never its message, as some messages repeat a value the application gave,
/// such as a vendor option's; the logs have the message.
/// </remarks>
internal static class CatalogTelemetry
{
	/// <summary>The span for listing printers.</summary>
	internal const string ListSpan = "latiprimere.catalog.list";

	/// <summary>The span for finding a printer by ID, or the default printer.</summary>
	internal const string GetPrinterSpan = "latiprimere.catalog.get_printer";

	/// <summary>The span for reading a printer's capabilities, or one size's printable area.</summary>
	internal const string GetCapabilitiesSpan = "latiprimere.printer.get_capabilities";

	/// <summary>The span for listing a printer's jobs (ADR 0070).</summary>
	internal const string GetJobsSpan = "latiprimere.printer.get_jobs";

	/// <summary>The span for submitting a job, or a test page.</summary>
	internal const string SubmitSpan = "latiprimere.job.submit";

	/// <summary>The span for cancelling a job.</summary>
	internal const string CancelSpan = "latiprimere.job.cancel";

	/// <summary>The span for holding a job (ADR 0077).</summary>
	internal const string HoldSpan = "latiprimere.job.hold";

	/// <summary>The span for releasing a held job (ADR 0077).</summary>
	internal const string ReleaseSpan = "latiprimere.job.release";

	/// <summary>The span for restarting a job (ADR 0077).</summary>
	internal const string RestartSpan = "latiprimere.job.restart";

	/// <summary>The span for changing a job's priority (ADR 0077).</summary>
	internal const string SetPrioritySpan = "latiprimere.job.set_priority";

	/// <summary>The event for a print system skipped while listing printers or finding the default.</summary>
	internal const string SkippedEvent = "latiprimere.print_system.skipped";

	/// <summary>OpenTelemetry's event for an exception, which carries only its type here.</summary>
	internal const string ExceptionEvent = "exception";

	/// <summary>OpenTelemetry's attribute for an exception's type, on its event.</summary>
	internal const string ExceptionTypeTag = "exception.type";

	/// <summary>Set on a span the caller cancelled, which isn't a failure.</summary>
	internal const string CallerCanceledTag = "latiprimere.caller_canceled";

	/// <summary>The print system's name, as <see cref="IPrintSystem.Name"/> gives it.</summary>
	internal const string PrintSystemTag = "latiprimere.print_system";

	/// <summary>The printer's ID.</summary>
	internal const string PrinterIdTag = "latiprimere.printer.id";

	/// <summary>The job's ID.</summary>
	internal const string JobIdTag = "latiprimere.job.id";

	/// <summary>The number of jobs a listing gave; never their names or users (ADR 0070).</summary>
	internal const string JobCountTag = "latiprimere.job.count";

	/// <summary>The document's format, as <see cref="DocumentFormat"/> names it, in lower case.</summary>
	internal const string DocumentFormatTag = "latiprimere.document.format";

	/// <summary>A job's final state, in lower case.</summary>
	internal const string JobStateTag = "latiprimere.job.state";

	/// <summary>Whether a cancellation was in time.</summary>
	internal const string CanceledTag = "latiprimere.job.canceled";

	/// <summary>Whether the print system did what was asked of a job: held, released, restarted or reordered it.</summary>
	internal const string JobChangedTag = "latiprimere.job.changed";

	/// <summary>OpenTelemetry's attribute for the kind of failure: the exception's full type name.</summary>
	internal const string ErrorTypeTag = "error.type";

	private static readonly string? Version = typeof(CatalogTelemetry).Assembly.GetName().Version?.ToString(); // The package's version

	private static readonly ActivitySource Source = new ActivitySource(LatiprimereTelemetry.Name, CatalogTelemetry.Version); // Spans
	private static readonly Meter Meter = new Meter(LatiprimereTelemetry.Name, CatalogTelemetry.Version);                    // Metrics

	private static readonly Histogram<double> SubmitDuration = CatalogTelemetry.Meter.CreateHistogram<double>
	(
		"latiprimere.job.submit.duration",
		"s",
		"How long submitting a job took, until the print system had it. Its count is the jobs submitted; with error.type, those that failed."
	);

	private static readonly Counter<long> JobsFinished = CatalogTelemetry.Meter.CreateCounter<long>
	(
		"latiprimere.job.finished",
		"{job}",
		"Jobs seen in a final state, completed, canceled or aborted, when the application read their status."
	);

	private static readonly Counter<long> PrintSystemsSkipped = CatalogTelemetry.Meter.CreateCounter<long>
	(
		"latiprimere.catalog.print_system.skipped",
		"{print_system}",
		"Print systems skipped because they failed, while listing printers or finding the default."
	);

	/// <summary>
	/// Starts a span, with the print system and printer it is about, if anything listens.
	/// </summary>
	/// <param name="name">The span's name.</param>
	/// <param name="printSystem">The print system's name, or <see langword="null"/> if not known.</param>
	/// <param name="printerId">The printer's ID, or <see langword="null"/>. Any user name or password in it is left
	/// out.</param>
	/// <returns>The span, or <see langword="null"/> if nothing listens.</returns>
	internal static Activity? StartSpan(string name, string? printSystem = null, string? printerId = null)
	{
		Activity? activity = CatalogTelemetry.Source.StartActivity(name);

		if (activity is not null)
		{
			activity.SetTag(CatalogTelemetry.PrintSystemTag, printSystem);
			activity.SetTag(CatalogTelemetry.PrinterIdTag, printerId is null ? null : CatalogTelemetry.WithoutUserInfo(printerId));
		}

		return activity;
	}

	/// <summary>
	/// Leaves out the user name and password of an address in a printer ID, such as <c>ipp:ipps://user:secret@host/</c>.
	/// </summary>
	/// <param name="printerId">The printer ID, as the application gave it: a lookup's ID is recorded before any print
	/// system has refused one with credentials in it.</param>
	/// <returns>The ID, without the text between its address's <c>//</c> and the last <c>@</c> before the path.</returns>
	internal static string WithoutUserInfo(string printerId)
	{
		int start = printerId.IndexOf("//", StringComparison.Ordinal);

		if (start < 0)
		{
			return printerId;
		}

		start += 2;
		int end = printerId.IndexOfAny(['/', '?', '#'], start);
		int at = (end < 0 ? printerId.AsSpan(start) : printerId.AsSpan(start, end - start)).LastIndexOf('@');

		return at < 0 ? printerId : string.Concat(printerId.AsSpan(0, start), printerId.AsSpan(start + at + 1));
	}

	/// <summary>
	/// Checks whether an exception is the caller's own cancellation, which isn't a failure of printing.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <param name="cancellationToken">The caller's token.</param>
	/// <returns>Whether the caller cancelled.</returns>
	internal static bool IsCanceledByCaller(Exception exception, CancellationToken cancellationToken)
	{
		return exception is OperationCanceledException && cancellationToken.IsCancellationRequested;
	}

	/// <summary>
	/// Records how an operation ended in an exception: as a failure, with its status, the kind of failure and an
	/// exception event carrying only the type; or, when the caller cancelled, as that.
	/// </summary>
	/// <param name="activity">The span, or <see langword="null"/> if nothing listens.</param>
	/// <param name="exception">The exception.</param>
	/// <param name="cancellationToken">The caller's token.</param>
	internal static void RecordException(Activity? activity, Exception exception, CancellationToken cancellationToken)
	{
		if (activity is null)
		{
			return;
		}

		if (CatalogTelemetry.IsCanceledByCaller(exception, cancellationToken))
		{
			activity.SetTag(CatalogTelemetry.CallerCanceledTag, true);

			return;
		}

		// The type alone: a message may repeat a value the application gave
		string errorType = CatalogTelemetry.GetErrorType(exception);
		activity.SetStatus(ActivityStatusCode.Error);
		activity.SetTag(CatalogTelemetry.ErrorTypeTag, errorType);
		activity.AddEvent(new ActivityEvent(CatalogTelemetry.ExceptionEvent, tags: new ActivityTagsCollection { { CatalogTelemetry.ExceptionTypeTag, errorType } }));
	}

	/// <summary>
	/// Records a submission: how long it took, and if it failed, how.
	/// </summary>
	/// <param name="startTimestamp">When it started, from <see cref="Stopwatch.GetTimestamp"/>.</param>
	/// <param name="printSystem">The print system's name.</param>
	/// <param name="format">The document's format.</param>
	/// <param name="failure">The failure, or <see langword="null"/> if it succeeded.</param>
	internal static void RecordSubmission(long startTimestamp, string printSystem, DocumentFormat format, Exception? failure)
	{
		if (!CatalogTelemetry.SubmitDuration.Enabled)
		{
			return;
		}

		TagList tags = new TagList
		{
			{ CatalogTelemetry.PrintSystemTag, printSystem },
			{ CatalogTelemetry.DocumentFormatTag, CatalogTelemetry.ToTagValue(format) }
		};

		if (failure is not null)
		{
			tags.Add(CatalogTelemetry.ErrorTypeTag, CatalogTelemetry.GetErrorType(failure));
		}

		CatalogTelemetry.SubmitDuration.Record(Stopwatch.GetElapsedTime(startTimestamp).TotalSeconds, tags);
	}

	/// <summary>
	/// Records a job seen in its final state, on the counter.
	/// </summary>
	/// <param name="printSystem">The print system's name.</param>
	/// <param name="state">The final state.</param>
	internal static void RecordFinished(string printSystem, PrintJobState state)
	{
		CatalogTelemetry.JobsFinished.Add
		(
			1,
			new KeyValuePair<string, object?>(CatalogTelemetry.PrintSystemTag, printSystem),
			new KeyValuePair<string, object?>(CatalogTelemetry.JobStateTag, state.ToString().ToLowerInvariant())
		);
	}

	/// <summary>
	/// Records a print system skipped because it failed: on the counter, and as an event on the span that is current.
	/// </summary>
	/// <param name="printSystem">The print system's name.</param>
	/// <param name="failure">Why.</param>
	internal static void RecordSkipped(string printSystem, Exception failure)
	{
		string errorType = CatalogTelemetry.GetErrorType(failure);

		CatalogTelemetry.PrintSystemsSkipped.Add
		(
			1,
			new KeyValuePair<string, object?>(CatalogTelemetry.PrintSystemTag, printSystem),
			new KeyValuePair<string, object?>(CatalogTelemetry.ErrorTypeTag, errorType)
		);

		ActivityTagsCollection tags = new ActivityTagsCollection
		{
			{ CatalogTelemetry.PrintSystemTag, printSystem },
			{ CatalogTelemetry.ErrorTypeTag, errorType }
		};

		Activity.Current?.AddEvent(new ActivityEvent(CatalogTelemetry.SkippedEvent, tags: tags));
	}

	/// <summary>
	/// Gives a document format as it is recorded: its name in lower case, such as <c>pdf</c>.
	/// </summary>
	/// <param name="format">The format.</param>
	/// <returns>The value.</returns>
	internal static string ToTagValue(DocumentFormat format)
	{
		return format.ToString().ToLowerInvariant();
	}

	/// <summary>
	/// Gives the kind of failure, as OpenTelemetry's <c>error.type</c> asks: the exception's full type name.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <returns>The type name.</returns>
	private static string GetErrorType(Exception exception)
	{
		return exception.GetType().FullName ?? exception.GetType().Name;
	}
}
