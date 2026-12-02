using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.ViewModels;
using Latiprimere.Demo.ViewModels.Printers;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels;

public sealed class PrintersPageViewModelTests
{
	[Fact]
	public async Task GivenPrintersFromTwoPrintSystemsWhenOpenedThenGroupsThemUnderEachPrintSystem()
	{
		// Arrange
		FakePrinterCatalog catalog = new FakePrinterCatalog();

		catalog.Printers.Add(TestPrinters.Printer("cups:Office", "CUPS"));
		catalog.Printers.Add(TestPrinters.Printer("ipp:Office", "IPP"));
		catalog.Printers.Add(TestPrinters.Printer("cups:Labels", "CUPS"));

		using PrintersPageViewModel page = TestPrinters.Page(catalog);

		// Act
		await PrintersPageViewModelTests.OpenAsync(page);

		// Assert
		Assert.Equal(PrinterListState.Loaded, page.ListState);

		Assert.Equal(
			["CUPS", "cups:Office", "cups:Labels", "IPP", "ipp:Office"],
			page.Entries.Select(entry => entry switch
			{
				PrinterGroupHeaderViewModel header => header.Title,
				PrinterItemViewModel printer => printer.Id,
				_ => "?",
			}));

		Assert.All(page.Entries.OfType<PrinterGroupHeaderViewModel>(), header => Assert.False(header.IsSelectable));
	}

