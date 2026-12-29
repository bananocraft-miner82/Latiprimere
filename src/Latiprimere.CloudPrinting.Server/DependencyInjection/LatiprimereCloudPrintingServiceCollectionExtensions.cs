using System.Diagnostics.CodeAnalysis;
using Latiprimere;
using Latiprimere.CloudPrinting.Server;
using Latiprimere.CloudPrinting.Server.Hosting;
using Latiprimere.CloudPrinting.Server.Queue;
using Latiprimere.CloudPrinting.Server.Storage;
using Latiprimere.Rendering;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Adds the cloud end of printing to an office to a service collection.
/// </summary>
public static class LatiprimereCloudPrintingServiceCollectionExtensions
{
	/// <summary>
	/// Adds offices' printers to the application's <see cref="IPrinterCatalog"/>, with IDs such as
	/// <c>cloud:amsterdam/labels</c>, and keeps their jobs in files until each office collects them. The application must
	/// also let offices in, with <c>MapLatiprimereCloudPrintOffices</c>.
	/// </summary>
	/// <remarks>
	/// Everything kept is encrypted with ASP.NET Core Data Protection, whose keys the application must keep between
	/// restarts: without them, waiting jobs are lost.
	/// </remarks>
	/// <param name="services">The service collection.</param>
	/// <param name="configure">Sets <see cref="CloudPrintServerOptions.Directory"/>, and any other settings.</param>
	/// <returns>The same service collection, for chaining.</returns>
	/// <exception cref="ArgumentException">A setting isn't valid.</exception>
	public static IServiceCollection AddLatiprimereCloudPrintServer(this IServiceCollection services, Action<CloudPrintServerOptions> configure)
	{
		ArgumentNullException.ThrowIfNull(services);
		ArgumentNullException.ThrowIfNull(configure);

		CloudPrintServerOptions options = LatiprimereCloudPrintingServiceCollectionExtensions.AddServer(services, configure, needsDirectory: true);

		services.TryAddSingleton<ICloudPrintStore>
		(
			serviceProvider => CloudPrintFileStore.Open(options.Directory, CloudPrintLog.CreateLogger(serviceProvider.GetService<ILoggerFactory>()))
		);

		return services;
	}

	/// <summary>
	/// Adds offices' printers to the application's <see cref="IPrinterCatalog"/>, and keeps their jobs in a store of the
	/// application's own, such as a database that several servers share.
	/// </summary>
	/// <typeparam name="TStore">The store.</typeparam>
	/// <param name="services">The service collection.</param>
	/// <param name="configure">Changes the settings, or <see langword="null"/> for the defaults.
	/// <see cref="CloudPrintServerOptions.Directory"/> isn't used.</param>
	/// <returns>The same service collection, for chaining.</returns>
	/// <exception cref="ArgumentException">A setting isn't valid.</exception>
	public static IServiceCollection AddLatiprimereCloudPrintServer<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TStore>
	(
		this IServiceCollection          services,
		Action<CloudPrintServerOptions>? configure = null
	)
		where TStore : class, ICloudPrintStore
	{
		ArgumentNullException.ThrowIfNull(services);

		LatiprimereCloudPrintingServiceCollectionExtensions.AddServer(services, configure, needsDirectory: false);
		services.TryAddSingleton<ICloudPrintStore, TStore>();

		return services;
	}

	/// <summary>
	/// Adds a sign-in for offices, with the name and secret the application gives each: the authentication scheme and
	/// authorisation policy in <see cref="CloudPrintOfficeSignInDefaults"/>. The application's own users aren't affected.
	/// </summary>
	/// <typeparam name="TDirectory">Finds which offices there are.</typeparam>
	/// <param name="services">The service collection.</param>
	/// <returns>The same service collection, for chaining.</returns>
	public static IServiceCollection AddLatiprimereCloudPrintOfficeSignIn<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TDirectory>(this IServiceCollection services)
		where TDirectory : class, ICloudPrintOfficeDirectory
	{
		ArgumentNullException.ThrowIfNull(services);

		// Scoped, so it can use the application's database context
		services.TryAddScoped<ICloudPrintOfficeDirectory, TDirectory>();

		return LatiprimereCloudPrintingServiceCollectionExtensions.AddSignIn<OfficeSignInHandler>(services, CloudPrintOfficeSignInDefaults.AuthenticationScheme, CloudPrintOfficeSignInDefaults.PolicyName);
	}

