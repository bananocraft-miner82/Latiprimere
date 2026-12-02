using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Latiprimere.Demo.Hosting;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.ViewModels;
using Latiprimere.Demo.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Latiprimere.Demo;

/// <summary>
/// The demo app: opens the main window from the host's services, and disposes the host when it closes.
/// </summary>
public sealed partial class App : Application
{
	private readonly IHost host; // The demo's services, owned by the app from here on

	/// <summary>
	/// Initialises a new instance of the <see cref="App"/> class, keeping the demo's files in the user's application
	/// data folder. Avalonia and its XAML previewer create the app this way.
	/// </summary>
	public App()
		: this(DemoHost.Create(DemoPaths.ForCurrentUser()))
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="App"/> class with the given services, as the tests do.
	/// </summary>
	/// <param name="host">The demo's services, which the app disposes when it closes.</param>
	public App(IHost host)
	{
		ArgumentNullException.ThrowIfNull(host);

		this.host = host;
	}

	/// <summary>Gets the demo's services.</summary>
	public IServiceProvider Services
	{
		get
		{
			return this.host.Services;
		}
	}

	/// <inheritdoc/>
	public override void Initialize()
	{
		AvaloniaXamlLoader.Load(this);
	}

	/// <inheritdoc/>
	public override void OnFrameworkInitializationCompleted()
	{
		// A desktop run opens the main window and starts the demo in it; tests open windows themselves
		if (this.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
		{
			MainWindowViewModel viewModel = this.host.Services.GetRequiredService<MainWindowViewModel>();

			desktop.MainWindow = new MainWindow { DataContext = viewModel };
			desktop.Exit += this.OnExit;
			viewModel.InitializeCommand.Execute(null);
		}

		base.OnFrameworkInitializationCompleted();
	}

	/// <summary>
	/// Disposes the host, and with it Latiprimere's print systems, when the demo closes.
	/// </summary>
	/// <param name="sender">The application's lifetime.</param>
	/// <param name="e">The exit code.</param>
	private void OnExit(object? sender, ControlledApplicationLifetimeExitEventArgs e)
	{
		this.host.Dispose();
	}
}
