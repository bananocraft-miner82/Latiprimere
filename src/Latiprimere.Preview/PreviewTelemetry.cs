using System.Diagnostics;

namespace Latiprimere.Preview;

/// <summary>
/// The preview's span, under <see cref="LatiprimereTelemetry.Name"/>, as the catalog's are (ADR 0065, ADR 0074): one
/// for opening a preview, and none for rendering, which is called a band at a time.
/// </summary>
internal static class PreviewTelemetry
{
	/// <summary>The span for opening a preview.</summary>
	internal const string OpenSpan = "latiprimere.preview.open";

	/// <summary>The content's format, as the catalog's spans give it.</summary>
	internal const string DocumentFormatTag = "latiprimere.document.format";

	/// <summary>The preview's number of pages.</summary>
	internal const string PageCountTag = "latiprimere.preview.page_count";

	/// <summary>Set when the caller's token cancelled the operation, which isn't an error.</summary>
	internal const string CallerCanceledTag = "latiprimere.caller_canceled";

	/// <summary>The failure's type, as OpenTelemetry names it.</summary>
	internal const string ErrorTypeTag = "error.type";

	private static readonly string? Version = typeof(PreviewTelemetry).Assembly.GetName().Version?.ToString(); // The package's version
	private static readonly ActivitySource Source = new ActivitySource(LatiprimereTelemetry.Name, PreviewTelemetry.Version); // Spans

	/// <summary>
	/// Starts the span for opening a preview, if anything listens.
	/// </summary>
	/// <param name="format">The content's format.</param>
	/// <returns>The span, or <see langword="null"/>.</returns>
	internal static Activity? StartOpenSpan(DocumentFormat format)
	{
		Activity? activity = PreviewTelemetry.Source.StartActivity(PreviewTelemetry.OpenSpan);
		activity?.SetTag(PreviewTelemetry.DocumentFormatTag, format.ToString().ToLowerInvariant());

		return activity;
	}

	/// <summary>
	/// Records the pages of a preview opened.
	/// </summary>
	/// <param name="activity">The span, or <see langword="null"/>.</param>
	/// <param name="pageCount">The number of pages.</param>
	internal static void RecordOpened(Activity? activity, int pageCount)
	{
		activity?.SetTag(PreviewTelemetry.PageCountTag, pageCount);
	}

	/// <summary>
	/// Records a failure on a span: the type alone, as a message may repeat a value the application gave. A
	/// cancellation the caller asked for is marked as such, not as an error.
	/// </summary>
	/// <param name="activity">The span, or <see langword="null"/>.</param>
	/// <param name="exception">The failure.</param>
	/// <param name="cancellationToken">The caller's token.</param>
	internal static void RecordException(Activity? activity, Exception exception, CancellationToken cancellationToken)
	{
		if (activity is null)
		{
			return;
		}

		if (exception is OperationCanceledException && cancellationToken.IsCancellationRequested)
		{
			activity.SetTag(PreviewTelemetry.CallerCanceledTag, true);

			return;
		}

		activity.SetStatus(ActivityStatusCode.Error);
		activity.SetTag(PreviewTelemetry.ErrorTypeTag, exception.GetType().FullName);
	}
}
