using System.Diagnostics;
using Latiprimere.Demo.Diagnostics;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.ViewModels;
using Latiprimere.Demo.ViewModels.Diagnostics;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Diagnostics;

public sealed class DiagnosticsPageViewModelTests
{
	private static readonly ActivitySource Latiprimere = new ActivitySource(LatiprimereTelemetry.Name); // As the catalog's

	[Fact]
	public void GivenEntriesLoggedWhenRefreshedThenListsThemNewestFirstWithTheirCategories()
	{
		// Arrange
		using DiagnosticsTestContext context = new DiagnosticsTestContext();
		using DiagnosticsPageViewModel page = context.CreatePage();

		context.Log("Latiprimere.Ipp.IppPrintSystem", LogLevel.Debug, "first");
		context.Log("Latiprimere.Cups.CupsPrintSystem", LogLevel.Warning, "second");

		// Act
		page.Refresh();

		// Assert
		Assert.Equal(["second", "first"], page.Logs.Entries.Select(entry => entry.Message));
		Assert.Equal(
			["All categories", "Latiprimere.Cups.CupsPrintSystem", "Latiprimere.Ipp.IppPrintSystem"],
			page.Logs.Categories.Select(choice => choice.Text));
		Assert.Null(page.Logs.EmptyText);
		Assert.Null(page.Logs.DroppedText);
	}

	[Fact]
	public void GivenEntriesWhenFilteredByLevelCategoryAndTextThenShowsOnlyThoseThatPass()
	{
		// Arrange
		using DiagnosticsTestContext context = new DiagnosticsTestContext();
		using DiagnosticsPageViewModel page = context.CreatePage();

		context.Log("Latiprimere.Ipp.IppPrintSystem", LogLevel.Debug, "ipp debug");
		context.Log("Latiprimere.Ipp.IppPrintSystem", LogLevel.Warning, "ipp warning about job 42");
		context.Log("Latiprimere.Cups.CupsPrintSystem", LogLevel.Warning, "cups warning");
		page.Refresh();

		// Act
		page.Logs.MinimumLevel = page.Logs.Levels.Single(choice => choice.Level == LogLevel.Warning);
		List<string> byLevel = [.. page.Logs.Entries.Select(entry => entry.Message)];

		page.Logs.SelectedCategory = page.Logs.Categories.Single(choice => choice.Category == "Latiprimere.Ipp.IppPrintSystem");
		List<string> byCategory = [.. page.Logs.Entries.Select(entry => entry.Message)];

		page.Logs.SelectedCategory = page.Logs.Categories[0];
		page.Logs.FilterText = " JOB 42 ";
		List<string> byText = [.. page.Logs.Entries.Select(entry => entry.Message)];

		page.Logs.FilterText = "nothing like it";

		// Assert
		Assert.Equal(["cups warning", "ipp warning about job 42"], byLevel);
		Assert.Equal(["ipp warning about job 42"], byCategory);
		Assert.Equal(["ipp warning about job 42"], byText);
		Assert.Empty(page.Logs.Entries);
		Assert.Equal("Nothing collected matches the filters.", page.Logs.EmptyText);
	}

	[Fact]
	public void GivenAFilterWhenNewEntriesArriveThenShowsOnlyThoseThatPass()
	{
		// Arrange
		using DiagnosticsTestContext context = new DiagnosticsTestContext();
		using DiagnosticsPageViewModel page = context.CreatePage();

		page.Logs.FilterText = "keep";

		// Act
		context.Log("Latiprimere.Test", LogLevel.Information, "keep this");
		context.Log("Latiprimere.Test", LogLevel.Information, "not that");
		page.Refresh();

		// Assert
		Assert.Equal(["keep this"], page.Logs.Entries.Select(entry => entry.Message));
		Assert.Equal(2, page.Logs.Collected.Count);
	}

	[Fact]
	public void GivenMoreEntriesThanAreKeptWhenRefreshedThenShowsTheNewestAndSaysHowManyWereDropped()
	{
		// Arrange
		using DiagnosticsTestContext context = new DiagnosticsTestContext();
		using DiagnosticsPageViewModel page = context.CreatePage();

		context.Log("Latiprimere.Test", LogLevel.Information, "early");
		page.Refresh();

		// Act
		for (int number = 0; number < LogCollector.Capacity + 5; number++)
		{
			context.Log("Latiprimere.Test", LogLevel.Information, "later");
		}

		page.Refresh();

		// Assert
		Assert.Equal(LogCollector.Capacity, page.Logs.Entries.Count);
		Assert.All(page.Logs.Entries, entry => Assert.Equal("later", entry.Message));
		Assert.Equal("6 older entries were dropped, as only the latest are kept.", page.Logs.DroppedText);
	}

