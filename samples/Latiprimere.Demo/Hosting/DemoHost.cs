using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Latiprimere.Demo.Hosting;

/// <summary>
/// Builds the demo's own container: its settings, Latiprimere's print systems, logging and the view models.
/// </summary>
internal static class DemoHost
{
	private const string ApplicationName = "Latiprimere.Demo"; // The host's name for the demo

	/// <summary>
	/// Builds the host.
	/// </summary>
	/// <param name="paths">Where the demo keeps its files.</param>
	/// <returns>The host, which the caller disposes when the demo closes.</returns>
	public static IHost Create(IDemoPaths paths)
	{
		ArgumentNullException.ThrowIfNull(paths);

		// An empty builder: no configuration files, environment or console logging a desktop app has no use for
		HostApplicationBuilder builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings
		{
			ApplicationName = DemoHost.ApplicationName,
			ContentRootPath = AppContext.BaseDirectory,
		});

		IServiceCollection services = builder.Services;

		// What the demo runs on, where it keeps its files, and its settings
		services.AddSingleton(AppInfo.ForCurrentProcess());
		services.AddSingleton(paths);
		services.AddSingleton<ISettingsStore, JsonSettingsStore>();

		// Latiprimere, built from the settings
		services.AddSingleton<IPrintServices, PrintServices>();

		// The pages, in the order of their tabs, and the window
		services.AddSingleton<PageViewModel, PrintersPageViewModel>();
		services.AddSingleton<PageViewModel, JobsPageViewModel>();
		services.AddSingleton<PageViewModel, SettingsPageViewModel>();
		services.AddSingleton<PageViewModel, DiagnosticsPageViewModel>();
		services.AddSingleton<MainWindowViewModel>();

		return builder.Build();
	}
}
