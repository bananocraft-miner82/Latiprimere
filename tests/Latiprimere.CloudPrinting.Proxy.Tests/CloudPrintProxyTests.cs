using System.Collections.Concurrent;
using System.Globalization;
using Latiprimere.CloudPrinting.Proxy.Tests.Fakes;
using Latiprimere.CloudPrinting.Server.Tests.Fakes;
using Latiprimere.Outbox.Tests.Fakes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.CloudPrinting.Proxy.Tests;

/// <summary>
/// Tests for the office end against our own cloud end, over HTTP.
/// </summary>
public sealed class CloudPrintProxyTests : IDisposable
{
	private readonly TemporaryFolder cloud = new TemporaryFolder();   // The cloud end's folder
	private readonly ProxyTestOffice office = new ProxyTestOffice();  // The office

	[Fact]
	public async Task GivenAPrinterInAnOfficeWhenPrintedToFromTheCloudThenItPrintsAndTheCloudIsToldHowItWent()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		this.office.Printer.FirstState = PrintJobState.Processing;

		// Act
		IPrintJob job = await host.PrintAsync(options: new PrintOptions { JobName = "Order 7", Copies = 2, Duplex = DuplexMode.LongEdge }, cancellationToken: TestContext.Current.CancellationToken);
		await Eventually.StandsAsync(job, PrintJobState.Processing);
		await Eventually.TrueAsync(() => this.office.Printer.Jobs.Count == 1, "the printer to get the job");
		this.office.Printer.Jobs[0].State = PrintJobState.Completed;
		PrintJobStatus printed = await Eventually.StandsAsync(job, PrintJobState.Completed);