	[Fact]
	public async Task GivenEntriesWhenCopiedThenPutsTheChosenOrAllShownOnTheClipboard()
	{
		// Arrange
		using DiagnosticsTestContext context = new DiagnosticsTestContext();
		using DiagnosticsPageViewModel page = context.CreatePage();

		context.Log("Latiprimere.Test", LogLevel.Information, "one");
		context.Log("Latiprimere.Test", LogLevel.Warning, "two");
		page.Refresh();

		bool couldCopyNothing = page.Logs.CopySelectedCommand.CanExecute(null);

		// Act
		page.Logs.SelectedEntry = page.Logs.Entries[1];
		await page.Logs.CopySelectedCommand.ExecuteAsync(null);
		string? chosen = context.View.Copied;

		await page.Logs.CopyAllCommand.ExecuteAsync(null);
		string? all = context.View.Copied;

		// Assert
		Assert.False(couldCopyNothing);
		Assert.EndsWith("Information Latiprimere.Test: one", chosen, StringComparison.Ordinal);
		Assert.Equal(2, all!.Split(Environment.NewLine).Length);
		Assert.Contains("Warning Latiprimere.Test: two", all.Split(Environment.NewLine)[0], StringComparison.Ordinal);
	}

	[Fact]
	public void GivenEntriesWhenClearedThenForgetsThemHereAndWhereTheyWereCollected()
	{
		// Arrange
		using DiagnosticsTestContext context = new DiagnosticsTestContext();
		using DiagnosticsPageViewModel page = context.CreatePage();

		context.Log("Latiprimere.Test", LogLevel.Information, "one");
		page.Refresh();
		page.Logs.SelectedEntry = page.Logs.Entries[0];

		// Act
		page.Logs.ClearCommand.Execute(null);
		page.Refresh();

		// Assert
		Assert.Empty(page.Logs.Entries);
		Assert.Null(page.Logs.SelectedEntry);
		Assert.Empty(context.Logs.Entries.ReadAfter(0).Entries);
		Assert.Equal("Nothing has been logged yet.", page.Logs.EmptyText);
	}

	[Fact]
	public void GivenSpansWhenFilteredByAJobsIdThenShowsItsSpans()
	{
		// Arrange
		using DiagnosticsTestContext context = new DiagnosticsTestContext();
		using DiagnosticsPageViewModel page = context.CreatePage();
		string printerId = "ipp:" + Guid.NewGuid().ToString("N");

		DiagnosticsPageViewModelTests.EndSpan("latiprimere.catalog.list", printerId, jobId: null);
		DiagnosticsPageViewModelTests.EndSpan("latiprimere.job.submit", printerId, jobId: "job-" + printerId);
		page.Refresh();

		// Act
		page.Traces.FilterText = "job-" + printerId;

		// Assert
		SpanRecord span = Assert.Single(page.Traces.Entries);

		Assert.Equal("latiprimere.job.submit", span.Name);
		Assert.Equal(2, page.Traces.Collected.Count(candidate => candidate.PrinterId == printerId));
	}

	[Fact]
	public async Task GivenAnInstrumentWhenRefreshedThenShowsARowForEachSetOfTagsAndOneBeforeItMeasures()
	{
		// Arrange
		using DiagnosticsTestContext context = new DiagnosticsTestContext();
		using DiagnosticsPageViewModel page = context.CreatePage();
		MetricInstrument counter = new MetricInstrument("test.finished." + Guid.NewGuid().ToString("N"), "{job}", "Jobs finished.", InstrumentKind.Counter);
		MetricInstrument quiet = new MetricInstrument("test.quiet." + Guid.NewGuid().ToString("N"), "s", "Nothing yet.", InstrumentKind.Histogram);

		context.Metrics.Record(counter, 1, [new TelemetryTag("latiprimere.job.state", "completed")]);
		context.Metrics.Record(counter, 1, [new TelemetryTag("latiprimere.job.state", "completed")]);
		context.Metrics.Record(quiet, 1, []);
		context.Metrics.Clear();
		context.Metrics.Record(counter, 1, [new TelemetryTag("latiprimere.job.state", "aborted")]);

		// Act
		page.Refresh();
		page.Metrics.FilterText = counter.Name;
		List<MetricRow> filtered = [.. page.Metrics.Rows];

		page.Metrics.FilterText = string.Empty;
		page.Metrics.SelectedRow = page.Metrics.Rows.Single(row => row.Instrument.Name == counter.Name);
		await page.Metrics.CopySelectedCommand.ExecuteAsync(null);

		// Assert
		MetricRow row = Assert.Single(filtered);
		MetricRow nothing = Assert.Single(page.Metrics.Rows, candidate => candidate.Instrument.Name == quiet.Name);

		Assert.Equal("latiprimere.job.state=aborted", row.TagsText);
		Assert.Equal("Total 1", row.ValuesText);
		Assert.Equal("Nothing measured yet", nothing.ValuesText);
		Assert.Equal($"{counter.Name} ({{job}}) [latiprimere.job.state=aborted]: Total 1", context.View.Copied);
	}

