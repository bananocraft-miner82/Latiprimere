using System.Text;
using Latiprimere.Outbox.Tests.Fakes;
using Latiprimere.Testing.Fakes;
using Xunit;

namespace Latiprimere.Outbox.Tests;

public sealed class PrintOutboxTests : IAsyncDisposable
{
	private const string Office = "ipp:ipp://192.0.2.10/ipp/print";     // A printer by its address

	private readonly TemporaryFolder folder = new TemporaryFolder();
	private readonly ManualTimeProvider clock = new ManualTimeProvider(new DateTimeOffset(2026, 12, 24, 8, 30, 0, TimeSpan.Zero));
	private readonly ScriptedCatalog catalog = new ScriptedCatalog();
	private readonly List<PrintOutbox> outboxes = [];

	[Fact]
	public async Task GivenAPrinterThatIsOnWhenADocumentIsQueuedThenItIsSentAndItsStatusSaysSo()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(PrintOutboxTests.Office);
		PrintOutbox outbox = this.Create();
		await outbox.StartAsync(TestContext.Current.CancellationToken);

		// Act
		OutboxJob job = await outbox.EnqueueAsync(PrintOutboxTests.Office, PrintOutboxTests.Raw("invoice"), new PrintOptions { Copies = 2 }, TestContext.Current.CancellationToken);
		OutboxJobStatus sent = await PrintOutboxTests.WaitForAsync(job, OutboxJobState.Sent);

