using Latiprimere.Windows.Interop;
using Latiprimere.Windows.Spooler;
using Latiprimere.Windows.Tests.Fakes;
using Xunit;

namespace Latiprimere.Windows.Tests;

public sealed class WindowsPrintJobTests
{
	[Fact]
	public async Task GivenListedJobWhenGetStatusThenMapsSpoolerStatus()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetJob(5, new WindowsJobRecord { JobId = 5, Status = JobStatusFlags.Printing });
		WindowsPrintJob job = WindowsPrintJobTests.CreateJob(spool, 5);

		// Act
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("5", status.JobId);
		Assert.Equal(PrintJobState.Processing, status.State);
	}

	[Fact]
	public async Task GivenJobThatLeftQueueWhenGetStatusThenReportsCompleted()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool();
		WindowsPrintJob job = WindowsPrintJobTests.CreateJob(spool, 5);

		// Act
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrintJobState.Completed, status.State);
		Assert.True(status.IsTerminal);
	}

	[Theory]
	[InlineData(true)]  // JOB_STATUS_PRINTED
	[InlineData(false)] // JOB_STATUS_COMPLETE
	public async Task GivenAJobLastReadAsPrintedWhenItLeavesTheQueueThenItKeepsTheSidesCounted(bool isPrinted)
	{
		// Arrange — counted once it had printed, then removed, as the spooler does (ADR 0084)
		FakeWinSpool spool = new FakeWinSpool();
		JobStatusFlags printed = isPrinted ? JobStatusFlags.Printed : JobStatusFlags.Complete;
		spool.SetJob(5, new WindowsJobRecord { JobId = 5, Status = printed, TotalPages = 3, PagesPrinted = 3 });
		WindowsPrintJob job = WindowsPrintJobTests.CreateJob(spool, 5);
		PrintJobStatus finished = await job.GetStatusAsync(TestContext.Current.CancellationToken);
		spool.SetJob(5, null);

		// Act
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert — sheets and colour aren't reported by the spooler
		Assert.Equal(PrintJobState.Completed, finished.State);
		Assert.Equal(PrintJobState.Completed, status.State);
		Assert.Equal((3, 3), (status.ImpressionsCompleted, status.PagesCompleted));
		Assert.Null(status.SheetsCompleted);
		Assert.Null(status.ColorImpressionsCompleted);
	}

	[Fact]
	public async Task GivenAJobLastReadWhilePrintingWhenItLeavesTheQueueThenWhatItUsedIsntKnown()
	{
		// Arrange — two of six pages counted mid-print, then removed once printed: two would undercount the job
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetJob(5, new WindowsJobRecord { JobId = 5, Status = JobStatusFlags.Printing, TotalPages = 6, PagesPrinted = 2 });
		WindowsPrintJob job = WindowsPrintJobTests.CreateJob(spool, 5);
		PrintJobStatus printing = await job.GetStatusAsync(TestContext.Current.CancellationToken);
		spool.SetJob(5, null);

		// Act
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal((2, 2), (printing.ImpressionsCompleted, printing.PagesCompleted));
		Assert.Equal(PrintJobState.Completed, status.State);
		Assert.Null(status.ImpressionsCompleted);
		Assert.Null(status.PagesCompleted);
	}

	[Fact]
	public async Task GivenListedJobWhenCancelThenDeletesItAndLaterReportsCancelled()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetJob(5, new WindowsJobRecord { JobId = 5, Status = JobStatusFlags.Paused });
		WindowsPrintJob job = WindowsPrintJobTests.CreateJob(spool, 5);

		// Act
		bool isCancelled = await job.CancelAsync(TestContext.Current.CancellationToken);
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.True(isCancelled);
		Assert.Equal(new[] { 5 }, spool.DeletedJobIds);
		Assert.Equal(PrintJobState.Canceled, status.State);
	}

	[Fact]
	public async Task GivenJobThatLeftQueueWhenCancelThenReturnsFalseAndStillReportsCompleted()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool();
		WindowsPrintJob job = WindowsPrintJobTests.CreateJob(spool, 5);

		// Act
		bool isCancelled = await job.CancelAsync(TestContext.Current.CancellationToken);
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert — the job finished before the cancellation, so it isn't reported as cancelled
		Assert.False(isCancelled);
		Assert.Equal(PrintJobState.Completed, status.State);
	}

	[Fact]
	public async Task GivenTwoReadsAtOnceWhenTheOlderIsAnsweredLastThenTheCountsReadOnceItPrintedStay()
	{
		// Arrange — a watch's read is held back while the job prints; the application's, once it has printed, is
		// answered first; then the spooler removes the job (S-02 of the ADR 0084 audit)
		using ManualResetEventSlim olderAsked = new ManualResetEventSlim(false);
		using ManualResetEventSlim releaseOlder = new ManualResetEventSlim(false);
		int calls = 0;
		FakeWinSpool spool = new FakeWinSpool
		{
			JobAnswer = _ => Interlocked.Increment(ref calls) switch
			{
				1 => WindowsPrintJobTests.HeldBack(olderAsked, releaseOlder, new WindowsJobRecord { JobId = 7, Status = JobStatusFlags.Printing, TotalPages = 6, PagesPrinted = 2 }),
				2 => new WindowsJobRecord { JobId = 7, Status = JobStatusFlags.Printed, TotalPages = 6, PagesPrinted = 6 },
				_ => null,
			}
		};
		WindowsPrintJob job = WindowsPrintJobTests.CreateJob(spool, 7);
		Task<PrintJobStatus> older = job.GetStatusAsync(TestContext.Current.CancellationToken);
		olderAsked.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
		await job.GetStatusAsync(TestContext.Current.CancellationToken);
		releaseOlder.Set();
		await older;

		// Act
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrintJobState.Completed, status.State);
		Assert.Equal(6, status.ImpressionsCompleted);
		Assert.Equal(6, status.PagesCompleted);
	}

	[Fact]
	public async Task GivenAPrintedJobRestartedWhenItLeavesTheQueueBeforeItIsReadAgainThenWhatItUsedIsntKnown()
	{
		// Arrange — the first run's counts aren't the second's
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetJob(7, new WindowsJobRecord { JobId = 7, Status = JobStatusFlags.Printed | JobStatusFlags.Retained, TotalPages = 6, PagesPrinted = 6 });
		WindowsPrintJob job = WindowsPrintJobTests.CreateJob(spool, 7);
		await job.GetStatusAsync(TestContext.Current.CancellationToken);
		await job.RestartAsync(TestContext.Current.CancellationToken);
		spool.SetJob(7, null);

		// Act
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrintJobState.Completed, status.State);
		Assert.Null(status.ImpressionsCompleted);
		Assert.Null(status.PagesCompleted);
	}

	[Fact]
	public async Task GivenAReadAnsweredAfterTheJobIsRestartedWhenItLeavesTheQueueThenTheRunBeforesPagesArentKept()
	{
		// Arrange — a watch's read, asked before the restart, is answered after it with the first run's end
		using ManualResetEventSlim olderAsked = new ManualResetEventSlim(false);
		using ManualResetEventSlim releaseOlder = new ManualResetEventSlim(false);
		int calls = 0;
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetJob(7, new WindowsJobRecord { JobId = 7, Status = JobStatusFlags.Printed | JobStatusFlags.Retained, TotalPages = 6, PagesPrinted = 6 });

		spool.JobAnswer = _ => Interlocked.Increment(ref calls) switch
		{
			1 => WindowsPrintJobTests.HeldBack(olderAsked, releaseOlder, new WindowsJobRecord { JobId = 7, Status = JobStatusFlags.Printed, TotalPages = 6, PagesPrinted = 6 }),
			2 => new WindowsJobRecord { JobId = 7, Status = JobStatusFlags.Printing, TotalPages = 6, PagesPrinted = 1 },
			_ => null,
		};

		WindowsPrintJob job = WindowsPrintJobTests.CreateJob(spool, 7);
		Task<PrintJobStatus> older = job.GetStatusAsync(TestContext.Current.CancellationToken);
		olderAsked.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
		await job.RestartAsync(TestContext.Current.CancellationToken);
		releaseOlder.Set();
		await older;
		await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Act — removed while the second run prints
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(status.ImpressionsCompleted);
	}

	/// <summary>
	/// Answers a read only once the test lets it, as a spooler call slow to return.
	/// </summary>
	/// <param name="asked">Set as the read is asked.</param>
	/// <param name="release">Waited on before answering.</param>
	/// <param name="answer">The answer.</param>
	/// <returns><paramref name="answer"/>.</returns>
	private static WindowsJobRecord HeldBack(ManualResetEventSlim asked, ManualResetEventSlim release, WindowsJobRecord answer)
	{
		asked.Set();
		release.Wait(TimeSpan.FromSeconds(10));

		return answer;
	}

	/// <summary>
	/// Creates a job on the fake spooler's Office printer.
	/// </summary>
	/// <param name="spool">The fake spooler.</param>
	/// <param name="jobNumber">The job ID.</param>
	/// <returns>The job.</returns>
	private static WindowsPrintJob CreateJob(FakeWinSpool spool, int jobNumber)
	{
		return new WindowsPrintJob(spool, "Office", "windows:Office", jobNumber, TimeProvider.System, countsSides: true);
	}
}