	[Fact]
	public async Task GivenThePrintersPagesChoiceWhenThePageOpensThenTheHealthTabStartsAtThatPrinter()
	{
		// Arrange
		using DiagnosticsTestContext context = new DiagnosticsTestContext();

		context.Catalog.Printers.Add(TestPrinters.Printer("cups:Office"));
		context.Catalog.Printers.Add(TestPrinters.Printer("ipp:Labels", "IPP"));
		await context.Settings.SaveAsync(new DemoSettings { LastPrinterId = "ipp:Labels" }, TestContext.Current.CancellationToken);

		using DiagnosticsPageViewModel page = context.CreatePage();

		// Act
		page.Activate();
		await page.Health.PrintersTask;
		page.Deactivate();

		// Assert
		Assert.Equal(["cups:Office (CUPS)", "ipp:Labels (IPP)"], page.Health.Printers.Select(choice => choice.Text));
		Assert.Equal("ipp:Labels", page.Health.SelectedPrinter?.Id);
	}

	[Fact]
	public async Task GivenAPrinterPickedWhenThePageOpensAgainThenKeepsItUnlessAnotherWasChosenOnThePrintersPage()
	{
		// Arrange
		using DiagnosticsTestContext context = new DiagnosticsTestContext();

		context.Catalog.Printers.Add(TestPrinters.Printer("cups:Office"));
		context.Catalog.Printers.Add(TestPrinters.Printer("ipp:Labels", "IPP"));
		context.Catalog.Printers.Add(TestPrinters.Printer("ipp:Photo", "IPP"));
		await context.Settings.SaveAsync(new DemoSettings { LastPrinterId = "ipp:Labels" }, TestContext.Current.CancellationToken);

		using DiagnosticsPageViewModel page = context.CreatePage();

		page.Activate();
		await page.Health.PrintersTask;
		page.Health.SelectedPrinter = page.Health.Printers[0];
		page.Deactivate();

		// Act
		page.Activate();
		string? kept = page.Health.SelectedPrinter?.Id;
		page.Deactivate();

		await context.Settings.SaveAsync(new DemoSettings { LastPrinterId = "ipp:Photo" }, TestContext.Current.CancellationToken);
		page.Activate();
		string? followed = page.Health.SelectedPrinter?.Id;
		page.Deactivate();

		// Assert
		Assert.Equal("cups:Office", kept);
		Assert.Equal("ipp:Photo", followed);
		Assert.Equal(1, context.Catalog.ListingCount);
	}

