using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Latiprimere.Scanning.Telemetry;

/// <summary>
/// The scanner catalog's spans and metrics, under <see cref="LatiprimereTelemetry.Name"/> as printing's are
/// (ADR 0065). Nothing is recorded until something listens.
/// </summary>
/// <remarks>
/// What is scanned, a password and credentials are never recorded: only the scan system, the scanner's and scan's IDs,
/// where it scans from, the format, and the kind of failure.
/// </remarks>
internal static class ScanTelemetry
{
	/// <summary>The span for listing scanners.</summary>
	internal const string ListSpan = "latiprimere.scanner_catalog.list";

	/// <summary>The span for finding a scanner by ID.</summary>
	internal const string GetScannerSpan = "latiprimere.scanner_catalog.get_scanner";

	/// <summary>The span for reading a scanner's capabilities.</summary>
	internal const string GetCapabilitiesSpan = "latiprimere.scanner.get_capabilities";

	/// <summary>The span for starting a scan.</summary>
	internal const string StartSpan = "latiprimere.scan.start";

	/// <summary>The span for waiting for a scan's next document, until it starts to arrive.</summary>
	internal const string GetDocumentSpan = "latiprimere.scan.get_document";

	/// <summary>The span for cancelling a scan.</summary>
	internal const string CancelSpan = "latiprimere.scan.cancel";

	/// <summary>The event for a scan system skipped while listing scanners.</summary>
	internal const string SkippedEvent = "latiprimere.scan_system.skipped";

	/// <summary>The scan system's name, as <see cref="IScanSystem.Name"/> gives it.</summary>
	internal const string ScanSystemTag = "latiprimere.scan_system";

	/// <summary>The scanner's ID.</summary>
	internal const string ScannerIdTag = "latiprimere.scanner.id";

	/// <summary>The scan's ID.</summary>
	internal const string JobIdTag = "latiprimere.scan.id";

	/// <summary>Where it scans from, in lower case.</summary>
	internal const string SourceTag = "latiprimere.scan.source";

	/// <summary>The scan's format, in lower case.</summary>
	internal const string FormatTag = "latiprimere.scan.format";

	/// <summary>A document's place in its scan.</summary>
	internal const string DocumentNumberTag = "latiprimere.scan.document.number";

	/// <summary>Whether a cancellation was in time.</summary>
	internal const string CanceledTag = "latiprimere.scan.canceled";

	private static readonly string? Version = typeof(ScanTelemetry).Assembly.GetName().Version?.ToString(); // The package's version

	private static readonly ActivitySource Source = new ActivitySource(LatiprimereTelemetry.Name, ScanTelemetry.Version); // Spans
	private static readonly Meter Meter = new Meter(LatiprimereTelemetry.Name, ScanTelemetry.Version);                    // Metrics

	private static readonly Histogram<double> StartDuration = ScanTelemetry.Meter.CreateHistogram<double>
	(
		"latiprimere.scan.start.duration",
		"s",
		"How long starting a scan took. Its count is the scans started; with error.type, those that failed to."
	);

	private static readonly Counter<long> DocumentsScanned = ScanTelemetry.Meter.CreateCounter<long>
	(
		"latiprimere.scan.documents",
		"{document}",
		"Documents scanners gave: a side of paper as an image, or a PDF."
	);

	private static readonly Counter<long> ScanSystemsSkipped = ScanTelemetry.Meter.CreateCounter<long>
	(
		"latiprimere.scanner_catalog.scan_system.skipped",
		"{scan_system}",
		"Scan systems skipped because they failed, while listing scanners."
	);

