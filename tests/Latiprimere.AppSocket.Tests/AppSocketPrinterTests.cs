using System.Diagnostics;
using System.Text;
using Latiprimere.AppSocket.Tests.Fakes;
using Latiprimere.Testing.Fakes;
using Xunit;

namespace Latiprimere.AppSocket.Tests;

public sealed class AppSocketPrinterTests
{
	private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15); // The longest a test waits for the fake

	[Fact]
	public async Task GivenRawDataWhenSubmittedThenThePrinterReceivesTheSameBytesAndTheJobIsSent()
	{
		// Arrange — larger than one read, so it goes in several parts
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);
		byte[] data = TestPrintSystems.Pattern(300_000);

		// Act
		IPrintJob job = await printer.SubmitAsync(TestPrintSystems.Raw(data), new PrintOptions { JobName = "Label" }, TestContext.Current.CancellationToken);

		// Assert
		IReadOnlyList<FakeSocketConnection> connections = await fake.WaitForEndedConnectionsAsync(1, AppSocketPrinterTests.Wait);
		FakeSocketConnection connection = Assert.Single(connections);
		Assert.Equal(data, connection.Data);
		Assert.True(connection.SawEnd, "the sending side is shut down cleanly");
		Assert.False(connection.WasReset);

		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);
		Assert.Equal(PrintJobState.Completed, status.State);
		Assert.Contains("don't report whether a job printed", status.StateMessage, StringComparison.Ordinal);
		Assert.Equal(fake.PrinterId, job.PrinterId);
	}

	[Fact]
	public async Task GivenRawDocumentsWhenSubmittedTogetherThenOneConnectionCarriesThemOneAfterAnother()
	{
		// Arrange: one job of several documents (ADR 0087)
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);
		byte[] first = TestPrintSystems.Pattern(70_000);
		byte[] second = TestPrintSystems.Pattern(1_000);

		// Act
		IPrintJob job = await printer.SubmitAsync([TestPrintSystems.Raw(first), TestPrintSystems.Raw(second)], new PrintOptions { JobName = "Labels" }, TestContext.Current.CancellationToken);

		// Assert
		IReadOnlyList<FakeSocketConnection> connections = await fake.WaitForEndedConnectionsAsync(1, AppSocketPrinterTests.Wait);
		Assert.Equal([.. first, .. second], Assert.Single(connections).Data);
		Assert.Equal(fake.PrinterId, job.PrinterId);
	}

	[Fact]
	public async Task GivenAPdfAmongRawDocumentsWhenSubmittedThenRefusedWithoutConnecting()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);

		// Act
		Func<Task> submit = () => printer.SubmitAsync([TestPrintSystems.Raw([1]), PrintContent.FromPdf(new MemoryStream([2]))], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Empty(fake.Connections);
	}

	[Fact]
	public async Task GivenAnEmptyListWhenSubmittedThenRefusedWithoutConnecting()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);

		// Act
		Func<Task> submit = () => printer.SubmitAsync([], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(submit);
		Assert.Equal("documents", exception.ParamName);
	}

	[Fact]
	public async Task GivenNoDataWhenSubmittedThenTheConnectionIsOpenedAndClosedAndTheJobIsSent()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);

		// Act
		IPrintJob job = await printer.SubmitAsync(TestPrintSystems.Raw([]), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		IReadOnlyList<FakeSocketConnection> connections = await fake.WaitForEndedConnectionsAsync(1, AppSocketPrinterTests.Wait);
		Assert.Empty(connections[0].Data);
		Assert.Equal(PrintJobState.Completed, (await job.GetStatusAsync(TestContext.Current.CancellationToken)).State);
	}

	[Theory]
	[InlineData(DocumentFormat.Pdf)]
	[InlineData(DocumentFormat.Png)]
	[InlineData(DocumentFormat.Text)]
	public async Task GivenContentThatIsNotRawWhenSubmittedThenItIsRefusedWithoutConnecting(DocumentFormat format)
	{
		// Arrange — format isn't raw (provided by InlineData above)
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);

		PrintContent content = format switch
		{
			DocumentFormat.Pdf => PrintContent.FromPdf(new MemoryStream([0x25])),
			DocumentFormat.Png => PrintContent.FromPng(new MemoryStream([0x89])),
			_                  => PrintContent.FromText("Hello")
		};

		// Act
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(() => printer.SubmitAsync(content, PrintOptions.Default, TestContext.Current.CancellationToken));

		// Assert
		Assert.Contains(format.ToString(), exception.Message, StringComparison.Ordinal);
		Assert.Contains("PrintContent.FromRaw", exception.Message, StringComparison.Ordinal);
		Assert.Empty(fake.Connections);
	}

	[Fact]
	public async Task GivenTwoJobsSubmittedTogetherWhenSentThenEachHasItsOwnConnectionOneAfterTheOther()
	{
		// Arrange — large enough that, sent together, they'd mix
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);
		byte[] first = TestPrintSystems.Pattern(500_000, seed: 1);
		byte[] second = TestPrintSystems.Pattern(500_000, seed: 2);

		// Act
		await Task.WhenAll
		(
			printer.SubmitAsync(TestPrintSystems.Raw(first), PrintOptions.Default, TestContext.Current.CancellationToken),
			printer.SubmitAsync(TestPrintSystems.Raw(second), PrintOptions.Default, TestContext.Current.CancellationToken)
		);

		// Assert
		IReadOnlyList<FakeSocketConnection> connections = await fake.WaitForEndedConnectionsAsync(2, AppSocketPrinterTests.Wait);
		Assert.Equal(2, connections.Count);
		Assert.Contains(connections, connection => connection.Data.AsSpan().SequenceEqual(first));
		Assert.Contains(connections, connection => connection.Data.AsSpan().SequenceEqual(second));
	}

	[Fact]
	public async Task GivenAPrinterThatSendsStatusUnaskedWhenAJobIsSentThenTheStatusIsDroppedAndTheJobIsSent()
	{
		// Arrange — an ESC/POS printer's automatic status back
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start(new FakeSocketPrinterOptions { Greeting = [0x14, 0x00, 0x00, 0x0F] });
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);

		// Act
		IPrintJob job = await printer.SubmitAsync(TestPrintSystems.Raw([0x1B, 0x40]), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrintJobState.Completed, (await job.GetStatusAsync(TestContext.Current.CancellationToken)).State);
		IReadOnlyList<FakeSocketConnection> connections = await fake.WaitForEndedConnectionsAsync(1, AppSocketPrinterTests.Wait);
		Assert.Equal(new byte[] { 0x1B, 0x40 }, connections[0].Data);
	}

	[Fact]
	public async Task GivenAPrinterThatNeverClosesWhenAJobIsSentThenItEndsWellOnceTheCloseTimeoutRunsOut()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start(new FakeSocketPrinterOptions { Close = FakeSocketClose.Never });
		using IPrintSystem printSystem = TestPrintSystems.Create(options => options.CloseTimeout = TimeSpan.FromMilliseconds(500), fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);
		Stopwatch stopwatch = Stopwatch.StartNew();

		// Act
		IPrintJob job = await printer.SubmitAsync(TestPrintSystems.Raw("^XA^XZ"u8.ToArray()), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.True(stopwatch.Elapsed >= TimeSpan.FromMilliseconds(400), $"it waited {stopwatch.Elapsed} for the printer to close");
		Assert.Equal(PrintJobState.Completed, (await job.GetStatusAsync(TestContext.Current.CancellationToken)).State);
		IReadOnlyList<FakeSocketConnection> connections = await fake.WaitForEndedConnectionsAsync(1, AppSocketPrinterTests.Wait);
		Assert.Equal("^XA^XZ"u8.ToArray(), connections[0].Data);
	}

	[Fact]
	public async Task GivenAPrinterThatResetsTheConnectionAfterTheJobWhenSentThenTheJobFailsSayingTheEndMayBeLost()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start(new FakeSocketPrinterOptions { Close = FakeSocketClose.Reset });
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);

		// Act
		PrintException exception = await Assert.ThrowsAsync<PrintException>(() => printer.SubmitAsync(TestPrintSystems.Raw([1, 2, 3]), PrintOptions.Default, TestContext.Current.CancellationToken));

		// Assert
		Assert.Contains("reset the connection", exception.Message, StringComparison.Ordinal);
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync(new PrintJobQuery { IncludeFinished = true }, TestContext.Current.CancellationToken);
		Assert.Equal(PrintJobState.Aborted, Assert.Single(jobs).Status.State);
	}

	[Fact]
	public async Task GivenNothingListeningWhenAJobIsSentWithoutRetriesThenItFailsAsUnreachableSayingTheConnectionWasRefused()
	{
		// Arrange — a port held but never listened on, so nothing else can take it
		await using FakeSocketPrinter refusing = FakeSocketPrinter.StartRefusing();
		using IPrintSystem printSystem = TestPrintSystems.Create(options => options.AllowAnyPrinterAddress = true);
		IPrinter printer = (await printSystem.FindPrinterAsync(refusing.PrinterId, TestContext.Current.CancellationToken))!;

		// Act
		PrinterUnreachableException exception = await Assert.ThrowsAsync<PrinterUnreachableException>(() => printer.SubmitAsync(TestPrintSystems.Raw([1]), PrintOptions.Default, TestContext.Current.CancellationToken));

		// Assert
		Assert.Contains("refused the connection", exception.Message, StringComparison.Ordinal);
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync(new PrintJobQuery { IncludeFinished = true }, TestContext.Current.CancellationToken);
		Assert.Equal(PrintJobState.Aborted, Assert.Single(jobs).Status.State);
	}

	[Fact]
	public async Task GivenAPrinterThatRefusesThenAcceptsWhenAJobIsSentThenItIsTriedAgainAndArrivesOnce()
	{
		// Arrange — the printer refuses at first, as one busy with another computer does, holding its port throughout
		await using FakeSocketPrinter fake = FakeSocketPrinter.StartRefusing();
		RecordingLoggerFactory logs = new RecordingLoggerFactory();
		using IPrintSystem printSystem = TestPrintSystems.Create(options => options.BusyRetryDuration = TimeSpan.FromSeconds(30), logs, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);

		// Act — accepted only once a connection has been refused and the job is to be tried again, not after a fixed
		// time: on Windows a refusal takes about two seconds, and a connection still being tried when the printer
		// starts accepting is taken on its first try, without the retry this is about
		Task<IPrintJob> submission = printer.SubmitAsync(TestPrintSystems.Raw([7, 8, 9]), PrintOptions.Default, TestContext.Current.CancellationToken);
		await logs.Logger.WaitForEntryAsync("turned the connection away, so it is tried again", AppSocketPrinterTests.Wait, TestContext.Current.CancellationToken);
		Assert.False(submission.IsCompleted, "the job waits while the printer refuses");
		fake.AcceptFromNow();
		IPrintJob job = await submission.WaitAsync(AppSocketPrinterTests.Wait, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrintJobState.Completed, (await job.GetStatusAsync(TestContext.Current.CancellationToken)).State);
		IReadOnlyList<FakeSocketConnection> connections = await fake.WaitForEndedConnectionsAsync(1, AppSocketPrinterTests.Wait);
		Assert.Equal(new byte[] { 7, 8, 9 }, Assert.Single(connections).Data);
	}

	[Fact]
	public async Task GivenAPrinterThatStopsReadingWhenAJobIsSentThenItFailsOnceTheStallTimeoutRunsOut()
	{
		// Arrange — far more than the network's buffers hold
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start(new FakeSocketPrinterOptions { PauseReading = true, ReceiveBufferSize = 1024 });
		using IPrintSystem printSystem = TestPrintSystems.Create(options => options.UploadStallTimeout = TimeSpan.FromSeconds(1), fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);

		// Act
		PrintException exception = await Assert.ThrowsAsync<PrintException>(() => printer.SubmitAsync(PrintContent.FromRaw(new LongStream(1L << 32)), PrintOptions.Default, TestContext.Current.CancellationToken));

		// Assert
		Assert.Contains("took no more of the job", exception.Message, StringComparison.Ordinal);
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync(new PrintJobQuery { IncludeFinished = true }, TestContext.Current.CancellationToken);
		Assert.Equal(PrintJobState.Aborted, Assert.Single(jobs).Status.State);
	}

	[Fact]
	public async Task GivenAJobBeingSentWhenItsSubmissionIsCancelledThenTheConnectionIsResetAndTheJobCanceled()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start(new FakeSocketPrinterOptions { PauseReading = true, ReceiveBufferSize = 1024 });
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);
		using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

		// Act
		Task<IPrintJob> submission = printer.SubmitAsync(PrintContent.FromRaw(new LongStream(1L << 32)), PrintOptions.Default, cancellation.Token);
		await AppSocketPrinterTests.WaitForConnectionAsync(fake);
		await cancellation.CancelAsync();
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => submission);
		fake.IsReadingPaused = false;

		// Assert — the connection ends, though the printer has had a fraction of the job. Whether it sees a reset or a
		// close depends on the platform, so only its ending is checked
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync(new PrintJobQuery { IncludeFinished = true }, TestContext.Current.CancellationToken);
		PrintJobInfo job = Assert.Single(jobs);
		Assert.Equal(PrintJobState.Canceled, job.Status.State);
		Assert.Contains("may have printed part", job.Status.StateMessage, StringComparison.Ordinal);
		await fake.WaitForEndedConnectionsAsync(1, AppSocketPrinterTests.Wait);
	}

	[Fact]
	public async Task GivenAJobWaitingForTheConnectionWhenCanceledThenItIsNeverSent()
	{
		// Arrange — a first job holds the connection to a printer that has stopped reading
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start(new FakeSocketPrinterOptions { PauseReading = true, ReceiveBufferSize = 1024 });
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);

		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);

		using CancellationTokenSource firstCancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

		Task<IPrintJob> first = printer.SubmitAsync(PrintContent.FromRaw(new LongStream(1L << 32)), new PrintOptions { JobName = "First" }, firstCancellation.Token);
		await AppSocketPrinterTests.WaitForConnectionAsync(fake);

		Task<IPrintJob> second = printer.SubmitAsync(TestPrintSystems.Raw([1, 2, 3]), new PrintOptions { JobName = "Second" }, TestContext.Current.CancellationToken);
		await AppSocketPrinterTests.WaitForStateAsync(printer, PrintJobState.Pending);

		// Act
		IReadOnlyList<PrintJobInfo> queue = await printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken);
		IPrintJob waiting = (await printer.GetJobAsync(queue[1].JobId, TestContext.Current.CancellationToken))!;
		bool isCanceled = await waiting.CancelAsync(TestContext.Current.CancellationToken);
		OperationCanceledException exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => second);
		await firstCancellation.CancelAsync();
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);

		// Assert
		Assert.Equal(["First", "Second"], queue.Select(job => job.Name));
		Assert.Equal([PrintJobState.Processing, PrintJobState.Pending], queue.Select(job => job.Status.State));
		Assert.True(isCanceled);
		Assert.Contains(waiting.Id, exception.Message, StringComparison.Ordinal);
		PrintJobStatus status = await waiting.GetStatusAsync(TestContext.Current.CancellationToken);
		Assert.Equal(PrintJobState.Canceled, status.State);
		Assert.Contains("before it was sent", status.StateMessage, StringComparison.Ordinal);
		fake.IsReadingPaused = false;
		await fake.WaitForEndedConnectionsAsync(1, AppSocketPrinterTests.Wait);
		Assert.Single(fake.Connections);
	}

	[Fact]
	public async Task GivenASentJobWhenCanceledThenItCantBe()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);
		IPrintJob job = await printer.SubmitAsync(TestPrintSystems.Raw([1]), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Act
		bool isCanceled = await job.CancelAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.False(isCanceled);
		Assert.Equal(PrintJobState.Completed, (await job.GetStatusAsync(TestContext.Current.CancellationToken)).State);
	}

	[Fact]
	public async Task GivenSentJobsWhenListedThenFinishedOnesComeNewestFirstOnlyWhenAskedForAndWithinTheLimit()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);

		for (int index = 1; index <= 3; index++)
		{
			await printer.SubmitAsync(TestPrintSystems.Raw([(byte)index]), new PrintOptions { JobName = $"Job {index}" }, TestContext.Current.CancellationToken);
		}

		// Act
		IReadOnlyList<PrintJobInfo> unfinished = await printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken);
		IReadOnlyList<PrintJobInfo> all = await printer.GetJobsAsync(new PrintJobQuery { IncludeFinished = true }, TestContext.Current.CancellationToken);
		IReadOnlyList<PrintJobInfo> limited = await printer.GetJobsAsync(new PrintJobQuery { IncludeFinished = true, Limit = 2 }, TestContext.Current.CancellationToken);

		// Assert
		Assert.Empty(unfinished);
		Assert.Equal(["Job 3", "Job 2", "Job 1"], all.Select(job => job.Name));
		Assert.All(all, job => Assert.Equal(Environment.UserName, job.UserName));
		Assert.All(all, job => Assert.Equal(fake.PrinterId, job.PrinterId));
		Assert.All(all, job => Assert.NotNull(job.SubmittedAt));
		Assert.Equal(["Job 3", "Job 2"], limited.Select(job => job.Name));
		Assert.NotNull(await printer.GetJobAsync(all[2].JobId, TestContext.Current.CancellationToken));
		Assert.Null(await printer.GetJobAsync("999", TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task GivenMoreFinishedJobsThanAreRememberedWhenListedThenTheOldestAreForgotten()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);
		IPrintJob first = await printer.SubmitAsync(TestPrintSystems.Raw([0]), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Act
		for (int index = 0; index < AppSocketPrinter.MaxFinishedJobs; index++)
		{
			await printer.SubmitAsync(TestPrintSystems.Raw([1]), PrintOptions.Default, TestContext.Current.CancellationToken);
		}

		// Assert
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync(new PrintJobQuery { IncludeFinished = true, Limit = 1000 }, TestContext.Current.CancellationToken);
		Assert.Equal(AppSocketPrinter.MaxFinishedJobs, jobs.Count);
		Assert.Null(await printer.GetJobAsync(first.Id, TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task GivenAPrinterWhenItsCapabilitiesAndAppliedOptionsAreReadThenOnlyRawDataAndTheJobNameAreGiven()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([DocumentFormat.Raw], capabilities.DocumentFormats);
		Assert.Empty(capabilities.MediaSizes);
		Assert.Equal(PrintOptionKinds.JobName, printer.AppliedOptions);
		Assert.Empty(fake.Connections);
	}

	[Fact]
	public async Task GivenAPrinterThatAnswersWhenItsStatusIsReadThenItIsIdle()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);

		// Act
		PrinterStatus status = await printer.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrinterState.Idle, status.State);
		Assert.Equal(fake.PrinterId, status.PrinterId);
		IReadOnlyList<FakeSocketConnection> connections = await fake.WaitForEndedConnectionsAsync(1, AppSocketPrinterTests.Wait);
		Assert.Empty(connections[0].Data);
	}

	[Fact]
	public async Task GivenNothingListeningWhenTheStatusIsReadThenItIsUnknownSayingTheConnectionWasRefused()
	{
		// Arrange — a refusal may be a printer busy with another computer, so it isn't an error
		await using FakeSocketPrinter refusing = FakeSocketPrinter.StartRefusing();
		using IPrintSystem printSystem = TestPrintSystems.Create(options => options.AllowAnyPrinterAddress = true);
		IPrinter printer = (await printSystem.FindPrinterAsync(refusing.PrinterId, TestContext.Current.CancellationToken))!;

		// Act
		PrinterStatus status = await printer.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrinterState.Unknown, status.State);
		Assert.Contains("refused the connection", status.StateMessage, StringComparison.Ordinal);
		Assert.Contains("busy with another computer", status.StateMessage, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenAPrinterThatDoesntAnswerWhenTheStatusIsReadThenItThrowsPrinterUnreachableException()
	{
		// Arrange — 192.0.2.1 is kept for documentation, so nothing answers there
		using IPrintSystem printSystem = TestPrintSystems.Create(options =>
		{
			options.AllowAnyPrinterAddress = true;
			options.ConnectTimeout = TimeSpan.FromMilliseconds(200);
		});

		IPrinter printer = (await printSystem.FindPrinterAsync("socket://192.0.2.1:9100", TestContext.Current.CancellationToken))!;

		// Act and assert
		await Assert.ThrowsAsync<PrinterUnreachableException>(() => printer.GetStatusAsync(TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task GivenAJobRetryingABusyPrinterWhenTheStatusIsReadThenItIsProcessingWithoutConnecting()
	{
		// Arrange — the printer refuses throughout, so the job keeps retrying, holding the printer's connection turn
		await using FakeSocketPrinter refusing = FakeSocketPrinter.StartRefusing();

		using IPrintSystem printSystem = TestPrintSystems.Create(options =>
		{
			options.AllowAnyPrinterAddress = true;
			options.BusyRetryDuration = TimeSpan.FromMinutes(1);
		});

		IPrinter printer = (await printSystem.FindPrinterAsync(refusing.PrinterId, TestContext.Current.CancellationToken))!;
		using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
		Task<IPrintJob> submission = printer.SubmitAsync(TestPrintSystems.Raw([1, 2, 3]), PrintOptions.Default, cancellation.Token);
		await AppSocketPrinterTests.WaitForStateAsync(printer, PrintJobState.Processing);

		// Act — a check that connected would be refused, and so Unknown
		PrinterStatus status = await printer.GetStatusAsync(TestContext.Current.CancellationToken);
		await cancellation.CancelAsync();
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => submission);

		// Assert
		Assert.Equal(PrinterState.Processing, status.State);
	}

	[Fact]
	public async Task GivenStatusChecksOffWhenTheStatusIsReadThenItIsUnknownWithoutConnecting()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		using IPrintSystem printSystem = TestPrintSystems.Create(options => options.CheckConnectionForStatus = false, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);

		// Act
		PrinterStatus status = await printer.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrinterState.Unknown, status.State);
		Assert.Contains("CheckConnectionForStatus", status.StateMessage, StringComparison.Ordinal);
		Assert.Empty(fake.Connections);
	}

	[Fact]
	public async Task GivenAJobBeingSentWhenTheStatusIsReadThenItIsProcessingWithoutConnectingAgain()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start(new FakeSocketPrinterOptions { PauseReading = true, ReceiveBufferSize = 1024 });
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);
		using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
		Task<IPrintJob> submission = printer.SubmitAsync(PrintContent.FromRaw(new LongStream(1L << 32)), PrintOptions.Default, cancellation.Token);

		// A job is Processing from when it has its turn, before its connection opens, so wait for the connection too
		await AppSocketPrinterTests.WaitForStateAsync(printer, PrintJobState.Processing);
		await AppSocketPrinterTests.WaitForConnectionAsync(fake);

		// Act
		PrinterStatus status = await printer.GetStatusAsync(TestContext.Current.CancellationToken);
		await cancellation.CancelAsync();
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => submission);

		// Assert
		Assert.Equal(PrinterState.Processing, status.State);
		Assert.Single(fake.Connections);
	}

	[Fact]
	public async Task GivenAJobBeingSentWhenThePrintSystemIsDisposedThenTheSubmissionEndsWithObjectDisposedException()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start(new FakeSocketPrinterOptions { PauseReading = true, ReceiveBufferSize = 1024 });
		IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);
		Task<IPrintJob> submission = printer.SubmitAsync(PrintContent.FromRaw(new LongStream(1L << 32)), PrintOptions.Default, TestContext.Current.CancellationToken);
		await AppSocketPrinterTests.WaitForConnectionAsync(fake);

		// Act
		printSystem.Dispose();

		// Assert
		await Assert.ThrowsAsync<ObjectDisposedException>(() => submission);
	}

	[Fact]
	public async Task GivenTextFromTheBuildersWhenSentThenItArrivesAsTheBytesGiven()
	{
		// Arrange — UTF-8, as a ZPL label with ^CI28 is
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);
		byte[] label = Encoding.UTF8.GetBytes("^XA^CI28^FO40,40^A0N,40^FDCafé^FS^XZ");

		// Act
		await printer.SubmitAsync(TestPrintSystems.Raw(label), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		IReadOnlyList<FakeSocketConnection> connections = await fake.WaitForEndedConnectionsAsync(1, AppSocketPrinterTests.Wait);
		Assert.Equal(label, connections[0].Data);
	}

	/// <summary>
	/// Waits until the scripted printer has taken a connection.
	/// </summary>
	/// <param name="fake">The scripted printer.</param>
	/// <returns>A task that completes once it has.</returns>
	private static async Task WaitForConnectionAsync(FakeSocketPrinter fake)
	{
		Stopwatch stopwatch = Stopwatch.StartNew();

		while (fake.Connections.Count == 0)
		{
			if (stopwatch.Elapsed > AppSocketPrinterTests.Wait)
			{
				throw new TimeoutException("The printer took no connection.");
			}

			await Task.Delay(20, TestContext.Current.CancellationToken);
		}
	}

	/// <summary>
	/// Waits until one of the printer's unfinished jobs is in a state.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="state">The state.</param>
	/// <returns>A task that completes once one is.</returns>
	private static async Task WaitForStateAsync(IPrinter printer, PrintJobState state)
	{
		Stopwatch stopwatch = Stopwatch.StartNew();

		while (stopwatch.Elapsed < AppSocketPrinterTests.Wait)
		{
			IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken);

			if (jobs.Any(job => job.Status.State == state))
			{
				return;
			}

			await Task.Delay(20, TestContext.Current.CancellationToken);
		}

		throw new TimeoutException($"No job reached {state}.");
	}
}
