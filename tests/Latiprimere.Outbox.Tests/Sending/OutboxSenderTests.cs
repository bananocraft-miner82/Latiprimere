using System.Text;
using Latiprimere.Outbox.Sending;
using Latiprimere.Outbox.Storage;
using Latiprimere.Outbox.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Latiprimere.Outbox.Tests.Sending;

public sealed class OutboxSenderTests : IAsyncDisposable
{
	private const string Office = "ipp:ipp://192.0.2.10/ipp/print";     // A printer by its address
	private const string Labels = "appsocket:192.0.2.20";                // Another
	private const string Announced = "ipp:dnssd:Office Laser";           // A printer by the name it announces

	private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10); // How long, in real time, to wait for a change

	private readonly TemporaryFolder folder = new TemporaryFolder();
	private readonly ManualTimeProvider clock = new ManualTimeProvider(new DateTimeOffset(2026, 12, 24, 8, 30, 0, TimeSpan.Zero));
	private readonly ScriptedCatalog catalog = new ScriptedCatalog();
	private readonly List<OutboxSender> senders = [];
	private readonly List<OutboxStore> stores = [];

	[Fact]
	public async Task GivenAPrinterThatIsOnWhenAJobIsQueuedThenItIsSentAtOnceWithItsDocumentsAndOptions()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(OutboxSenderTests.Office);
		OutboxSender sender = await this.StartAsync();
		PrintOptions options = new PrintOptions { Copies = 2, JobName = "Invoice" };

		// Act
		OutboxJobRecord job = await sender.EnqueueAsync(OutboxSenderTests.Office, [OutboxSenderTests.Raw("cover"), OutboxSenderTests.Raw("invoice")], options, reference: null, TestContext.Current.CancellationToken);
		OutboxJobRecord sent = await OutboxSenderTests.WaitForAsync(sender, job.Id, OutboxRecordState.Sent);

		// Assert
		(IReadOnlyList<string> documents, PrintOptions sentOptions) = Assert.Single(office.Submissions);
		Assert.Equal(["cover", "invoice"], documents);
		Assert.Equal(2, sentOptions.Copies);
		Assert.Equal("Invoice", sentOptions.JobName);
		Assert.Equal("job-1", sent.PrinterJobId);
		Assert.Equal(1, sent.Attempts);
		Assert.Equal(this.clock.GetUtcNow(), sent.FinishedAt);
		Assert.Equal([OutboxStore.JobFileName], this.FilesOf(job.Id));
	}

	[Fact]
	public async Task GivenJobsQueuedBeforeAStartWhenStartedThenTheyAreSent()
	{
		// Arrange — queued by an outbox that stopped before sending them
		ScriptedPrinter office = this.catalog.Add(OutboxSenderTests.Office);
		string id;

		using (OutboxStore earlier = this.OpenStore())
		{
			id = (await earlier.AddAsync(OutboxSenderTests.Office, [OutboxSenderTests.Raw("queued")], PrintOptions.Default, reference: null, TestContext.Current.CancellationToken)).Id;
		}

		// Act
		OutboxSender sender = await this.StartAsync();
		await OutboxSenderTests.WaitForAsync(sender, id, OutboxRecordState.Sent);

		// Assert
		Assert.Equal("queued", Assert.Single(Assert.Single(office.Submissions).Documents));
	}

	[Fact]
	public async Task GivenAnUnreachablePrinterWhenItComesBackThenTheJobIsSentAtItsNextAttempt()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(OutboxSenderTests.Office);
		office.Failure = new PrinterUnreachableException("Off.");
		OutboxSender sender = await this.StartAsync();
		OutboxJobRecord job = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Office);
		OutboxJobRecord waiting = await OutboxSenderTests.WaitForAsync(sender, job.Id, record => record.State == OutboxRecordState.Waiting && record.Attempts == 1);
		await this.clock.WaitForTimersAsync(1);

		// Act
		office.Failure = null;
		this.clock.Advance(TimeSpan.FromSeconds(30));
		OutboxJobRecord sent = await OutboxSenderTests.WaitForAsync(sender, job.Id, OutboxRecordState.Sent);

		// Assert
		Assert.Equal(this.clock.GetUtcNow(), waiting.NextAttemptAt);
		Assert.Equal("Off.", waiting.Reason);
		Assert.Equal(2, sent.Attempts);
		Assert.Null(sent.Reason);
	}

	[Fact]
	public async Task GivenAPrinterThatStaysOffWhenTimePassesThenTheWaitsGrowToFiveMinutes()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(OutboxSenderTests.Office);
		office.Failure = new PrinterUnreachableException("Off.");
		OutboxSender sender = await this.StartAsync();
		OutboxJobRecord job = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Office);
		List<TimeSpan> waits = [];

		// Act
		for (int attempts = 1; attempts <= 7; attempts++)
		{
			OutboxJobRecord waiting = await OutboxSenderTests.WaitForAsync(sender, job.Id, record => record.State == OutboxRecordState.Waiting && record.Attempts == attempts);
			await this.clock.WaitForTimersAsync(1);
			TimeSpan wait = waiting.NextAttemptAt!.Value - this.clock.GetUtcNow();
			waits.Add(wait);
			this.clock.Advance(wait);
		}

		// Assert
		Assert.Equal([30, 60, 120, 240, 300, 300, 300], waits.Select(wait => wait.TotalSeconds));
		await office.WaitForSubmissionsAsync(8);
	}

	[Theory]
	[InlineData("busy", OutboxRetries.Busy)]
	[InlineData("not accepting jobs", OutboxRetries.NotAcceptingJobs)]
	public async Task GivenAPrinterThatIsBusyOrPausedWhenItTakesJobsAgainThenTheJobIsSent(string why, int code)
	{
		// Arrange — the IPP status provided by InlineData above, its description for the test's name
		_ = why;
		ScriptedPrinter office = this.catalog.Add(OutboxSenderTests.Office);
		office.Failure = new PrintException("Not now.") { NativeErrorCode = code };
		OutboxSender sender = await this.StartAsync();
		OutboxJobRecord job = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Office);
		await OutboxSenderTests.WaitForAsync(sender, job.Id, record => record.State == OutboxRecordState.Waiting && record.Attempts == 1);
		await this.clock.WaitForTimersAsync(1);

		// Act
		office.Failure = null;
		this.clock.Advance(TimeSpan.FromSeconds(30));

		// Assert
		await OutboxSenderTests.WaitForAsync(sender, job.Id, OutboxRecordState.Sent);
	}

	[Fact]
	public async Task GivenAPrinterRefusingTheJobWhenSentThenItFailsAtOnceAndItsDocumentsAreDeleted()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(OutboxSenderTests.Office);
		office.Failure = new PrintException("client-error-document-format-not-supported") { NativeErrorCode = 0x040A };
		OutboxSender sender = await this.StartAsync();

		// Act
		OutboxJobRecord job = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Office);
		OutboxJobRecord failed = await OutboxSenderTests.WaitForAsync(sender, job.Id, OutboxRecordState.Failed);

		// Assert
		Assert.Equal(1, failed.Attempts);
		Assert.Equal("client-error-document-format-not-supported", failed.Reason);
		Assert.Equal(this.clock.GetUtcNow(), failed.FinishedAt);
		Assert.Equal([OutboxStore.JobFileName], this.FilesOf(job.Id));
		Assert.Equal(0, this.clock.PendingTimers);
	}

	[Fact]
	public async Task GivenAPrinterWhoseOwnTimeoutCancelsTheUploadWhenSentThenTheJobFailsAsItMayHavePrinted()
	{
		// Arrange — cancelled by the print system, not by the outbox stopping
		ScriptedPrinter office = this.catalog.Add(OutboxSenderTests.Office);
		office.Failure = new TaskCanceledException("The request timed out.");
		OutboxSender sender = await this.StartAsync();

		// Act
		OutboxJobRecord job = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Office);
		OutboxJobRecord failed = await OutboxSenderTests.WaitForAsync(sender, job.Id, OutboxRecordState.Failed);

		// Assert
		Assert.Equal("The request timed out.", failed.Reason);
		Assert.Single(office.Submissions);
	}

	[Fact]
	public async Task GivenAPrinterIdThatIsntFoundWhenSentThenItFailsAtOnce()
	{
		// Arrange — no printer of that address in the catalog
		OutboxSender sender = await this.StartAsync();

		// Act
		OutboxJobRecord job = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Office);
		OutboxJobRecord failed = await OutboxSenderTests.WaitForAsync(sender, job.Id, OutboxRecordState.Failed);

		// Assert
		Assert.Equal(1, failed.Attempts);
		Assert.Equal(1, this.catalog.Lookups);
	}

	[Fact]
	public async Task GivenAnAnnouncedPrinterThatIsntFoundWhenItIsAnnouncedAgainThenTheJobIsSent()
	{
		// Arrange — not announced while it is off
		OutboxSender sender = await this.StartAsync();
		OutboxJobRecord job = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Announced);
		await OutboxSenderTests.WaitForAsync(sender, job.Id, record => record.State == OutboxRecordState.Waiting && record.Attempts == 1);
		await this.clock.WaitForTimersAsync(1);

		// Act
		ScriptedPrinter announced = this.catalog.Add(OutboxSenderTests.Announced);
		this.clock.Advance(TimeSpan.FromSeconds(30));
		await OutboxSenderTests.WaitForAsync(sender, job.Id, OutboxRecordState.Sent);

		// Assert
		Assert.Single(announced.Submissions);
	}

	[Fact]
	public async Task GivenAPrinterOffForLongerThanTheRetryTimeWhenItRunsOutThenTheJobExpiresAfterALastAttemptAtTheDeadline()
	{
		// Arrange — attempts at 0, 30 and 90 seconds, then at 2 minutes, the deadline, rather than at 3.5
		ScriptedPrinter office = this.catalog.Add(OutboxSenderTests.Office);
		office.Failure = new PrinterUnreachableException("Off.");
		OutboxSender sender = await this.StartAsync(new OutboxSenderSettings { RetryFor = TimeSpan.FromMinutes(2) });
		DateTimeOffset queued = this.clock.GetUtcNow();
		OutboxJobRecord job = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Office);

		// Act
		for (int attempts = 1; attempts <= 3; attempts++)
		{
			OutboxJobRecord waiting = await OutboxSenderTests.WaitForAsync(sender, job.Id, record => record.State == OutboxRecordState.Waiting && record.Attempts == attempts);
			await this.clock.WaitForTimersAsync(1);
			this.clock.Advance(waiting.NextAttemptAt!.Value - this.clock.GetUtcNow());
		}

		OutboxJobRecord expired = await OutboxSenderTests.WaitForAsync(sender, job.Id, OutboxRecordState.Expired);

		// Assert
		Assert.Equal(4, expired.Attempts);
		Assert.Equal(queued.AddMinutes(2), expired.LastAttemptAt);
		Assert.Equal(queued.AddMinutes(2), expired.FinishedAt);
		Assert.Equal("Off.", expired.Reason);
		Assert.Equal([OutboxStore.JobFileName], this.FilesOf(job.Id));
	}

	[Fact]
	public async Task GivenAJobWhoseRetryTimeRanOutWhileTheOutboxWasStoppedWhenStartedThenItExpiresWithoutAnAttempt()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(OutboxSenderTests.Office);
		string id;

		using (OutboxStore earlier = this.OpenStore())
		{
			id = (await earlier.AddAsync(OutboxSenderTests.Office, [OutboxSenderTests.Raw("late")], PrintOptions.Default, reference: null, TestContext.Current.CancellationToken)).Id;
		}

		this.clock.Advance(TimeSpan.FromHours(25));

		// Act
		OutboxSender sender = await this.StartAsync();
		OutboxJobRecord expired = await OutboxSenderTests.WaitForAsync(sender, id, OutboxRecordState.Expired);

		// Assert
		Assert.Equal(0, expired.Attempts);
		Assert.Empty(office.Submissions);
		Assert.Contains("1.00:00:00", expired.Reason, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenTwoJobsForAPrinterWhenTheFirstIsBeingSentThenTheSecondWaitsForItAndTheyGoInOrder()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(OutboxSenderTests.Office);
		office.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		OutboxSender sender = await this.StartAsync();
		OutboxJobRecord first = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Office, "first");
		OutboxJobRecord second = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Office, "second");
		await office.WaitForSubmissionsAsync(1);

		// Act
		int whileFirstIsSent = office.Submissions.Count;
		OutboxJobRecord? secondMeanwhile = sender.GetJob(second.Id);
		office.Gate.SetResult();
		await OutboxSenderTests.WaitForAsync(sender, second.Id, OutboxRecordState.Sent);

		// Assert
		Assert.Equal(1, whileFirstIsSent);
		Assert.Equal(OutboxRecordState.Waiting, secondMeanwhile?.State);
		Assert.Equal(OutboxRecordState.Sent, sender.GetJob(first.Id)?.State);
		Assert.Equal(["first", "second"], office.Submissions.Select(submission => Assert.Single(submission.Documents)));
	}

	[Fact]
	public async Task GivenAPrinterThatIsOffWhenAnotherPrintersJobIsQueuedThenThatOneIsSentAndTheOffPrintersLaterJobsWait()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(OutboxSenderTests.Office);
		ScriptedPrinter labels = this.catalog.Add(OutboxSenderTests.Labels);
		office.Failure = new PrinterUnreachableException("Off.");
		OutboxSender sender = await this.StartAsync();
		OutboxJobRecord first = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Office, "first");
		await OutboxSenderTests.WaitForAsync(sender, first.Id, record => record.Attempts == 1 && record.State == OutboxRecordState.Waiting);
		OutboxJobRecord second = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Office, "second");

		// Act
		OutboxJobRecord label = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Labels, "label");
		await OutboxSenderTests.WaitForAsync(sender, label.Id, OutboxRecordState.Sent);
		await this.clock.WaitForTimersAsync(1);

		// Assert
		Assert.Single(labels.Submissions);
		Assert.Single(office.Submissions);
		Assert.Equal(0, sender.GetJob(second.Id)?.Attempts);
	}

	[Fact]
	public async Task GivenAJobWaitingForItsNextAttemptWhenRetriedNowThenItIsSentWithoutWaiting()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(OutboxSenderTests.Office);
		office.Failure = new PrinterUnreachableException("Off.");
		OutboxSender sender = await this.StartAsync();
		OutboxJobRecord job = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Office);
		await OutboxSenderTests.WaitForAsync(sender, job.Id, record => record.State == OutboxRecordState.Waiting && record.Attempts == 1);
		await this.clock.WaitForTimersAsync(1);
		DateTimeOffset before = this.clock.GetUtcNow();

		// Act
		office.Failure = null;
		await sender.RetryNowAsync(OutboxSenderTests.Office, TestContext.Current.CancellationToken);
		OutboxJobRecord sent = await OutboxSenderTests.WaitForAsync(sender, job.Id, OutboxRecordState.Sent);

		// Assert
		Assert.Equal(before, sent.FinishedAt);
		Assert.Equal(2, sent.Attempts);
	}

	[Fact]
	public async Task GivenAJobThatWasBeingSentWhenTheOutboxStoppedWhenStartedAgainThenItIsUnknownAndNotSent()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(OutboxSenderTests.Office);
		string id = await this.AddInterruptedJobAsync();

		// Act
		OutboxSender sender = await this.StartAsync();
		OutboxJobRecord unknown = await OutboxSenderTests.WaitForAsync(sender, id, OutboxRecordState.Unknown);

		// Assert
		Assert.Empty(office.Submissions);
		Assert.Equal(1, unknown.Attempts);
		Assert.NotNull(unknown.Reason);
		Assert.Contains("document-0", this.FilesOf(id));
		Assert.Equal(OutboxRecordState.Unknown, Assert.Single(this.ReadJobFiles()).State);
	}

	[Fact]
	public async Task GivenAJobThatWasBeingSentWhenStartedAgainWithResendUnknownThenItIsSentAgain()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(OutboxSenderTests.Office);
		string id = await this.AddInterruptedJobAsync();

		// Act
		OutboxSender sender = await this.StartAsync(new OutboxSenderSettings { ResendUnknown = true });
		OutboxJobRecord sent = await OutboxSenderTests.WaitForAsync(sender, id, OutboxRecordState.Sent);

		// Assert
		Assert.Single(office.Submissions);
		Assert.Equal(2, sent.Attempts);
	}

	[Fact]
	public async Task GivenAWaitingJobWhenCancelledThenItIsntSentAndItsDocumentsAreDeleted()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(OutboxSenderTests.Office);
		office.Failure = new PrinterUnreachableException("Off.");
		OutboxSender sender = await this.StartAsync();
		OutboxJobRecord job = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Office);
		await OutboxSenderTests.WaitForAsync(sender, job.Id, record => record.State == OutboxRecordState.Waiting && record.Attempts == 1);
		await this.clock.WaitForTimersAsync(1);

		// Act
		bool cancelled = await sender.CancelAsync(job.Id, TestContext.Current.CancellationToken);
		office.Failure = null;
		this.clock.Advance(TimeSpan.FromMinutes(10));

		// Assert
		Assert.True(cancelled);
		Assert.Equal(OutboxRecordState.Canceled, sender.GetJob(job.Id)?.State);
		Assert.Single(office.Submissions);
		Assert.Equal([OutboxStore.JobFileName], this.FilesOf(job.Id));
		Assert.False(await sender.CancelAsync(job.Id, TestContext.Current.CancellationToken), "a finished job isn't cancelled twice");
		Assert.False(await sender.CancelAsync("no-such-job", TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task GivenAJobBeingSentWhenCancelledThenItIsntAsItIsThePrintersNow()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(OutboxSenderTests.Office);
		office.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		OutboxSender sender = await this.StartAsync();
		OutboxJobRecord job = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Office);
		await office.WaitForSubmissionsAsync(1);

		// Act
		bool cancelled = await sender.CancelAsync(job.Id, TestContext.Current.CancellationToken);
		office.Gate.SetResult();

		// Assert
		Assert.False(cancelled);
		await OutboxSenderTests.WaitForAsync(sender, job.Id, OutboxRecordState.Sent);
	}

	[Fact]
	public async Task GivenAnUnknownJobWhenCancelledThenItsDocumentsAreDeleted()
	{
		// Arrange — the application decided not to send it again
		string id = await this.AddInterruptedJobAsync();
		OutboxSender sender = await this.StartAsync();

		// Act
		bool cancelled = await sender.CancelAsync(id, TestContext.Current.CancellationToken);

		// Assert
		Assert.True(cancelled);
		Assert.Equal([OutboxStore.JobFileName], this.FilesOf(id));
	}

	[Fact]
	public async Task GivenAJobBeingSentWhenStoppedThenItIsLetFinish()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(OutboxSenderTests.Office);
		office.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		OutboxSender sender = await this.StartAsync();
		OutboxJobRecord job = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Office);
		await office.WaitForSubmissionsAsync(1);

		// Act
		Task stopping = sender.StopAsync(TestContext.Current.CancellationToken);
		bool stoppedBeforeItFinished = stopping.IsCompleted;
		office.Gate.SetResult();
		await stopping;

		// Assert
		Assert.False(stoppedBeforeItFinished);
		Assert.Equal(OutboxRecordState.Sent, sender.GetJob(job.Id)?.State);
	}

	[Fact]
	public async Task GivenAJobBeingSentWhenStoppedWithoutWaitingThenItIsUnknownAndKeepsItsDocuments()
	{
		// Arrange
		ScriptedPrinter office = this.catalog.Add(OutboxSenderTests.Office);
		office.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		OutboxSender sender = await this.StartAsync();
		OutboxJobRecord job = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Office);
		await office.WaitForSubmissionsAsync(1);

		// Act
		await sender.StopAsync(new CancellationToken(canceled: true));

		// Assert
		OutboxJobRecord? stopped = sender.GetJob(job.Id);
		Assert.Equal(OutboxRecordState.Unknown, stopped?.State);
		Assert.Contains("document-0", this.FilesOf(job.Id));
		Assert.Equal(OutboxRecordState.Unknown, Assert.Single(this.ReadJobFiles()).State);
	}

	[Fact]
	public async Task GivenAPrinterBeingLookedUpWhenStoppedWithoutWaitingThenTheJobWaitsAsNothingWasSent()
	{
		// Arrange
		this.catalog.Add(OutboxSenderTests.Office);
		this.catalog.LookupGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		OutboxSender sender = await this.StartAsync();
		OutboxJobRecord job = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Office);
		await OutboxSenderTests.WaitForAsync(sender, job.Id, OutboxRecordState.Sending);

		// Act
		await sender.StopAsync(new CancellationToken(canceled: true));

		// Assert
		Assert.Equal(OutboxRecordState.Waiting, sender.GetJob(job.Id)?.State);
		Assert.Equal(OutboxRecordState.Waiting, Assert.Single(this.ReadJobFiles()).State);
	}

	[Fact]
	public async Task GivenAStoppedSenderWhenAJobIsQueuedThenItIsRefused()
	{
		// Arrange
		OutboxSender sender = await this.StartAsync();
		await sender.StopAsync(TestContext.Current.CancellationToken);

		// Act
		Task queued = OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Office);

		// Assert
		await Assert.ThrowsAsync<InvalidOperationException>(() => queued);
	}

	[Fact]
	public async Task GivenAStartedSenderWhenStartedAgainThenItIsRefused()
	{
		// Arrange
		OutboxSender sender = await this.StartAsync();

		// Act
		Task again = sender.StartAsync(TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<InvalidOperationException>(() => again);
	}

	[Fact]
	public async Task GivenJobsFinishedLongAgoWhenStartedThenTheirRecordsAreDeleted()
	{
		// Arrange
		string id;

		using (OutboxStore earlier = this.OpenStore())
		{
			OutboxJobRecord job = await earlier.AddAsync(OutboxSenderTests.Office, [OutboxSenderTests.Raw("old")], PrintOptions.Default, reference: null, TestContext.Current.CancellationToken);
			await earlier.SaveAsync(job with { State = OutboxRecordState.Sent, FinishedAt = this.clock.GetUtcNow() }, TestContext.Current.CancellationToken);
			id = job.Id;
		}

		this.clock.Advance(TimeSpan.FromDays(8));

		// Act
		OutboxSender sender = await this.StartAsync();

		// Assert
		Assert.Null(sender.GetJob(id));
		Assert.Empty(sender.GetJobs());
	}

	[Fact]
	public async Task GivenAJobWhenItChangesThenEachChangeIsReported()
	{
		// Arrange
		this.catalog.Add(OutboxSenderTests.Office);
		OutboxSender sender = await this.StartAsync();
		List<OutboxRecordState> states = [];
		sender.JobChanged += record =>
		{
			lock (states)
			{
				states.Add(record.State);
			}
		};

		// Act
		OutboxJobRecord job = await OutboxSenderTests.EnqueueAsync(sender, OutboxSenderTests.Office);
		await OutboxSenderTests.WaitForAsync(sender, job.Id, OutboxRecordState.Sent);
		await OutboxSenderTests.WaitUntilAsync(() =>
		{
			lock (states)
			{
				return states.Contains(OutboxRecordState.Sent);
			}
		});

		// Assert
		lock (states)
		{
			Assert.Equal([OutboxRecordState.Waiting, OutboxRecordState.Sending, OutboxRecordState.Sent], states);
		}
	}

	/// <inheritdoc/>
	public async ValueTask DisposeAsync()
	{
		foreach (OutboxSender sender in this.senders)
		{
			await sender.StopAsync(new CancellationToken(canceled: true));
		}

		foreach (OutboxStore store in this.stores)
		{
			store.Dispose();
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
	/// <param name="sender">The sender.</param>
	/// <param name="id">The job.</param>
	/// <param name="state">The state.</param>
	/// <returns>The job in that state.</returns>
	private static Task<OutboxJobRecord> WaitForAsync(OutboxSender sender, string id, OutboxRecordState state)
	{
		return OutboxSenderTests.WaitForAsync(sender, id, record => record.State == state);
	}

	/// <summary>
	/// Waits, in real time, until a job is as wanted.
	/// </summary>
	/// <param name="sender">The sender.</param>
	/// <param name="id">The job.</param>
	/// <param name="wanted">What it is to be.</param>
	/// <returns>The job as wanted.</returns>
	private static async Task<OutboxJobRecord> WaitForAsync(OutboxSender sender, string id, Func<OutboxJobRecord, bool> wanted)
	{
		OutboxJobRecord? record = null;

		await OutboxSenderTests.WaitUntilAsync(() =>
		{
			record = sender.GetJob(id);

			return record is not null && wanted(record);
		},
		() => $"job {id} is {record?.State.ToString() ?? "missing"}, after {record?.Attempts} attempts");

		return record!;
	}

	/// <summary>
	/// Waits, in real time, until something is true.
	/// </summary>
	/// <param name="condition">The thing.</param>
	/// <param name="describe">Says how things are, if it times out.</param>
	/// <returns>A task that completes once it is.</returns>
	private static async Task WaitUntilAsync(Func<bool> condition, Func<string>? describe = null)
	{
		DateTime giveUp = DateTime.UtcNow + OutboxSenderTests.Timeout;

		while (!condition())
		{
			if (DateTime.UtcNow > giveUp)
			{
				throw new TimeoutException(describe?.Invoke() ?? "It didn't happen.");
			}

			await Task.Delay(5);
		}
	}

	/// <summary>
	/// Opens the test's outbox folder.
	/// </summary>
	/// <returns>The store, disposed when the test ends.</returns>
	private OutboxStore OpenStore()
	{
		OutboxStore store = OutboxStore.Open(this.folder.Path, NullLogger.Instance, this.clock);
		this.stores.Add(store);

		return store;
	}

	/// <summary>
	/// Starts a sender on the test's outbox folder, with no jitter.
	/// </summary>
	/// <param name="settings">How it retries, or <see langword="null"/> for the defaults.</param>
	/// <returns>The sender, stopped when the test ends.</returns>
	private async Task<OutboxSender> StartAsync(OutboxSenderSettings? settings = null)
	{
		foreach (OutboxStore earlier in this.stores)
		{
			earlier.Dispose();
		}

		this.stores.Clear();

		OutboxSender sender = new OutboxSender(this.OpenStore(), this.catalog, settings ?? new OutboxSenderSettings(), NullLogger.Instance, this.clock, () => 1);
		this.senders.Add(sender);
		await sender.StartAsync(TestContext.Current.CancellationToken);

		return sender;
	}

	/// <summary>
	/// Queues a job of one raw document.
	/// </summary>
	/// <param name="sender">The sender.</param>
	/// <param name="printerId">The printer.</param>
	/// <param name="text">What it prints.</param>
	/// <returns>The job.</returns>
	private static Task<OutboxJobRecord> EnqueueAsync(OutboxSender sender, string printerId, string text = "page")
	{
		return sender.EnqueueAsync(printerId, [OutboxSenderTests.Raw(text)], PrintOptions.Default, reference: null, TestContext.Current.CancellationToken);
	}

	/// <summary>
	/// Adds a job as an outbox that stopped while sending it would have left it.
	/// </summary>
	/// <returns>The job's identifier.</returns>
	private async Task<string> AddInterruptedJobAsync()
	{
		using OutboxStore earlier = OutboxStore.Open(this.folder.Path, NullLogger.Instance, this.clock);
		OutboxJobRecord job = await earlier.AddAsync(OutboxSenderTests.Office, [OutboxSenderTests.Raw("interrupted")], PrintOptions.Default, reference: null, TestContext.Current.CancellationToken);
		await earlier.SaveAsync(job with { State = OutboxRecordState.Sending, Attempts = 1, LastAttemptAt = this.clock.GetUtcNow() }, TestContext.Current.CancellationToken);

		return job.Id;
	}

	/// <summary>
	/// Lists a job's files.
	/// </summary>
	/// <param name="id">The job.</param>
	/// <returns>Their names, in order.</returns>
	private List<string> FilesOf(string id)
	{
		return Directory.GetFiles(Path.Combine(this.folder.Path, OutboxStore.JobsFolderName, id)).Select(file => Path.GetFileName(file)).Order(StringComparer.Ordinal).ToList();
	}

	/// <summary>
	/// Reads the job files as they are on disk, without the store, which the sender holds.
	/// </summary>
	/// <returns>The jobs.</returns>
	private List<OutboxJobRecord> ReadJobFiles()
	{
		return Directory.GetDirectories(Path.Combine(this.folder.Path, OutboxStore.JobsFolderName))
			.Select(folder => Path.Combine(folder, OutboxStore.JobFileName))
			.Select(file => OutboxJobFile.Read(File.ReadAllBytes(file), file))
			.ToList();
	}
}
