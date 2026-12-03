using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace Latiprimere.Demo.Diagnostics;

/// <summary>
/// Runs Latiprimere's health check for a printer chosen while the demo runs (ADR 0068, "DA-6 in detail", decision 3).
/// </summary>
/// <remarks>
/// <c>AddLatiprimerePrinter</c> takes the printer's ID when the services are built, as an application knows the
/// printers it depends on; the demo's printer is chosen as it runs. So each check builds a throwaway container, as an
/// application's would be: the current catalog, the demo's logging, and <c>AddHealthChecks().AddLatiprimerePrinter</c>,
/// run through <see cref="HealthCheckService"/>. The catalog stays the print services' own: a container doesn't
/// dispose an instance it was given.
/// </remarks>
internal sealed class PrinterHealthCheckRunner
{
	/// <summary>How long a check may take before it is reported unhealthy.</summary>
	public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

	private readonly ILoggerFactory loggerFactory; // The demo's logging, which the health checks log through

	/// <summary>
	/// Initialises a new instance of the <see cref="PrinterHealthCheckRunner"/> class.
	/// </summary>
	/// <param name="loggerFactory">The demo's logging.</param>
	public PrinterHealthCheckRunner(ILoggerFactory loggerFactory)
	{
		ArgumentNullException.ThrowIfNull(loggerFactory);

		this.loggerFactory = loggerFactory;
	}

	/// <summary>
	/// Checks a printer's health.
	/// </summary>
	/// <param name="catalog">The catalog to find it in.</param>
	/// <param name="printerId">The printer's ID.</param>
	/// <param name="cancellationToken">Cancels the check.</param>
	/// <returns>What the check gave.</returns>
	public async Task<HealthCheckOutcome> CheckAsync(IPrinterCatalog catalog, string printerId, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		ArgumentException.ThrowIfNullOrWhiteSpace(printerId);

		ServiceCollection services = new ServiceCollection();

		services.AddSingleton(this.loggerFactory);
		services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
		services.AddSingleton(catalog);
		services.AddHealthChecks().AddLatiprimerePrinter(printerId, timeout: PrinterHealthCheckRunner.Timeout);

		await using ServiceProvider provider = services.BuildServiceProvider();

		HealthReport report = await provider.GetRequiredService<HealthCheckService>().CheckHealthAsync(cancellationToken);
		(string name, HealthReportEntry entry) = report.Entries.Single();

		return new HealthCheckOutcome(
			name,
			entry.Status,
			entry.Description,
			entry.Duration,
			[.. entry.Data.Select(item => new TelemetryTag(item.Key, DiagnosticsText.FormatValue(item.Value)))],
			entry.Exception?.GetType().FullName,
			entry.Exception?.Message);
	}
}
