using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.ViewModels.Jobs;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Jobs;

public sealed class JobEntryViewModelTests
{
	[Fact]
	public async Task GivenAJobInHandWhenFollowedThenShowsEachStatusAndWhatChangedUntilItEnds()
	{
		// Arrange
		FakePrintJob job = new FakePrintJob("42");
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job);
		PrintJobStatus printing = job.Status(PrintJobState.Processing, pages: 1) with
		{
			StateMessage = "Printing page 1",
			StateReasons = ["job-printing"],
		};

		// Act
		entry.Follow(TestContext.Current.CancellationToken);
		await job.StatusFeed.Writer.WriteAsync(printing, TestContext.Current.CancellationToken);
		await job.StatusFeed.Writer.WriteAsync(job.Status(PrintJobState.Completed, pages: 3), TestContext.Current.CancellationToken);
		await entry.FollowTask.WaitAsync(TestPrinters.WaitLimit, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("Printed", entry.StateText);
		Assert.Equal("3 pages printed", entry.PagesText);
		Assert.True(entry.IsFinished);
		Assert.False(entry.IsFollowing);
		Assert.False(entry.CancelCommand.CanExecute(null));
		Assert.Equal(
			["State Printing → Printed; Message: Not reported; Pages: 3 pages printed; − job-printing", "First read: Printing"],
			entry.Changes.Select(change => change.Text));
	}

	[Fact]
	public async Task GivenAStatusWithReasonsWhenShownThenGivesTheMessageAndTheKeywords()
	{
		// Arrange
		FakePrintJob job = new FakePrintJob("42");
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job);

		job.StatusAnswer = job.Status(PrintJobState.Stopped) with
		{
			StateMessage = "The printer is out of paper.",
			StateReasons = ["job-printing", "printer-stopped"],
		};

