using System.Diagnostics;
using Latiprimere.Demo.Diagnostics;
using Xunit;

namespace Latiprimere.Demo.Tests.Diagnostics;

// Spans are started here under Latiprimere's name, as its catalog starts them. Other tests may emit at the same time,
// so each looks for its own printer
public sealed class SpanCollectorTests
{
	private static readonly ActivitySource Latiprimere = new ActivitySource(LatiprimereTelemetry.Name); // As the catalog's
	private static readonly ActivitySource Other = new ActivitySource("Not.Latiprimere");               // An application's own

	[Fact]
	public void GivenASpanThatSucceededWhenItEndsThenKeepsItWithItsTagsAndEvents()
	{
		// Arrange
		using SpanCollector collector = new SpanCollector();
		string printerId = "ipp:" + Guid.NewGuid().ToString("N");

		// Act
		using (Activity? span = SpanCollectorTests.Latiprimere.StartActivity("latiprimere.job.submit"))
		{
			span?.SetTag("latiprimere.print_system", "IPP");
			span?.SetTag("latiprimere.printer.id", printerId);
			span?.SetTag("latiprimere.job.id", "42");
			span?.AddEvent(new ActivityEvent("latiprimere.ipp.busy_retry", tags: new ActivityTagsCollection { { "latiprimere.ipp.retry_delay", 2.5 } }));
		}

		// Assert
		SpanRecord record = Assert.Single(SpanCollectorTests.Find(collector, printerId));

		Assert.Equal("latiprimere.job.submit", record.Name);
		Assert.Equal(SpanOutcome.Succeeded, record.Outcome);
		Assert.Equal("IPP", record.PrintSystem);
		Assert.Contains(new TelemetryTag("latiprimere.job.id", "42"), record.Tags);
		SpanEventRecord retry = Assert.Single(record.Events);
		Assert.Equal("latiprimere.ipp.busy_retry", retry.Name);
		Assert.Equal([new TelemetryTag("latiprimere.ipp.retry_delay", "2.5")], retry.Tags);
		Assert.True(record.Contains("42"));
		Assert.Contains("latiprimere.job.id=42", record.ToText(), StringComparison.Ordinal);
	}

	[Fact]
	public void GivenASpanThatFailedWhenItEndsThenSaysSoWithTheKindOfFailure()
	{
		// Arrange
		using SpanCollector collector = new SpanCollector();
		string printerId = "ipp:" + Guid.NewGuid().ToString("N");

		// Act
		using (Activity? span = SpanCollectorTests.Latiprimere.StartActivity("latiprimere.catalog.get_printer"))
		{
			span?.SetTag("latiprimere.printer.id", printerId);
			span?.SetStatus(ActivityStatusCode.Error);
			span?.SetTag("error.type", typeof(PrinterNotFoundException).FullName);
			span?.AddEvent(new ActivityEvent("exception", tags: new ActivityTagsCollection { { "exception.type", typeof(PrinterNotFoundException).FullName } }));
		}

		// Assert
		SpanRecord record = Assert.Single(SpanCollectorTests.Find(collector, printerId));

		Assert.Equal(SpanOutcome.Failed, record.Outcome);
		Assert.True(record.IsFailed);
		Assert.Equal("exception", Assert.Single(record.Events).Name);
		Assert.True(record.Contains("PrinterNotFoundException"));
	}

	[Fact]
	public void GivenASpanTheCallerCancelledWhenItEndsThenSaysSoRatherThanFailed()
	{
		// Arrange
		using SpanCollector collector = new SpanCollector();
		string printerId = "ipp:" + Guid.NewGuid().ToString("N");

		// Act
		using (Activity? span = SpanCollectorTests.Latiprimere.StartActivity("latiprimere.printer.get_capabilities"))
		{
			span?.SetTag("latiprimere.printer.id", printerId);
			span?.SetTag("latiprimere.caller_canceled", true);
		}

		// Assert
		Assert.Equal(SpanOutcome.CanceledByCaller, Assert.Single(SpanCollectorTests.Find(collector, printerId)).Outcome);
	}

	[Fact]
	public void GivenAnotherSourcesSpanWhenItEndsThenIgnoresIt()
	{
		// Arrange
		using SpanCollector collector = new SpanCollector();
		string printerId = "ipp:" + Guid.NewGuid().ToString("N");

		// Act
		using (Activity? span = SpanCollectorTests.Other.StartActivity("application.work"))
		{
			span?.SetTag("latiprimere.printer.id", printerId);
		}

		// Assert
		Assert.Empty(SpanCollectorTests.Find(collector, printerId));
	}

	private static List<SpanRecord> Find(SpanCollector collector, string printerId)
	{
		return [.. collector.Spans.ReadAfter(0).Entries.Where(span => span.PrinterId == printerId)];
	}
}
