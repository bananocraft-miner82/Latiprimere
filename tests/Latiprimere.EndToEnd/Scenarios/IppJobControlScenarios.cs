using Latiprimere.EndToEnd.Support;
using Latiprimere.FakeIppPrinter;
using Latiprimere.Testing.Fixtures;
using SharpIpp;
using SharpIpp.Models.Requests;
using SharpIpp.Models.Responses;
using SharpIpp.Protocol.Models;

namespace Latiprimere.EndToEnd.Scenarios;

/// <summary>
/// Holding, releasing, restarting and reordering direct IPP jobs, on the scripted printer (ADR 0077).
/// </summary>
public static class IppJobControlScenarios
{
	/// <summary>
	/// A job submitted held waits until it is released, then prints, and can be printed again.
	/// </summary>
	public static readonly Scenario HoldAndRelease = new Scenario
	{
		Id = "ipp.jobs.hold-release",
		Area = ScenarioArea.Lifecycle,
		Title = "A job submitted held waits Held, listed as held, until it's released; it then completes, a second release reports nothing to release, and restarting it prints it again; a printer that would hold a job it can't release is refused one, whether asked by Hold or by ipp:job-hold-until",
		Needs = TargetNeeds.None,
		RunAsync = IppJobControlScenarios.HoldAndReleaseAsync
	};

	/// <summary>
	/// A job's priority is sent with it, listed, and changed while it waits.
	/// </summary>
	public static readonly Scenario Priority = new Scenario
	{
		Id = "ipp.jobs.priority",
		Area = ScenarioArea.Lifecycle,
		Title = "A job's priority is sent with it and listed; changed while it waits, the listing shows the new one; a later job with a higher priority prints first; a printer that neither holds nor orders jobs refuses both before anything is sent, where a hold sent to it directly is ignored and the job printed",
		Needs = TargetNeeds.None,
		RunAsync = IppJobControlScenarios.PriorityAsync
	};

	/// <summary>
	/// Runs <see cref="HoldAndRelease"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task HoldAndReleaseAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context);
		IPrinter printer = await IppJobControlScenarios.GetPrinterAsync(context, fake);

		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(context.CancellationToken);
		context.CheckEqual("the printer says it holds jobs", true, capabilities.SupportsHoldingJobs);
		context.CheckEqual("and restarts them", true, capabilities.SupportsRestartingJobs);

		IPrintJob job = await IppJobControlScenarios.SubmitAsync(context, printer, new PrintOptions { Hold = true });
		PrintJobStatus held = await job.GetStatusAsync(context.CancellationToken);
		context.CheckEqual("the job waits Held", PrintJobState.Held, held.State);

		IReadOnlyList<PrintJobInfo> listed = await printer.GetJobsAsync(cancellationToken: context.CancellationToken);
		PrintJobInfo? entry = listed.FirstOrDefault(info => info.JobId == job.Id);
		context.CheckEqual("the listing shows it Held", PrintJobState.Held, entry?.Status.State);

		bool isReleased = await job.ReleaseAsync(context.CancellationToken);
		context.Check("releasing it is accepted", isReleased);
		PrintJobStatus finished = await JobFollower.WaitUntilFinishedAsync(context, job);
		context.CheckEqual("once released, it completes", PrintJobState.Completed, finished.State);

		bool isReleasedAgain = await job.ReleaseAsync(context.CancellationToken);
		context.Check("releasing it again reports nothing to release", !isReleasedAgain);

		bool isRestarted = await job.RestartAsync(context.CancellationToken);
		context.Check("restarting the finished job is accepted", isRestarted);
		PrintJobStatus again = await JobFollower.WaitUntilFinishedAsync(context, job);
		await FakePrinters.SaveRequestsAsync(context, fake);
		context.CheckEqual("and it completes again", PrintJobState.Completed, again.State);
#pragma warning disable CS0618 // Restart-Job is deprecated by RFC 8011, but CUPS supports it (ADR 0077)
		IppOperation restartJob = IppOperation.RestartJob;
#pragma warning restore CS0618
		context.Check("the requests went as Release-Job and Restart-Job", fake.GetRequests(IppOperation.ReleaseJob).Count > 0 && fake.GetRequests(restartJob).Count > 0);

		// A printer that holds a job sent with job-hold-until=indefinite but can't release it
		await using FakePrinter keeper = await FakePrinters.StartAsync(context);
		keeper.Behaviour.SupportsReleasingJobs = false;
		IPrinter keeperPrinter = await IppJobControlScenarios.GetPrinterAsync(context, keeper);

		PrinterCapabilities keeperCapabilities = await keeperPrinter.GetCapabilitiesAsync(context.CancellationToken);
		context.CheckEqual("a printer without Release-Job says it doesn't hold jobs", false, keeperCapabilities.SupportsHoldingJobs);

