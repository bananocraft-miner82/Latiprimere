using Latiprimere.EndToEnd.Support;
using Latiprimere.FakeIppPrinter;
using Latiprimere.Outbox;
using Latiprimere.Testing.Fixtures;
using SharpIpp.Protocol.Models;

namespace Latiprimere.EndToEnd.Scenarios;

/// <summary>
/// The durable outbox, Latiprimere.Outbox, against the scripted IPP printer, so on every runner (ADR 0088).
/// </summary>
public static class OutboxScenarios
{
	/// <summary>
	/// A job for a printer that is off waits on disk, survives the outbox stopping, and is printed once the printer is
	/// back.
	/// </summary>
	public static readonly Scenario PrinterOffThenOn = new Scenario
	{
		Id = "outbox.printer-off-then-on",
		Area = ScenarioArea.Faults,
		Title = "A job queued in the outbox for a printer that is off waits on disk, is still there after the outbox stops and starts again, and is printed once, whole, when the printer is back",
		Needs = TargetNeeds.None,
		RunAsync = OutboxScenarios.PrinterOffThenOnAsync
	};

	private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30); // How long a change may take, in real time

	/// <summary>
	/// Runs <see cref="PrinterOffThenOn"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task PrinterOffThenOnAsync(ScenarioContext context)
	{
		// A printer that was there a moment ago, so its port is known to be free now: it is off
		Uri printerUri;

		await using (FakePrinter earlier = await FakePrinters.StartAsync(context))
		{
			printerUri = earlier.PrinterUri;
		}

		string printerId = TestPrinters.GetIppPrinterId(printerUri);
		string folder = Path.Combine(context.EvidenceDirectory, "outbox");
		byte[] pdf = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Data", TestDocuments.ThreePages), context.CancellationToken);
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(printerUri);
		string jobId;

		// Queued while it is off, then the outbox stops, as an application would at the end of the day
		await using (PrintOutbox outbox = new PrintOutbox(fixture.Catalog, new PrintOutboxOptions { Directory = folder }))
		{
			await outbox.StartAsync(context.CancellationToken);

			using (MemoryStream document = new MemoryStream(pdf))
			{
				OutboxJob queued = await outbox.EnqueueAsync(printerId, PrintContent.FromPdf(document), new PrintOptions { JobName = "Outbox scenario" }, context.CancellationToken);
				jobId = queued.Id;
			}

			OutboxJobStatus waiting = await OutboxScenarios.WaitForAsync(outbox, jobId, status => status.State == OutboxJobState.Waiting && status.Attempts >= 1, context);
			context.Note($"After attempt {waiting.Attempts}: {waiting.Reason}");
			context.Check("the job waits after its first attempt finds the printer off", waiting.State == OutboxJobState.Waiting, waiting.State.ToString());
			context.Check("it says why", !string.IsNullOrEmpty(waiting.Reason));

			// The wait, 24 to 30 seconds, starts once the attempt has failed, which the 10 s connect timeout bounds
			TimeSpan wait = (waiting.NextAttemptAt ?? DateTimeOffset.MinValue) - (waiting.LastAttemptAt ?? DateTimeOffset.MaxValue);
			context.Check("its next attempt is 24 to 30 seconds after the first failed", wait >= TimeSpan.FromSeconds(24) && wait <= TimeSpan.FromSeconds(40), $"{wait.TotalSeconds:0.0} s after it began");

			string jobFolder = Path.Combine(folder, "jobs", jobId);
			context.Check("the job and its document are on disk", File.Exists(Path.Combine(jobFolder, "job.json")) && File.Exists(Path.Combine(jobFolder, "document-0")));

			await outbox.StopAsync(context.CancellationToken);
		}

		// The printer comes back on the address it had
		await using FakePrinter printer = await FakePrinters.StartAsync(context, new FakePrinterOptions { Port = printerUri.Port });

		await using (PrintOutbox outbox = new PrintOutbox(fixture.Catalog, new PrintOutboxOptions { Directory = folder }))
		{
			await outbox.StartAsync(context.CancellationToken);
			OutboxJob? reloaded = await outbox.GetJobAsync(jobId, context.CancellationToken);
			context.Require("the job is still in the outbox after it started again", reloaded is not null);

			// The application knows the printer is back, so it needn't wait for the next attempt
			await outbox.RetryNowAsync(printerId, context.CancellationToken);
			OutboxJobStatus sent = await OutboxScenarios.WaitForAsync(outbox, jobId, status => status.IsFinished, context);
			await FakePrinters.SaveRequestsAsync(context, printer);

			context.RequireEqual("the job is sent", OutboxJobState.Sent, sent.State);
			context.Note($"Sent at attempt {sent.Attempts} as the printer's job {sent.PrinterJobId}");

			IReadOnlyList<RecordedRequest> printJobs = printer.GetRequests(IppOperation.PrintJob);
			context.CheckEqual("the printer gets it once", 1, printJobs.Count);
			context.Check("with the whole document", printJobs.Count == 1 && printJobs[0].Document.AsSpan().SequenceEqual(pdf));

			IPrinter found = await fixture.Catalog.GetPrinterAsync(printerId, context.CancellationToken);
			IPrintJob? printerJob = sent.PrinterJobId is string id ? await found.GetJobAsync(id, context.CancellationToken) : null;
			context.Check("its printer job ID reaches the printer's job", printerJob is not null, sent.PrinterJobId);

			string[] left = Directory.GetFiles(Path.Combine(folder, "jobs", jobId)).Select(Path.GetFileName).OfType<string>().ToArray();
			context.Check("its document is deleted once sent, and its record kept", left.SequenceEqual(["job.json"]), string.Join(", ", left));
		}
	}

	/// <summary>
	/// Waits until a job in the outbox is as wanted.
	/// </summary>
	/// <param name="outbox">The outbox.</param>
	/// <param name="jobId">The job.</param>
	/// <param name="wanted">What it is to be.</param>
	/// <param name="context">The scenario's context.</param>
	/// <returns>Its status then.</returns>
	private static async Task<OutboxJobStatus> WaitForAsync(PrintOutbox outbox, string jobId, Func<OutboxJobStatus, bool> wanted, ScenarioContext context)
	{
		OutboxJob? job = await outbox.GetJobAsync(jobId, context.CancellationToken);
		context.Require("the job is in the outbox", job is not null);

		using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken);
		limit.CancelAfter(OutboxScenarios.WaitLimit);
		OutboxJobStatus last = await job!.GetStatusAsync(context.CancellationToken);

		try
		{
			await foreach (OutboxJobStatus status in job.WatchStatusAsync(limit.Token))
			{
				last = status;

				if (wanted(status))
				{
					return status;
				}
			}
		}
		catch (OperationCanceledException) when (limit.IsCancellationRequested && !context.CancellationToken.IsCancellationRequested)
		{
			// Timed out: reported below
		}

		context.Require($"the job changes as expected within {OutboxScenarios.WaitLimit.TotalSeconds:0} s", wanted(last), $"{last.State} after {last.Attempts} attempts: {last.Reason}");

		return last;
	}
}
