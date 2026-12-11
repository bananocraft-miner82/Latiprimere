using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.ViewModels;
using Latiprimere.Demo.ViewModels.Jobs;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Jobs;

public sealed class JobsPageViewModelTests
{
	[Fact]
	public async Task GivenJobsPrintedWhenListedThenGivesThemNewestFirstAndRemembersThem()
	{
		// Arrange
		JobsPageTestContext context = new JobsPageTestContext();
		using JobsPageViewModel page = context.CreatePage();

		// Act
		context.SessionJobs.Add(JobsPageViewModelTests.SessionJob(new FakePrintJob("1"), "First.pdf"));
		context.SessionJobs.Add(JobsPageViewModelTests.SessionJob(new FakePrintJob("2"), "Second.pdf"));
		await page.SaveTask;

		// Assert
		Assert.Equal(["Second.pdf", "First.pdf"], page.Entries.Select(entry => entry.ContentName));
		Assert.All(page.Entries, entry => Assert.Equal(JobOrigin.ThisSession, entry.Origin));
		Assert.True(page.HasEntries);
		Assert.Equal(["2", "1"], context.Store.Saved[^1].RecentJobs.Select(job => job.JobId));
	}

	[Fact]
	public async Task GivenMoreJobsThanAreRememberedWhenSavedThenKeepsTheNewest()
	{
		// Arrange
		JobsPageTestContext context = new JobsPageTestContext();
		using JobsPageViewModel page = context.CreatePage();

		// Act
		for (int number = 1; number <= JobsPageViewModel.MaxRememberedJobs + 5; number++)
		{
			context.SessionJobs.Add(JobsPageViewModelTests.SessionJob(new FakePrintJob(number.ToString(System.Globalization.CultureInfo.InvariantCulture)), "Page.pdf"));
		}

		await page.SaveTask;

		// Assert
		IReadOnlyList<RememberedJob> saved = context.Store.Saved[^1].RecentJobs;

		Assert.Equal(JobsPageViewModel.MaxRememberedJobs + 5, page.Entries.Count);
		Assert.Equal(JobsPageViewModel.MaxRememberedJobs, saved.Count);
		Assert.Equal("25", saved[0].JobId);
		Assert.Equal("6", saved[^1].JobId);
	}

	[Fact]
	public async Task GivenJobsWhenThePageOpensThenFollowsTheUnfinishedOnesUntilItCloses()
	{
		// Arrange
		JobsPageTestContext context = new JobsPageTestContext();
		using JobsPageViewModel page = context.CreatePage();
		FakePrintJob printing = new FakePrintJob("1");
		FakePrintJob printed = new FakePrintJob("2");

		context.SessionJobs.Add(JobsPageViewModelTests.SessionJob(printing, "Printing.pdf"));
		context.SessionJobs.Add(JobsPageViewModelTests.SessionJob(printed, "Printed.pdf"));
		page.Entries[0].Apply(printed.Status(PrintJobState.Completed));

		// Act
		page.Activate();
		await TestPrinters.WaitUntilAsync(() => printing.WatchCount == 1);
		page.Deactivate();
		await TestPrinters.WaitUntilAsync(() => printing.WatchEnded);

		// The entry lets go of the job once its watch has returned, just after the watch ends
		await TestPrinters.WaitUntilAsync(() => page.Entries.All(entry => !entry.IsFollowing));

		// Assert
		Assert.Equal(0, printed.WatchCount);
	}

	[Fact]
	public async Task GivenThePageOpenWhenAJobIsPrintedThenFollowsIt()
	{
		// Arrange
		JobsPageTestContext context = new JobsPageTestContext();
		using JobsPageViewModel page = context.CreatePage();
		FakePrintJob job = new FakePrintJob("1");

		page.Activate();

		// Act
		context.SessionJobs.Add(JobsPageViewModelTests.SessionJob(job, "Invoice.pdf"));
		await job.StatusFeed.Writer.WriteAsync(job.Status(PrintJobState.Processing, pages: 1), TestContext.Current.CancellationToken);
		await TestPrinters.WaitUntilAsync(() => page.Entries[0].StateText == "Printing");

		// Assert
		Assert.Same(page.Entries[0], page.SelectedEntry);
		Assert.Equal("1 pages printed", page.Entries[0].PagesText);
	}

