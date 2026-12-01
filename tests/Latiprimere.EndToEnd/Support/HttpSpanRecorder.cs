using System.Collections.Concurrent;
using System.Diagnostics;

namespace Latiprimere.EndToEnd.Support;

/// <summary>
/// Listens to the spans <c>HttpClient</c> emits for its requests, as OpenTelemetry's HTTP instrumentation would, so a
/// scenario can see them beneath Latiprimere's.
/// </summary>
internal sealed class HttpSpanRecorder : IDisposable
{
	/// <summary>The name .NET emits HTTP client spans under.</summary>
	private const string HttpSourceName = "System.Net.Http";

	private readonly ActivityListener listener;                                         // Hears the spans
	private readonly ConcurrentQueue<Activity> spans = new ConcurrentQueue<Activity>(); // Spans ended, in order

	/// <summary>
	/// Initialises a new instance of the <see cref="HttpSpanRecorder"/> class, and starts listening.
	/// </summary>
	public HttpSpanRecorder()
	{
		this.listener = new ActivityListener
		{
			ShouldListenTo  = source => source.Name == HttpSpanRecorder.HttpSourceName,
			Sample          = HttpSpanRecorder.SampleEverything,
			ActivityStopped = this.spans.Enqueue
		};

		ActivitySource.AddActivityListener(this.listener);
	}

	/// <summary>Gets the spans that have ended, in the order they ended.</summary>
	public IReadOnlyList<Activity> Spans
	{
		get
		{
			return this.spans.ToList();
		}
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.listener.Dispose();
	}

	/// <summary>
	/// Records every span.
	/// </summary>
	/// <param name="options">The span about to start.</param>
	/// <returns>Record it all.</returns>
	private static ActivitySamplingResult SampleEverything(ref ActivityCreationOptions<ActivityContext> options)
	{
		return ActivitySamplingResult.AllDataAndRecorded;
	}
}
