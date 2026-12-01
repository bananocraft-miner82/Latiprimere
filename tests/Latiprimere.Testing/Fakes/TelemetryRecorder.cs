using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Latiprimere.Testing.Fakes;

/// <summary>
/// Listens to Latiprimere's spans and metrics while it exists, as OpenTelemetry would, keeping what it hears. Tests
/// run at the same time hear each other's too, so each looks for its own, by a print system or printer name of its
/// own.
/// </summary>
public sealed class TelemetryRecorder : IDisposable
{
	private static readonly ActivitySource CatalogSource = new ActivitySource(LatiprimereTelemetry.Name); // Spans a test starts as the catalog would

	private readonly ActivityListener activityListener;                                      // Hears the spans
	private readonly MeterListener meterListener;                                             // Hears the metrics
	private readonly ConcurrentQueue<Activity> spans = new ConcurrentQueue<Activity>();       // Spans ended, in order
	private readonly ConcurrentQueue<RecordedMeasurement> measurements = new ConcurrentQueue<RecordedMeasurement>(); // Measurements, in order

	/// <summary>
	/// Initialises a new instance of the <see cref="TelemetryRecorder"/> class, and starts listening.
	/// </summary>
	public TelemetryRecorder()
	{
		this.activityListener = new ActivityListener
		{
			ShouldListenTo = source => source.Name == LatiprimereTelemetry.Name,
			Sample         = TelemetryRecorder.SampleEverything,
			ActivityStopped = this.spans.Enqueue
		};

		ActivitySource.AddActivityListener(this.activityListener);

		this.meterListener = new MeterListener { InstrumentPublished = TelemetryRecorder.EnableLatiprimere };
		this.meterListener.SetMeasurementEventCallback<double>(this.RecordMeasurement);
		this.meterListener.SetMeasurementEventCallback<long>(this.RecordMeasurement);
		this.meterListener.Start();
	}

	/// <summary>Gets the spans that have ended, in the order they ended.</summary>
	public IReadOnlyList<Activity> Spans
	{
		get
		{
			return this.spans.ToList();
		}
	}

	/// <summary>Gets the measurements recorded, in order.</summary>
	public IReadOnlyList<RecordedMeasurement> Measurements
	{
		get
		{
			return this.measurements.ToList();
		}
	}

	/// <summary>
	/// Starts a span of Latiprimere's own name, as the catalog does, so an adapter's details on the current span can be
	/// seen without the catalog.
	/// </summary>
	/// <param name="name">The span's name.</param>
	/// <returns>The span, which the test ends.</returns>
	public static Activity StartCatalogSpan(string name)
	{
		return TelemetryRecorder.CatalogSource.StartActivity(name) ?? throw new InvalidOperationException("Nothing listens to Latiprimere's spans.");
	}

	/// <summary>
	/// Gets the spans with a name that have a tag of a value.
	/// </summary>
	/// <param name="name">The span's name.</param>
	/// <param name="tag">The tag.</param>
	/// <param name="value">Its value.</param>
	/// <returns>Those spans.</returns>
	public IReadOnlyList<Activity> FindSpans(string name, string tag, string value)
	{
		return this.Spans.Where(span => span.OperationName == name && span.GetTagItem(tag) as string == value).ToList();
	}

	/// <summary>
	/// Gets the measurements of an instrument that have a tag of a value.
	/// </summary>
	/// <param name="instrument">The instrument's name.</param>
	/// <param name="tag">The tag.</param>
	/// <param name="value">Its value.</param>
	/// <returns>Those measurements.</returns>
	public IReadOnlyList<RecordedMeasurement> FindMeasurements(string instrument, string tag, string value)
	{
		return this.Measurements
			.Where(measurement => measurement.Instrument == instrument && measurement.Tags.GetValueOrDefault(tag) as string == value)
			.ToList();
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.activityListener.Dispose();
		this.meterListener.Dispose();
	}

	/// <summary>
	/// Records every span, with its tags and events.
	/// </summary>
	/// <param name="options">The span about to start.</param>
	/// <returns>Record it all.</returns>
	private static ActivitySamplingResult SampleEverything(ref ActivityCreationOptions<ActivityContext> options)
	{
		return ActivitySamplingResult.AllDataAndRecorded;
	}

	/// <summary>
	/// Listens to every instrument of Latiprimere's meter.
	/// </summary>
	/// <param name="instrument">An instrument just published.</param>
	/// <param name="listener">The listener.</param>
	private static void EnableLatiprimere(Instrument instrument, MeterListener listener)
	{
		if (instrument.Meter.Name == LatiprimereTelemetry.Name)
		{
			listener.EnableMeasurementEvents(instrument);
		}
	}

	/// <summary>
	/// Keeps a measurement.
	/// </summary>
	/// <typeparam name="T">The kind of value.</typeparam>
	/// <param name="instrument">The instrument.</param>
	/// <param name="value">The value.</param>
	/// <param name="tags">Its tags.</param>
	/// <param name="state">Not used.</param>
	private void RecordMeasurement<T>(Instrument instrument, T value, ReadOnlySpan<KeyValuePair<string, object?>> tags, object? state)
		where T : struct
	{
		Dictionary<string, object?> copied = new Dictionary<string, object?>(StringComparer.Ordinal);

		foreach (KeyValuePair<string, object?> tag in tags)
		{
			copied[tag.Key] = tag.Value;
		}

		this.measurements.Enqueue(new RecordedMeasurement { Instrument = instrument.Name, Value = Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture), Tags = copied });
	}
}
