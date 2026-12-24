using Latiprimere;
using Latiprimere.Cups;
using Latiprimere.Rendering;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registers the CUPS print system with a dependency injection container.
/// </summary>
public static class LatiprimereCupsServiceCollectionExtensions
{
	/// <summary>
	/// Registers the CUPS print system. Use together with <c>AddLatiprimere()</c> from the Latiprimere package.
	/// </summary>
	/// <param name="services">The service collection to add to.</param>
	/// <param name="configure">Configures how to connect to CUPS, or <see langword="null"/> for the defaults.</param>
	/// <returns>The same service collection, for chaining.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><see cref="CupsOptions.Server"/> isn't a socket path or host[:port], or
	/// <see cref="CupsOptions.Credentials"/> has no user name, or one containing a colon, or
	/// <see cref="CupsOptions.Kerberos"/> is set without a principal for a server given by IP address or <c>.local</c>
	/// name in <see cref="CupsOptions.Server"/>. One in <c>CUPS_SERVER</c> instead fails each request, saying
	/// why.</exception>
	/// <remarks>
	/// A PDF rasteriser registered too, such as the Latiprimere.Rendering.Pdfium package's, combines a job's documents
	/// into one PDF, so several print as one set (ADR 0087). CUPS renders the pages itself, rasteriser or not.
	/// </remarks>
	public static IServiceCollection AddLatiprimereCups(this IServiceCollection services, Action<CupsOptions>? configure = null)
	{
		ArgumentNullException.ThrowIfNull(services);

		// Capture the options now, so later changes to the delegate's state don't affect the registration
		CupsOptions options = new CupsOptions();
		configure?.Invoke(options);

		// Checked now, where the mistake was made, rather than when the catalog is first resolved
		CupsPrintSystemFactory.ValidateOptions(options);

		// Register once, even if called more than once; the container disposes the print system on shutdown
		services.TryAddEnumerable(ServiceDescriptor.Singleton<IPrintSystem, CupsPrintSystem>
		(
			serviceProvider => (CupsPrintSystem)CupsPrintSystemFactory.CreateForEnvironment
			(
				options,
				Environment.GetEnvironmentVariable(CupsEndpoint.ServerEnvironmentVariable),
				serviceProvider.GetService<ILoggerFactory>(),
				serviceProvider.GetService<IPdfRasterizer>() as IPdfCombiner
			))
		);

		return services;
	}
}
