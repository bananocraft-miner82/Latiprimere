using Latiprimere;
using Latiprimere.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registers health checks for printers, with <c>AddHealthChecks()</c>.
/// </summary>
public static class LatiprimereHealthChecksBuilderExtensions
{
	/// <summary>
	/// The start of a check's default name, before the printer's ID: <c>latiprimere:</c>.
	/// </summary>
	public static readonly string DefaultNamePrefix = "latiprimere:";

	/// <summary>
	/// Adds a check that a printer answers and takes jobs, through the application's <see cref="IPrinterCatalog"/>,
	/// which <c>AddLatiprimere()</c> registers.
	/// </summary>
	/// <param name="builder">The health checks builder, from <c>AddHealthChecks()</c>.</param>
	/// <param name="printerId">The printer to check, as <see cref="PrinterInfo.Id"/> gives it.</param>
	/// <param name="name">The check's name, or <see langword="null"/> for <see cref="DefaultNamePrefix"/> and the
	/// printer's ID.</param>
	/// <param name="failureStatus">What to report when the printer can't be found or read, or <see langword="null"/>
	/// for <see cref="HealthStatus.Unhealthy"/>.</param>
	/// <param name="tags">Tags to filter checks by, such as <c>ready</c>, or <see langword="null"/> for none.</param>
	/// <param name="timeout">How long the check may take, or <see langword="null"/> for no limit of its own.</param>
	/// <returns>The same builder, for chaining.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="printerId"/> is <see langword="null"/>, empty or
	/// whitespace.</exception>
	/// <remarks>
	/// <para>
	/// The check is healthy when the printer is idle or printing and doesn't say it refuses jobs. It is degraded when
	/// the printer answers but is stopped, refuses jobs, or doesn't say its state, as a Windows queue whose printer is
	/// off may not. It reports <paramref name="failureStatus"/> when the printer can't be found or read, with the
	/// exception. The printer's state, its message, its reasons and whether it takes jobs are in the result's data.
	/// </para>
	/// <para>
	/// Each run reads the printer's status, a request to a network printer or a CUPS server, so poll the health
	/// endpoint no more often than a printer should be asked.
	/// </para>
	/// </remarks>
	public static IHealthChecksBuilder AddLatiprimerePrinter
	(
		this IHealthChecksBuilder builder,
		string                    printerId,
		string?                   name          = null,
		HealthStatus?             failureStatus = null,
		IEnumerable<string>?      tags          = null,
		TimeSpan?                 timeout       = null
	)
	{
		ArgumentNullException.ThrowIfNull(builder);
		ArgumentException.ThrowIfNullOrWhiteSpace(printerId);

		HealthCheckRegistration registration = new HealthCheckRegistration
		(
			name ?? LatiprimereHealthChecksBuilderExtensions.DefaultNamePrefix + printerId,
			serviceProvider => new PrinterHealthCheck(serviceProvider.GetRequiredService<IPrinterCatalog>(), printerId),
			failureStatus,
			tags,
			timeout
		);

		return builder.Add(registration);
	}
}
