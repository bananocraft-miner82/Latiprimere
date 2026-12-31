using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Latiprimere.Demo.Hosting;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Scanning;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.ViewModels;
using Latiprimere.Demo.Views;
using Latiprimere.Scanning;
using Latiprimere.Scanning.Dialogs.Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Latiprimere.Demo;

/// <summary>
/// The demo app: opens the main window from the host's services, and disposes the host when it closes.
/// </summary>
public sealed partial class App : Application
{
	private readonly IHost host;                  // The demo's services, owned by the app from here on
	private readonly StartupCheck? startupCheck;  // The start-up check to run, or null for an ordinary run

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

	/// <summary>
	/// Initialises a new instance of the <see cref="App"/> class that runs the start-up check, then exits with its
	/// result.
	/// </summary>
	/// <param name="host">The demo's services, which the app disposes when it closes.</param>
	/// <param name="startupCheck">The check to run.</param>
	internal App(IHost host, StartupCheck startupCheck)
		: this(host)
	{
		ArgumentNullException.ThrowIfNull(startupCheck);

		this.startupCheck = startupCheck;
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

			if (this.startupCheck is StartupCheck check)
			{
				// Once the window is shown and the dispatcher runs, the check starts the demo itself
				Dispatcher.UIThread.UnhandledException += this.OnUnhandledException;
				_ = Dispatcher.UIThread.InvokeAsync(() => this.RunStartupCheckAsync(check, viewModel, desktop));
			}
			else
			{
				viewModel.InitializeCommand.Execute(null);
			}
		}

		base.OnFrameworkInitializationCompleted();
	}

	/// <summary>
	/// Runs the start-up check, then closes the demo with its exit code.
	/// </summary>
	/// <param name="check">The check.</param>
	/// <param name="viewModel">The main window, shown.</param>
	/// <param name="desktop">The application's lifetime.</param>
	/// <returns>A task that completes once the demo is closing.</returns>
	private async Task RunStartupCheckAsync(StartupCheck check, MainWindowViewModel viewModel, IClassicDesktopStyleApplicationLifetime desktop)
	{
		using CancellationTokenSource timeLimit = new CancellationTokenSource(StartupCheck.TimeLimit);
		IScanDialogs dialogs = this.Services.GetRequiredService<IScanDialogs>();
		IScannerCatalog scanners = this.Services.GetRequiredService<IScanServices>().GetCatalog(this.Services.GetRequiredService<ICurrentSettings>().Current.Scanning);
		int exitCode = await check.RunAsync(viewModel, token => dialogs.ScanAsync(scanners, null, PageButtonStyle.Icons, token), timeLimit.Token);

		desktop.Shutdown(exitCode);
	}

	/// <summary>
	/// Records an exception that reached the UI thread unhandled during the start-up check, which fails it, and lets
	/// the check end the demo rather than the exception.
	/// </summary>
	/// <param name="sender">The dispatcher.</param>
	/// <param name="e">The exception.</param>
	private void OnUnhandledException(object? sender, DispatcherUnhandledExceptionEventArgs e)
	{
		this.startupCheck?.RecordUnhandled(e.Exception);
		e.Handled = true;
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
