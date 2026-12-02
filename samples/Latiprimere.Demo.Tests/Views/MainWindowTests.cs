using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Demo.Hosting;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.Tests.Fixtures;
using Latiprimere.Demo.ViewModels;
using Latiprimere.Demo.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Latiprimere.Demo.Tests.Views;

// Loads the real window, with the real services but fake printers, on Avalonia's headless platform, so XAML that fails
// to load or bind fails CI on each operating system
public sealed class MainWindowTests
{
	private readonly HeadlessSessionFixture headless; // Avalonia without a screen, shared by the window tests

	public MainWindowTests(HeadlessSessionFixture headless)
	{
		this.headless = headless;
	}

	[Fact]
	public async Task GivenTheDemoWhenItsWindowOpensThenShowsATabForEachPageAndThePrinters()
	{
		await this.headless.Session.Dispatch(
			async () =>
			{
				// Arrange
				using TemporaryDirectory folder = new TemporaryDirectory();
				using IHost host = MainWindowTests.CreateHost(folder);
				MainWindowViewModel viewModel = host.Services.GetRequiredService<MainWindowViewModel>();
				MainWindow window = new MainWindow { DataContext = viewModel };

				// Act
				window.Show();
				await viewModel.InitializeCommand.ExecuteAsync(null);
				await MainWindowTests.SettleAsync(viewModel);

				// Assert
				TabControl pages = Assert.Single(window.GetVisualDescendants().OfType<TabControl>(), tabs => tabs.ItemCount == 4 && tabs.SelectedItem is PageViewModel);
				ListBox printers = Assert.Single(window.GetVisualDescendants().OfType<ListBox>());

				Assert.Equal("Latiprimere Demo", window.Title);
				Assert.Same(viewModel.Pages[0], pages.SelectedItem);
				Assert.Single(window.GetVisualDescendants().OfType<PrintersPageView>());
				Assert.Equal(4, printers.ItemCount);
				Assert.Single(window.GetVisualDescendants().OfType<PrinterDetailView>());
				Assert.Single(window.GetVisualDescendants().OfType<OverviewTabView>());
				Assert.Null(((PrintersPageViewModel)viewModel.Pages[0]).Error);

				window.Close();

				return true;
			},
			TestContext.Current.CancellationToken);
	}

	[Fact]
	public async Task GivenThePrinterShownWhenEachOfItsTabsIsOpenedThenEachShowsItsView()
	{
		await this.headless.Session.Dispatch(
			async () =>
			{
				// Arrange
				using TemporaryDirectory folder = new TemporaryDirectory();
				using IHost host = MainWindowTests.CreateHost(folder);
				MainWindowViewModel viewModel = host.Services.GetRequiredService<MainWindowViewModel>();
				MainWindow window = new MainWindow { DataContext = viewModel };

				window.Show();
				await viewModel.InitializeCommand.ExecuteAsync(null);
				await MainWindowTests.SettleAsync(viewModel);

				PrintersPageViewModel page = (PrintersPageViewModel)viewModel.Pages[0];

				// Act: the Status tab follows the printer until it closes, so it is only shown, not waited for
				page.Detail!.SelectedTab = page.Detail.Tabs[1];
				Dispatcher.UIThread.RunJobs();
				bool status = window.GetVisualDescendants().OfType<StatusTabView>().Any();

				page.Detail.SelectedTab = page.Detail.Tabs[2];
				await page.Detail.SelectedTab.ActivationTask;
				Dispatcher.UIThread.RunJobs();
				bool capabilities = window.GetVisualDescendants().OfType<CapabilitiesTabView>().Any();

				page.Detail.SelectedTab = page.Detail.Tabs[3];
				await page.Detail.SelectedTab.ActivationTask;
				Dispatcher.UIThread.RunJobs();
				bool print = window.GetVisualDescendants().OfType<PrintTabView>().Any();
				bool preview = window.GetVisualDescendants().OfType<PreviewView>().Any();

				// Assert
				Assert.True(status);
				Assert.True(capabilities);
				Assert.True(print);
				Assert.True(preview);
				Assert.Null(page.Detail.SelectedTab.Error);

				window.Close();

				return true;
			},
			TestContext.Current.CancellationToken);
	}

	[Fact]
	public async Task GivenAJobPrintedWhenTheJobsPageIsOpenedThenShowsItsViewAndTheJob()
	{
		await this.headless.Session.Dispatch(
			async () =>
			{
				// Arrange
				using TemporaryDirectory folder = new TemporaryDirectory();
				using IHost host = MainWindowTests.CreateHost(folder);
				MainWindowViewModel viewModel = host.Services.GetRequiredService<MainWindowViewModel>();
				MainWindow window = new MainWindow { DataContext = viewModel };

				window.Show();
				await viewModel.InitializeCommand.ExecuteAsync(null);
				await MainWindowTests.SettleAsync(viewModel);
				host.Services.GetRequiredService<ISessionJobs>().Add(
					new SessionJob(new FakePrintJob("1", "cups:Office"), "Office", "CUPS", "Invoice.pdf", DateTimeOffset.Now));

				// Act: the page follows the job until it closes, so its work is waited for only as far as its printers
				viewModel.SelectedPage = viewModel.Pages[1];
				await viewModel.Pages[1].ActivationTask;
				Dispatcher.UIThread.RunJobs();

				// Assert
				JobsPageViewModel page = Assert.IsType<JobsPageViewModel>(viewModel.Pages[1]);

				Assert.Single(window.GetVisualDescendants().OfType<JobsPageView>());
				Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Invoice.pdf");
				Assert.Equal(2, page.FindPrinters.Count);
				Assert.Null(page.Error);

				viewModel.SelectedPage = viewModel.Pages[0];
				window.Close();

				return true;
			},
			TestContext.Current.CancellationToken);
	}

	private static IHost CreateHost(TemporaryDirectory folder)
	{
		// Fake printers from two print systems, so the test doesn't depend on the machine's
		FakePrinterCatalog catalog = new FakePrinterCatalog();

		catalog.Printers.Add(TestPrinters.Printer("cups:Office", "CUPS"));
		catalog.Printers.Add(TestPrinters.Printer("ipp:Labels", "IPP"));

		return DemoHost.Create(
			new DemoPaths(folder.FullPath),
			services => services.AddSingleton<IPrintServices>(new FakePrintServices(catalog)));
	}

	private static async Task SettleAsync(MainWindowViewModel viewModel)
	{
		// The Printers page reads its list and shows the printer chosen, then the view catches up
		PrintersPageViewModel page = (PrintersPageViewModel)viewModel.Pages[0];

		await page.ActivationTask;
		await page.SelectionTask;
		Dispatcher.UIThread.RunJobs();
	}
}
