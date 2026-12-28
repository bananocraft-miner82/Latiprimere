using Latiprimere.Scanning;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registers Latiprimere's scanning services with a dependency injection container.
/// </summary>
public static class LatiprimereScanningServiceCollectionExtensions
{
	/// <summary>
	/// Registers the Latiprimere scanner catalog. Register at least one scanning adapter as well, or the catalog will
	/// report that no scan system is available.
	/// </summary>
	/// <param name="services">The service collection to add to.</param>
	/// <returns>The same service collection, for chaining.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
	public static IServiceCollection AddLatiprimereScanning(this IServiceCollection services)
	{
		// Register the catalog once, even if called more than once
		ArgumentNullException.ThrowIfNull(services);
		services.TryAddSingleton<IScannerCatalog, ScannerCatalog>();

		return services;
	}
}
