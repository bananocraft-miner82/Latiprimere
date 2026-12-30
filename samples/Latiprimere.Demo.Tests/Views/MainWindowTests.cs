using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Demo.Hosting;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Scanning;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.Tests.Fixtures;
using Latiprimere.Demo.ViewModels;
using Latiprimere.Demo.ViewModels.Prompts;
using Latiprimere.Demo.ViewModels.Printers;
using Latiprimere.Demo.ViewModels.Printing;
using Latiprimere.Demo.Views;
using Latiprimere.Dialogs.Avalonia;
using Latiprimere.Rendering.Pdfium;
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
				TabControl pages = Assert.Single(window.GetVisualDescendants().OfType<TabControl>(), tabs => tabs.ItemCount == 6 && tabs.SelectedItem is PageViewModel);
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
				bool preview = window.GetVisualDescendants().OfType<PrintPreviewView>().Any();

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

	[Fact]
	public async Task GivenTheSettingsPageWhenOpenedThenShowsEachPrintSystemsSectionAndAppliesAnEdit()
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

				// Act
				viewModel.SelectedPage = viewModel.Pages[4];
				await viewModel.Pages[4].ActivationTask;
				Dispatcher.UIThread.RunJobs();

				SettingsPageViewModel page = Assert.IsType<SettingsPageViewModel>(viewModel.Pages[4]);

				page.Ipp.DiscoveryDuration.Value = 1;
				await page.ApplyCommand.ExecuteAsync(null);
				Dispatcher.UIThread.RunJobs();

				// Assert
				Assert.Single(window.GetVisualDescendants().OfType<SettingsPageView>());
				Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Network printers (IPP)");
				Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "PDFium");
				Assert.Equal(TimeSpan.FromSeconds(1), host.Services.GetRequiredService<ICurrentSettings>().Current.Ipp.DiscoveryDuration);
				Assert.False(page.IsDirty);
				Assert.Null(page.Error);

				viewModel.SelectedPage = viewModel.Pages[0];
				window.Close();

				return true;
			},
			TestContext.Current.CancellationToken);
	}

	[Fact]
	public async Task GivenAPrintSystemSkippedForWantOfAPasswordWhenItsButtonIsPressedThenTheSignInPromptOpensOverTheWindow()
	{
		await this.headless.Session.Dispatch(
			async () =>
			{
				// Arrange: a print system that asked for a password, so the Printers page offers to sign in
				using TemporaryDirectory folder = new TemporaryDirectory();
				FakePrinterCatalog catalog = new FakePrinterCatalog();

				catalog.Printers.Add(TestPrinters.Printer("ipp:Labels", "IPP"));
				catalog.Skipped.Add(new SkippedPrintSystem { PrintSystemName = "CUPS", Exception = new PrintAuthenticationException("CUPS asked for a password.") });

				using IHost host = MainWindowTests.CreateHost(folder, catalog);
				MainWindowViewModel viewModel = host.Services.GetRequiredService<MainWindowViewModel>();
				MainWindow window = new MainWindow { DataContext = viewModel };

				window.Show();
				await viewModel.InitializeCommand.ExecuteAsync(null);
				await MainWindowTests.SettleAsync(viewModel);

				Button signIn = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button => Equals(button.Content, "Sign in…"));

				// Act
				signIn.Command?.Execute(signIn.CommandParameter);
				Dispatcher.UIThread.RunJobs();

				// Assert
				SignInPromptViewModel prompt = Assert.IsType<SignInPromptViewModel>(viewModel.Prompts.Current);

				Assert.Equal(PrintSystemScope.CupsServer, prompt.Target.Scope);
				Assert.Single(window.GetVisualDescendants().OfType<SignInPromptView>());

				prompt.CancelCommand.Execute(null);
				Dispatcher.UIThread.RunJobs();

				Assert.Null(viewModel.Prompts.Current);
				Assert.Empty(window.GetVisualDescendants().OfType<SignInPromptView>());

				window.Close();

				return true;
			},
			TestContext.Current.CancellationToken);
	}

	[Fact]
	public async Task GivenThePrintersPageWhenAddAPrinterIsPressedThenItsPromptOpensOverTheWindow()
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

				Button add = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button => Equals(button.Content, "Add a printer…"));

				// Act
				add.Command?.Execute(add.CommandParameter);
				Dispatcher.UIThread.RunJobs();

				// Assert
				Assert.IsType<AddPrinterPromptViewModel>(viewModel.Prompts.Current);
				Assert.Single(window.GetVisualDescendants().OfType<AddPrinterPromptView>());

				window.Close();

				return true;
			},
			TestContext.Current.CancellationToken);
	}

	[Fact]
	public async Task GivenTheDemoStartedWhenTheDiagnosticsPageIsOpenedThenShowsItsViewWithEachTab()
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

				DiagnosticsPageViewModel page = Assert.IsType<DiagnosticsPageViewModel>(viewModel.Pages[5]);

				// Act: the page refreshes until it closes, so it is only shown, not waited for; each tab is opened
				viewModel.SelectedPage = page;
				await page.Health.PrintersTask;
				page.Refresh();
				Dispatcher.UIThread.RunJobs();

				TabControl tabs = Assert.Single(window.GetVisualDescendants().OfType<DiagnosticsPageView>()).GetVisualDescendants().OfType<TabControl>().First();
				List<string> headers = [.. tabs.Items.OfType<TabItem>().Select(tab => (string)tab.Header!)];

				for (int index = 0; index < tabs.ItemCount; index++)
				{
					tabs.SelectedIndex = index;
					Dispatcher.UIThread.RunJobs();
				}

				// Assert
				Assert.Equal(["Logs", "Traces", "Metrics", "Health"], headers);
				Assert.Equal(2, page.Health.Printers.Count);
				Assert.Contains(window.GetVisualDescendants().OfType<Button>(), button => Equals(button.Content, "Check"));
				Assert.Null(page.Error);

				viewModel.SelectedPage = viewModel.Pages[0];
				window.Close();

				return true;
			},
			TestContext.Current.CancellationToken);
	}

	[Fact]
	public async Task GivenAScannerWhenTheScanPageIsOpenedAndUsedThenShowsItsViewAndThePage()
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

				// Act
				ScanPageViewModel page = Assert.IsType<ScanPageViewModel>(viewModel.Pages[3]);
				viewModel.SelectedPage = page;
				await page.ActivationTask;
				await page.SelectionTask;
				await page.ScanCommand.ExecuteAsync(null);
				Dispatcher.UIThread.RunJobs();

				// Assert
				ScanPageView shown = Assert.Single(window.GetVisualDescendants().OfType<ScanPageView>());
				Assert.Equal(4, shown.GetVisualDescendants().OfType<ComboBox>().Count());
				Assert.Contains(shown.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Hall");
				Assert.Contains(shown.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == page.Result && text.IsVisible);
				Assert.Null(page.Error);

				viewModel.SelectedPage = viewModel.Pages[0];
				window.Close();

				return true;
			},
			TestContext.Current.CancellationToken);
	}

	[Fact]
	public async Task GivenTextTypedWhenPreviewedAndPrintedWithTheDialogThenItsPagesAreShownAndThePrinterGetsIt()
	{
		await this.headless.Session.Dispatch(
			async () =>
			{
				// Arrange
				using TemporaryDirectory folder = new TemporaryDirectory();
				FakePrinter printer = TestPrinters.Printer("cups:Office", "CUPS");
				printer.AppliedOptions |= PrintOptionKinds.JobName;
				printer.Capabilities = new PrinterCapabilities { MediaSizes = [MediaSize.A4], DefaultMediaSize = MediaSize.A4 };
				FakePrinterCatalog catalog = new FakePrinterCatalog();
				catalog.Printers.Add(printer);
				MainWindow window = new MainWindow();
				using IHost host = MainWindowTests.CreateHost(folder, catalog, window);
				MainWindowViewModel viewModel = host.Services.GetRequiredService<MainWindowViewModel>();
				window.DataContext = viewModel;
				window.Show();
				await viewModel.InitializeCommand.ExecuteAsync(null);
				await MainWindowTests.SettleAsync(viewModel);
				PrinterDetailViewModel detail = ((PrintersPageViewModel)viewModel.Pages[0]).Detail!;
				PrintTabViewModel tab = detail.Tabs.OfType<PrintTabViewModel>().Single();
				detail.SelectedTab = tab;
				await tab.ActivationTask;
				tab.Content.SelectedKind = tab.Content.Kinds.Single(choice => (ContentKind)choice.Value! == ContentKind.Text);
				tab.Content.UseTypedText = true;
				tab.Content.TypedText = "One\fTwo";
				await tab.PreviewTask;
				PrintPreviewView preview = Assert.Single(window.GetVisualDescendants().OfType<PrintPreviewView>());
				await TestPrinters.WaitUntilAsync(() => preview.PageCount == 2 || preview.Error != null);

				// Act
				Task printing = tab.PrintWithDialogCommand.ExecuteAsync(null);
				Window dialog = Assert.Single(window.OwnedWindows);
				await TestPrinters.WaitUntilAsync(() => dialog.GetVisualDescendants().OfType<NumericUpDown>().Any());
				dialog.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
				await printing;

				// Assert
				SubmittedJob submitted = Assert.Single(printer.Submitted);
				Assert.Null(preview.Error);
				Assert.Equal(2, preview.PageCount);
				Assert.Equal("One\fTwo", System.Text.Encoding.UTF8.GetString(submitted.Document));
				Assert.Equal((DocumentFormat.Text, "Typed text"), (submitted.Format, submitted.Options.JobName));
				Assert.Equal("1", tab.LastJob?.JobId);
				window.Close();

				return true;
			},
			TestContext.Current.CancellationToken);
	}

	private static IHost CreateHost(TemporaryDirectory folder, FakePrinterCatalog? catalog = null, Window? window = null)
	{
		// Fake printers from two print systems, so the test doesn't depend on the machine's
		if (catalog == null)
		{
			catalog = new FakePrinterCatalog();
			catalog.Printers.Add(TestPrinters.Printer("cups:Office", "CUPS"));
			catalog.Printers.Add(TestPrinters.Printer("ipp:Labels", "IPP"));
		}

		return DemoHost.Create(
			new DemoPaths(folder.FullPath),
			services => services
				.AddSingleton<IPrintServices>(new FakePrintServices(catalog) { Rasterizer = new PdfiumRasterizer() })
				.AddSingleton<IScanServices>(new FakeScanServices())
				.AddSingleton<IPrintDialogs>(provider => new AvaloniaPrintDialogs(provider.GetRequiredService<IPrintServices>(), () => window)));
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
