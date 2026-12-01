using System.Diagnostics;
using Latiprimere.EndToEnd.Support;
using Latiprimere.FakeIppPrinter;
using Latiprimere.Testing.Fakes;
using Latiprimere.Testing.Fixtures;

namespace Latiprimere.EndToEnd.Scenarios;

/// <summary>
/// Latiprimere's traces and metrics, heard as OpenTelemetry would hear them (ADR 0065), with every package registered
/// together, as an application does.
/// </summary>
public static class TelemetryScenarios
{
	/// <summary>
	/// A job to a busy printer is traced with its retries, and the HTTP requests beneath it, and measured.
	/// </summary>
	public static readonly Scenario BusyJobTraced = new Scenario
	{
		Id = "telemetry.busy-job-traced",
		Area = ScenarioArea.Submission,
		Title = "A job to a printer that is busy twice has a submit span with two retry events, the format sent and the HTTP requests beneath it, and is measured: its duration, its busy retries, and its final state once read",
		Needs = TargetNeeds.None,
		RunAsync = TelemetryScenarios.BusyJobTracedAsync
	};

	/// <summary>
	/// Runs <see cref="BusyJobTraced"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task BusyJobTracedAsync(ScenarioContext context)
	{
		using TelemetryRecorder recorder = new TelemetryRecorder();
		using HttpSpanRecorder httpSpans = new HttpSpanRecorder();
		await using FakePrinter fake = await FakePrinters.StartAsync(context);
		fake.Behaviour.BusyPrintJobs = 2;
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);
		string printerId = FakePrinters.GetPrinterId(fake);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(printerId, context.CancellationToken);
		using FileStream document = TestDocuments.Open(TestDocuments.ThreePages);

		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), PrintOptions.Default, context.CancellationToken);
		PrintJobStatus status = await JobFollower.WaitUntilFinishedAsync(context, job);
		context.CheckEqual("the job completes", PrintJobState.Completed, status.State);

		// The span for the submission, with what IPP added to it
		Activity? span = recorder.FindSpans("latiprimere.job.submit", "latiprimere.printer.id", printerId).SingleOrDefault();
		context.Require("the submission has one span", span is not null);
		await context.SaveEvidenceAsync("submit-span.txt", TelemetryScenarios.Describe(span!), "The submission's span");
		context.CheckEqual("its print system", "IPP", span!.GetTagItem("latiprimere.print_system") as string);
		context.CheckEqual("its job ID", job.Id, span.GetTagItem("latiprimere.job.id") as string);
		context.CheckEqual("the format sent", "application/pdf", span.GetTagItem("latiprimere.document.format_sent") as string);
		context.CheckEqual("two busy retries", 2, span.Events.Count(spanEvent => spanEvent.Name == "latiprimere.ipp.busy_retry"));

		// HttpClient's own spans, beneath it
		int requestsBeneath = httpSpans.Spans.Count(httpSpan => httpSpan.ParentSpanId == span.SpanId);
		context.Check("the Print-Job requests are beneath it", requestsBeneath >= 3, $"{requestsBeneath} HTTP spans beneath it");

		// The metrics, for this print system
		context.CheckEqual("its duration is recorded once", 1, recorder.FindMeasurements("latiprimere.job.submit.duration", "latiprimere.print_system", "IPP").Count(measurement => !measurement.Tags.ContainsKey("error.type")));
		context.Check("its busy retries are counted", recorder.Measurements.Count(measurement => measurement.Instrument == "latiprimere.ipp.busy_retries") >= 2);
		context.Check("its final state is counted", recorder.FindMeasurements("latiprimere.job.finished", "latiprimere.print_system", "IPP").Any(measurement => measurement.Tags["latiprimere.job.state"] as string == "completed"));
	}

	/// <summary>
	/// Describes a span for the evidence: its name, status, tags and events.
	/// </summary>
	/// <param name="span">The span.</param>
	/// <returns>One line for each part.</returns>
	private static List<string> Describe(Activity span)
	{
		List<string> lines = [$"{span.OperationName} ({span.Status}, {span.Duration.TotalMilliseconds:0} ms)"];
		lines.AddRange(span.TagObjects.Select(tag => $"  {tag.Key} = {tag.Value}"));
		lines.AddRange(span.Events.Select(spanEvent => $"  event {spanEvent.Name}"));

		return lines;
	}
}