	[Fact]
	public async Task GivenFinishedAndUnfinishedJobsWhenFinishedAreClearedThenRemovesAndForgetsOnlyThem()
	{
		// Arrange
		JobsPageTestContext context = new JobsPageTestContext();
		using JobsPageViewModel page = context.CreatePage();
		FakePrintJob printing = new FakePrintJob("1");
		FakePrintJob failed = new FakePrintJob("2");

		context.SessionJobs.Add(JobsPageViewModelTests.SessionJob(printing, "Printing.pdf"));
		context.SessionJobs.Add(JobsPageViewModelTests.SessionJob(failed, "Failed.pdf"));
		page.Entries[0].Apply(failed.Status(PrintJobState.Aborted));
		page.SelectedEntry = page.Entries[0];

		// Act
		page.ClearFinishedCommand.Execute(null);
		await page.SaveTask;

		// Assert
		JobEntryViewModel left = Assert.Single(page.Entries);

		Assert.Equal("Printing.pdf", left.ContentName);
		Assert.Null(page.SelectedEntry);
		Assert.Equal(["1"], context.Store.Saved[^1].RecentJobs.Select(job => job.JobId));
	}

	[Fact]
	public async Task GivenAJobOnAPrinterWhenFoundByItsIdThenListsItAsLookedUpAndFollowsIt()
	{
		// Arrange
		JobsPageTestContext context = new JobsPageTestContext();
		FakePrintJob job = context.Office.AddJob("5");
		using JobsPageViewModel page = context.CreatePage();

		await context.StartAsync(page);
		page.FindJobId = " 5 ";

		// Act
		await page.FindCommand.ExecuteAsync(null);
		await TestPrinters.WaitUntilAsync(() => job.WatchCount == 1);
		await page.SaveTask;

		// Assert
		JobEntryViewModel entry = Assert.Single(page.Entries);

		Assert.Equal(JobOrigin.LookedUp, entry.Origin);
		Assert.Same(job, entry.Job);
		Assert.Same(entry, page.SelectedEntry);
		Assert.Equal("office", entry.PrinterId);
		Assert.Null(page.FindMessage);
		Assert.Equal(["5"], context.Store.Saved[^1].RecentJobs.Select(remembered => remembered.JobId));
	}

	[Fact]
	public async Task GivenJobsInThePrintersQueueWhenListedThenShowsThemWithTheChoicesMade()
	{
		// Arrange (ADR 0070)
		JobsPageTestContext context = new JobsPageTestContext();
		context.Office.QueueJobs.Add(JobsPageViewModelTests.Queued("7", "Invoice.pdf", "ann"));
		context.Office.QueueJobs.Add(JobsPageViewModelTests.Queued("8", name: null, user: null));
		using JobsPageViewModel page = context.CreatePage();

		await context.StartAsync(page);
		page.QueueIncludeFinished = true;
		page.QueueOnlyMine = true;

		// Act
		await page.ListQueueCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(["7", "8"], page.QueueJobs.Select(row => row.JobId));
		Assert.Equal("Invoice.pdf", page.QueueJobs[0].NameText);
		Assert.Equal(DemoStrings.NotReported, page.QueueJobs[1].NameText);
		Assert.Contains("ann", page.QueueJobs[0].DetailText, StringComparison.Ordinal);
		Assert.Equal(DemoStrings.FormatQueueListed(2, "office"), page.QueueSummary);
		Assert.Null(page.QueueMessage);
		Assert.False(page.IsListingQueue);
		PrintJobQuery query = Assert.IsType<PrintJobQuery>(Assert.Single(context.Office.QueueQueries));
		Assert.True(query.IncludeFinished);
		Assert.True(query.OnlyOwnJobs);
	}

	[Fact]
	public async Task GivenAnEmptyQueueWhenListedThenSaysSo()
	{
		// Arrange
		JobsPageTestContext context = new JobsPageTestContext();
		using JobsPageViewModel page = context.CreatePage();

		await context.StartAsync(page);

		// Act
		await page.ListQueueCommand.ExecuteAsync(null);

		// Assert
		Assert.Empty(page.QueueJobs);
		Assert.Equal(DemoStrings.FormatQueueEmpty("office"), page.QueueSummary);
	}

