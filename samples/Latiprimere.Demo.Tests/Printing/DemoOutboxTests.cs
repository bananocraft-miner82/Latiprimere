using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.Tests.Fixtures;
using Latiprimere.Demo.ViewModels;
using Latiprimere.Demo.ViewModels.Jobs;
using Latiprimere.Demo.ViewModels.Printers;
using Latiprimere.Demo.ViewModels.Printing;
using Latiprimere.Outbox;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Latiprimere.Demo.Tests.Printing;

/// <summary>
/// The demo's outbox (ADR 0088, DO-6): the outbox itself, a Print tab queueing in it, and the Jobs page listing it.
/// </summary>
public sealed class DemoOutboxTests : IDisposable
{
	private readonly TemporaryDirectory folder = new TemporaryDirectory();   // The demo's data folder
	private readonly FakePrinterCatalog catalog = new FakePrinterCatalog(); // The printers
	private readonly FakePrinter office;                                    // A printer in it
	private readonly FakePrintServices printServices;                       // Latiprimere, as built from the settings
	private readonly List<DemoOutbox> outboxes = [];                        // Disposed at the end

	// The outbox sends every job through IPrinter.SubmitAsync's list overload, which takes one document as the other
	// overload would, so the fake printer records its jobs in SubmittedTogether

	/// <summary>
	/// Initialises a new instance of the <see cref="DemoOutboxTests"/> class.
	/// </summary>
	public DemoOutboxTests()
	{
		this.office = DemoOutboxTests.Printer();
		this.catalog.Printers.Add(this.office);
		this.printServices = new FakePrintServices(this.catalog);
	}

	[Fact]
	public async Task GivenAJobWhenQueuedThenItIsSentToThePrinterAndTold()
	{
		// Arrange
		DemoOutbox outbox = this.Create();
		List<OutboxJob> told = [];
		outbox.JobQueued += (_, job) => told.Add(job);

		// Act
		OutboxJob job = await outbox.EnqueueAsync(this.office.Info.Id, [DemoOutboxTests.Raw("page")], PrintOptions.Default, TestContext.Current.CancellationToken);
		await TestPrinters.WaitUntilAsync(() => this.office.SubmittedTogether.Count == 1);

		// Assert
		Assert.Equal(job.Id, Assert.Single(told).Id);
		Assert.Equal(Path.Combine(this.folder.FullPath, DemoOutbox.FolderName), outbox.Folder);
		Assert.True(Directory.Exists(outbox.Folder));
	}

	[Fact]
	public async Task GivenThePrintSystemsRebuiltWhenAJobIsSentThenItGoesThroughTheNewCatalog()
	{
		// Arrange
		DemoOutbox outbox = this.Create();
		await outbox.GetJobsAsync(TestContext.Current.CancellationToken);
		FakePrinterCatalog rebuilt = new FakePrinterCatalog();
		FakePrinter again = DemoOutboxTests.Printer();
		rebuilt.Printers.Add(again);

		// Act
		this.printServices.Catalog = rebuilt;
		await outbox.EnqueueAsync(this.office.Info.Id, [DemoOutboxTests.Raw("page")], PrintOptions.Default, TestContext.Current.CancellationToken);
		await TestPrinters.WaitUntilAsync(() => again.SubmittedTogether.Count == 1);

		// Assert
		Assert.Empty(this.office.SubmittedTogether);
	}

	[Fact]
	public async Task GivenThePrintSystemsBuiltWhenJobsAreLeftFromBeforeThenTheyAreSentWithoutAsking()
	{
		// Arrange
		this.office.SubmitFailure = new PrinterUnreachableException("Off.");
		DemoOutbox before = this.Create();
		await before.EnqueueAsync(this.office.Info.Id, [DemoOutboxTests.Raw("page")], PrintOptions.Default, TestContext.Current.CancellationToken);
		await before.DisposeAsync();
		this.office.SubmitFailure = null;
		DemoOutbox outbox = this.Create();

		// Act — it keeps the wait it was given, so is tried now, which only a started outbox does
		await this.printServices.ApplyAsync(new DemoSettings(), TestContext.Current.CancellationToken);
		await outbox.StartTask;
		await outbox.RetryNowAsync(this.office.Info.Id, TestContext.Current.CancellationToken);
		await TestPrinters.WaitUntilAsync(() => this.office.SubmittedTogether.Count == 1);

		// Assert
		Assert.Single(this.office.SubmittedTogether);
	}