		// Assert
		(byte[] document, PrintOptions options) = Assert.Single(this.office.Printer.Printed);
		Assert.Equal(CloudTestHost.Pdf, document);
		Assert.Equal("Order 7", options.JobName);
		Assert.Equal(2, options.Copies);
		Assert.Equal(DuplexMode.LongEdge, options.Duplex);
		Assert.Equal(3, printed.ImpressionsCompleted);
		await Eventually.TrueAsync(() => proxy.GetPrinters()[0].UnfinishedJobs == 0, "no jobs to be left");
		Assert.DoesNotContain(this.office.Log.Entries, entry => entry.Message.Contains("Order 7", StringComparison.Ordinal) || entry.Message.Contains(host.AmsterdamSecret, StringComparison.Ordinal));
		await Eventually.TrueAsync(() => Directory.GetFiles(this.office.Folder, "*.collecting").Length == 0, "nothing to be left of the job");
	}

	[Fact]
	public async Task GivenJobsMadeWhileTheOfficeWasAwayWhenItConnectsThenTheyPrintInOrder()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);

		await using (CloudPrintProxy first = await this.office.StartAsync(host))
		{
			await Eventually.StandsAsync(first, SharedPrinterState.Connected);
		}

		List<IPrintJob> jobs = [];

		for (int number = 1; number <= 15; number++)
		{
			jobs.Add(await host.PrintAsync(options: new PrintOptions { JobName = $"Job {number}" }, cancellationToken: TestContext.Current.CancellationToken));
		}

		// Act
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);

		foreach (IPrintJob job in jobs)
		{
			await Eventually.StandsAsync(job, PrintJobState.Completed);
		}

		// Assert
		Assert.Equal(Enumerable.Range(1, 15).Select(number => $"Job {number}"), this.office.Printer.Printed.Select(printed => printed.Options.JobName));
	}

	[Fact]
	public async Task GivenAPrinterThatIsOffWhenPrintedThenItIsShownAsOfflineAndTheJobPrintsOnceItIsOn()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		this.office.Printer.Failure = new PrinterUnreachableException("10.1.2.3 doesn't answer.");

		// Act
		IPrinter shown = await host.Catalog.GetPrinterAsync("cloud:amsterdam/labels", TestContext.Current.CancellationToken);
		await Eventually.TrueAsync(async () => (await shown.GetStatusAsync()).State == PrinterState.Stopped, "the printer to be shown as stopped");
		PrinterStatus off = await shown.GetStatusAsync(TestContext.Current.CancellationToken);
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await Eventually.TrueAsync(async () => (await job.GetStatusAsync()).StateMessage?.Contains("Waiting in the office", StringComparison.Ordinal) == true, "the job to wait for the printer");
		this.office.Printer.Failure = null;
		await Eventually.TrueAsync(async () => (await shown.GetStatusAsync()).State == PrinterState.Idle, "the printer to be shown as idle");
		await Eventually.StandsAsync(job, PrintJobState.Completed);

		// Assert
		Assert.DoesNotContain("10.1.2.3", off.StateMessage ?? string.Empty, StringComparison.Ordinal);
		Assert.Single(this.office.Printer.Printed);
		Assert.Single(this.office.Log.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("doesn't answer, so its jobs wait", StringComparison.Ordinal));
		Assert.Single(this.office.Log.Entries, entry => entry.Level == LogLevel.Information && entry.Message.Contains("answers again", StringComparison.Ordinal));
	}

	[Theory]
	[InlineData(IppOperation.CreatePrinterSubscriptions, false, false)]
	[InlineData(IppOperation.UpdateOutputDeviceAttributes, true, false)]
	[InlineData(IppOperation.UpdateActiveJobs, true, false)]
	[InlineData(IppOperation.FetchJob, true, false)]
	[InlineData(IppOperation.FetchJob, true, true)]
	[InlineData(IppOperation.AcknowledgeJob, false, false)]
	[InlineData(IppOperation.AcknowledgeJob, false, true)]
	[InlineData(IppOperation.AcknowledgeJob, true, false)]
	[InlineData(IppOperation.AcknowledgeJob, true, true)]
	[InlineData(IppOperation.FetchDocument, false, false)]
	[InlineData(IppOperation.FetchDocument, false, true)]
	[InlineData(IppOperation.FetchDocument, true, false)]
	[InlineData(IppOperation.FetchDocument, true, true)]
	[InlineData(IppOperation.AcknowledgeDocument, false, false)]
	[InlineData(IppOperation.AcknowledgeDocument, false, true)]
	[InlineData(IppOperation.AcknowledgeDocument, true, false)]
	[InlineData(IppOperation.AcknowledgeDocument, true, true)]
	[InlineData(IppOperation.UpdateJobStatus, false, false)]
	[InlineData(IppOperation.UpdateJobStatus, false, true)]
	[InlineData(IppOperation.UpdateJobStatus, true, false)]
	[InlineData(IppOperation.UpdateJobStatus, true, true)]
	public async Task GivenTheConnectionBreaksAtAStepWhenItIsBackThenTheJobHasPrintedOnce(IppOperation step, bool isAnswerLost, bool isRestarted)
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		TaskCompletionSource broken = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		bool isDown = false;

		host.Intercept = async (operation, context, answer) =>
		{
			if (isDown || (operation == step && !broken.Task.IsCompleted))
			{
				isDown = isRestarted;

				if (isAnswerLost && !broken.Task.IsCompleted)
				{
					// It is done, but the office never hears of it
					context.Response.Body = Stream.Null;
					await answer();
				}

				broken.TrySetResult();
				context.Abort();

				return;
			}

			await answer();
		};

		CloudPrintProxy proxy = await this.office.StartAsync(host);

		// Act
		if (step is not (IppOperation.CreatePrinterSubscriptions or IppOperation.UpdateOutputDeviceAttributes or IppOperation.UpdateActiveJobs))
		{
			await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		}

		await Eventually.TrueAsync(async () => (await host.Catalog.GetPrintersAsync()).Count == 1, "the printer to be shared");
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await broken.Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

		if (isRestarted)
		{
			await proxy.DisposeAsync();
			isDown = false;
			proxy = await this.office.StartAsync(host);
		}

		await using CloudPrintProxy last = proxy;
		await Eventually.StandsAsync(job, PrintJobState.Completed);

		// Assert
		Assert.Single(this.office.Printer.Printed);
		await Eventually.TrueAsync(() => proxy.GetPrinters()[0].UnfinishedJobs == 0, "no jobs to be left");
	}

	[Fact]
	public async Task GivenAPrintingJobWhenTheApplicationCancelsItThenThePrinterIsAskedTo()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		this.office.Printer.FirstState = PrintJobState.Processing;
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await Eventually.TrueAsync(() => this.office.Printer.Jobs.Count == 1, "the printer to get the job");

		// Act
		await job.CancelAsync(TestContext.Current.CancellationToken);
		await Eventually.StandsAsync(job, PrintJobState.Canceled);

		// Assert
		Assert.Equal(PrintJobState.Canceled, this.office.Printer.Jobs[0].State);
	}

	[Fact]
	public async Task GivenAJobWaitingInTheOfficeWhenTheApplicationCancelsItThenItIsNeverPrinted()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		this.office.Printer.Failure = new PrinterUnreachableException("10.1.2.3 doesn't answer.");
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await Eventually.TrueAsync(async () => (await job.GetStatusAsync()).StateMessage is not null, "the job to wait for the printer");

		// Act
		await job.CancelAsync(TestContext.Current.CancellationToken);
		await Eventually.StandsAsync(job, PrintJobState.Canceled);
		this.office.Printer.Failure = null;
		IPrintJob next = await host.PrintAsync(options: new PrintOptions { JobName = "next" }, cancellationToken: TestContext.Current.CancellationToken);
		await Eventually.StandsAsync(next, PrintJobState.Completed);

		// Assert
		Assert.Equal("next", Assert.Single(this.office.Printer.Printed).Options.JobName);
	}

	[Fact]
	public async Task GivenAJobBeingCollectedWhenTheApplicationCancelsItThenCollectingStops()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		TaskCompletionSource asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		host.Intercept = async (operation, context, answer) =>
		{
			if (operation == IppOperation.FetchDocument && asked.TrySetResult())
			{
				// Never answered
				await Task.Delay(Timeout.Infinite, context.RequestAborted).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

				return;
			}

			await answer();
		};

		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await asked.Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

		// Act
		await job.CancelAsync(TestContext.Current.CancellationToken);
		await Eventually.StandsAsync(job, PrintJobState.Canceled);
		IPrintJob next = await host.PrintAsync(options: new PrintOptions { JobName = "next" }, cancellationToken: TestContext.Current.CancellationToken);
		await Eventually.StandsAsync(next, PrintJobState.Completed);

		// Assert
		Assert.Equal("next", Assert.Single(this.office.Printer.Printed).Options.JobName);
		await Eventually.TrueAsync(() => Directory.GetFiles(this.office.Folder, "*.collecting").Length == 0, "nothing to be left of the job");
	}

	[Fact]
	public async Task GivenAJobCancelledWhileTheOfficeIsAwayWhenItIsBackThenItIsntPrinted()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		IPrintJob job;

		await using (CloudPrintProxy first = await this.office.StartAsync(host))
		{
			await Eventually.StandsAsync(first, SharedPrinterState.Connected);
			this.office.Printer.Failure = new PrinterUnreachableException("10.1.2.3 doesn't answer.");
			job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
			await Eventually.TrueAsync(async () => (await job.GetStatusAsync()).StateMessage is not null, "the job to wait for the printer");
		}

		// Act
		await job.CancelAsync(TestContext.Current.CancellationToken);
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(job, PrintJobState.Canceled);
		this.office.Printer.Failure = null;
		await Eventually.TrueAsync(() => proxy.GetPrinters()[0].UnfinishedJobs == 0, "no jobs to be left");

		// Assert
		Assert.Empty(this.office.Printer.Printed);
	}

	[Fact]
	public async Task GivenAJobThePrinterForgotWhenTheOfficeRestartsThenItsEndIsUnknownAndItIsntPrintedAgain()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		this.office.Printer.FirstState = PrintJobState.Processing;
		IPrintJob job;

		await using (CloudPrintProxy first = await this.office.StartAsync(host))
		{
			await Eventually.StandsAsync(first, SharedPrinterState.Connected);
			job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
			await Eventually.TrueAsync(() => this.office.Printer.Jobs.Count == 1, "the printer to get the job");
			await Eventually.StandsAsync(job, PrintJobState.Processing);
		}

		// Act: the printer now fails to answer for longer than is waited
		this.office.Printer.Failure = new PrinterUnreachableException("10.1.2.3 doesn't answer.");
		await using CloudPrintProxy proxy = await this.office.StartAsync(host, timings: ProxyTestOffice.Timings with { JobSilence = TimeSpan.FromMilliseconds(200) });
		PrintJobStatus lost = await Eventually.StandsAsync(job, PrintJobState.Unknown);
		this.office.Printer.Failure = null;
		await Eventually.TrueAsync(() => proxy.GetPrinters()[0].UnfinishedJobs == 0, "no jobs to be left");

		// Assert
		Assert.True(lost.IsEndUnknown);
		Assert.Contains("isn't known", lost.StateMessage, StringComparison.Ordinal);
		Assert.Single(this.office.Printer.Printed);
	}

	[Fact]
	public async Task GivenTheCloudEndRestartsWhenItIsBackThenTheOfficeConnectsByItselfAndJobsGoOn()
	{
		// Arrange
		CloudTestHost first = await CloudTestHost.StartAsync(this.cloud);
		await using CloudPrintProxy proxy = await this.office.StartAsync(first);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		this.office.Printer.FirstState = PrintJobState.Processing;
		IPrintJob job = await first.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await Eventually.TrueAsync(() => this.office.Printer.Jobs.Count == 1, "the printer to get the job");

		// Act
		await first.DisposeAsync();
		SharedPrinter away = await Eventually.StandsAsync(proxy, SharedPrinterState.Unreachable);
		this.office.Printer.Jobs[0].State = PrintJobState.Completed;
		await using CloudTestHost second = await CloudTestHost.StartAsync(this.cloud, previous: first);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		IPrinter printer = await second.Catalog.GetPrinterAsync("cloud:amsterdam/labels", TestContext.Current.CancellationToken);
		IPrintJob? found = await printer.GetJobAsync(job.Id, TestContext.Current.CancellationToken);
		Assert.NotNull(found);
		await Eventually.StandsAsync(found, PrintJobState.Completed);

		// Assert
		Assert.NotNull(away.Message);
		Assert.Single(this.office.Printer.Printed);
	}

	[Fact]
	public async Task GivenAWrongSecretWhenStartedThenItSaysSoAndNotOften()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		ConcurrentBag<IppOperation> asked = [];

		host.Intercept = (operation, _, answer) =>
		{
			asked.Add(operation);

			return answer();
		};

		// Act
		await using CloudPrintProxy proxy = await this.office.StartAsync(host, options => options.Secret = "wrong", ProxyTestOffice.Timings with { ReconnectAtMost = TimeSpan.FromMinutes(2) });
		SharedPrinter refused = await Eventually.StandsAsync(proxy, SharedPrinterState.Refused);
		await Task.Delay(500, TestContext.Current.CancellationToken);

		// Assert
		Assert.Contains("refuses the office's sign-in", refused.Message, StringComparison.Ordinal);
		Assert.Single(asked);
		Assert.Single(this.office.Log.Entries, entry => entry.Message.Contains("isn't connected", StringComparison.Ordinal));
	}

	[Fact]
	public void GivenOptionsThatCantBeUsedWhenMadeThenEachSaysWhich()
	{
		// Arrange
		(string Option, Action<CloudPrintProxyOptions> Change)[] wrong =
		[
			(nameof(CloudPrintProxyOptions.Server), options => options.Server = null),
			(nameof(CloudPrintProxyOptions.Server), options => options.Server = new Uri("http://print.example.com/ipp/print")),
			(nameof(CloudPrintProxyOptions.Server), options => options.Server = new Uri("https://a:b@print.example.com/ipp/print")),
			(nameof(CloudPrintProxyOptions.OfficeId), options => options.OfficeId = "a:b"),
			(nameof(CloudPrintProxyOptions.OfficeId), options => options.OfficeId = " "),
			(nameof(CloudPrintProxyOptions.Secret), options => options.Secret = string.Empty),
			(nameof(CloudPrintProxyOptions.AccessTokenProvider), options => options.AccessTokenProvider = (_, _) => ValueTask.FromResult<string?>("token")),
			(nameof(CloudPrintProxyOptions.Printers), options => options.Printers.Clear()),
			(nameof(CloudPrintProxyOptions.Printers), options => options.Printers["../Labels"] = "ipp://10.1.2.3/"),
			(nameof(CloudPrintProxyOptions.Printers), options => options.Printers["labels"] = " "),
			(nameof(CloudPrintProxyOptions.Directory), options => options.Directory = string.Empty),
			(nameof(CloudPrintProxyOptions.RetryFor), options => options.RetryFor = TimeSpan.Zero),
			(nameof(CloudPrintProxyOptions.MaxDocumentBytes), options => options.MaxDocumentBytes = 0)
		];

		foreach ((string option, Action<CloudPrintProxyOptions> change) in wrong)
		{
			CloudPrintProxyOptions options = new CloudPrintProxyOptions { Server = new Uri("https://print.example.com/ipp/print"), OfficeId = "amsterdam", Secret = "secret", Directory = this.office.Folder };
			options.Printers["labels"] = ProxyTestOffice.PrinterId;
			change(options);

			// Act
			ArgumentException exception = Assert.ThrowsAny<ArgumentException>(() => new CloudPrintProxy(new OfficeCatalog(this.office.Printer), options));

			// Assert
			Assert.Equal($"options.{option}", exception.ParamName);
		}
	}

	[Fact]
	public async Task GivenAPrintingJobWhenItIsCancelledWhileThePrinterDoesntAnswerThenItIsCancelledOnceItDoes()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		this.office.Printer.FirstState = PrintJobState.Processing;
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await Eventually.TrueAsync(() => this.office.Printer.Jobs.Count == 1 && this.office.Printer.Jobs[0].TimesAsked > 0, "the office to follow the job");
		this.office.Printer.Failure = new PrinterUnreachableException("10.1.2.3 doesn't answer.");

		// Act
		await job.CancelAsync(TestContext.Current.CancellationToken);
		await Eventually.TrueAsync(() => this.office.Log.Entries.Any(entry => entry.Message.Contains("couldn't be cancelled at its printer", StringComparison.Ordinal)), "the printer to be asked in vain");
		this.office.Printer.Failure = null;
		await Eventually.StandsAsync(job, PrintJobState.Canceled);

		// Assert
		Assert.Equal(PrintJobState.Canceled, this.office.Printer.Jobs[0].State);
	}

	[Fact]
	public async Task GivenAJobTheCloudCantGiveWhenOthersWaitBehindItThenTheyPrint()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);

		await using (CloudPrintProxy first = await this.office.StartAsync(host))
		{
			await Eventually.StandsAsync(first, SharedPrinterState.Connected);
		}

		IPrintJob stuck = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		IPrintJob behind = await host.PrintAsync(options: new PrintOptions { JobName = "behind" }, cancellationToken: TestContext.Current.CancellationToken);
		bool isBroken = true;
		host.Intercept = (operation, context, next) => isBroken && operation == IppOperation.FetchJob ? CloudPrintProxyTests.FailForAsync(stuck.Id, context, next) : next();

		// Act
		await using CloudPrintProxy proxy = await this.office.StartAsync(host, timings: ProxyTestOffice.Timings with { SetAsideFor = TimeSpan.FromSeconds(1), CollectAnyway = TimeSpan.FromMilliseconds(100) });
		await Eventually.StandsAsync(behind, PrintJobState.Completed);
		int printed = this.office.Printer.Printed.Count;
		isBroken = false;
		await Eventually.StandsAsync(stuck, PrintJobState.Completed);

		// Assert
		Assert.Equal(1, printed);
		Assert.Equal(2, this.office.Printer.Printed.Count);
		Assert.Single(this.office.Log.Entries, entry => entry.Message.Contains("the jobs after it go first", StringComparison.Ordinal));
	}

	[Fact]
	public async Task GivenADocumentTheCloudCantGiveWhenTriedAgainAndAgainThenItsJobIsGivenUpAndTheNextPrints()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);

		await using (CloudPrintProxy first = await this.office.StartAsync(host))
		{
			await Eventually.StandsAsync(first, SharedPrinterState.Connected);
		}

		IPrintJob stuck = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		IPrintJob behind = await host.PrintAsync(options: new PrintOptions { JobName = "behind" }, cancellationToken: TestContext.Current.CancellationToken);
		host.Intercept = (operation, context, next) => operation == IppOperation.FetchDocument ? CloudPrintProxyTests.FailForAsync(stuck.Id, context, next) : next();

		// Act
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(behind, PrintJobState.Completed);
		PrintJobStatus given = await Eventually.StandsAsync(stuck, PrintJobState.Aborted);

		// Assert
		Assert.Contains("couldn't collect the job's document", given.StateMessage, StringComparison.Ordinal);
		Assert.Equal("behind", Assert.Single(this.office.Printer.Printed).Options.JobName);
	}

	[Fact]
	public async Task GivenAPrinterThatGetsAnotherAddressWhenItCantBeReadThenItIsLookedUpAgain()
	{
		// Arrange: what was looked up first keeps to the old address, where nothing answers any more
		OfficePrinter old = new OfficePrinter(ProxyTestOffice.PrinterId);
		this.office.Catalog.Find = _ => old;
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		IPrinter shared = await host.Catalog.GetPrinterAsync("cloud:amsterdam/labels", TestContext.Current.CancellationToken);
		await Eventually.TrueAsync(async () => (await shared.GetStatusAsync()).State == PrinterState.Idle, "the printer to be ready");
		int before = this.office.Catalog.Lookups;

		// Act
		this.office.Catalog.Find = null;
		old.Failure = new PrinterUnreachableException("10.1.2.3 doesn't answer.");
		await Eventually.TrueAsync(() => this.office.Log.Entries.Any(entry => entry.Message.Contains("answers again", StringComparison.Ordinal)), "the printer to be found at its new address");

		// Assert
		Assert.Equal(1, before);
		await Eventually.TrueAsync(async () => (await shared.GetStatusAsync()).State == PrinterState.Idle, "the printer to be ready again");
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.office.Dispose();
		this.cloud.Dispose();
	}

	private static async Task FailForAsync(string jobId, HttpContext context, Func<Task> next)
	{
		using MemoryStream request = new MemoryStream();
		await context.Request.Body.CopyToAsync(request, context.RequestAborted);
		context.Request.Body.Position = 0;
		byte[] asked = [.. "job-id"u8, 0, 4, 0, 0, 0, byte.Parse(jobId, CultureInfo.InvariantCulture)];

		if (request.ToArray().AsSpan().IndexOf(asked) < 0)
		{
			await next();

			return;
		}

		context.Response.StatusCode = StatusCodes.Status500InternalServerError;
	}
}
