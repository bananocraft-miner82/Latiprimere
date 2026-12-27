using Latiprimere;
using Latiprimere.Outbox;
using Latiprimere.Outbox.Hosting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registers Latiprimere's durable outbox.
/// </summary>
public static class LatiprimereOutboxServiceCollectionExtensions
{
	/// <summary>
	/// Registers a <see cref="PrintOutbox"/> as a singleton, with a hosted service that starts it with the host and
	/// stops it with the host, letting jobs being sent finish within the host's shutdown time. It looks printers up
	/// through the <see cref="IPrinterCatalog"/>, which <c>AddLatiprimere</c> registers, and uses the registered
	/// <see cref="TimeProvider"/>, if there is one. Registering it again does nothing.
	/// </summary>
	/// <param name="services">The services.</param>
	/// <param name="configure">Sets where the jobs are kept, and how long they are retried and kept.</param>
	/// <returns>The services, to chain more calls.</returns>
	/// <exception cref="ArgumentException">The folder is missing, or a time is out of range.</exception>
	public static IServiceCollection AddLatiprimereOutbox(this IServiceCollection services, Action<PrintOutboxOptions> configure)
	{
		ArgumentNullException.ThrowIfNull(services);
		ArgumentNullException.ThrowIfNull(configure);

		// Captured and checked now, where the mistake was made, rather than when the outbox is first resolved
		PrintOutboxOptions options = new PrintOutboxOptions();
		configure(options);
		PrintOutbox.Validate(options);

		services.TryAddSingleton
		(
			serviceProvider => new PrintOutbox
			(
				serviceProvider.GetRequiredService<IPrinterCatalog>(),
				options,
				serviceProvider.GetService<ILoggerFactory>(),
				serviceProvider.GetService<TimeProvider>()
			)
		);

		services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, OutboxHostedService>());

		return services;
	}
}
