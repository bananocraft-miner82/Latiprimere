using Avalonia.Controls;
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
using Latiprimere.Demo.Views;
using Latiprimere.Scanning.Dialogs.Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Latiprimere.Demo.Tests.Hosting;

// The start-up check CI runs on each published build (ADR 0068, "DA-7 in detail", decision 5), in the real window on
// Avalonia's headless platform, with fake printers. Each page is given a second, as the Diagnostics page's work goes on
// until it closes.
public sealed class StartupCheckTests
{
	private static readonly TimeSpan PageWait = TimeSpan.FromSeconds(1); // How long each page is given here

	private readonly HeadlessSessionFixture headless; // Avalonia without a screen, shared by the window tests

	public StartupCheckTests(HeadlessSessionFixture headless)
	{
		this.headless = headless;
	}

	[Fact]
	public void GivenTheCommandLineWhenItHasTheSwitchThenTheCheckIsRequested()
	{
		// Act and assert
		Assert.True(StartupCheck.IsRequested(["--startup-check"]));
		Assert.False(StartupCheck.IsRequested([]));
		Assert.False(StartupCheck.IsRequested(["--startup"]));
	}

	[Fact]
	public async Task GivenTheDemoWhenTheCheckRunsThenOpensEveryPageAndExitsWithZero()
	{
		await this.headless.Session.Dispatch(
			async () =>
			{
				// Arrange
				using TemporaryDirectory folder = new TemporaryDirectory();
				using IHost host = StartupCheckTests.CreateHost(folder);
				MainWindowViewModel viewModel = host.Services.GetRequiredService<MainWindowViewModel>();
				MainWindow window = new MainWindow { DataContext = viewModel };
				using StringWriter output = new StringWriter();
				using StringWriter error = new StringWriter();
				StartupCheck check = new StartupCheck(output, error, StartupCheckTests.PageWait);

				window.Show();

				// Act
				int exitCode = await check.RunAsync(viewModel, StartupCheckTests.OpenDialogAsync, TestContext.Current.CancellationToken);

				// Assert
				Assert.Equal(0, exitCode);
				Assert.Equal(
					[
						"Opened the Printers page.",
						"Opened the Jobs page.",
						"Opened the Designer page.",
						"Opened the Scan page.",
						"Opened the Settings page.",
						"Opened the Diagnostics page.",
						"Opened the scan dialog, and closed it.",
						"The demo started, and every page opened."
					],
					output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
				Assert.Empty(error.ToString());
				Assert.All(viewModel.Pages, page => Assert.False(page.IsActive));

				window.Close();

				return true;
			},
			TestContext.Current.CancellationToken);
	}

	[Fact]
	public async Task GivenAPageThatFailsToOpenWhenTheCheckRunsThenSaysWhichAndExitsWithOne()
	{
		await this.headless.Session.Dispatch(
			async () =>
			{
				// Arrange: the demo's services, with a page whose work throws
				using TemporaryDirectory folder = new TemporaryDirectory();
				using IHost host = StartupCheckTests.CreateHost(folder);
				using FailingPage page = new FailingPage();
				MainWindowViewModel viewModel = StartupCheckTests.CreateViewModel(host, page);
				using StringWriter output = new StringWriter();
				using StringWriter error = new StringWriter();
				StartupCheck check = new StartupCheck(output, error, StartupCheckTests.PageWait);

				// Act
				int exitCode = await check.RunAsync(viewModel, StartupCheckTests.OpenDialogAsync, TestContext.Current.CancellationToken);

				// Assert
				Assert.Equal(1, exitCode);
				Assert.StartsWith("The Broken page failed to open: ", error.ToString(), StringComparison.Ordinal);
				Assert.Contains("The page's work threw.", error.ToString(), StringComparison.Ordinal);
				Assert.Empty(output.ToString());

				return true;
			},
			TestContext.Current.CancellationToken);
	}

	[Fact]
	public async Task GivenAnExceptionUnhandledOnTheUIThreadWhenTheCheckRunsThenExitsWithOne()
	{
		await this.headless.Session.Dispatch(
			async () =>
			{
				// Arrange
				using TemporaryDirectory folder = new TemporaryDirectory();
				using IHost host = StartupCheckTests.CreateHost(folder);
				MainWindowViewModel viewModel = host.Services.GetRequiredService<MainWindowViewModel>();
				using StringWriter output = new StringWriter();
				using StringWriter error = new StringWriter();
				StartupCheck check = new StartupCheck(output, error, StartupCheckTests.PageWait);

				check.RecordUnhandled(new InvalidOperationException("A view failed to load."));

				// Act
				int exitCode = await check.RunAsync(viewModel, StartupCheckTests.OpenDialogAsync, TestContext.Current.CancellationToken);

				// Assert
				Assert.Equal(1, exitCode);
				Assert.Contains("Something went wrong that nothing handled: System.InvalidOperationException: A view failed to load.", error.ToString(), StringComparison.Ordinal);
				Assert.DoesNotContain("every page opened", output.ToString(), StringComparison.Ordinal);

				viewModel.SelectedPage?.Deactivate();

				return true;
			},
			TestContext.Current.CancellationToken);
	}

	[Fact]
	public async Task GivenAScanDialogThatClosesByItselfWhenTheCheckRunsThenExitsWithOne()
	{
		await this.headless.Session.Dispatch(
			async () =>
			{
				// Arrange
				using TemporaryDirectory folder = new TemporaryDirectory();
				using IHost host = StartupCheckTests.CreateHost(folder);
				MainWindowViewModel viewModel = host.Services.GetRequiredService<MainWindowViewModel>();
				using StringWriter output = new StringWriter();
				using StringWriter error = new StringWriter();
				StartupCheck check = new StartupCheck(output, error, StartupCheckTests.PageWait);

				// Act
				int exitCode = await check.RunAsync(viewModel, _ => Task.CompletedTask, TestContext.Current.CancellationToken);

				// Assert
				Assert.Equal(1, exitCode);
				Assert.Contains("The scan dialog didn't open", error.ToString(), StringComparison.Ordinal);

				return true;
			},
			TestContext.Current.CancellationToken);
	}

	/// <summary>Opens the scan dialog over a window of its own, as the app does over its main one.</summary>
	private static async Task OpenDialogAsync(CancellationToken cancellationToken)
	{
		Window owner = new Window();
		owner.Show();

		try
		{
			await new AvaloniaScanDialogs(() => owner).ScanAsync(new FakeScanServices(), null, PageButtonStyle.Icons, cancellationToken);
		}
		finally
		{
			owner.Close();
		}
	}

	private static IHost CreateHost(TemporaryDirectory folder)
	{
		// Fake printers, so the test doesn't depend on the machine's
		FakePrinterCatalog catalog = new FakePrinterCatalog();

		catalog.Printers.Add(TestPrinters.Printer("cups:Office", "CUPS"));

		return DemoHost.Create(
			new DemoPaths(folder.FullPath),
			services => services.AddSingleton<IPrintServices>(new FakePrintServices(catalog)).AddSingleton<IScanServices>(new FakeScanServices()));
	}

	private static MainWindowViewModel CreateViewModel(IHost host, PageViewModel page)
	{
		return new MainWindowViewModel(
			host.Services.GetRequiredService<ICurrentSettings>(),
			host.Services.GetRequiredService<IPrintServices>(),
			[page],
			host.Services.GetRequiredService<AppInfo>(),
			host.Services.GetRequiredService<PromptHostViewModel>());
	}

	private sealed class FailingPage : PageViewModel
	{
		public FailingPage()
			: base("Broken", "A page whose work throws.")
		{
		}

		protected override Task OnActivatedAsync(CancellationToken cancellationToken)
		{
			throw new InvalidOperationException("The page's work threw.");
		}
	}
}