	[Fact]
	public async Task GivenAPrinterWhenCheckedThenShowsTheResultAndCopiesIt()
	{
		// Arrange
		using DiagnosticsTestContext context = new DiagnosticsTestContext();

		context.Catalog.Printers.Add(TestPrinters.Printer("cups:Office"));

		using DiagnosticsPageViewModel page = context.CreatePage();

		page.Activate();
		await page.Health.PrintersTask;

		// Act
		await page.Health.CheckCommand.ExecuteAsync(null);
		await page.Health.CopyCommand.ExecuteAsync(null);
		page.Deactivate();

		// Assert
		Assert.Equal(HealthStatus.Healthy, page.Health.Result?.Status);
		Assert.False(page.Health.IsChecking);
		Assert.StartsWith("latiprimere:cups:Office: Healthy", context.View.Copied, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenAResultWhenAnotherPrinterIsPickedThenTheResultIsClearedAndShowsAgainForTheNextCheck()
	{
		// Arrange
		using DiagnosticsTestContext context = new DiagnosticsTestContext();

		context.Catalog.Printers.Add(TestPrinters.Printer("cups:Office"));
		context.Catalog.Printers.Add(TestPrinters.Printer("ipp:Labels", "IPP"));

		using DiagnosticsPageViewModel page = context.CreatePage();

		page.Activate();
		await page.Health.PrintersTask;
		page.Health.SelectedPrinter = page.Health.Printers[0];
		await page.Health.CheckCommand.ExecuteAsync(null);

		// Act
		page.Health.SelectedPrinter = page.Health.Printers[1];

		HealthCheckOutcome? afterPicking = page.Health.Result;
		bool canCopyAfterPicking = page.Health.CopyCommand.CanExecute(null);

		await page.Health.CheckCommand.ExecuteAsync(null);
		page.Deactivate();

		// Assert
		Assert.Null(afterPicking);
		Assert.False(canCopyAfterPicking);
		Assert.Equal("latiprimere:ipp:Labels", page.Health.Result?.CheckName);
	}

	[Fact]
	public async Task GivenThePrintSystemsRebuiltWhenThePageIsOpenThenReadsThePrintersAgain()
	{
		// Arrange
		using DiagnosticsTestContext context = new DiagnosticsTestContext();

		context.Catalog.Printers.Add(TestPrinters.Printer("cups:Office"));

		using DiagnosticsPageViewModel page = context.CreatePage();

		page.Activate();
		await page.Health.PrintersTask;

		// Act
		context.Catalog.Printers.Add(TestPrinters.Printer("ipp:Labels", "IPP"));
		await context.PrintServices.ApplyAsync(new DemoSettings(), TestContext.Current.CancellationToken);
		await page.Health.PrintersTask;
		page.Deactivate();

		// Assert
		Assert.Equal(2, page.Health.Printers.Count);
		Assert.Equal(2, context.Catalog.ListingCount);
	}

	[Fact]
	public async Task GivenListingFailsWhenThePageOpensThenTheHealthTabExplainsAndTriesAgainNextTime()
	{
		// Arrange
		using DiagnosticsTestContext context = new DiagnosticsTestContext();

		context.Catalog.ListingFailure = new PrintSystemUnavailableException("No print system.");

		using DiagnosticsPageViewModel page = context.CreatePage();

		// Act
		page.Activate();
		await page.Health.PrintersTask;
		page.Deactivate();

		context.Catalog.ListingFailure = null;
		context.Catalog.Printers.Add(TestPrinters.Printer("cups:Office"));
		page.Activate();
		await page.Health.PrintersTask;
		page.Deactivate();

		// Assert
		Assert.Null(page.Health.Error);
		Assert.Single(page.Health.Printers);
		Assert.Equal(2, context.Catalog.ListingCount);
	}

	[Fact]
	public async Task GivenThePageOpenWhenSomethingIsLoggedThenListsItWithoutBeingAsked()
	{
		// Arrange
		using DiagnosticsTestContext context = new DiagnosticsTestContext();
		using DiagnosticsPageViewModel page = context.CreatePage();

		// Act
		page.Activate();
		context.Log("Latiprimere.Test", LogLevel.Information, "while open");
		await TestPrinters.WaitUntilAsync(() => page.Logs.Entries.Count == 1);
		page.Deactivate();

		// Assert
		Assert.Equal("while open", page.Logs.Entries[0].Message);
	}

	private static void EndSpan(string name, string printerId, string? jobId)
	{
		using Activity? span = DiagnosticsPageViewModelTests.Latiprimere.StartActivity(name);

		span?.SetTag("latiprimere.printer.id", printerId);
		span?.SetTag("latiprimere.job.id", jobId);
	}

	/// <summary>
	/// The page's collectors, a fake catalog, clipboard and settings.
	/// </summary>
	private sealed class DiagnosticsTestContext : IDisposable
	{
		public DiagnosticsTestContext()
		{
			this.PrintServices = new FakePrintServices(this.Catalog);
			this.Settings = TestPrinters.Settings(new FakeSettingsStore());
		}

		public LogCollector Logs { get; } = new LogCollector();

		public SpanCollector Spans { get; } = new SpanCollector();

		public MetricCollector Metrics { get; } = new MetricCollector();

		public FakeViewServices View { get; } = new FakeViewServices();

		public FakePrinterCatalog Catalog { get; } = new FakePrinterCatalog();

		public FakePrintServices PrintServices { get; }

		public CurrentSettings Settings { get; }

		public DiagnosticsPageViewModel CreatePage()
		{
			return new DiagnosticsPageViewModel(
				this.Logs,
				this.Spans,
				this.Metrics,
				new PrinterHealthCheckRunner(NullLoggerFactory.Instance),
				this.PrintServices,
				this.Settings,
				this.View);
		}

		public void Log(string category, LogLevel level, string message)
		{
			this.Logs.CreateLogger(category).Log(level, new EventId(1), message, null, (state, _) => state);
		}

		public void Dispose()
		{
			this.Spans.Dispose();
			this.Metrics.Dispose();
		}
	}
}