		// Act
		await entry.ReadAgainCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal("Stopped", entry.StateText);
		Assert.Equal("The printer is out of paper.", entry.MessageText);
		Assert.Equal("job-printing, printer-stopped", entry.ReasonsText);
		Assert.Equal("Not reported", entry.PagesText);
	}

	[Fact]
	public async Task GivenAStatusWithCountsWhenShownThenSaysTheSidesSheetsAndColourUsed()
	{
		// Arrange (ADR 0084)
		FakePrintJob job = new FakePrintJob("42");
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job);

		job.StatusAnswer = job.Status(PrintJobState.Completed, pages: 4) with
		{
			ImpressionsCompleted = 4,
			SheetsCompleted = 2,
			ColorImpressionsCompleted = 1,
			MonochromeImpressionsCompleted = 3,
		};

		// Act
		await entry.ReadAgainCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal("4 sides printed, 2 sheets, 1 in colour and 3 in black", entry.UsedText);
	}

	[Fact]
	public async Task GivenAStatusWithoutCountsWhenShownThenSaysTheyArentReported()
	{
		// Arrange
		FakePrintJob job = new FakePrintJob("42");
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job);
		job.StatusAnswer = job.Status(PrintJobState.Completed, pages: 4);

		// Act
		await entry.ReadAgainCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal("Not reported", entry.UsedText);
	}

	[Theory]
	[InlineData("Windows", "None: the Windows spooler gives no reasons for jobs")]
	[InlineData("CUPS", "None")]
	public async Task GivenAStatusWithoutReasonsWhenShownThenSaysWhetherThePrintSystemGivesNone(string printSystemName, string expected)
	{
		// Arrange
		FakePrintJob job = new FakePrintJob("42");
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job, printSystemName);

		// Act
		await entry.ReadAgainCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(expected, entry.ReasonsText);
	}

	[Fact]
	public void GivenAFinishedJobWhenFollowedThenDoesNotWatchIt()
	{
		// Arrange
		FakePrintJob job = new FakePrintJob("42");
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job);

		entry.Apply(job.Status(PrintJobState.Canceled));

		// Act
		entry.Follow(TestContext.Current.CancellationToken);

		// Assert
		Assert.True(entry.IsFinished);
		Assert.False(entry.IsFollowing);
		Assert.Equal(0, job.WatchCount);
	}

	[Fact]
	public async Task GivenAFollowedJobWhenThePageClosesThenStopsFollowing()
	{
		// Arrange
		FakePrintJob job = new FakePrintJob("42");
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job);
		using CancellationTokenSource page = new CancellationTokenSource();

		entry.Follow(page.Token);
		await TestPrinters.WaitUntilAsync(() => job.WatchCount == 1);

		// Act
		await page.CancelAsync();
		await entry.FollowTask.WaitAsync(TestPrinters.WaitLimit, TestContext.Current.CancellationToken);

		// Assert
		Assert.True(job.WatchEnded);
		Assert.False(entry.IsFollowing);
		Assert.False(entry.IsFinished);
	}

	[Fact]
	public async Task GivenAFollowedJobWhenFollowedAgainThenWatchesItOnce()
	{
		// Arrange
		FakePrintJob job = new FakePrintJob("42");
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job);

		entry.Follow(TestContext.Current.CancellationToken);
		await TestPrinters.WaitUntilAsync(() => job.WatchCount == 1);

		// Act
		entry.Follow(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(1, job.WatchCount);
		Assert.True(entry.IsFollowing);
	}

	[Fact]
	public async Task GivenAWatchThatFailsWhenFollowedThenShowsWhy()
	{
		// Arrange
		FakePrintJob job = new FakePrintJob("42");
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job);

		job.StatusFeed.Writer.Complete(new PrintException("The printer stopped answering."));

		// Act
		entry.Follow(TestContext.Current.CancellationToken);
		await entry.FollowTask.WaitAsync(TestPrinters.WaitLimit, TestContext.Current.CancellationToken);

		// Assert
		Assert.NotNull(entry.Problem);
		Assert.Equal(DemoStrings.ErrorPrintTitle, entry.Problem.Title);
		Assert.Equal("The printer stopped answering.", entry.Problem.Message);
		Assert.False(entry.IsFollowing);
	}

	[Theory]
	[InlineData(true, "Cancelled.")]
	[InlineData(false, "It couldn't be cancelled: it has most likely finished.")]
	public async Task GivenAJobInHandWhenCancelledThenSaysWhatCameOfIt(bool answer, string expected)
	{
		// Arrange
		FakePrintJob job = new FakePrintJob("42") { CancelAnswer = answer };
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job);

		// Act
		await entry.CancelCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(1, job.CancelCount);
		Assert.Equal(expected, entry.CancelResult);
	}

	[Fact]
	public async Task GivenAPrintSystemThatRefusesWhenCancelledThenSaysWhy()
	{
		// Arrange
		FakePrintJob job = new FakePrintJob("42") { Failure = new PrintException("Not allowed.") };
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job);

		// Act
		await entry.CancelCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal("Not allowed.", entry.CancelResult);
	}

	[Fact]
	public async Task GivenAJobReadWhenReadAgainUnchangedThenRecordsThatNothingChanged()
	{
		// Arrange
		FakePrintJob job = new FakePrintJob("42");
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job);

		job.StatusAnswer = job.Status(PrintJobState.Processing, pages: 2);
		await entry.ReadAgainCommand.ExecuteAsync(null);

		// Act
		await entry.ReadAgainCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(["Read again: no change", "First read: Printing"], entry.Changes.Select(change => change.Text));
		Assert.Equal("2 pages printed", entry.PagesText);
	}

	[Fact]
	public void GivenAJobInHandWhenShownThenGivesWhatGetFeatureGives()
	{
		// Arrange
		FakePrintJob job = new FakePrintJob("42");

		// Act
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job);

		// Assert
		Assert.Contains(nameof(FakePrintJob), entry.FeatureText, StringComparison.Ordinal);
		Assert.StartsWith("GetFeature<IPrintJob>() gives the job itself", entry.FeatureText, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenARememberedJobWhenReconnectedThenTakesItInHand()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("office");
		FakePrintJob job = new FakePrintJob("7", "office");
		FakePrinterCatalog catalog = new FakePrinterCatalog();
		using JobEntryViewModel entry = JobEntryViewModel.FromRemembered(JobEntryViewModelTests.Remembered("office", "7"));

		printer.Jobs.Add(job);
		catalog.Printers.Add(printer);

		// Act
		await entry.ReconnectAsync(catalog, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(JobLookup.Connected, entry.Lookup);
		Assert.Same(job, entry.Job);
		Assert.Equal("CUPS", entry.PrintSystemName);
		Assert.Equal(JobOrigin.EarlierRun, entry.Origin);
		Assert.Equal("Not read yet", entry.StateText);
		Assert.True(entry.CancelCommand.CanExecute(null));
		Assert.Null(entry.Problem);
	}

	[Fact]
	public async Task GivenAJobThePrintSystemHasForgottenWhenReconnectedThenSaysItIsNoLongerKnown()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("office");
		FakePrinterCatalog catalog = new FakePrinterCatalog();
		FakePrintJob job = new FakePrintJob("42", "office");
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job);

		catalog.Printers.Add(printer);

		// Act
		await entry.ReconnectAsync(catalog, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(JobLookup.NoLongerKnown, entry.Lookup);
		Assert.Null(entry.Job);
		Assert.Equal("No longer known", entry.StateText);
		Assert.True(entry.IsFinished);
		Assert.Equal(DemoStrings.JobNoLongerKnownMessage, entry.Problem?.Message);
		Assert.False(entry.CancelCommand.CanExecute(null));
		Assert.False(entry.ReadAgainCommand.CanExecute(null));
	}

	[Fact]
	public async Task GivenAPrinterThatHasGoneWhenReconnectedThenSaysWhyAndIsNotFinished()
	{
		// Arrange
		FakePrinterCatalog catalog = new FakePrinterCatalog();
		using JobEntryViewModel entry = JobEntryViewModel.FromRemembered(JobEntryViewModelTests.Remembered("office", "7"));

		// Act
		await entry.ReconnectAsync(catalog, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(JobLookup.Unreachable, entry.Lookup);
		Assert.Equal(DemoStrings.ErrorPrinterGoneTitle, entry.Problem?.Title);
		Assert.Equal("Can't be reached", entry.StateText);
		Assert.False(entry.IsFinished);
	}

	[Fact]
	public async Task GivenAFollowedJobWhenReconnectedThenStopsFollowingTheOldOne()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("office");
		FakePrinterCatalog catalog = new FakePrinterCatalog();
		FakePrintJob old = new FakePrintJob("42", "office");
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(old);

		printer.Jobs.Add(new FakePrintJob("42", "office"));
		catalog.Printers.Add(printer);
		entry.Follow(TestContext.Current.CancellationToken);
		await TestPrinters.WaitUntilAsync(() => old.WatchCount == 1);

		// Act
		await entry.ReconnectAsync(catalog, TestContext.Current.CancellationToken);
		await TestPrinters.WaitUntilAsync(() => old.WatchEnded);

		// Assert
		Assert.Same(printer.Jobs[0], entry.Job);
		Assert.False(entry.IsFollowing);
	}

	[Fact]
	public void GivenAJobWhenRememberedThenKeepsItsIdsAndWhatItWas()
	{
		// Arrange
		RememberedJob remembered = JobEntryViewModelTests.Remembered("office", "7");
		using JobEntryViewModel entry = JobEntryViewModel.FromRemembered(remembered);

		// Act
		RememberedJob again = entry.ToRemembered();

		// Assert
		Assert.Equal(remembered, again);
	}

	[Fact]
	public async Task GivenAJobWaitingWhenHeldReleasedAndReorderedThenEachIsAskedForAndSaidAndTheStatusReadAgain()
	{
		// Arrange (ADR 0077)
		FakePrintJob job = new FakePrintJob("42") { StatusAnswer = null };
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job);
		job.StatusAnswer = job.Status(PrintJobState.Held);

		// Act
		await entry.HoldCommand.ExecuteAsync(null);
		string? held = entry.ChangeResult;
		string state = entry.StateText;
		await entry.ReleaseCommand.ExecuteAsync(null);
		string? released = entry.ChangeResult;
		entry.NewPriority = 80;
		await entry.SetPriorityCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(["hold", "release", "priority 80"], job.Changes);
		Assert.Equal("Held: it waits until released.", held);
		Assert.Equal("Held", state);
		Assert.Equal("Released.", released);
		Assert.Equal("Its priority is now 80.", entry.ChangeResult);
	}

	[Fact]
	public async Task GivenAJobThatHasStartedWhenHeldThenSaysItCouldntBe()
	{
		// Arrange
		FakePrintJob job = new FakePrintJob("42") { ChangeAnswer = false };
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job);

		// Act
		await entry.HoldCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal("It couldn't be held: it has started printing or finished.", entry.ChangeResult);
	}

	[Fact]
	public async Task GivenAPrintSystemThatCantWhenHeldThenSaysWhy()
	{
		// Arrange
		FakePrintJob job = new FakePrintJob("42") { ChangeFailure = new NotSupportedException("This printer can't hold jobs.") };
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job);

		// Act
		await entry.HoldCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal("This printer can't hold jobs.", entry.ChangeResult);
	}

	[Fact]
	public async Task GivenAFinishedJobWhenRestartedThenItIsFollowedAgain()
	{
		// Arrange: followed to the end
		FakePrintJob job = new FakePrintJob("42");
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job);
		entry.Follow(TestContext.Current.CancellationToken);
		await job.StatusFeed.Writer.WriteAsync(job.Status(PrintJobState.Completed), TestContext.Current.CancellationToken);
		await entry.FollowTask.WaitAsync(TestPrinters.WaitLimit, TestContext.Current.CancellationToken);
		bool couldHold = entry.HoldCommand.CanExecute(null);
		job.StatusAnswer = job.Status(PrintJobState.Pending);

		// Act
		await entry.RestartCommand.ExecuteAsync(null);

		// Assert
		Assert.False(couldHold);
		Assert.Equal(["restart"], job.Changes);
		Assert.Equal("Restarted: it prints again.", entry.ChangeResult);
		Assert.False(entry.IsFinished);
		Assert.True(entry.IsFollowing);
		Assert.Equal(2, job.WatchCount);
		entry.StopFollowing();
	}

	[Fact]
	public async Task GivenAFractionTypedWhenThePriorityIsSetThenTheWholeNumberTheBoxShowsIsSent()
	{
		// Arrange: the box shows "0", which rounds 50.7 to 51
		FakePrintJob job = new FakePrintJob("42");
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job);

		// Act
		entry.NewPriority = 50.7m;
		await entry.SetPriorityCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(["priority 51"], job.Changes);
	}

	[Theory]
	[InlineData(null, false)]
	[InlineData(0, false)]
	[InlineData(1, true)]
	[InlineData(100, true)]
	public void GivenAPriorityTypedWhenCheckedThenItCanBeSetOnlyFromOneToAHundred(int? priority, bool allowed)
	{
		// Arrange (provided by InlineData above)
		FakePrintJob job = new FakePrintJob("42");
		using JobEntryViewModel entry = JobEntryViewModelTests.Entry(job);

		// Act
		entry.NewPriority = priority;

		// Assert
		Assert.Equal(allowed, entry.SetPriorityCommand.CanExecute(null));
	}

	internal static JobEntryViewModel Entry(FakePrintJob job, string printSystemName = "CUPS")
	{
		return JobEntryViewModel.FromSession(new SessionJob(job, "Office", printSystemName, "Invoice.pdf", DateTimeOffset.Now));
	}

	internal static RememberedJob Remembered(string printerId, string jobId)
	{
		return new RememberedJob
		{
			PrinterId = printerId,
			JobId = jobId,
			PrinterName = printerId,
			ContentName = "Invoice.pdf",
			SubmittedAt = new DateTimeOffset(2026, 12, 1, 15, 0, 0, TimeSpan.Zero),
		};
	}
}
