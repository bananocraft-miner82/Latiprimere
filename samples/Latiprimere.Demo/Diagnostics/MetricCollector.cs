using System.Diagnostics.Metrics;

namespace Latiprimere.Demo.Diagnostics;

/// <summary>
/// Listens to Latiprimere's instruments from the demo's start, summing up what each measures for each set of tags,
/// for the Diagnostics page (ADR 0068, D12 and "DA-6 in detail").
/// </summary>
/// <remarks>
/// A <see cref="MeterListener"/> on the meter named <see cref="LatiprimereTelemetry.Name"/>, as OpenTelemetry's
/// <c>AddMeter</c> would be. Measurements arrive on whatever thread made them; instruments of the same name, from
/// different packages' meters, are summed up together, as an exporter would.
/// </remarks>
internal sealed class MetricCollector : IDisposable
{
	private readonly MeterListener listener;                                                // Hears the instruments
	private readonly Lock gate = new Lock();                                                // Guards everything below
	private readonly List<MetricInstrument> instruments = [];                               // In the order published
	private readonly Dictionary<string, Accumulator> series = new Dictionary<string, Accumulator>(StringComparer.Ordinal); // By instrument and tags
	private readonly List<string> seriesOrder = [];                                         // Series keys, in the order first measured
	private long version;                                                                   // Changes with every change

	/// <summary>
	/// Initialises a new instance of the <see cref="MetricCollector"/> class, and starts listening.
	/// </summary>
	public MetricCollector()
	{
		this.listener = new MeterListener { InstrumentPublished = this.OnInstrumentPublished };
		this.listener.SetMeasurementEventCallback<long>(this.OnMeasurement);
		this.listener.SetMeasurementEventCallback<int>(this.OnMeasurement);
		this.listener.SetMeasurementEventCallback<double>(this.OnMeasurement);
		this.listener.Start();
	}

	/// <summary>Gets a number that changes whenever an instrument is published or measures, or it is cleared.</summary>
	public long Version
	{
		get
		{
			lock (this.gate)
			{
				return this.version;
			}
		}
	}

	/// <summary>
	/// Reads the instruments and what they have measured.
	/// </summary>
	/// <returns>The snapshot.</returns>
	public MetricsSnapshot Read()
	{
		lock (this.gate)
		{
			List<MetricSeries> read = [];

			foreach (string key in this.seriesOrder)
			{
				Accumulator accumulator = this.series[key];

				read.Add(new MetricSeries(accumulator.Instrument, accumulator.Tags, accumulator.Count, accumulator.Sum, accumulator.Last, accumulator.Max));
			}

			return new MetricsSnapshot(this.version, [.. this.instruments], read);
		}
	}

	/// <summary>
	/// Forgets what has been measured, keeping the instruments.
	/// </summary>
	public void Clear()
	{
		lock (this.gate)
		{
			this.series.Clear();
			this.seriesOrder.Clear();
			this.version++;
		}
	}

	/// <summary>
	/// Adds a measurement to the series for its instrument and tags: one the listener heard, or a test's.
	/// </summary>
	/// <param name="instrument">The instrument.</param>
	/// <param name="value">The value.</param>
	/// <param name="tags">Its tags.</param>
	internal void Record(MetricInstrument instrument, double value, IReadOnlyList<TelemetryTag> tags)
	{
		ArgumentNullException.ThrowIfNull(instrument);
		ArgumentNullException.ThrowIfNull(tags);

		lock (this.gate)
		{
			MetricInstrument? known = this.instruments.Find(candidate => candidate.Name == instrument.Name);

			if (known == null)
			{
				known = instrument;
				this.instruments.Add(known);
			}

			List<TelemetryTag> sorted = [.. tags.OrderBy(tag => tag.Key, StringComparer.Ordinal)];
			string key = known.Name + "\n" + TelemetryTag.Join(sorted);

			if (!this.series.TryGetValue(key, out Accumulator? accumulator))
			{
				accumulator = new Accumulator(known, sorted);
				this.series.Add(key, accumulator);
				this.seriesOrder.Add(key);
			}

			accumulator.Add(value);
			this.version++;
		}
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.listener.Dispose();
	}

