using System.Diagnostics;

namespace Latiprimere.Demo.Diagnostics;

/// <summary>
/// Listens to Latiprimere's spans from the demo's start, keeping the last ones to end, for the Diagnostics page
/// (ADR 0068, D12 and "DA-6 in detail").
/// </summary>
/// <remarks>
/// An <see cref="ActivityListener"/> on <see cref="LatiprimereTelemetry.Name"/>, as OpenTelemetry's
/// <c>AddSource</c> would be, recording every span with its tags and events. Each is copied when it ends, on whatever
/// thread ended it; the page reads them on its own.
/// </remarks>
internal sealed class SpanCollector : IDisposable
{
	/// <summary>How many spans are kept.</summary>
	public const int Capacity = 500;

	/// <summary>The tag naming the print system a span was about.</summary>
	internal const string PrintSystemTag = "latiprimere.print_system";

	/// <summary>The tag naming the printer a span was about.</summary>
	internal const string PrinterIdTag = "latiprimere.printer.id";

	/// <summary>The tag set on a span the caller cancelled, which isn't a failure.</summary>
	internal const string CallerCanceledTag = "latiprimere.caller_canceled";

	private readonly ActivityListener listener; // Hears Latiprimere's spans

	/// <summary>
	/// Initialises a new instance of the <see cref="SpanCollector"/> class, and starts listening.
	/// </summary>
	public SpanCollector()
	{
		this.listener = new ActivityListener
		{
			ShouldListenTo = source => source.Name == LatiprimereTelemetry.Name,
			Sample = SpanCollector.RecordEverything,
			ActivityStopped = this.OnStopped,
		};

		ActivitySource.AddActivityListener(this.listener);
	}

	/// <summary>Gets the spans kept, in the order they ended.</summary>
	public CappedLog<SpanRecord> Spans { get; } = new CappedLog<SpanRecord>(SpanCollector.Capacity);

	/// <inheritdoc/>
	public void Dispose()
	{
		this.listener.Dispose();
	}

	/// <summary>
	/// Copies an activity that has ended into what the page shows.
	/// </summary>
	/// <param name="activity">The activity.</param>
	/// <returns>The span.</returns>
	internal static SpanRecord ToRecord(Activity activity)
	{
		ArgumentNullException.ThrowIfNull(activity);

		List<TelemetryTag> tags = [.. activity.TagObjects.Select(tag => new TelemetryTag(tag.Key, DiagnosticsText.FormatValue(tag.Value)))];
		List<SpanEventRecord> events = [];

		foreach (ActivityEvent activityEvent in activity.Events)
		{
			events.Add(new SpanEventRecord(
				activityEvent.Name,
				activityEvent.Timestamp,
				[.. activityEvent.Tags.Select(tag => new TelemetryTag(tag.Key, DiagnosticsText.FormatValue(tag.Value)))]));
		}

		SpanOutcome outcome = activity.Status == ActivityStatusCode.Error
			? SpanOutcome.Failed
			: activity.GetTagItem(SpanCollector.CallerCanceledTag) is true ? SpanOutcome.CanceledByCaller : SpanOutcome.Succeeded;

		return new SpanRecord(
			activity.OperationName,
			new DateTimeOffset(activity.StartTimeUtc, TimeSpan.Zero),
			activity.Duration,
			outcome,
			activity.GetTagItem(SpanCollector.PrintSystemTag) as string,
			activity.GetTagItem(SpanCollector.PrinterIdTag) as string,
			tags,
			events);
	}

	/// <summary>
	/// Records every span with its tags and events, as an exporter would.
	/// </summary>
	/// <param name="options">The span about to start.</param>
	/// <returns>Record it all.</returns>
	private static ActivitySamplingResult RecordEverything(ref ActivityCreationOptions<ActivityContext> options)
	{
		return ActivitySamplingResult.AllDataAndRecorded;
	}

	/// <summary>
	/// Keeps a span that has ended.
	/// </summary>
	/// <param name="activity">The span.</param>
	private void OnStopped(Activity activity)
	{
		this.Spans.Add(SpanCollector.ToRecord(activity));
	}
}
