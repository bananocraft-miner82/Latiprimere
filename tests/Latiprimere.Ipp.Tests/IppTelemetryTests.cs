using System.Diagnostics;
using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using Latiprimere.Testing.Fakes;
using Xunit;

namespace Latiprimere.Ipp.Tests;

/// <summary>
/// What IPP printing adds to the catalog's span for a submission, and its busy retries counter (ADR 0065). The catalog
/// isn't used here, so each test starts a span of Latiprimere's name itself, as the catalog does.
/// </summary>
public sealed class IppTelemetryTests
{
	[Fact]
	public async Task GivenAPrinterBusyTwiceWhenAPdfIsSubmittedThenTheCatalogsSpanHasTwoRetriesAndTheFormatSent()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		FakeIppClient client = new FakeIppClient { BusyPrintJobCount = 2, PrintJobId = 7 };
		IppPrinter printer = IppTelemetryTests.CreateRetryingPrinter(client);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);
		Activity span = TelemetryRecorder.StartCatalogSpan("latiprimere.job.submit");

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(document), PrintOptions.Default, TestContext.Current.CancellationToken);
		span.Stop();

		// Assert
		Assert.Equal(2, span.Events.Count(spanEvent => spanEvent.Name == "latiprimere.ipp.busy_retry"));
		Assert.Equal("application/pdf", span.GetTagItem("latiprimere.document.format_sent"));
		Assert.True(recorder.Measurements.Count(measurement => measurement.Instrument == "latiprimere.ipp.busy_retries") >= 2);
	}

	[Fact]
	public async Task GivenAPrinterThatTurnsTheJobAwayWhenAPdfIsSubmittedThenNoFormatIsSaidToBeSent()
	{
		// Arrange — busy, with no retries, so the job never reaches it; on Windows, the driver would print it instead
		using TelemetryRecorder recorder = new TelemetryRecorder();
		FakeIppClient client = new FakeIppClient { BusyPrintJobCount = 1, PrintJobId = 7 };
		IppPrinter printer = IppTelemetryTests.CreateRetryingPrinter(client, TimeSpan.Zero);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);
		Activity span = TelemetryRecorder.StartCatalogSpan("latiprimere.job.submit");

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(document), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<PrintException>(submit);
		span.Stop();
		Assert.Null(span.GetTagItem("latiprimere.document.format_sent"));
	}

	[Fact]
	public async Task GivenASpanOfTheApplicationsOwnWhenAPdfIsSubmittedThenItIsLeftAsItIs()
	{
		// Arrange — a span from another source, current while the job is sent
		using ActivitySource applicationSource = new ActivitySource("Example.Application");
		using ActivityListener listener = new ActivityListener
		{
			ShouldListenTo = source => source.Name == "Example.Application",
			Sample         = IppTelemetryTests.SampleEverything
		};

		ActivitySource.AddActivityListener(listener);
		FakeIppClient client = new FakeIppClient { BusyPrintJobCount = 1, PrintJobId = 7 };
		IppPrinter printer = IppTelemetryTests.CreateRetryingPrinter(client);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);
		using Activity span = applicationSource.StartActivity("print payslips")!;

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(document), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.Empty(span.Events);
		Assert.Empty(span.TagObjects);
	}

	/// <summary>
	/// Creates a printer that resends jobs turned away as busy, with millisecond waits between attempts.
	/// </summary>
	/// <param name="client">The fake IPP client.</param>
	/// <param name="busyRetryDuration">How long to keep resending, or <see langword="null"/> for a minute.</param>
	/// <returns>The printer.</returns>
	private static IppPrinter CreateRetryingPrinter(FakeIppClient client, TimeSpan? busyRetryDuration = null)
	{
		IppPrintContext context = new IppPrintContextBuilder()
			.WithClient(client)
			.WithBusyRetryDuration(busyRetryDuration ?? TimeSpan.FromMinutes(1))
			.Build();
		PrinterInfo info = new PrinterInfo { Id = "ipp:ipp://printer.local/ipp/print", Name = "Office" };

		return new IppPrinter(context, new Uri("ipp://localhost:631/printers/Office"), info);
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
}
