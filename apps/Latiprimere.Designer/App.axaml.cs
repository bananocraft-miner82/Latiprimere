using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Latiprimere.Designer.Dialogs;
using Latiprimere.Designer.Hosting;
using Latiprimere.Designer.Printing;
using Latiprimere.Designer.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace Latiprimere.Designer;

/// <summary>
/// Latiprimere Designer: opens the main window, and the template named on the command line, if any.
/// </summary>
public sealed partial class App : Application
{
	/// <summary>Latiprimere's services, made the first time the user prints, or <see langword="null"/>.</summary>
	private ServiceProvider? services;

	/// <summary>
	/// Makes printing: Latiprimere's catalog of the CUPS, network and Windows printers.
	/// </summary>
	/// <returns>Printing.</returns>
	private CatalogPrinting MakePrinting()
	{
		ServiceCollection collection = new ServiceCollection();
		collection.AddLatiprimere();
		collection.AddLatiprimereCups();
		collection.AddLatiprimereIpp();
		collection.AddLatiprimereWindows();
		collection.AddLatiprimerePdfium();
		this.services = collection.BuildServiceProvider();

		return new CatalogPrinting(this.services.GetRequiredService<IPrinterCatalog>());
	}

	/// <inheritdoc/>
	public override void Initialize()
	{
		AvaloniaXamlLoader.Load(this);
	}

	/// <inheritdoc/>
	public override void OnFrameworkInitializationCompleted()
	{
		if (this.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
		{
			MainWindow window = new MainWindow();
			MainWindowViewModel viewModel = new MainWindowViewModel(window.Designer, new AvaloniaDialogs(window), this.MakePrinting);
			desktop.Exit += (sender, e) => this.services?.Dispose();

			window.DataContext = viewModel;
			desktop.MainWindow = window;
			bool checking = StartupCheck.IsRequested(desktop.Args ?? []);

			// The start-up check neither reads nor writes the user's settings
			if (!checking)
			{
				window.RememberSettingsIn(AppSettings.PathForCurrentUser());
			}

			if (checking)
			{
				// Once the window is shown and the dispatcher runs, the check drives the designer, then ends the app
				StartupCheck check = new StartupCheck(Console.Out, Console.Error);
				Dispatcher.UIThread.UnhandledException += (sender, e) =>
				{
					check.RecordUnhandled(e.Exception);
					e.Handled = true;
				};
				_ = Dispatcher.UIThread.InvokeAsync(async () =>
				{
					using CancellationTokenSource timeLimit = new CancellationTokenSource(StartupCheck.TimeLimit);
					desktop.Shutdown(await check.RunAsync(window.DesignerControl, this.MakePrinting, timeLimit.Token));
				});
			}
			else if (desktop.Args is [string path, ..])
			{
				viewModel.OpenFile(path);
			}
		}

		base.OnFrameworkInitializationCompleted();
	}
}
