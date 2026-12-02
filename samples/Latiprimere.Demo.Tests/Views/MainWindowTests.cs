using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Demo.Hosting;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Fixtures;
using Latiprimere.Demo.ViewModels;
using Latiprimere.Demo.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Latiprimere.Demo.Tests.Views;

// Loads the real window, with the real services, on Avalonia's headless platform, so XAML that fails to load or bind
// fails CI on each operating system
public sealed class MainWindowTests
{
	private readonly HeadlessSessionFixture headless; // Avalonia without a screen, shared by the window tests

	public MainWindowTests(HeadlessSessionFixture headless)
	{
		this.headless = headless;
	}

	[Fact]
	public async Task GivenTheDemoWhenItsWindowOpensThenShowsATabForEachPageAndTheFirstPage()
	{
		await this.headless.Session.Dispatch(
			async () =>
			{
				// Arrange
				using TemporaryDirectory folder = new TemporaryDirectory();
				using IHost host = DemoHost.Create(new DemoPaths(folder.FullPath));
				MainWindowViewModel viewModel = host.Services.GetRequiredService<MainWindowViewModel>();
				MainWindow window = new MainWindow { DataContext = viewModel };

				// Act
				window.Show();
				await viewModel.InitializeCommand.ExecuteAsync(null);
				Dispatcher.UIThread.RunJobs();

				// Assert
				TabControl tabs = Assert.Single(window.GetVisualDescendants().OfType<TabControl>());
				PlaceholderPageView page = Assert.Single(window.GetVisualDescendants().OfType<PlaceholderPageView>());

				Assert.Equal("Latiprimere Demo", window.Title);
				Assert.Equal(4, tabs.ItemCount);
				Assert.Same(viewModel.Pages[0], tabs.SelectedItem);
				Assert.Same(viewModel.Pages[0], page.DataContext);

				window.Close();

				return true;
			},
			TestContext.Current.CancellationToken);
	}
}
