using Latiprimere.Scanning;
using Latiprimere.Scanning.Escl;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registers scanning over eSCL with a dependency injection container.
/// </summary>
public static class LatiprimereEsclServiceCollectionExtensions
{
	/// <summary>
	/// Adds network scanners that speak eSCL to the scanner catalog. Register the catalog as well, with
	/// <c>AddLatiprimereScanning</c>.
	/// </summary>
	/// <param name="services">The service collection to add to.</param>
	/// <param name="configure">Configures how to find and reach scanners, or <see langword="null"/> for the
	/// defaults.</param>
	/// <returns>The same service collection, for chaining.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The options can't be used, as
	/// <see cref="EsclScanSystemFactory.Create"/> says.</exception>
	public static IServiceCollection AddLatiprimereEscl(this IServiceCollection services, Action<EsclOptions>? configure = null)
	{
		ArgumentNullException.ThrowIfNull(services);

		EsclOptions options = new EsclOptions();
		configure?.Invoke(options);

		// Checked now, where the mistake was made, rather than when the catalog is first resolved
		EsclScanSystemFactory.ValidateOptions(options);

		// Registered once, even if called more than once; the container disposes it on shutdown
		services.TryAddEnumerable
		(
			ServiceDescriptor.Singleton<IScanSystem, EsclScanSystem>
			(
				serviceProvider => (EsclScanSystem)EsclScanSystemFactory.Create(options, serviceProvider.GetService<ILoggerFactory>())
			)
		);

		return services;
	}
}
