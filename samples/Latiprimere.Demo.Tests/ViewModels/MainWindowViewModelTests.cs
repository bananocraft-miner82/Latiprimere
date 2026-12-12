using Latiprimere.Demo.Diagnostics;
using Latiprimere.Demo.Hosting;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels;

public sealed class MainWindowViewModelTests
{
	private static readonly AppInfo TestAppInfo = new AppInfo("11.0.13-preview", "Test OS 1.0", "X64", ".NET 10.0.0");

	// Listeners for the Diagnostics page, shared by the tests here, which don't read them
	private static readonly SpanCollector Spans = new SpanCollector();
	private static readonly MetricCollector Metrics = new MetricCollector();

	[Fact]
	public void GivenAppInfoWhenCreatedThenTheStatusBarGivesItAll()
	{
		// Arrange
		FakeSettingsStore store = new FakeSettingsStore();

		// Act
		MainWindowViewModel viewModel = MainWindowViewModelTests.Create(store, new FakePrintServices());

		// Assert
		Assert.Equal("Latiprimere 11.0.13-preview · Test OS 1.0 (X64) · .NET 10.0.0", viewModel.StatusText);
	}

	[Fact]
	public void GivenANewWindowWhenCreatedThenNoPageIsOpenYet()
	{
		// Arrange
		FakeSettingsStore store = new FakeSettingsStore();

		// Act
		MainWindowViewModel viewModel = MainWindowViewModelTests.Create(store, new FakePrintServices());

		// Assert
		Assert.Null(viewModel.SelectedPage);
		Assert.All(viewModel.Pages, page => Assert.False(page.IsActive));
	}

	[Fact]
	public async Task GivenSavedSettingsWhenInitializedThenAppliesThemAndOpensTheFirstPage()
	{
		// Arrange
		DemoSettings saved = new DemoSettings { PrintSystems = new PrintSystemSettings { UseCups = false } };
		FakeSettingsStore store = new FakeSettingsStore
		{
			LoadResult = new SettingsLoadResult(saved, SettingsLoadOutcome.Loaded),
		};
		FakePrintServices printServices = new FakePrintServices();
		MainWindowViewModel viewModel = MainWindowViewModelTests.Create(store, printServices);

		// Act
		await viewModel.InitializeCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal([saved], printServices.Applied);
		Assert.Same(viewModel.Pages[0], viewModel.SelectedPage);
		Assert.True(viewModel.Pages[0].IsActive);
		Assert.Null(viewModel.Notice);
	}