	/// <summary>
	/// Adds a sign-in for clients, which is any software that prints with IPP, with the name and secret the application
	/// gives each: the authentication scheme and authorisation policy in <see cref="CloudPrintClientSignInDefaults"/>. The
	/// application's own users and offices aren't affected.
	/// </summary>
	/// <typeparam name="TDirectory">Finds which clients there are.</typeparam>
	/// <param name="services">The service collection.</param>
	/// <returns>The same service collection, for chaining.</returns>
	/// <remarks>
	/// The secrets are random ones from <see cref="CloudPrintSecret"/>, for software to keep. For people with passwords of
	/// their own, use the application's authentication, and give its policy to <c>MapLatiprimereCloudPrintClients</c>.
	/// </remarks>
	public static IServiceCollection AddLatiprimereCloudPrintClientSignIn<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TDirectory>(this IServiceCollection services)
		where TDirectory : class, ICloudPrintClientDirectory
	{
		ArgumentNullException.ThrowIfNull(services);

		// Scoped, so it can use the application's database context
		services.TryAddScoped<ICloudPrintClientDirectory, TDirectory>();

		return LatiprimereCloudPrintingServiceCollectionExtensions.AddSignIn<ClientSignInHandler>(services, CloudPrintClientSignInDefaults.AuthenticationScheme, CloudPrintClientSignInDefaults.PolicyName);
	}

	/// <summary>
	/// Adds a sign-in with a name and secret, and a policy that lets in only those who used it.
	/// </summary>
	/// <typeparam name="THandler">Checks the name and secret.</typeparam>
	/// <param name="services">The service collection.</param>
	/// <param name="scheme">The authentication scheme's name.</param>
	/// <param name="policyName">The policy's name.</param>
	/// <returns>The same service collection, for chaining.</returns>
	private static IServiceCollection AddSignIn<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] THandler>(IServiceCollection services, string scheme, string policyName)
		where THandler : BasicSignInHandler
	{
		// ASP.NET Core takes a scheme only once
		if (services.Any(service => service.ServiceType == typeof(THandler)))
		{
			return services;
		}

		services.TryAddSingleton(serviceProvider => new SignInDelay(serviceProvider.GetService<TimeProvider>() ?? TimeProvider.System));
		services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, THandler>(scheme, configureOptions: null);
		services.AddAuthorizationBuilder().AddPolicy(policyName, policy => policy.AddAuthenticationSchemes(scheme).RequireAuthenticatedUser());

		return services;
	}

	/// <summary>
	/// Adds everything but the store.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <param name="configure">Changes the settings.</param>
	/// <param name="needsDirectory">Whether the settings must name a folder.</param>
	/// <returns>The settings.</returns>
	private static CloudPrintServerOptions AddServer(IServiceCollection services, Action<CloudPrintServerOptions>? configure, bool needsDirectory)
	{
		// Captured and checked now, where the mistake was made, rather than at the first request
		CloudPrintServerOptions options = new CloudPrintServerOptions();
		configure?.Invoke(options);
		options.Validate(needsDirectory);

		services.AddDataProtection();
		services.TryAddSingleton(options);

		services.TryAddSingleton
		(
			serviceProvider => new CloudPrintQueue
			(
				serviceProvider.GetRequiredService<ICloudPrintStore>(),
				serviceProvider.GetRequiredService<IDataProtectionProvider>(),
				serviceProvider.GetRequiredService<CloudPrintServerOptions>(),
				serviceProvider.GetService<TimeProvider>() ?? TimeProvider.System,
				CloudPrintLog.CreateLogger(serviceProvider.GetService<ILoggerFactory>())
			)
		);

		services.TryAddSingleton
		(
			serviceProvider => new OfficeEndpoint
			(
				serviceProvider.GetRequiredService<CloudPrintQueue>(),
				CloudPrintLog.CreateLogger(serviceProvider.GetService<ILoggerFactory>()),
				serviceProvider.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping
			)
		);

		services.TryAddSingleton
		(
			serviceProvider => new ClientEndpoint
			(
				serviceProvider.GetRequiredService<CloudPrintQueue>(),
				CloudPrintLog.CreateLogger(serviceProvider.GetService<ILoggerFactory>())
			)
		);

		services.TryAddSingleton(serviceProvider => new CloudPrintServer(serviceProvider.GetRequiredService<CloudPrintQueue>()));

		services.TryAddEnumerable
		(
			ServiceDescriptor.Singleton<IPrintSystem, CloudPrintSystem>
			(
				serviceProvider => new CloudPrintSystem
				(
					serviceProvider.GetRequiredService<CloudPrintQueue>(),
					serviceProvider.GetService<IPdfRasterizer>(),
					serviceProvider.GetService<ILoggerFactory>()
				)
			)
		);

		services.TryAddEnumerable
		(
			ServiceDescriptor.Singleton<IHostedService, CloudPrintMaintenanceService>
			(
				serviceProvider => new CloudPrintMaintenanceService
				(
					serviceProvider.GetRequiredService<CloudPrintQueue>(),
					CloudPrintLog.CreateLogger(serviceProvider.GetService<ILoggerFactory>())
				)
			)
		);

		return options;
	}
}
