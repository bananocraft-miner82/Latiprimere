using Latiprimere;
using Latiprimere.CloudPrinting.Proxy;
using Latiprimere.CloudPrinting.Proxy.Hosting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registers the office end of cloud printing.
/// </summary>
public static class LatiprimereCloudPrintProxyServiceCollectionExtensions
{
	/// <summary>
	/// Registers a <see cref="CloudPrintProxy"/> as a singleton, with a hosted service that starts it with the host and
	/// stops it with the host. It looks printers up through the <see cref="IPrinterCatalog"/>, which
	/// <c>AddLatiprimere</c> registers, and uses the registered <see cref="TimeProvider"/>, if there is one. Registering
	/// it again does nothing.
	/// </summary>
	/// <param name="services">The services.</param>
	/// <param name="configure">Sets where the cloud end is, how to sign in, and what to share.</param>
	/// <returns>The services, to chain more calls.</returns>
	/// <exception cref="ArgumentException">An option is missing or can't be used.</exception>
	public static IServiceCollection AddLatiprimereCloudPrintProxy(this IServiceCollection services, Action<CloudPrintProxyOptions> configure)
	{
		ArgumentNullException.ThrowIfNull(services);
		ArgumentNullException.ThrowIfNull(configure);

		// Captured and checked now, where the mistake was made, rather than when the proxy is first resolved
		CloudPrintProxyOptions options = new CloudPrintProxyOptions();
		configure(options);
		CloudPrintProxy.Validate(options);

		services.TryAddSingleton
		(
			serviceProvider => new CloudPrintProxy
			(
				serviceProvider.GetRequiredService<IPrinterCatalog>(),
				options,
				serviceProvider.GetService<ILoggerFactory>(),
				serviceProvider.GetService<TimeProvider>()
			)
		);

		services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, CloudPrintProxyHostedService>());

		return services;
	}
}