	/// <summary>
	/// Tells what kind an instrument is.
	/// </summary>
	/// <param name="instrument">The instrument.</param>
	/// <returns>Its kind.</returns>
	private static InstrumentKind KindOf(Instrument instrument)
	{
		Type type = instrument.GetType();

		if (type.IsGenericType)
		{
			Type definition = type.GetGenericTypeDefinition();

			if (definition == typeof(Counter<>))
			{
				return InstrumentKind.Counter;
			}

			if (definition == typeof(Histogram<>))
			{
				return InstrumentKind.Histogram;
			}
		}

		return InstrumentKind.Other;
	}

	/// <summary>
	/// Listens to each of Latiprimere's instruments as its meter publishes it, and remembers it.
	/// </summary>
	/// <param name="instrument">An instrument just published.</param>
	/// <param name="listener">The listener.</param>
	private void OnInstrumentPublished(Instrument instrument, MeterListener listener)
	{
		if (instrument.Meter.Name != LatiprimereTelemetry.Name)
		{
			return;
		}

		lock (this.gate)
		{
			if (!this.instruments.Exists(candidate => candidate.Name == instrument.Name))
			{
				this.instruments.Add(new MetricInstrument(instrument.Name, instrument.Unit, instrument.Description, MetricCollector.KindOf(instrument)));
				this.version++;
			}
		}

		listener.EnableMeasurementEvents(instrument);
	}

	/// <summary>
	/// Adds a measurement to its series.
	/// </summary>
	/// <typeparam name="T">The kind of value.</typeparam>
	/// <param name="instrument">The instrument.</param>
	/// <param name="value">The value.</param>
	/// <param name="tags">Its tags.</param>
	/// <param name="state">Not used.</param>
	private void OnMeasurement<T>(Instrument instrument, T value, ReadOnlySpan<KeyValuePair<string, object?>> tags, object? state)
		where T : struct
	{
		List<TelemetryTag> copied = [];

		foreach (KeyValuePair<string, object?> tag in tags)
		{
			copied.Add(new TelemetryTag(tag.Key, DiagnosticsText.FormatValue(tag.Value)));
		}

		double number = Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture);

		this.Record(new MetricInstrument(instrument.Name, instrument.Unit, instrument.Description, MetricCollector.KindOf(instrument)), number, copied);
	}

	/// <summary>
	/// What one instrument has measured with one set of tags, so far.
	/// </summary>
	private sealed class Accumulator
	{
		/// <summary>
		/// Initialises a new instance of the <see cref="Accumulator"/> class.
		/// </summary>
		/// <param name="instrument">The instrument.</param>
		/// <param name="tags">The tags, by name.</param>
		public Accumulator(MetricInstrument instrument, IReadOnlyList<TelemetryTag> tags)
		{
			this.Instrument = instrument;
			this.Tags = tags;
		}

		/// <summary>Gets the instrument.</summary>
		public MetricInstrument Instrument { get; }

		/// <summary>Gets the tags.</summary>
		public IReadOnlyList<TelemetryTag> Tags { get; }

		/// <summary>Gets how many were measured.</summary>
		public long Count { get; private set; }

		/// <summary>Gets their sum.</summary>
		public double Sum { get; private set; }

		/// <summary>Gets the latest.</summary>
		public double Last { get; private set; }

		/// <summary>Gets the largest.</summary>
		public double Max { get; private set; }

		/// <summary>
		/// Adds a measurement.
		/// </summary>
		/// <param name="value">The value.</param>
		public void Add(double value)
		{
			this.Max = this.Count == 0 ? value : Math.Max(this.Max, value);
			this.Count++;
			this.Sum += value;
			this.Last = value;
		}
	}
}
