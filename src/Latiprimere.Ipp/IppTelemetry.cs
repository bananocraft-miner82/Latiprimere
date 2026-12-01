using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Latiprimere.Ipp;

/// <summary>
/// What IPP printing adds to Latiprimere's traces and metrics (ADR 0065): the busy retries, which only it sees, and the
/// format a document was sent in, on the catalog's span for the submission.
/// </summary>
internal static class IppTelemetry
{
	/// <summary>The event for a job sent again to a busy printer.</summary>
	internal const string BusyRetryEvent = "latiprimere.ipp.busy_retry";

	/// <summary>The format a document was sent to the printer in, as its MIME type.</summary>
	internal const string FormatSentTag = "latiprimere.document.format_sent";

	private static readonly Meter Meter = new Meter(LatiprimereTelemetry.Name, typeof(IppTelemetry).Assembly.GetName().Version?.ToString()); // Metrics

	private static readonly Counter<long> BusyRetries = IppTelemetry.Meter.CreateCounter<long>
	(
		"latiprimere.ipp.busy_retries",
		"{retry}",
		"Jobs sent again to a printer that answered it was busy with another job."
	);

	/// <summary>
	/// Gets the span the catalog started for the operation under way, if anything listens: a span of the application's
	/// own is left as it is.
	/// </summary>
	internal static Activity? CurrentSpan
	{
		get
		{
			Activity? current = Activity.Current;

			return current?.Source.Name == LatiprimereTelemetry.Name ? current : null;
		}
	}

	/// <summary>
	/// Records a job sent again to a busy printer: on the counter, and as an event on the catalog's span.
	/// </summary>
	/// <param name="delay">How long it waits before sending it again.</param>
	internal static void RecordBusyRetry(TimeSpan delay)
	{
		IppTelemetry.BusyRetries.Add(1);

		ActivityTagsCollection tags = new ActivityTagsCollection { { "latiprimere.ipp.retry_delay", delay.TotalSeconds } };
		IppTelemetry.CurrentSpan?.AddEvent(new ActivityEvent(IppTelemetry.BusyRetryEvent, tags: tags));
	}

	/// <summary>
	/// Records the format a document is sent in, on the catalog's span.
	/// </summary>
	/// <param name="mimeType">The MIME type, such as <c>image/pwg-raster</c> for a PDF sent as raster.</param>
	internal static void RecordFormatSent(string mimeType)
	{
		IppTelemetry.CurrentSpan?.SetTag(IppTelemetry.FormatSentTag, mimeType);
	}
}