	[Fact]
	public async Task GivenSettingsSetAsideWhenInitializedThenSaysWhereTheOldFileIs()
	{
		// Arrange
		FakeSettingsStore store = new FakeSettingsStore
		{
			LoadResult = new SettingsLoadResult(new DemoSettings(), SettingsLoadOutcome.SetAside, "/data/settings.json.bad"),
		};
		MainWindowViewModel viewModel = MainWindowViewModelTests.Create(store, new FakePrintServices());

		// Act
		await viewModel.InitializeCommand.ExecuteAsync(null);

		// Assert
		Assert.NotNull(viewModel.Notice);
		Assert.Contains("/data/settings.json.bad", viewModel.Notice, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenUnreadableSettingsWhenInitializedThenShowsANotice()
	{
		// Arrange
		FakeSettingsStore store = new FakeSettingsStore
		{
			LoadResult = new SettingsLoadResult(new DemoSettings(), SettingsLoadOutcome.Unreadable),
		};
		MainWindowViewModel viewModel = MainWindowViewModelTests.Create(store, new FakePrintServices());

		// Act
		await viewModel.InitializeCommand.ExecuteAsync(null);

		// Assert
		Assert.False(string.IsNullOrEmpty(viewModel.Notice));
	}

	[Fact]
	public async Task GivenANoticeWhenDismissedThenClearsIt()
	{
		// Arrange
		FakeSettingsStore store = new FakeSettingsStore
		{
			LoadResult = new SettingsLoadResult(new DemoSettings(), SettingsLoadOutcome.Unreadable),
		};
		MainWindowViewModel viewModel = MainWindowViewModelTests.Create(store, new FakePrintServices());

		await viewModel.InitializeCommand.ExecuteAsync(null);

		// Act
		viewModel.DismissNoticeCommand.Execute(null);

		// Assert
		Assert.Null(viewModel.Notice);
	}

	[Fact]
	public async Task GivenAnOpenPageWhenAnotherIsSelectedThenClosesTheFirstAndOpensTheOther()
	{
		// Arrange
		MainWindowViewModel viewModel = MainWindowViewModelTests.Create(new FakeSettingsStore(), new FakePrintServices());

		await viewModel.InitializeCommand.ExecuteAsync(null);

		PageViewModel first = viewModel.Pages[0];
		PageViewModel second = viewModel.Pages[1];

		// Act
		viewModel.SelectedPage = second;

		// Assert
		Assert.False(first.IsActive);
		Assert.True(second.IsActive);
	}

	[Fact]
	public async Task GivenAPageChosenBeforeTheDemoStartedWhenStartedThenItOpensOnlyThen()
	{
		// Arrange — the window's tabs choose their first page as soon as they have pages, before the settings are read
		FakePrintServices printServices = new FakePrintServices();
		MainWindowViewModel viewModel = MainWindowViewModelTests.Create(new FakeSettingsStore(), printServices);

		viewModel.SelectedPage = viewModel.Pages[0];

		bool openBeforeStarting = viewModel.Pages[0].IsActive;

		// Act
		await viewModel.InitializeCommand.ExecuteAsync(null);

		// Assert
		Assert.False(openBeforeStarting);
		Assert.True(viewModel.Pages[0].IsActive);
		Assert.Single(printServices.Applied);
	}

	[Fact]
	public void GivenAnotherPageOpenWhenTheDesignerOffersATemplateThenThePrintersPageOpens()
	{
		// Arrange
		CurrentSettings settings = TestPrinters.Settings(new FakeSettingsStore());
		FakePrintServices printServices = new FakePrintServices();
		FakeViewServices view = new FakeViewServices();
		DesignHandoff handoff = new DesignHandoff();
		PageViewModel[] pages =
		[
			new PrintersPageViewModel(printServices, settings, view, view, view, view, new SessionJobs(), handoff),
			new DesignerPageViewModel(TestPrinters.Paths, view, handoff),
		];
		MainWindowViewModel viewModel = new MainWindowViewModel(settings, printServices, pages, MainWindowViewModelTests.TestAppInfo, TestPrinters.Prompts(settings, printServices), handoff);
		viewModel.SelectedPage = pages[1];

		// Act
		handoff.Offer(Path.Combine(TestPrinters.Paths.DataDirectory, DesignerPageViewModel.DesignedFileName));

		// Assert
		Assert.Same(pages[0], viewModel.SelectedPage);
	}

	private static MainWindowViewModel Create(FakeSettingsStore store, FakePrintServices printServices)
	{
		CurrentSettings settings = TestPrinters.Settings(store);
		FakeViewServices view = new FakeViewServices();
		PageViewModel[] pages =
		[
			new PrintersPageViewModel(printServices, settings, view, view, view, view, new SessionJobs()),
			new JobsPageViewModel(printServices, settings, new SessionJobs()),
			new SettingsPageViewModel(TestPrinters.Changes(settings, printServices), printServices, new SessionPasswords(), TestPrinters.Paths),
			new DiagnosticsPageViewModel(
				new LogCollector(),
				MainWindowViewModelTests.Spans,
				MainWindowViewModelTests.Metrics,
				new PrinterHealthCheckRunner(NullLoggerFactory.Instance),
				printServices,
				settings,
				view),
		];

		return new MainWindowViewModel(settings, printServices, pages, MainWindowViewModelTests.TestAppInfo, TestPrinters.Prompts(settings, printServices));
	}
}
