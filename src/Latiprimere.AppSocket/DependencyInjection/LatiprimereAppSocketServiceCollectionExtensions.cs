using Latiprimere;
using Latiprimere.AppSocket;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registers the AppSocket print system with a dependency injection container.
/// </summary>
public static class LatiprimereAppSocketServiceCollectionExtensions
{
	/// <summary>
	/// Registers printing raw data to printers on port 9100, or another raw port, such as label and receipt printers.
	/// Use together with <c>AddLatiprimere()</c> from the Latiprimere package.
	/// </summary>
	/// <param name="services">The service collection to add to.</param>
	/// <param name="configure">Configures the printers and settings, or <see langword="null"/> for none.</param>
	/// <returns>The same service collection, for chaining.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">A printer has no settings or no address, an address isn't a
	/// <c>socket://host[:port]</c> URI, two printers have the same address, or
	/// <see cref="AppSocketOptions.DefaultPrinterAddress"/> isn't one of them.</exception>
	public static IServiceCollection AddLatiprimereAppSocket(this IServiceCollection services, Action<AppSocketOptions>? configure = null)
	{
		ArgumentNullException.ThrowIfNull(services);

		// Capture the options now; the print system copies them again when created
		AppSocketOptions options = new AppSocketOptions();
		configure?.Invoke(options);

		// Checked now, where the mistake was made, rather than when the catalog is first resolved
		AppSocketPrintSystemFactory.ValidateOptions(options);

		// Register once, even if called more than once; the container disposes the print system on shutdown
		services.TryAddEnumerable(ServiceDescriptor.Singleton<IPrintSystem, AppSocketPrintSystem>
		(
			serviceProvider => (AppSocketPrintSystem)AppSocketPrintSystemFactory.Create
			(
				options,
				serviceProvider.GetService<ILoggerFactory>()
			))
		);

		return services;
	}
}