	/// <summary>
	/// Runs an operation in a span, recording its failure.
	/// </summary>
	/// <typeparam name="T">What it returns.</typeparam>
	/// <param name="spanName">The span's name.</param>
	/// <param name="scanSystem">The scan system's name, or <see langword="null"/> if not known.</param>
	/// <param name="scannerId">The scanner's ID, or <see langword="null"/>. Any user name or password in it is left
	/// out.</param>
	/// <param name="operationAsync">The operation, given the span, or <see langword="null"/> if nothing listens.</param>
	/// <param name="cancellationToken">The caller's token, to tell its cancellation from a failure.</param>
	/// <returns>What it returned.</returns>
	internal static async Task<T> TrackAsync<T>
	(
		string                   spanName,
		string?                  scanSystem,
		string?                  scannerId,
		Func<Activity?, Task<T>> operationAsync,
		CancellationToken        cancellationToken
	)
	{
		using Activity? activity = ScanTelemetry.Source.StartActivity(spanName);
		activity?.SetTag(ScanTelemetry.ScanSystemTag, scanSystem);
		activity?.SetTag(ScanTelemetry.ScannerIdTag, scannerId is null ? null : PrinterIdRedaction.WithoutUserInfo(scannerId));

		try
		{
			return await operationAsync(activity).ConfigureAwait(false);
		}
		catch (Exception exception)
		{
			// Recorded and thrown on as it was
			CatalogFailures.RecordException(activity, exception, cancellationToken);

			throw;
		}
	}

	/// <summary>
	/// Records a scan started: how long it took, and if it failed, how.
	/// </summary>
	/// <param name="startTimestamp">When it was asked for, from <see cref="Stopwatch.GetTimestamp"/>.</param>
	/// <param name="scanSystem">The scan system's name.</param>
	/// <param name="failure">The failure, or <see langword="null"/> if it started.</param>
	internal static void RecordStart(long startTimestamp, string scanSystem, Exception? failure)
	{
		TagList tags = new TagList { { ScanTelemetry.ScanSystemTag, scanSystem } };

		if (failure is not null)
		{
			tags.Add(CatalogFailures.ErrorTypeTag, CatalogFailures.GetErrorType(failure));
		}

		ScanTelemetry.StartDuration.Record(Stopwatch.GetElapsedTime(startTimestamp).TotalSeconds, tags);
	}

	/// <summary>
	/// Counts a document a scanner gave.
	/// </summary>
	/// <param name="scanSystem">The scan system's name.</param>
	/// <param name="format">The document's format.</param>
	internal static void RecordDocument(string scanSystem, ScanFormat format)
	{
		ScanTelemetry.DocumentsScanned.Add
		(
			1,
			new KeyValuePair<string, object?>(ScanTelemetry.ScanSystemTag, scanSystem),
			new KeyValuePair<string, object?>(ScanTelemetry.FormatTag, ScanTelemetry.ToTagValue(format))
		);
	}

	/// <summary>
	/// Records a scan system skipped, as a metric and an event on the current span.
	/// </summary>
	/// <param name="scanSystem">Its name.</param>
	/// <param name="failure">Its failure.</param>
	internal static void RecordSkipped(string scanSystem, Exception failure)
	{
		string errorType = CatalogFailures.GetErrorType(failure);

		ScanTelemetry.ScanSystemsSkipped.Add
		(
			1,
			new KeyValuePair<string, object?>(ScanTelemetry.ScanSystemTag, scanSystem),
			new KeyValuePair<string, object?>(CatalogFailures.ErrorTypeTag, errorType)
		);

		ActivityTagsCollection tags = new ActivityTagsCollection
		{
			{ ScanTelemetry.ScanSystemTag, scanSystem },
			{ CatalogFailures.ErrorTypeTag, errorType }
		};

		Activity.Current?.AddEvent(new ActivityEvent(ScanTelemetry.SkippedEvent, tags: tags));
	}

	/// <summary>
	/// Gives an enum's value as it is recorded: its name in lower case, such as <c>feeder</c>.
	/// </summary>
	/// <typeparam name="TEnum">The enum.</typeparam>
	/// <param name="value">The value.</param>
	/// <returns>Its name.</returns>
	internal static string ToTagValue<TEnum>(TEnum value)
		where TEnum : struct, Enum
	{
		return value.ToString().ToLowerInvariant();
	}
}