	[Fact]
	public async Task GivenAnotherCopyOfTheDemoWithTheFolderWhenListedThenItIsRefused()
	{
		// Arrange
		DemoOutbox first = this.Create();
		await first.GetJobsAsync(TestContext.Current.CancellationToken);
		DemoOutbox second = this.Create();

		// Act
		Task listed = second.GetJobsAsync(TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<IOException>(() => listed);
	}

	[Fact]
	public async Task GivenThroughTheOutboxWhenPrintedThenTheJobIsQueuedAndSent()
	{
		// Arrange
		DemoOutbox outbox = this.Create();
		SessionJobs jobs = new SessionJobs();
		using PrintTabViewModel tab = new PrintTabViewModel(this.office, TestPrinters.ViewServices(new FakeViewServices(), jobs) with { Outbox = outbox });
		tab.Activate();
		await tab.ActivationTask;
		DemoOutboxTests.TypeText(tab, "Hello");

		// Act
		tab.UseOutbox = true;
		await tab.PrintCommand.ExecuteAsync(null);
		await TestPrinters.WaitUntilAsync(() => this.office.SubmittedTogether.Count == 1);

		// Assert
		Assert.True(tab.HasOutbox);
		Assert.Null(tab.PrintError);
		Assert.StartsWith("Queued as outbox job ", tab.OutboxResult, StringComparison.Ordinal);
		Assert.Equal("Hello", System.Text.Encoding.UTF8.GetString(Assert.Single(Assert.Single(this.office.SubmittedTogether)).Document));
		Assert.Null(tab.LastJob);
		Assert.Empty(jobs.Jobs);
	}

	[Fact]
	public async Task GivenAPrinterThatCantBeReachedWhenPrintedThenSaysTheOutboxCanQueueIt()
	{
		// Arrange
		DemoOutbox outbox = this.Create();
		using PrintTabViewModel tab = new PrintTabViewModel(this.office, TestPrinters.ViewServices(new FakeViewServices()) with { Outbox = outbox });
		tab.Activate();
		await tab.ActivationTask;
		DemoOutboxTests.TypeText(tab, "Hello");
		this.office.SubmitFailure = new PrinterUnreachableException("Could not communicate with the printer.");

		// Act
		await tab.PrintCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(DemoStrings.ErrorUnreachableTitle, tab.PrintError?.Title);
		Assert.Contains("Through the outbox", tab.PrintError?.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAPrinterThatCantBeReachedWhenDescribedThenSaysSo()
	{
		// Act
		ErrorInfo error = ErrorPresenter.Describe(new PrinterUnreachableException("Could not communicate with the printer."));

		// Assert
		Assert.Equal(DemoStrings.ErrorUnreachableTitle, error.Title);
		Assert.Equal("Could not communicate with the printer.", error.Message);
	}

	[Fact]
	public async Task GivenJobsInTheOutboxWhenTheJobsPageOpensThenListsThemNewestFirstAndFollowsThem()
	{
		// Arrange
		this.office.SubmitFailure = new PrinterUnreachableException("Off.");
		DemoOutbox outbox = this.Create();
		OutboxJob first = await outbox.EnqueueAsync(this.office.Info.Id, [DemoOutboxTests.Raw("one")], PrintOptions.Default, TestContext.Current.CancellationToken);
		using JobsPageViewModel page = new JobsPageViewModel(this.printServices, TestPrinters.Settings(new FakeSettingsStore()), new SessionJobs(), outbox);

		// Act
		page.Activate();
		await page.ActivationTask;
		OutboxJob second = await outbox.EnqueueAsync(this.office.Info.Id, [DemoOutboxTests.Raw("two")], PrintOptions.Default, TestContext.Current.CancellationToken);
		await page.OutboxTask;
		OutboxJobRow waiting = page.OutboxJobs[^1];
		await TestPrinters.WaitUntilAsync(() => waiting.DetailText.StartsWith("1 attempt(s)", StringComparison.Ordinal));

		// Assert
		Assert.True(page.HasOutbox);
		Assert.Contains(outbox.Folder, page.OutboxSummary, StringComparison.Ordinal);
		Assert.Equal([second.Id, first.Id], page.OutboxJobs.Select(row => row.Job.Id));
		Assert.Equal(DemoStrings.OutboxStateWaiting, waiting.StateText);
		Assert.True(waiting.CanCancel);
		Assert.True(waiting.CanRetry);
	}

	[Fact]
	public async Task GivenAWaitingJobWhenCanceledOnTheJobsPageThenItIsCanceledAndNeverSent()
	{
		// Arrange
		this.office.SubmitFailure = new PrinterUnreachableException("Off.");
		DemoOutbox outbox = this.Create();
		await outbox.EnqueueAsync(this.office.Info.Id, [DemoOutboxTests.Raw("one")], PrintOptions.Default, TestContext.Current.CancellationToken);
		using JobsPageViewModel page = new JobsPageViewModel(this.printServices, TestPrinters.Settings(new FakeSettingsStore()), new SessionJobs(), outbox);
		page.Activate();
		await page.ActivationTask;
		OutboxJobRow row = Assert.Single(page.OutboxJobs);
		await TestPrinters.WaitUntilAsync(() => row.CanRetry && row.DetailText.StartsWith("1 attempt(s)", StringComparison.Ordinal));

		// Act
		await page.CancelOutboxJobCommand.ExecuteAsync(row);
		this.office.SubmitFailure = null;
		await page.RetryOutboxJobCommand.ExecuteAsync(row);

		// Assert
		Assert.Equal(DemoStrings.OutboxStateCanceled, row.StateText);
		Assert.False(row.CanCancel);
		Assert.True(row.IsSettled);
		Assert.Null(page.OutboxMessage);
		Assert.Empty(this.office.SubmittedTogether);
	}

	[Fact]
	public async Task GivenAnotherCopyOfTheDemoWithTheFolderWhenTheJobsPageOpensThenSaysSo()
	{
		// Arrange
		DemoOutbox first = this.Create();
		await first.GetJobsAsync(TestContext.Current.CancellationToken);
		using JobsPageViewModel page = new JobsPageViewModel(this.printServices, TestPrinters.Settings(new FakeSettingsStore()), new SessionJobs(), this.Create());

		// Act
		page.Activate();
		await page.ActivationTask;

		// Assert
		Assert.Equal(DemoStrings.OutboxUnavailableTitle, page.OutboxMessage?.Title);
		Assert.Empty(page.OutboxJobs);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		foreach (DemoOutbox outbox in this.outboxes)
		{
			outbox.Dispose();
		}

		this.folder.Dispose();
	}

	/// <summary>
	/// A printer that prints text, to the Print tab's options.
	/// </summary>
	/// <returns>The printer.</returns>
	private static FakePrinter Printer()
	{
		FakePrinter printer = TestPrinters.Printer("office");

		printer.Capabilities = new PrinterCapabilities
		{
			MediaSizes = [MediaSize.A4],
			DefaultMediaSize = MediaSize.A4,
			DocumentFormats = [DocumentFormat.Pdf, DocumentFormat.Text],
		};

		return printer;
	}

	/// <summary>
	/// Makes a raw document of ASCII text.
	/// </summary>
	/// <param name="text">What it holds.</param>
	/// <returns>The document.</returns>
	private static PrintContent Raw(string text)
	{
		return PrintContent.FromRaw(new MemoryStream(System.Text.Encoding.ASCII.GetBytes(text)));
	}

	/// <summary>
	/// Types text to print on a Print tab.
	/// </summary>
	/// <param name="tab">The tab.</param>
	/// <param name="text">The text.</param>
	private static void TypeText(PrintTabViewModel tab, string text)
	{
		tab.Content.SelectedKind = tab.Content.Kinds.Single(choice => (ContentKind)choice.Value! == ContentKind.Text);
		tab.Content.UseTypedText = true;
		tab.Content.TypedText = text;
	}

	/// <summary>
	/// Makes the demo's outbox on the test's folder.
	/// </summary>
	/// <returns>The outbox, disposed when the test ends.</returns>
	private DemoOutbox Create()
	{
		DemoOutbox outbox = new DemoOutbox(this.printServices, new DemoPaths(this.folder.FullPath), NullLoggerFactory.Instance);
		this.outboxes.Add(outbox);

		return outbox;
	}
}