		foreach ((string how, PrintOptions options) in IppJobControlScenarios.HoldRequests())
		{
			using FileStream document = TestDocuments.Open(TestDocuments.ThreePages);
			Exception? refusal = await IppJobControlScenarios.CatchAsync(() => keeperPrinter.SubmitAsync(PrintContent.FromPdf(document), options, context.CancellationToken));
			context.Check($"it refuses a job held by {how}", refusal is NotSupportedException, refusal?.Message ?? "accepted");
		}

		context.Check("nothing was sent to it", keeper.GetRequests(IppOperation.PrintJob).Count == 0);

		// What the refusals stop: sent without Latiprimere's check, the job is held with no way to release it
		IppStatusCode status;
		JobState? state;

		using (FileStream document = TestDocuments.Open(TestDocuments.ThreePages))
		{
			(status, state) = await IppJobControlScenarios.SendHeldAsync(context, keeper.PrinterUri, document);
		}

		context.CheckEqual("sent a hold directly, it accepts it", IppStatusCode.SuccessfulOk, status);
		context.CheckEqual("and holds the job, which only cancelling would end", JobState.PendingHeld, state);
	}

	/// <summary>
	/// Gives the two ways of asking for a hold: <see cref="PrintOptions.Hold"/>, and the <c>ipp:job-hold-until</c>
	/// vendor option.
	/// </summary>
	/// <returns>Each way, named, with its options.</returns>
	private static IEnumerable<(string How, PrintOptions Options)> HoldRequests()
	{
		yield return ("Hold", new PrintOptions { Hold = true });
		yield return ("ipp:job-hold-until=indefinite", new PrintOptions { VendorOptions = new Dictionary<string, string> { ["ipp:job-hold-until"] = "indefinite" } });
	}

	/// <summary>
	/// Runs <see cref="Priority"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task PriorityAsync(ScenarioContext context)
	{
		// ippeveprinter lists one level, so it doesn't order jobs: this printer has CUPS's hundred
		FakePrinterProfile ordering = (await FakePrinterProfile.LoadIppeveprinterAsync(context.CancellationToken)).Set("job-priority-supported", Tag.Integer, 100);
		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions { Profile = ordering });
		fake.Behaviour.IsStopped = true;
		IPrinter printer = await IppJobControlScenarios.GetPrinterAsync(context, fake);

		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(context.CancellationToken);
		context.CheckEqual("the printer says it orders jobs by priority", true, capabilities.SupportsJobPriority);

		IPrintJob job = await IppJobControlScenarios.SubmitAsync(context, printer, new PrintOptions { Priority = 30 });
		PrintJobInfo? sent = await IppJobControlScenarios.FindAsync(context, printer, job);
		context.CheckEqual("the listing gives the priority it was sent with", 30, sent?.Priority);

		bool isSet = await job.SetPriorityAsync(90, context.CancellationToken);
		context.Check("changing it while the job waits is accepted", isSet);
		PrintJobInfo? changed = await IppJobControlScenarios.FindAsync(context, printer, job);
		context.CheckEqual("the listing gives the new priority", 90, changed?.Priority);
		await job.CancelAsync(context.CancellationToken);

		// Waiting jobs start highest priority first, so a later job at 100 prints before an earlier one at 50
		fake.Behaviour.ProcessingTime = TimeSpan.FromMinutes(1);
		IPrintJob earlier = await IppJobControlScenarios.SubmitAsync(context, printer, new PrintOptions { Priority = 50 });
		IPrintJob later = await IppJobControlScenarios.SubmitAsync(context, printer, new PrintOptions { Priority = 100 });
		fake.Behaviour.IsStopped = false;
		PrintJobStatus laterStatus = await later.GetStatusAsync(context.CancellationToken);
		PrintJobStatus earlierStatus = await earlier.GetStatusAsync(context.CancellationToken);
		context.CheckEqual("started again, the printer prints the later job at 100 first", PrintJobState.Processing, laterStatus.State);
		context.CheckEqual("while the earlier one at 50 waits its turn", PrintJobState.Pending, earlierStatus.State);
		await later.CancelAsync(context.CancellationToken);
		await earlier.CancelAsync(context.CancellationToken);
		await FakePrinters.SaveRequestsAsync(context, fake);

		// A printer with neither, as ippeveprinter is: no Hold-Job, Release-Job or job-hold-until-supported, and one
		// priority level
		FakePrinterProfile profile = await FakePrinterProfile.LoadIppeveprinterAsync(context.CancellationToken);
		await using FakePrinter plain = await FakePrinters.StartAsync(context, new FakePrinterOptions { Profile = profile });
		plain.Behaviour.SupportsJobControl = false;
		context.CheckEqual("its profile lists one priority level", "1", string.Join(",", profile.GetValues("job-priority-supported")));
		IPrinter plainPrinter = await IppJobControlScenarios.GetPrinterAsync(context, plain);

		PrinterCapabilities plainCapabilities = await plainPrinter.GetCapabilitiesAsync(context.CancellationToken);
		context.CheckEqual("a printer without them says it doesn't hold jobs", false, plainCapabilities.SupportsHoldingJobs);
		context.CheckEqual("nor order them", false, plainCapabilities.SupportsJobPriority);

		foreach ((string how, PrintOptions options) in IppJobControlScenarios.HoldRequests().Append(("Priority=30", new PrintOptions { Priority = 30 })))
		{
			using FileStream document = TestDocuments.Open(TestDocuments.ThreePages);
			Exception? refusal = await IppJobControlScenarios.CatchAsync(() => plainPrinter.SubmitAsync(PrintContent.FromPdf(document), options, context.CancellationToken));
			context.Check($"it refuses a job with {how}", refusal is NotSupportedException, refusal?.Message ?? "accepted");
		}

		context.Check("nothing was sent to it", plain.GetRequests(IppOperation.PrintJob).Count == 0);

		// What the refusals stop: sent without Latiprimere's check, the printer ignores the hold and prints the job
		IppStatusCode status;
		JobState? state;

		using (FileStream document = TestDocuments.Open(TestDocuments.ThreePages))
		{
			(status, state) = await IppJobControlScenarios.SendHeldAsync(context, plain.PrinterUri, document);
		}

		context.CheckEqual("sent a hold directly, it says it ignored it", IppStatusCode.SuccessfulOkIgnoredOrSubstitutedAttributes, status);
		context.Check("and the job isn't held", state is not null && state != JobState.PendingHeld, state?.ToString() ?? "no state");
	}

	/// <summary>
	/// Sends a job with <c>job-hold-until=indefinite</c> straight to a printer, without Latiprimere's checks, as a
	/// printer would get it if they were wrong.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <param name="printerUri">The printer's URI.</param>
	/// <param name="document">The PDF.</param>
	/// <returns>The printer's status code and the job's state.</returns>
	private static async Task<(IppStatusCode Status, JobState? State)> SendHeldAsync(ScenarioContext context, Uri printerUri, Stream document)
	{
		using HttpClient httpClient = new HttpClient();
		SharpIppClient client = new SharpIppClient(httpClient);

		PrintJobRequest request = new PrintJobRequest
		{
			Document = document,
			OperationAttributes = new PrintJobOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(printerUri),
				RequestingUserName = new StringWithLanguage("latiprimere-tests"),
				DocumentFormat     = new IppValue<SharpIpp.Protocol.Models.DocumentFormat>(new SharpIpp.Protocol.Models.DocumentFormat("application/pdf"))
			},
			JobTemplateAttributes = new JobTemplateAttributes { JobHoldUntil = new IppValue<JobHoldUntil>(JobHoldUntil.Indefinite) }
		};

		PrintJobResponse response = await client.PrintJobAsync(request, context.CancellationToken);

		return (response.StatusCode, response.JobAttributes?.JobState);
	}

	/// <summary>
	/// Runs a submission, catching what it throws.
	/// </summary>
	/// <param name="submit">The submission.</param>
	/// <returns>What it threw, or <see langword="null"/> if it was accepted.</returns>
	private static async Task<Exception?> CatchAsync(Func<Task<IPrintJob>> submit)
	{
		try
		{
			await submit();

			return null;
		}
		catch (Exception exception) when (exception is NotSupportedException or PrintException)
		{
			return exception;
		}
	}

	/// <summary>
	/// Finds a job among the printer's jobs.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <param name="printer">The printer.</param>
	/// <param name="job">The job.</param>
	/// <returns>Its listing, or <see langword="null"/> if it isn't listed.</returns>
	private static async Task<PrintJobInfo?> FindAsync(ScenarioContext context, IPrinter printer, IPrintJob job)
	{
		IReadOnlyList<PrintJobInfo> listed = await printer.GetJobsAsync(cancellationToken: context.CancellationToken);

		return listed.FirstOrDefault(info => info.JobId == job.Id);
	}

	/// <summary>
	/// Finds a fake printer through a catalog, which its jobs need, so it is kept until the scenario ends.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <param name="fake">The printer.</param>
	/// <returns>The printer.</returns>
	private static async Task<IPrinter> GetPrinterAsync(ScenarioContext context, FakePrinter fake)
	{
		CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);
		context.RegisterForDisposal(fixture);

		return await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);
	}

	/// <summary>
	/// Sends the three-page PDF.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <param name="printer">The printer.</param>
	/// <param name="options">How to print it.</param>
	/// <returns>The job.</returns>
	private static async Task<IPrintJob> SubmitAsync(ScenarioContext context, IPrinter printer, PrintOptions options)
	{
		using FileStream document = TestDocuments.Open(TestDocuments.ThreePages);
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), options, context.CancellationToken);
		context.Note($"Submitted job {job.Id}.");

		return job;
	}
}
