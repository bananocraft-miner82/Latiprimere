using Latiprimere.Ipp;
using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using Latiprimere.Windows.DirectIpp;
using Latiprimere.Windows.Interop;
using Latiprimere.Windows.Mapping;
using Latiprimere.Windows.Spooler;
using Latiprimere.Windows.Tests.Builders;
using Latiprimere.Windows.Tests.Fakes;
using Xunit;

namespace Latiprimere.Windows.Tests;

/// <summary>
/// Holding, releasing, restarting and reordering jobs with the spooler (ADR 0077).
/// </summary>
public sealed class WindowsHoldAndPriorityTests
{
	[Fact]
	public async Task GivenRawJobHeldWithTopPriorityWhenSubmittedThenItStartsPausedAtTheSpoolersHighest()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool();
		WindowsPrinter printer = WindowsHoldAndPriorityTests.CreatePrinter(spool);
		using MemoryStream document = new MemoryStream([0x1B, 0x40]);

		// Act
		await printer.SubmitAsync(PrintContent.FromRaw(document), new PrintOptions { Hold = true, Priority = 100 }, TestContext.Current.CancellationToken);

		// Assert: the spooler's priorities stop at 99
		Assert.Equal(new WindowsJobStart(true, 99), spool.LastSubmittedStart);
	}

	[Fact]
	public async Task GivenRawJobWithNeitherWhenSubmittedThenItStartsAsTheQueueSays()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool();
		WindowsPrinter printer = WindowsHoldAndPriorityTests.CreatePrinter(spool);
		using MemoryStream document = new MemoryStream([0x1B, 0x40]);

		// Act
		await printer.SubmitAsync(PrintContent.FromRaw(document), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.False(spool.LastSubmittedStart.IsSet);
	}

	[Fact]
	public async Task GivenHeldJobToAFileWhenSubmittedThenThrowsNotSupportedWithoutQueueingAnything()
	{
		// Arrange: the spooler would finish the file only once the job was released
		FakeWinSpool spool = new FakeWinSpool();
		WindowsPrinter printer = WindowsHoldAndPriorityTests.CreatePrinter(spool);
		using MemoryStream document = new MemoryStream([0x1B, 0x40]);
		PrintOptions options = new PrintOptions { Hold = true, OutputFile = "held.prn" };

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromRaw(document), options, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("OutputFile", exception.Message, StringComparison.Ordinal);
		Assert.Null(spool.LastSubmittedBytes);
	}

	[Fact]
	public async Task GivenHeldJobForAQueueThatPrintsDirectlyWhenSubmittedThenThrowsNotSupportedWithoutQueueingAnything()
	{
		// Arrange: the job is written to the port as it is submitted, so a held one's last call would never return
		FakeWinSpool spool = new FakeWinSpool();
		WindowsPrinter printer = WindowsHoldAndPriorityTests.CreatePrinter(spool, printsDirectly: true);
		using MemoryStream document = new MemoryStream([0x1B, 0x40]);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromRaw(document), new PrintOptions { Hold = true }, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("prints directly", exception.Message, StringComparison.Ordinal);
		Assert.Null(spool.LastSubmittedBytes);
	}

	[Fact]
	public async Task GivenAQueueThatPrintsDirectlyWhenSubmittedUnheldThenItIsQueued()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool();
		WindowsPrinter printer = WindowsHoldAndPriorityTests.CreatePrinter(spool, printsDirectly: true);
		using MemoryStream document = new MemoryStream([0x1B, 0x40]);

		// Act
		await printer.SubmitAsync(PrintContent.FromRaw(document), new PrintOptions { Priority = 40 }, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([0x1B, 0x40], spool.LastSubmittedBytes);
	}

	[Theory]
	[InlineData(false, true)]
	[InlineData(true, false)]
	public async Task GivenAQueueWhenItsCapabilitiesAreReadThenItHoldsJobsUnlessItPrintsDirectly(bool printsDirectly, bool expected)
	{
		// Arrange (provided by InlineData above)
		FakeWinSpool spool = new FakeWinSpool();
		WindowsPrinter printer = WindowsHoldAndPriorityTests.CreatePrinter(spool, printsDirectly);
		spool.SetCapabilities("Office", new WindowsCapabilitiesRecord());

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(expected, capabilities.SupportsHoldingJobs);
		Assert.True(capabilities.SupportsJobPriority);
	}

	[Fact]
	public void GivenAnyQueueWhenItsAppliedOptionsAreReadThenTheyIncludeHoldAndPriority()
	{
		// Arrange
		WindowsPrinter printer = WindowsHoldAndPriorityTests.CreatePrinter(new FakeWinSpool());

		// Act
		PrintOptionKinds applied = printer.AppliedOptions;

		// Assert
		Assert.True(applied.HasFlag(PrintOptionKinds.Hold));
		Assert.True(applied.HasFlag(PrintOptionKinds.Priority));
	}

	[Fact]
	public void GivenAnyDriverWhenCapabilitiesMappedThenTheSpoolerHoldsRestartsAndOrdersJobs()
	{
		// Arrange
		WindowsCapabilitiesRecord record = new WindowsCapabilitiesRecord();

		// Act
		PrinterCapabilities capabilities = WindowsCapabilitiesMapper.ToCapabilities(record);

		// Assert
		Assert.True(capabilities.SupportsHoldingJobs);
		Assert.True(capabilities.SupportsJobPriority);
		Assert.True(capabilities.SupportsRestartingJobs);
	}

	[Fact]
	public async Task GivenQueuedJobWhenHoldThenPausesIt()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetJob(5, new WindowsJobRecord { JobId = 5, Status = JobStatusFlags.Spooling });
		WindowsPrintJob job = WindowsHoldAndPriorityTests.CreateJob(spool);

		// Act
		bool isHeld = await job.HoldAsync(TestContext.Current.CancellationToken);
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.True(isHeld);
		Assert.Equal((5, WindowsJobControl.Pause), Assert.Single(spool.JobControls));
		Assert.Equal(PrintJobState.Held, status.State);
	}

	[Theory]
	[InlineData(1 << 7)]  // Printed
	[InlineData(1 << 12)] // Complete
	[InlineData(1 << 2)]  // Deleting
	public async Task GivenFinishedJobWhenHoldThenReturnsFalseWithoutPausing(int finished)
	{
		// Arrange: the spooler's own flags, which are internal (provided by InlineData above)
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetJob(5, new WindowsJobRecord { JobId = 5, Status = (JobStatusFlags)finished });
		WindowsPrintJob job = WindowsHoldAndPriorityTests.CreateJob(spool);

		// Act
		bool isHeld = await job.HoldAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.False(isHeld);
		Assert.Empty(spool.JobControls);
	}

	[Fact]
	public async Task GivenJobThatLeftTheQueueWhenEachOperationThenReturnsFalse()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool();
		WindowsPrintJob job = WindowsHoldAndPriorityTests.CreateJob(spool);

		// Act
		bool[] results =
		[
			await job.HoldAsync(TestContext.Current.CancellationToken),
			await job.ReleaseAsync(TestContext.Current.CancellationToken),
			await job.RestartAsync(TestContext.Current.CancellationToken),
			await job.SetPriorityAsync(80, TestContext.Current.CancellationToken)
		];

		// Assert
		Assert.All(results, Assert.False);
	}

	[Fact]
	public async Task GivenPausedJobWhenReleaseThenResumesIt()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetJob(5, new WindowsJobRecord { JobId = 5, Status = JobStatusFlags.Paused });
		WindowsPrintJob job = WindowsHoldAndPriorityTests.CreateJob(spool);

		// Act
		bool isReleased = await job.ReleaseAsync(TestContext.Current.CancellationToken);
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.True(isReleased);
		Assert.Equal((5, WindowsJobControl.Resume), Assert.Single(spool.JobControls));
		Assert.NotEqual(PrintJobState.Held, status.State);
	}

	[Fact]
	public async Task GivenJobThatIsntPausedWhenReleaseThenReturnsFalseWithoutResuming()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetJob(5, new WindowsJobRecord { JobId = 5, Status = JobStatusFlags.Printing });
		WindowsPrintJob job = WindowsHoldAndPriorityTests.CreateJob(spool);

		// Act
		bool isReleased = await job.ReleaseAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.False(isReleased);
		Assert.Empty(spool.JobControls);
	}

	[Fact]
	public async Task GivenCancelledJobStillListedWhenRestartThenRestartsItAndNoLongerReportsItCancelled()
	{
		// Arrange: cancelled, as the spooler deletes it; then still listed, as a retained job is
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetJob(5, new WindowsJobRecord { JobId = 5, Status = JobStatusFlags.Printing });
		WindowsPrintJob job = WindowsHoldAndPriorityTests.CreateJob(spool);
		await job.CancelAsync(TestContext.Current.CancellationToken);
		spool.SetJob(5, new WindowsJobRecord { JobId = 5, Status = JobStatusFlags.Printed | JobStatusFlags.Retained });

		// Act
		bool isRestarted = await job.RestartAsync(TestContext.Current.CancellationToken);
		spool.SetJob(5, null);
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.True(isRestarted);
		Assert.Equal((5, WindowsJobControl.Restart), Assert.Single(spool.JobControls));
		Assert.Equal(PrintJobState.Completed, status.State);
	}

	[Fact]
	public async Task GivenJobCancelledWhileItsRestartIsAnsweredWhenItLeavesTheQueueThenReportsItCancelled()
	{
		// Arrange: the cancel lands after the spooler restarted the job, before RestartAsync has its answer
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetJob(5, new WindowsJobRecord { JobId = 5, Status = JobStatusFlags.Printed | JobStatusFlags.Retained });
		WindowsPrintJob job = WindowsHoldAndPriorityTests.CreateJob(spool);
		bool isCancelled = false;
		spool.AfterJobControl = (_, _) => isCancelled = job.CancelAsync(TestContext.Current.CancellationToken).GetAwaiter().GetResult();

		// Act
		bool isRestarted = await job.RestartAsync(TestContext.Current.CancellationToken);
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert: the restart doesn't make the later cancel forgotten
		Assert.True(isRestarted);
		Assert.True(isCancelled);
		Assert.Equal(PrintJobState.Canceled, status.State);
	}

	[Theory]
	[InlineData(1, 1)]
	[InlineData(50, 50)]
	[InlineData(99, 99)]
	[InlineData(100, 99)]
	public async Task GivenQueuedJobWhenSetPriorityThenSetsItOnTheSpoolersScale(int priority, int expected)
	{
		// Arrange (provided by InlineData above)
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetJob(5, new WindowsJobRecord { JobId = 5, Status = JobStatusFlags.Paused, Priority = 1 });
		WindowsPrintJob job = WindowsHoldAndPriorityTests.CreateJob(spool);

		// Act
		bool isSet = await job.SetPriorityAsync(priority, TestContext.Current.CancellationToken);

		// Assert
		Assert.True(isSet);
		Assert.Equal((5, expected), Assert.Single(spool.JobPriorities));
	}

	[Fact]
	public async Task GivenPrintingJobWhenSetPriorityThenReturnsFalse()
	{
		// Arrange: too late to put it ahead of anything
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetJob(5, new WindowsJobRecord { JobId = 5, Status = JobStatusFlags.Printing });
		WindowsPrintJob job = WindowsHoldAndPriorityTests.CreateJob(spool);

		// Act
		bool isSet = await job.SetPriorityAsync(80, TestContext.Current.CancellationToken);

		// Assert
		Assert.False(isSet);
		Assert.Empty(spool.JobPriorities);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(101)]
	public async Task GivenPriorityOutOfRangeWhenSetPriorityThenThrows(int priority)
	{
		// Arrange (provided by InlineData above)
		FakeWinSpool spool = new FakeWinSpool();
		spool.SetJob(5, new WindowsJobRecord { JobId = 5, Status = JobStatusFlags.Paused });
		WindowsPrintJob job = WindowsHoldAndPriorityTests.CreateJob(spool);

		// Act
		Func<Task> setPriority = () => job.SetPriorityAsync(priority, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<ArgumentOutOfRangeException>(setPriority);
		Assert.Empty(spool.JobPriorities);
	}

	[Fact]
	public async Task GivenSpoolerRefusesWhenHoldThenPrintExceptionPropagates()
	{
		// Arrange: as for another user's job
		FakeWinSpool spool = new FakeWinSpool { JobChangeFailureToThrow = new PrintException("Access is denied.") { NativeErrorCode = 5 } };
		spool.SetJob(5, new WindowsJobRecord { JobId = 5, Status = JobStatusFlags.Spooling });
		WindowsPrintJob job = WindowsHoldAndPriorityTests.CreateJob(spool);

		// Act
		Func<Task> hold = () => job.HoldAsync(TestContext.Current.CancellationToken);

		// Assert
		PrintException exception = await Assert.ThrowsAsync<PrintException>(hold);
		Assert.Equal(5, exception.NativeErrorCode);
	}

	[Theory]
	[InlineData(0, null)]
	[InlineData(1, 1)]
	[InlineData(75, 75)]
	public void GivenListedJobWhenMappedThenItsPriorityIsGivenWhenTheSpoolerGivesOne(int spoolerPriority, int? expected)
	{
		// Arrange (provided by InlineData above)
		WindowsJobRecord record = new WindowsJobRecord { JobId = 5, Priority = spoolerPriority };

		// Act
		PrintJobInfo info = WindowsJobListingMapper.ToPrintJobInfo(record, "windows:Office", DateTimeOffset.UnixEpoch);

		// Assert
		Assert.Equal(expected, info.Priority);
	}

	[Theory]
	[InlineData(false, false, true, null, "Hold")]
	[InlineData(true, false, true, null, null)]
	[InlineData(true, false, false, 80, "Priority")]
	[InlineData(true, true, false, 80, null)]
	[InlineData(false, false, false, null, null)]
	public void GivenWhatThePrinterListsWhenAHeldOrOrderedJobIsCheckedThenTheQueueTakesWhatTheIppPrinterCant
	(
		bool    canHoldJobs,
		bool    hasPriorities,
		bool    hold,
		int?    priority,
		string? expected
	)
	{
		// Arrange (provided by InlineData above)
		using FakeIppClient client = new FakeIppClient();

		WindowsIppMatch match = new WindowsIppMatch
		{
			Printer       = new IppPrinter(new IppPrintContextBuilder().WithClient(client).Build(), new Uri("ipp://printer.local/ipp/print"), new PrinterInfo { Id = "windows:Office", Name = "Office" }),
			TakesPdf      = true,
			CanHoldJobs   = canHoldJobs,
			HasPriorities = hasPriorities
		};

		// Act
		string? unsupported = match.FindUnsupported(new PrintOptions { Hold = hold, Priority = priority });

		// Assert
		Assert.Equal(expected, unsupported);
	}

	/// <summary>
	/// Creates the Office queue on a fake spooler.
	/// </summary>
	/// <param name="spool">The fake spooler.</param>
	/// <param name="printsDirectly">Whether the queue prints directly to the printer, without spooling.</param>
	/// <returns>The printer.</returns>
	private static WindowsPrinter CreatePrinter(FakeWinSpool spool, bool printsDirectly = false)
	{
		WindowsPrintContext context = new WindowsPrintContextBuilder().WithSpool(spool).Build();
		spool.AddPrinter(new WindowsPrinterRecord { Name = "Office", PrintsDirectly = printsDirectly });

		return new WindowsPrinter(context, "Office", driverName: null, portName: null, new PrinterInfo { Id = "windows:Office", Name = "Office" });
	}

	/// <summary>
	/// Creates job 5 on the fake spooler's Office printer.
	/// </summary>
	/// <param name="spool">The fake spooler.</param>
	/// <returns>The job.</returns>
	private static WindowsPrintJob CreateJob(FakeWinSpool spool)
	{
		return new WindowsPrintJob(spool, "Office", "windows:Office", 5, TimeProvider.System);
	}
}