	[Fact]
	public async Task GivenASkippedPrintSystemWhenOpenedThenSaysWhyItWasSkipped()
	{
		// Arrange
		FakePrinterCatalog catalog = new FakePrinterCatalog();

		catalog.Printers.Add(TestPrinters.Printer("ipp:Office", "IPP"));
		catalog.Skipped.Add(new SkippedPrintSystem { PrintSystemName = "CUPS", Exception = new PrintException("CUPS isn't running.") });

		using PrintersPageViewModel page = TestPrinters.Page(catalog);

		// Act
		await PrintersPageViewModelTests.OpenAsync(page);

		// Assert
		SkippedPrintSystemViewModel skipped = Assert.Single(page.SkippedPrintSystems);

		Assert.Contains("CUPS", skipped.Text, StringComparison.Ordinal);
		Assert.Contains("CUPS isn't running.", skipped.Text, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenNoPrintersWhenOpenedThenSaysNoneWereFound()
	{
		// Arrange
		using PrintersPageViewModel page = TestPrinters.Page(new FakePrinterCatalog());

		// Act
		await PrintersPageViewModelTests.OpenAsync(page);

		// Assert
		Assert.Equal(PrinterListState.Empty, page.ListState);
		Assert.NotNull(page.ListMessage);
		Assert.Empty(page.Entries);
		Assert.Null(page.Detail);
	}

	[Fact]
	public async Task GivenNoPrintSystemWhenOpenedThenSaysNoneIsAvailable()
	{
		// Arrange
		FakePrinterCatalog catalog = new FakePrinterCatalog { ListingFailure = new PrintSystemUnavailableException() };
		using PrintersPageViewModel page = TestPrinters.Page(catalog);

		// Act
		await PrintersPageViewModelTests.OpenAsync(page);

		// Assert
		Assert.Equal(PrinterListState.NoPrintSystem, page.ListState);
		Assert.NotNull(page.ListMessage);
	}

	[Fact]
	public async Task GivenAListingThatFailsWhenOpenedThenShowsTheFailure()
	{
		// Arrange
		FakePrinterCatalog catalog = new FakePrinterCatalog { ListingFailure = new PrintException("Every print system failed.") };
		using PrintersPageViewModel page = TestPrinters.Page(catalog);

		// Act
		await PrintersPageViewModelTests.OpenAsync(page);

		// Assert
		Assert.Equal(PrinterListState.Failed, page.ListState);
		Assert.Equal("Every print system failed.", page.ListMessage?.Message);
	}

	[Fact]
	public async Task GivenAPrinterChosenBeforeWhenOpenedThenChoosesItAgain()
	{
		// Arrange
		FakePrinterCatalog catalog = PrintersPageViewModelTests.ThreePrinters();
		FakeSettingsStore store = new FakeSettingsStore
		{
			LoadResult = new SettingsLoadResult(new DemoSettings { LastPrinterId = "third" }, SettingsLoadOutcome.Loaded),
		};

		CurrentSettings settings = TestPrinters.Settings(store);

		catalog.DefaultPrinterId = "second";
		await settings.LoadAsync(TestContext.Current.CancellationToken);

		using PrintersPageViewModel page = TestPrinters.Page(catalog, settings);

		// Act
		await PrintersPageViewModelTests.OpenAsync(page);

		// Assert
		Assert.Equal("third", (page.SelectedEntry as PrinterItemViewModel)?.Id);
		Assert.Equal("third", page.Detail?.Name);
	}

	[Fact]
	public async Task GivenNoPrinterChosenBeforeWhenOpenedThenChoosesTheCatalogsDefault()
	{
		// Arrange
		FakePrinterCatalog catalog = PrintersPageViewModelTests.ThreePrinters();

		catalog.DefaultPrinterId = "second";

		using PrintersPageViewModel page = TestPrinters.Page(catalog);

		// Act
		await PrintersPageViewModelTests.OpenAsync(page);

		// Assert
		Assert.Equal("second", page.Detail?.Name);
	}

	[Fact]
	public async Task GivenNoDefaultPrinterWhenOpenedThenChoosesTheFirst()
	{
		// Arrange
		using PrintersPageViewModel page = TestPrinters.Page(PrintersPageViewModelTests.ThreePrinters());

		// Act
		await PrintersPageViewModelTests.OpenAsync(page);

		// Assert
		Assert.Equal("first", page.Detail?.Name);
		Assert.True(page.Detail?.IsActive);
	}

	[Fact]
	public async Task GivenAPrinterChosenWhenShownThenItIsRememberedForNextTime()
	{
		// Arrange
		FakeSettingsStore store = new FakeSettingsStore();
		using PrintersPageViewModel page = TestPrinters.Page(PrintersPageViewModelTests.ThreePrinters(), TestPrinters.Settings(store));

		await PrintersPageViewModelTests.OpenAsync(page);

		// Act
		page.SelectedEntry = page.Entries.OfType<PrinterItemViewModel>().Last();
		await page.SelectionTask;

		// Assert
		Assert.Equal("third", store.Saved[^1].LastPrinterId);
		Assert.Equal("third", page.Detail?.Name);
	}

	[Fact]
	public async Task GivenAPrinterGoneWhenChosenThenSaysSoAndReadsTheListAgain()
	{
		// Arrange
		FakePrinterCatalog catalog = PrintersPageViewModelTests.ThreePrinters();
		using PrintersPageViewModel page = TestPrinters.Page(catalog);

		await PrintersPageViewModelTests.OpenAsync(page);
		catalog.Gone.Add("third");

		// Act
		page.SelectedEntry = page.Entries.OfType<PrinterItemViewModel>().Last();
		await page.SelectionTask;

		// Assert
		Assert.Equal(2, catalog.ListingCount);
		Assert.NotNull(page.SelectionMessage);
		Assert.Equal("first", page.Detail?.Name);
	}

	[Fact]
	public async Task GivenTheListShownWhenThePrintSystemsAreRebuiltThenReadsItAgain()
	{
		// Arrange
		FakePrinterCatalog catalog = PrintersPageViewModelTests.ThreePrinters();
		FakePrintServices services = new FakePrintServices(catalog);
		CurrentSettings settings = TestPrinters.Settings(new FakeSettingsStore());
		FakeViewServices view = new FakeViewServices();
		using PrintersPageViewModel page = new PrintersPageViewModel(services, settings, view, view, view, view, new SessionJobs());

		page.Activate();
		await page.ActivationTask;
		await page.SelectionTask;

		// Act
		await services.ApplyAsync(new DemoSettings(), TestContext.Current.CancellationToken);
		await TestPrinters.WaitUntilAsync(() => page.Detail != null);

		// Assert
		Assert.Equal(2, catalog.ListingCount);
	}

	[Fact]
	public async Task GivenThePageClosedWhenThePrintSystemsAreRebuiltThenReadsTheListWhenItOpensAgain()
	{
		// Arrange
		FakePrinterCatalog catalog = PrintersPageViewModelTests.ThreePrinters();
		FakePrintServices services = new FakePrintServices(catalog);
		CurrentSettings settings = TestPrinters.Settings(new FakeSettingsStore());
		FakeViewServices view = new FakeViewServices();
		using PrintersPageViewModel page = new PrintersPageViewModel(services, settings, view, view, view, view, new SessionJobs());

		page.Activate();
		await page.ActivationTask;
		page.Deactivate();

		// Act
		await services.ApplyAsync(new DemoSettings(), TestContext.Current.CancellationToken);
		int whileClosed = catalog.ListingCount;

		page.Activate();
		await page.ActivationTask;

		// Assert
		Assert.Equal(1, whileClosed);
		Assert.Equal(2, catalog.ListingCount);
	}

	private static FakePrinterCatalog ThreePrinters()
	{
		FakePrinterCatalog catalog = new FakePrinterCatalog();

		catalog.Printers.Add(TestPrinters.Printer("first"));
		catalog.Printers.Add(TestPrinters.Printer("second"));
		catalog.Printers.Add(TestPrinters.Printer("third"));

		return catalog;
	}

	private static async Task OpenAsync(PrintersPageViewModel page)
	{
		page.Activate();
		await page.ActivationTask;
		await page.SelectionTask;
	}
}