	[Fact]
	public async Task GivenAPrinterThatCantListItsJobsWhenListedThenSaysWhy()
	{
		// Arrange
		JobsPageTestContext context = new JobsPageTestContext();
		context.Office.QueueFailure = new NotSupportedException("It can't list its jobs.");
		using JobsPageViewModel page = context.CreatePage();

		await context.StartAsync(page);

		// Act
		await page.ListQueueCommand.ExecuteAsync(null);

		// Assert
		Assert.Empty(page.QueueJobs);
		Assert.Null(page.QueueSummary);
		Assert.Equal(DemoStrings.ErrorNotSupportedTitle, page.QueueMessage?.Title);
		Assert.Equal("It can't list its jobs.", page.QueueMessage?.Message);
	}

	[Fact]
	public async Task GivenAJobListedFromTheQueueWhenOpenedThenListsItAsLookedUpUnderItsNameAndFollowsIt()
	{
		// Arrange
		JobsPageTestContext context = new JobsPageTestContext();
		FakePrintJob job = context.Office.AddJob("7");
		context.Office.QueueJobs.Add(JobsPageViewModelTests.Queued("7", "Invoice.pdf", "ann"));
		using JobsPageViewModel page = context.CreatePage();

		await context.StartAsync(page);
		await page.ListQueueCommand.ExecuteAsync(null);

		// Act
		await page.OpenQueueJobCommand.ExecuteAsync(page.QueueJobs[0]);
		await TestPrinters.WaitUntilAsync(() => job.WatchCount == 1);

		// Assert
		JobEntryViewModel entry = Assert.Single(page.Entries);
		Assert.Equal(JobOrigin.LookedUp, entry.Origin);
		Assert.Equal("Invoice.pdf", entry.ContentName);
		Assert.Same(job, entry.Job);
		Assert.Same(entry, page.SelectedEntry);
	}

	[Fact]
	public async Task GivenAJobListedThatHasSinceFinishedWhenOpenedThenSaysItHasMostLikelyFinished()
	{
		// Arrange
		JobsPageTestContext context = new JobsPageTestContext();
		context.Office.QueueJobs.Add(JobsPageViewModelTests.Queued("9", "Gone.pdf", "ann"));
		using JobsPageViewModel page = context.CreatePage();

		await context.StartAsync(page);
		await page.ListQueueCommand.ExecuteAsync(null);

		// Act
		await page.OpenQueueJobCommand.ExecuteAsync(page.QueueJobs[0]);

		// Assert
		Assert.Empty(page.Entries);
		Assert.Equal(DemoStrings.FormatJobNotKnownMessage("9", "office"), page.QueueMessage?.Message);
	}

	[Fact]
	public async Task GivenAJobAlreadyListedWhenFoundAgainThenChoosesItWithoutListingItTwice()
	{
		// Arrange
		JobsPageTestContext context = new JobsPageTestContext();
		FakePrintJob job = context.Office.AddJob("5");
		using JobsPageViewModel page = context.CreatePage();

		context.SessionJobs.Add(JobsPageViewModelTests.SessionJob(job, "Invoice.pdf"));
		await context.StartAsync(page);
		page.SelectedEntry = null;
		page.FindJobId = "5";

		// Act
		await page.FindCommand.ExecuteAsync(null);

		// Assert
		JobEntryViewModel entry = Assert.Single(page.Entries);

		Assert.Same(entry, page.SelectedEntry);
		Assert.Equal(JobOrigin.ThisSession, entry.Origin);
	}

	[Fact]
	public async Task GivenAJobThePrinterDoesNotKnowWhenFoundThenSaysItHasMostLikelyFinished()
	{
		// Arrange
		JobsPageTestContext context = new JobsPageTestContext();
		using JobsPageViewModel page = context.CreatePage();

		await context.StartAsync(page);
		page.FindJobId = "99";

		// Act
		await page.FindCommand.ExecuteAsync(null);

		// Assert
		Assert.Empty(page.Entries);
		Assert.Equal(DemoStrings.JobNotKnownTitle, page.FindMessage?.Title);
		Assert.Equal(DemoStrings.FormatJobNotKnownMessage("99", "office"), page.FindMessage?.Message);
	}

