using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.ViewModels;
using Latiprimere.Demo.ViewModels.Prompts;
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
	/// <param name="replace">Registers services in place of the demo's, as the tests replace the print systems with
	/// fakes; or null.</param>
	/// <returns>The host, which the caller disposes when the demo closes.</returns>
	public static IHost Create(IDemoPaths paths, Action<IServiceCollection>? replace = null)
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
		services.AddSingleton<ICurrentSettings, CurrentSettings>();

		// Latiprimere, built from the settings and the passwords given this session, which are never saved
		services.AddSingleton<ISessionPasswords, SessionPasswords>();
		services.AddSingleton<CupsCertificateTrust>();
		services.AddSingleton<IPrintServices, PrintServices>();
		services.AddSingleton<SettingsChanges>();

		// Printers' pictures, fetched within limits; their web pages; the clipboard
		services.AddSingleton<IIconLoader>(_ => new HttpIconLoader(HttpIconLoader.CreateClient()));
		services.AddSingleton<ILinkOpener, AvaloniaLinkOpener>();
		services.AddSingleton<IClipboardWriter, AvaloniaClipboardWriter>();
		services.AddSingleton<IFileDialogs, AvaloniaFileDialogs>();

		// The jobs printed in this session, for the Jobs page
		services.AddSingleton<ISessionJobs, SessionJobs>();

		// The pages, in the order of their tabs, and the window
		services.AddSingleton<PageViewModel, PrintersPageViewModel>();
		services.AddSingleton<PageViewModel, JobsPageViewModel>();
		services.AddSingleton<PageViewModel, SettingsPageViewModel>();
		services.AddSingleton<PageViewModel, DiagnosticsPageViewModel>();
		services.AddSingleton<PromptHostViewModel>();
		services.AddSingleton<MainWindowViewModel>();

		// Registered last, so they are the ones resolved
		replace?.Invoke(services);

		return builder.Build();
	}
}