		// Assert
		Assert.Equal(PrintOutboxTests.Office, job.PrinterId);
		Assert.Equal(this.clock.GetUtcNow(), job.QueuedAt);
		Assert.Equal(job.Id, sent.JobId);
		Assert.Equal(PrintOutboxTests.Office, sent.PrinterId);
		Assert.Equal("job-1", sent.PrinterJobId);
		Assert.Equal(1, sent.Attempts);
		Assert.True(sent.IsFinished);
		Assert.Equal(2, Assert.Single(office.Submissions).Options.Copies);
	}

	[Fact]
	public async Task GivenSeveralDocumentsWhenQueuedThenTheyAreSentAsOneJob()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(PrintOutboxTests.Office);
		PrintOutbox outbox = this.Create();
		await outbox.StartAsync(TestContext.Current.CancellationToken);

		// Act
		OutboxJob job = await outbox.EnqueueAsync(PrintOutboxTests.Office, [PrintOutboxTests.Raw("cover"), PrintOutboxTests.Raw("invoice")], PrintOptions.Default, TestContext.Current.CancellationToken);
		await PrintOutboxTests.WaitForAsync(job, OutboxJobState.Sent);

		// Assert
		Assert.Equal(["cover", "invoice"], Assert.Single(office.Submissions).Documents);
	}

	[Fact]
	public async Task GivenAnOutboxNotYetStartedWhenAJobIsQueuedThenItIsKeptAndSentOnceStarted()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(PrintOutboxTests.Office);
		PrintOutbox outbox = this.Create();
		OutboxJob job = await outbox.EnqueueAsync(PrintOutboxTests.Office, PrintOutboxTests.Raw("early"), PrintOptions.Default, TestContext.Current.CancellationToken);
		OutboxJobStatus before = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Act
		await outbox.StartAsync(TestContext.Current.CancellationToken);
		await PrintOutboxTests.WaitForAsync(job, OutboxJobState.Sent);

		// Assert
		Assert.Equal(OutboxJobState.Waiting, before.State);
		Assert.Single(office.Submissions);
	}

	[Fact]
	public async Task GivenAJobWhenWatchedThenEachChangeIsGivenUntilItIsSent()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(PrintOutboxTests.Office);
		office.Failure = new PrinterUnreachableException("Off.");
		PrintOutbox outbox = this.Create();
		await outbox.StartAsync(TestContext.Current.CancellationToken);
		OutboxJob job = await outbox.EnqueueAsync(PrintOutboxTests.Office, PrintOutboxTests.Raw("page"), PrintOptions.Default, TestContext.Current.CancellationToken);
		await PrintOutboxTests.WaitForAsync(job, status => status.State == OutboxJobState.Waiting && status.Attempts == 1);
		await this.clock.WaitForTimersAsync(1);
		List<OutboxJobStatus> seen = [];

		// Act
		await foreach (OutboxJobStatus status in job.WatchStatusAsync(TestContext.Current.CancellationToken))
		{
			seen.Add(status);

			if (seen.Count == 1)
			{
				office.Failure = null;
				this.clock.Advance(TimeSpan.FromSeconds(30));
			}
		}

		// Assert
		Assert.Equal([OutboxJobState.Waiting, OutboxJobState.Sending, OutboxJobState.Sent], seen.Select(status => status.State));
		Assert.Equal("Off.", seen[0].Reason);
	}

	[Fact]
	public async Task GivenAFinishedJobWhenWatchedThenItsStatusIsGivenOnceAndTheWatchEnds()
	{
		// Arrange
		this.catalog.Add(PrintOutboxTests.Office);
		PrintOutbox outbox = this.Create();
		await outbox.StartAsync(TestContext.Current.CancellationToken);
		OutboxJob job = await outbox.EnqueueAsync(PrintOutboxTests.Office, PrintOutboxTests.Raw("page"), PrintOptions.Default, TestContext.Current.CancellationToken);
		await PrintOutboxTests.WaitForAsync(job, OutboxJobState.Sent);

		// Act
		List<OutboxJobStatus> seen = [];

		await foreach (OutboxJobStatus status in job.WatchStatusAsync(TestContext.Current.CancellationToken))
		{
			seen.Add(status);
		}

		// Assert
		Assert.Equal(OutboxJobState.Sent, Assert.Single(seen).State);
	}

	[Fact]
	public async Task GivenAWaitingJobWhenCanceledThenItIsntSent()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(PrintOutboxTests.Office);
		office.Failure = new PrinterUnreachableException("Off.");
		PrintOutbox outbox = this.Create();
		await outbox.StartAsync(TestContext.Current.CancellationToken);
		OutboxJob job = await outbox.EnqueueAsync(PrintOutboxTests.Office, PrintOutboxTests.Raw("page"), PrintOptions.Default, TestContext.Current.CancellationToken);
		await PrintOutboxTests.WaitForAsync(job, status => status.State == OutboxJobState.Waiting && status.Attempts == 1);

		// Act
		bool canceled = await job.CancelAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.True(canceled);
		Assert.Equal(OutboxJobState.Canceled, (await job.GetStatusAsync(TestContext.Current.CancellationToken)).State);
	}

	[Fact]
	public async Task GivenAJobWaitingForItsPrinterWhenRetriedNowThenItIsSentWithoutWaiting()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(PrintOutboxTests.Office);
		office.Failure = new PrinterUnreachableException("Off.");
		PrintOutbox outbox = this.Create();
		await outbox.StartAsync(TestContext.Current.CancellationToken);
		OutboxJob job = await outbox.EnqueueAsync(PrintOutboxTests.Office, PrintOutboxTests.Raw("page"), PrintOptions.Default, TestContext.Current.CancellationToken);
		await PrintOutboxTests.WaitForAsync(job, status => status.State == OutboxJobState.Waiting && status.Attempts == 1);
		await this.clock.WaitForTimersAsync(1);

		// Act
		office.Failure = null;
		await outbox.RetryNowAsync(PrintOutboxTests.Office, TestContext.Current.CancellationToken);

		// Assert
		await PrintOutboxTests.WaitForAsync(job, OutboxJobState.Sent);
	}

	[Fact]
	public async Task GivenJobsWhenListedAndLookedUpThenTheyAreThereInOrder()
	{
		// Arrange
		this.catalog.Add(PrintOutboxTests.Office);
		PrintOutbox outbox = this.Create();
		OutboxJob first = await outbox.EnqueueAsync(PrintOutboxTests.Office, PrintOutboxTests.Raw("1"), PrintOptions.Default, TestContext.Current.CancellationToken);
		OutboxJob second = await outbox.EnqueueAsync(PrintOutboxTests.Office, PrintOutboxTests.Raw("2"), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Act
		IReadOnlyList<OutboxJob> jobs = await outbox.GetJobsAsync(TestContext.Current.CancellationToken);
		OutboxJob? found = await outbox.GetJobAsync(second.Id, TestContext.Current.CancellationToken);
		OutboxJob? missing = await outbox.GetJobAsync("no-such-job", TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([first.Id, second.Id], jobs.Select(job => job.Id));
		Assert.Equal(second.Id, found?.Id);
		Assert.Null(missing);
	}

	[Fact]
	public async Task GivenJobsLeftInTheFolderWhenListedBeforeStartingThenTheyAreThereAndNothingIsSent()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(PrintOutboxTests.Office);
		PrintOutbox earlier = this.Create();
		OutboxJob first = await earlier.EnqueueAsync(PrintOutboxTests.Office, PrintOutboxTests.Raw("one"), PrintOptions.Default, TestContext.Current.CancellationToken);
		OutboxJob second = await earlier.EnqueueAsync(PrintOutboxTests.Office, PrintOutboxTests.Raw("two"), PrintOptions.Default, TestContext.Current.CancellationToken);
		await earlier.DisposeAsync();
		PrintOutbox outbox = this.Create();

		// Act
		IReadOnlyList<OutboxJob> jobs = await outbox.GetJobsAsync(TestContext.Current.CancellationToken);
		OutboxJob? found = await outbox.GetJobAsync(second.Id, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([first.Id, second.Id], jobs.Select(job => job.Id));
		Assert.NotNull(found);
		Assert.Equal(OutboxJobState.Waiting, (await found.GetStatusAsync(TestContext.Current.CancellationToken)).State);
		Assert.Empty(office.Submissions);
	}

	[Fact]
	public async Task GivenAnOutboxUsingTheFolderWhenAnotherListsOrLooksUpJobsThenItIsRefused()
	{
		// Arrange
		PrintOutbox first = this.Create();
		await first.StartAsync(TestContext.Current.CancellationToken);
		PrintOutbox second = this.Create();

		// Act
		Task listed = second.GetJobsAsync(TestContext.Current.CancellationToken);
		Task lookedUp = second.GetJobAsync("any", TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<IOException>(() => listed);
		await Assert.ThrowsAsync<IOException>(() => lookedUp);
	}

	[Fact]
	public async Task GivenAnOutboxNeverStartedWhenDisposedThenItsJobsAreCountedOutAgain()
	{
		// Arrange — the recorder hears every outbox in the process, so this test's jobs are told apart by their printer
		using TelemetryRecorder telemetry = new TelemetryRecorder();
		string printerId = "ipp:ipp://192.0.2.78/ipp/print";
		PrintOutbox earlier = this.Create();
		await earlier.EnqueueAsync(printerId, PrintOutboxTests.Raw("page"), PrintOptions.Default, TestContext.Current.CancellationToken);
		await earlier.DisposeAsync();
		PrintOutbox outbox = this.Create();

		// Act
		await outbox.GetJobsAsync(TestContext.Current.CancellationToken);
		await outbox.DisposeAsync();

		// Assert — counted in twice, once by each outbox, and out twice
		List<RecordedMeasurement> counted = telemetry.FindMeasurements("latiprimere.outbox.jobs", "latiprimere.printer.id", printerId).ToList();
		Assert.Equal(4, counted.Count);
		Assert.Equal(0, counted.Sum(measurement => measurement.Value));
	}

	[Fact]
	public async Task GivenAJobWithAReleasePinWhenQueuedThenItIsRefused()
	{
		// Arrange
		PrintOutbox outbox = this.Create();

		// Act
		Task queued = outbox.EnqueueAsync(PrintOutboxTests.Office, PrintOutboxTests.Raw("secret"), new PrintOptions { ReleasePin = "4321" }, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<NotSupportedException>(() => queued);
	}

	[Fact]
	public async Task GivenAnOutboxUsingTheFolderWhenAnotherStartsOnItThenItIsRefusedUntilTheFirstIsDisposed()
	{
		// Arrange
		PrintOutbox first = this.Create();
		await first.StartAsync(TestContext.Current.CancellationToken);
		PrintOutbox second = this.Create();

		// Act
		await Assert.ThrowsAsync<IOException>(() => second.StartAsync(TestContext.Current.CancellationToken));
		await first.DisposeAsync();
		PrintOutbox third = this.Create();
		await third.StartAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Empty(await third.GetJobsAsync(TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task GivenAStoppedOutboxWhenAJobIsQueuedThenItIsRefused()
	{
		// Arrange
		PrintOutbox outbox = this.Create();
		await outbox.StartAsync(TestContext.Current.CancellationToken);
		await outbox.StopAsync(TestContext.Current.CancellationToken);

		// Act
		Task queued = outbox.EnqueueAsync(PrintOutboxTests.Office, PrintOutboxTests.Raw("late"), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<InvalidOperationException>(() => queued);
	}

	[Theory]
	[InlineData("directory")]
	[InlineData("retry for zero")]
	[InlineData("retry for over a year")]
	[InlineData("keep finished for negative")]
	[InlineData("keep finished for over a year")]
	public void GivenOptionsOutOfRangeWhenTheOutboxIsMadeThenTheyAreRefused(string what)
	{
		// Arrange — the option provided by InlineData above
		PrintOutboxOptions options = new PrintOutboxOptions { Directory = this.folder.Path };

		switch (what)
		{
			case "directory":
				options.Directory = " ";
				break;
			case "retry for zero":
				options.RetryFor = TimeSpan.Zero;
				break;
			case "retry for over a year":
				options.RetryFor = PrintOutboxOptions.MaximumTime + TimeSpan.FromTicks(1);
				break;
			case "keep finished for negative":
				options.KeepFinishedFor = TimeSpan.FromSeconds(-1);
				break;
			default:
				options.KeepFinishedFor = PrintOutboxOptions.MaximumTime + TimeSpan.FromTicks(1);
				break;
		}

		// Act
		Action create = () => _ = new PrintOutbox(this.catalog, options, timeProvider: this.clock);

		// Assert
		Assert.ThrowsAny<ArgumentException>(create);
	}

	[Fact]
	public async Task GivenOptionsChangedAfterTheOutboxIsMadeWhenItRunsThenItUsesThoseItWasGiven()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(PrintOutboxTests.Office);
		office.Failure = new PrinterUnreachableException("Off.");
		PrintOutboxOptions options = new PrintOutboxOptions { Directory = this.folder.Path, RetryFor = TimeSpan.FromMinutes(1) };
		PrintOutbox outbox = this.Create(options);
		options.RetryFor = TimeSpan.FromDays(1);
		await outbox.StartAsync(TestContext.Current.CancellationToken);
		OutboxJob job = await outbox.EnqueueAsync(PrintOutboxTests.Office, PrintOutboxTests.Raw("page"), PrintOptions.Default, TestContext.Current.CancellationToken);
		await PrintOutboxTests.WaitForAsync(job, status => status.State == OutboxJobState.Waiting && status.Attempts == 1);
		await this.clock.WaitForTimersAsync(1);

		// Act
		this.clock.Advance(TimeSpan.FromSeconds(30));
		await PrintOutboxTests.WaitForAsync(job, status => status.State == OutboxJobState.Waiting && status.Attempts == 2);
		await this.clock.WaitForTimersAsync(1);
		this.clock.Advance(TimeSpan.FromSeconds(30));

		// Assert
		await PrintOutboxTests.WaitForAsync(job, OutboxJobState.Expired);
	}

	[Fact]
	public async Task GivenJobsWhenTheyAreSentRetriedAndFailThenTheOutboxMeasuresThem()
	{
		// Arrange — the recorder hears every outbox in the process, so this test's jobs are told apart by their printer
		using TelemetryRecorder telemetry = new TelemetryRecorder();
		string printerId = "ipp:ipp://192.0.2.77/ipp/print";
		ScriptedPrinter printer = this.catalog.Add(printerId);
		printer.Failure = new PrinterUnreachableException("Off.");
		PrintOutbox outbox = this.Create();
		await outbox.StartAsync(TestContext.Current.CancellationToken);
		OutboxJob job = await outbox.EnqueueAsync(printerId, PrintOutboxTests.Raw("page"), PrintOptions.Default, TestContext.Current.CancellationToken);
		await PrintOutboxTests.WaitForAsync(job, status => status.State == OutboxJobState.Waiting && status.Attempts == 1);
		await this.clock.WaitForTimersAsync(1);

		// Act
		printer.Failure = null;
		this.clock.Advance(TimeSpan.FromSeconds(30));
		await PrintOutboxTests.WaitForAsync(job, OutboxJobState.Sent);
		printer.Failure = new PrintException("Refused.");
		OutboxJob refused = await outbox.EnqueueAsync(printerId, PrintOutboxTests.Raw("page"), PrintOptions.Default, TestContext.Current.CancellationToken);
		await PrintOutboxTests.WaitForAsync(refused, OutboxJobState.Failed);

		// Assert
		List<RecordedMeasurement> attempts = telemetry.FindMeasurements("latiprimere.outbox.attempts", "latiprimere.printer.id", printerId).ToList();
		Assert.Equal(["retried", "sent", "failed"], attempts.Select(measurement => measurement.Tags["latiprimere.outbox.outcome"] as string));
		Assert.Equal(typeof(PrinterUnreachableException).FullName, attempts[0].Tags["error.type"]);
		Assert.Equal(typeof(PrintException).FullName, attempts[2].Tags["error.type"]);

		List<RecordedMeasurement> finished = telemetry.FindMeasurements("latiprimere.outbox.jobs.finished", "latiprimere.printer.id", printerId).ToList();
		Assert.Equal(["sent", "failed"], finished.Select(measurement => measurement.Tags["latiprimere.outbox.state"] as string));

		RecordedMeasurement waited = Assert.Single(telemetry.FindMeasurements("latiprimere.outbox.job.queue_duration", "latiprimere.printer.id", printerId));
		Assert.Equal(30, waited.Value);

		// Each job counted in as waiting and out again as it finished, so the outbox's jobs add up to none
		double inOutbox = telemetry.FindMeasurements("latiprimere.outbox.jobs", "latiprimere.printer.id", printerId).Sum(measurement => measurement.Value);
		Assert.Equal(0, inOutbox);

		Assert.Equal(3, telemetry.FindSpans("latiprimere.outbox.send", "latiprimere.printer.id", printerId).Count);
	}

	/// <inheritdoc/>
	public async ValueTask DisposeAsync()
	{
		foreach (PrintOutbox outbox in this.outboxes)
		{
			await outbox.StopAsync(new CancellationToken(canceled: true));
			await outbox.DisposeAsync();
		}

		this.folder.Dispose();
	}

	/// <summary>
	/// Makes a raw document of ASCII text.
	/// </summary>
	/// <param name="text">What it holds.</param>
	/// <returns>The document.</returns>
	private static PrintContent Raw(string text)
	{
		return PrintContent.FromRaw(new MemoryStream(Encoding.ASCII.GetBytes(text)));
	}

	/// <summary>
	/// Waits, in real time, until a job is in a state.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="state">The state.</param>
	/// <returns>Its status then.</returns>
	private static Task<OutboxJobStatus> WaitForAsync(OutboxJob job, OutboxJobState state)
	{
		return PrintOutboxTests.WaitForAsync(job, status => status.State == state);
	}

	/// <summary>
	/// Waits, in real time, until a job is as wanted.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="wanted">What it is to be.</param>
	/// <returns>Its status then.</returns>
	private static async Task<OutboxJobStatus> WaitForAsync(OutboxJob job, Func<OutboxJobStatus, bool> wanted)
	{
		DateTime giveUp = DateTime.UtcNow.AddSeconds(10);

		while (true)
		{
			OutboxJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

			if (wanted(status))
			{
				return status;
			}

			if (DateTime.UtcNow > giveUp)
			{
				throw new TimeoutException($"Job {job.Id} is {status.State}, after {status.Attempts} attempts.");
			}

			await Task.Delay(5, TestContext.Current.CancellationToken);
		}
	}

	/// <summary>
	/// Makes an outbox on the test's folder.
	/// </summary>
	/// <param name="options">Its options, or <see langword="null"/> for the test's folder and the defaults.</param>
	/// <returns>The outbox, stopped and disposed when the test ends.</returns>
	private PrintOutbox Create(PrintOutboxOptions? options = null)
	{
		PrintOutbox outbox = new PrintOutbox(this.catalog, options ?? new PrintOutboxOptions { Directory = this.folder.Path }, timeProvider: this.clock);
		this.outboxes.Add(outbox);

		return outbox;
	}
}