	[Fact]
	public async Task GivenAPrinterThatHasGoneWhenAJobIsFoundOnItThenSaysSo()
	{
		// Arrange
		JobsPageTestContext context = new JobsPageTestContext();
		using JobsPageViewModel page = context.CreatePage();

		await context.StartAsync(page);
		context.Catalog.Gone.Add("office");
		page.FindJobId = "5";

		// Act
		await page.FindCommand.ExecuteAsync(null);

		// Assert
		Assert.Empty(page.Entries);
		Assert.Equal(DemoStrings.ErrorPrinterGoneTitle, page.FindMessage?.Title);
		Assert.False(page.IsFinding);
	}

	[Fact]
	public async Task GivenAPrintSystemThatFailsWhenAJobIsFoundThenSaysWhy()
	{
		// Arrange
		JobsPageTestContext context = new JobsPageTestContext();
		using JobsPageViewModel page = context.CreatePage();

		await context.StartAsync(page);
		context.Office.JobLookupFailure = new PrintException("The spooler isn't running.");
		page.FindJobId = "5";

		// Act
		await page.FindCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(DemoStrings.ErrorPrintTitle, page.FindMessage?.Title);
		Assert.Equal("The spooler isn't running.", page.FindMessage?.Message);
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	public async Task GivenNoJobIdWhenFindIsOfferedThenCannotBeUsed(string jobId)
	{
		// Arrange
		JobsPageTestContext context = new JobsPageTestContext();
		using JobsPageViewModel page = context.CreatePage();

		await context.StartAsync(page);

		// Act
		page.FindJobId = jobId;

		// Assert
		Assert.NotNull(page.FindPrinter);
		Assert.False(page.FindCommand.CanExecute(null));
	}

	[Fact]
	public async Task GivenThePageOpenWhenItsPrintersAreReadThenOffersThemWithTheOneChosenLastFirst()
	{
		// Arrange
		JobsPageTestContext context = new JobsPageTestContext();

		context.Catalog.Printers.Add(TestPrinters.Printer("labels", "IPP"));
		context.Store.LoadResult = new SettingsLoadResult(new DemoSettings { LastPrinterId = "labels" }, SettingsLoadOutcome.Loaded);

		using JobsPageViewModel page = context.CreatePage();

		// Act
		await context.StartAsync(page);

		// Assert
		Assert.Equal(["office (CUPS)", "labels (IPP)"], page.FindPrinters.Select(printer => printer.Text));
		Assert.Equal("labels", page.FindPrinter?.Id);
	}

	[Fact]
	public async Task GivenJobsWhenThePrintSystemsAreRebuiltThenLooksEachUpAgain()
	{
		// Arrange
		JobsPageTestContext context = new JobsPageTestContext();
		using JobsPageViewModel page = context.CreatePage();

		await context.StartAsync(page);

		FakePrintJob stillKnown = context.Office.AddJob("1");
		FakePrintJob forgotten = context.Office.AddJob("2");

		context.SessionJobs.Add(JobsPageViewModelTests.SessionJob(forgotten, "Forgotten.pdf"));
		context.SessionJobs.Add(JobsPageViewModelTests.SessionJob(stillKnown, "Known.pdf"));

		// The same printer from the print systems rebuilt, which still knows one job but not the other
		FakePrinterCatalog rebuilt = new FakePrinterCatalog();
		FakePrinter office = TestPrinters.Printer("office");
		FakePrintJob found = office.AddJob("1");

		rebuilt.Printers.Add(office);
		context.PrintServices.Catalog = rebuilt;

		// Act
		await context.PrintServices.ApplyAsync(context.Settings.Current, TestContext.Current.CancellationToken);
		await page.ReconnectTask;
		await TestPrinters.WaitUntilAsync(() => found.WatchCount == 1);

		// Assert
		Assert.Same(found, page.Entries[0].Job);
		Assert.Equal(JobLookup.Connected, page.Entries[0].Lookup);
		Assert.Equal(JobLookup.NoLongerKnown, page.Entries[1].Lookup);
		await TestPrinters.WaitUntilAsync(() => stillKnown.WatchEnded && forgotten.WatchEnded);
	}

	[Fact]
	public async Task GivenJobsRememberedFromAnEarlierRunWhenTheDemoStartsThenListsAndLooksThemUp()
	{
		// Arrange
		JobsPageTestContext context = new JobsPageTestContext();
		FakePrintJob job = context.Office.AddJob("7");

		context.Store.LoadResult = new SettingsLoadResult(
			new DemoSettings
			{
				RecentJobs =
				[
					JobEntryViewModelTests.Remembered("office", "7"),
					JobEntryViewModelTests.Remembered("office", "8"),
					JobEntryViewModelTests.Remembered("gone", "9"),
				],
			},
			SettingsLoadOutcome.Loaded);

		using JobsPageViewModel page = context.CreatePage();

		// Act
		await context.StartAsync(page, open: false);
		await page.ReconnectTask;

		// Assert
		Assert.Equal(["7", "8", "9"], page.Entries.Select(entry => entry.JobId));
		Assert.All(page.Entries, entry => Assert.Equal(JobOrigin.EarlierRun, entry.Origin));
		Assert.Same(job, page.Entries[0].Job);
		Assert.Equal(JobLookup.NoLongerKnown, page.Entries[1].Lookup);
		Assert.Equal(JobLookup.Unreachable, page.Entries[2].Lookup);
		Assert.Equal(0, job.WatchCount);
		Assert.Same(page.Entries[0], page.SelectedEntry);
	}

	[Fact]
	public async Task GivenJobsRememberedWhenThePrintSystemsAreRebuiltLaterThenDoesNotListThemTwice()
	{
		// Arrange
		JobsPageTestContext context = new JobsPageTestContext();

		context.Office.AddJob("7");
		context.Store.LoadResult = new SettingsLoadResult(
			new DemoSettings { RecentJobs = [JobEntryViewModelTests.Remembered("office", "7")] },
			SettingsLoadOutcome.Loaded);

		using JobsPageViewModel page = context.CreatePage();

		await context.StartAsync(page, open: false);
		await page.ReconnectTask;

		// Act
		await context.PrintServices.ApplyAsync(context.Settings.Current, TestContext.Current.CancellationToken);
		await page.ReconnectTask;

		// Assert
		Assert.Single(page.Entries);
	}

	private static PrintJobInfo Queued(string jobId, string? name, string? user)
	{
		return new PrintJobInfo
		{
			JobId       = jobId,
			PrinterId   = "office",
			Name        = name,
			UserName    = user,
			SubmittedAt = DateTimeOffset.UnixEpoch,
			Status      = new PrintJobStatus { JobId = jobId, State = PrintJobState.Pending, Timestamp = DateTimeOffset.UnixEpoch }
		};
	}

	private static SessionJob SessionJob(FakePrintJob job, string contentName)
	{
		return new SessionJob(job, job.PrinterId, "CUPS", contentName, DateTimeOffset.Now);
	}

	// A page with a catalog holding one printer, "office", and settings saved to a fake store
	private sealed class JobsPageTestContext
	{
		public JobsPageTestContext()
		{
			this.Office = TestPrinters.Printer("office");
			this.Catalog.Printers.Add(this.Office);
			this.PrintServices = new FakePrintServices(this.Catalog);
			this.Settings = TestPrinters.Settings(this.Store);
		}

		public FakePrinter Office { get; }

		public FakePrinterCatalog Catalog { get; } = new FakePrinterCatalog();

		public FakePrintServices PrintServices { get; }

		public FakeSettingsStore Store { get; } = new FakeSettingsStore();

		public CurrentSettings Settings { get; }

		public SessionJobs SessionJobs { get; } = new SessionJobs();

		public JobsPageViewModel CreatePage()
		{
			return new JobsPageViewModel(this.PrintServices, this.Settings, this.SessionJobs);
		}

		// As the main window starts: reads the settings, builds the print systems, then opens the page
		public async Task StartAsync(JobsPageViewModel page, bool open = true)
		{
			SettingsLoadResult loaded = await this.Settings.LoadAsync(TestContext.Current.CancellationToken);

			await this.PrintServices.ApplyAsync(loaded.Settings, TestContext.Current.CancellationToken);

			if (open)
			{
				page.Activate();
				await page.ActivationTask;
			}
		}
	}
}
