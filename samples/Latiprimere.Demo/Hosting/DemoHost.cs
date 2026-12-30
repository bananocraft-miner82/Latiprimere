using Latiprimere.Demo.Diagnostics;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Scanning;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.ViewModels;
using Latiprimere.Demo.ViewModels.Prompts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Latiprimere.Demo.Hosting;

/// <summary>
/// Builds the demo's own container: its diagnostics and logging, its settings, Latiprimere's print systems and the
/// view models.
/// </summary>
internal static class DemoHost
{
	/// <summary>The start of the log categories collected at Debug and up: Latiprimere's and the demo's own.</summary>
	internal const string LatiprimereCategories = "Latiprimere";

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

		// Diagnostics, collected from the start (ADR 0068, "DA-6 in detail"): the demo's own log provider, at Debug
		// and up for Latiprimere and the demo and Warning and up for the rest; Latiprimere's spans and metrics; and
		// its health check, run for a printer on request
		services.AddSingleton<LogCollector>();
		services.AddSingleton<ILoggerProvider>(provider => provider.GetRequiredService<LogCollector>());
		builder.Logging.SetMinimumLevel(LogLevel.Warning);
		builder.Logging.AddFilter(DemoHost.LatiprimereCategories, LogLevel.Debug);
		services.AddSingleton<SpanCollector>();
		services.AddSingleton<MetricCollector>();
		services.AddSingleton<PrinterHealthCheckRunner>();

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

		// Scanning, in a container of its own (ADR 0091)
		services.AddSingleton<IScanServices, ScanServices>();

		// Printers' pictures, fetched within limits; their web pages; the clipboard
		services.AddSingleton<IIconLoader>(_ => new HttpIconLoader(HttpIconLoader.CreateClient()));
		services.AddSingleton<ILinkOpener, AvaloniaLinkOpener>();
		services.AddSingleton<IClipboardWriter, AvaloniaClipboardWriter>();
		services.AddSingleton<IFileDialogs, AvaloniaFileDialogs>();
		services.AddSingleton<IPrintDialogs, AvaloniaPrintDialogs>();
		services.AddSingleton<IScanDialogs, AvaloniaScanDialogs>();

		// The jobs printed in this session, for the Jobs page
		services.AddSingleton<ISessionJobs, SessionJobs>();

		// Jobs for printers that are off, kept on disk and sent when they are back (ADR 0088)
		services.AddSingleton<IDemoOutbox, DemoOutbox>();
		services.AddSingleton<DesignHandoff>();

		// The pages, in the order of their tabs, and the window
		services.AddSingleton<PageViewModel, PrintersPageViewModel>();
		services.AddSingleton<PageViewModel, JobsPageViewModel>();
		services.AddSingleton<PageViewModel, DesignerPageViewModel>();
		services.AddSingleton<PageViewModel, ScanPageViewModel>();
		services.AddSingleton<PageViewModel, SettingsPageViewModel>();
		services.AddSingleton<PageViewModel, DiagnosticsPageViewModel>();
		services.AddSingleton<PromptHostViewModel>();
		services.AddSingleton<MainWindowViewModel>();

		// Registered last, so they are the ones resolved
		replace?.Invoke(services);

		return builder.Build();
	}
}
