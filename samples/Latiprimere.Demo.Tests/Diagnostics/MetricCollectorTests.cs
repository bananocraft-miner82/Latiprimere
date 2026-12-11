using System.Diagnostics.Metrics;
using System.Globalization;
using Latiprimere.Demo.Diagnostics;
using Latiprimere.Demo.ViewModels.Diagnostics;
using Xunit;

namespace Latiprimere.Demo.Tests.Diagnostics;

// Instruments are made here under Latiprimere's meter name, as its packages make them, each with a name of its own,
// as other tests may measure at the same time
public sealed class MetricCollectorTests
{
	[Fact]
	public void GivenACounterWhenItCountsThenGivesItsTotalForEachSetOfTags()
	{
		// Arrange
		using MetricCollector collector = new MetricCollector();
		using Meter meter = new Meter(LatiprimereTelemetry.Name);
		string name = "test.counter." + Guid.NewGuid().ToString("N");
		Counter<long> counter = meter.CreateCounter<long>(name, "{job}", "Jobs counted by a test.");

		// Act
		counter.Add(1, new KeyValuePair<string, object?>("latiprimere.job.state", "completed"));
		counter.Add(2, new KeyValuePair<string, object?>("latiprimere.job.state", "completed"));
		counter.Add(1, new KeyValuePair<string, object?>("latiprimere.job.state", "aborted"));

		// Assert
		List<MetricSeries> series = [.. collector.Read().Series.Where(candidate => candidate.Instrument.Name == name)];
		MetricInstrument instrument = Assert.Single(collector.Read().Instruments, candidate => candidate.Name == name);

		Assert.Equal(InstrumentKind.Counter, instrument.Kind);
		Assert.Equal("Jobs counted by a test.", instrument.Description);
		Assert.Equal(2, series.Count);
		Assert.Equal(3, series[0].Sum);
		Assert.Equal([new TelemetryTag("latiprimere.job.state", "completed")], series[0].Tags);
		Assert.Equal("Total 3", new MetricRow(instrument, series[0]).ValuesText);
		Assert.Equal("Total 1", new MetricRow(instrument, series[1]).ValuesText);
	}

	[Fact]
	public void GivenAHistogramWhenItRecordsThenGivesItsCountLatestAverageAndLargest()
	{
		// Arrange
		using MetricCollector collector = new MetricCollector();
		using Meter meter = new Meter(LatiprimereTelemetry.Name);
		string name = "test.duration." + Guid.NewGuid().ToString("N");
		Histogram<double> histogram = meter.CreateHistogram<double>(name, "s", "How long a test took.");

		// Act
		histogram.Record(0.5);
		histogram.Record(1.5);
		histogram.Record(1);

		// Assert
		MetricSeries series = Assert.Single(collector.Read().Series, candidate => candidate.Instrument.Name == name);
		MetricRow row = new MetricRow(series.Instrument, series);

		Assert.Equal(InstrumentKind.Histogram, series.Instrument.Kind);
		Assert.Equal(3, series.Count);
		Assert.Equal(1, series.Last);
		Assert.Equal(1, series.Average);
		Assert.Equal(1.5, series.Max);
		Assert.Equal($"{name} (s)", row.Title);
		Assert.Equal("no tags", row.TagsText);

		// Figures follow the user's culture, as the rest of the window does
		CultureInfo culture = CultureInfo.CurrentCulture;

		try
		{
			CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
			Assert.Equal("3 measured, latest 1 s, average 1 s, largest 1.5 s", row.ValuesText);
		}
		finally
		{
			CultureInfo.CurrentCulture = culture;
		}
	}

	[Fact]
	public void GivenMeasurementsWhenClearedThenForgetsThemButKeepsTheInstruments()
	{
		// Arrange
		using MetricCollector collector = new MetricCollector();
		using Meter meter = new Meter(LatiprimereTelemetry.Name);
		string name = "test.counter." + Guid.NewGuid().ToString("N");
		Counter<long> counter = meter.CreateCounter<long>(name);

		counter.Add(1);

		long before = collector.Version;

		// Act
		collector.Clear();

		// Assert
		MetricsSnapshot snapshot = collector.Read();

		Assert.NotEqual(before, collector.Version);
		Assert.DoesNotContain(snapshot.Series, candidate => candidate.Instrument.Name == name);
		Assert.Contains(snapshot.Instruments, candidate => candidate.Name == name);
	}

	[Fact]
	public void GivenAnotherMetersInstrumentWhenItMeasuresThenIgnoresIt()
	{
		// Arrange
		using MetricCollector collector = new MetricCollector();
		using Meter meter = new Meter("Not.Latiprimere");
		string name = "test.counter." + Guid.NewGuid().ToString("N");

		// Act
		meter.CreateCounter<long>(name).Add(1);

		// Assert
		Assert.DoesNotContain(collector.Read().Instruments, candidate => candidate.Name == name);
	}
}
