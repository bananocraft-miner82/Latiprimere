using System.Diagnostics.CodeAnalysis;
using Latiprimere.CloudPrinting.Server;
using Latiprimere.CloudPrinting.Server.Hosting;
using Latiprimere.CloudPrinting.Server.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Microsoft.AspNetCore.Builder;

/// <summary>
/// Lets offices in to collect their print jobs, and clients in to print.
/// </summary>
public static class LatiprimereCloudPrintingEndpointRouteBuilderExtensions
{
	/// <summary>
	/// Maps the address that offices share their printers at and collect their jobs from. Each office reaches only its own
	/// printers: which office it is comes from its sign-in, never from the address.
	/// </summary>
	/// <param name="endpoints">The application's endpoints.</param>
	/// <param name="pattern">The address, which a printer's name follows, such as
	/// <c>https://example.com/ipp/print/labels</c>.</param>
	/// <param name="authorizationPolicy">The authorisation policy that lets offices in, which must sign them in with a
	/// claim of type <see cref="CloudPrintServerOptions.OfficeClaimType"/>; or <see langword="null"/> for the one that
	/// <c>AddLatiprimereCloudPrintOfficeSignIn</c> adds.</param>
	/// <returns>The endpoint, to add to its conventions, such as a rate limit.</returns>
	/// <exception cref="InvalidOperationException">The server hasn't been added, or there is no such policy: the endpoint
	/// is never open to anyone.</exception>
	public static IEndpointConventionBuilder MapLatiprimereCloudPrintOffices
	(
		this IEndpointRouteBuilder               endpoints,
		[StringSyntax("Route")] string           pattern = "/ipp/print",
		string?                                  authorizationPolicy = null
	)
	{
		ArgumentNullException.ThrowIfNull(endpoints);
		ArgumentNullException.ThrowIfNull(pattern);

		OfficeEndpoint endpoint = LatiprimereCloudPrintingEndpointRouteBuilderExtensions.Find<OfficeEndpoint>(endpoints);
		string policyName = authorizationPolicy ?? CloudPrintOfficeSignInDefaults.PolicyName;

		LatiprimereCloudPrintingEndpointRouteBuilderExtensions.CheckPolicy(endpoints, policyName, authorizationPolicy is null ? ExceptionMessages.OfficeSignInNotAdded : null);

		return endpoints
			.MapPost($"{pattern.TrimEnd('/')}/{{{IppEndpoint.PrinterRouteValue}}}", new RequestDelegate(endpoint.InvokeAsync))
			.RequireAuthorization(policyName)
			.DisableRequestTimeout();  // Offices are kept waiting for jobs, for as long as the settings say
	}

	/// <summary>
	/// Maps the address that software of any kind can print to an office's printers at, with IPP: a separate print service,
	/// CUPS, or another Latiprimere application with <c>Latiprimere.Ipp</c>. Without this only the application itself
	/// prints. Each client reaches only the printers its sign-in names, and sees only its own jobs.
	/// </summary>
	/// <param name="endpoints">The application's endpoints.</param>
	/// <param name="pattern">The address, which an office's and a printer's name follow, such as
	/// <c>ipps://example.com:443/ipp/cloud/amsterdam/labels</c>. Not the one offices use.</param>
	/// <param name="authorizationPolicy">The authorisation policy that lets clients in, which must sign them in with a
	/// claim of type <see cref="CloudPrintServerOptions.ClientClaimType"/> and one of type
	/// <see cref="CloudPrintServerOptions.PrinterClaimType"/> for each printer or office they can use; or
	/// <see langword="null"/> for the one that <c>AddLatiprimereCloudPrintClientSignIn</c> adds.</param>
	/// <returns>The endpoint, to add to its conventions, such as a rate limit.</returns>
	/// <exception cref="InvalidOperationException">The server hasn't been added, or there is no such policy: the endpoint
	/// is never open to anyone.</exception>
	public static IEndpointConventionBuilder MapLatiprimereCloudPrintClients
	(
		this IEndpointRouteBuilder               endpoints,
		[StringSyntax("Route")] string           pattern = "/ipp/cloud",
		string?                                  authorizationPolicy = null
	)
	{
		ArgumentNullException.ThrowIfNull(endpoints);
		ArgumentNullException.ThrowIfNull(pattern);

		ClientEndpoint endpoint = LatiprimereCloudPrintingEndpointRouteBuilderExtensions.Find<ClientEndpoint>(endpoints);
		string policyName = authorizationPolicy ?? CloudPrintClientSignInDefaults.PolicyName;
		LatiprimereCloudPrintingEndpointRouteBuilderExtensions.CheckPolicy(endpoints, policyName, authorizationPolicy is null ? ExceptionMessages.ClientSignInNotAdded : null);

		return endpoints
			.MapPost
			(
				$"{pattern.TrimEnd('/')}/{{{ClientEndpoint.OfficeRouteValue}}}/{{{IppEndpoint.PrinterRouteValue}}}/{{{ClientEndpoint.JobRouteValue}:int?}}",
				new RequestDelegate(endpoint.InvokeAsync)
			)
			.RequireAuthorization(policyName)
			.DisableRequestTimeout();  // A large document can take a while to send
	}

	/// <summary>
	/// Finds an endpoint.
	/// </summary>
	/// <typeparam name="TEndpoint">The endpoint.</typeparam>
	/// <param name="endpoints">The application's endpoints.</param>
	/// <returns>The endpoint.</returns>
	/// <exception cref="InvalidOperationException">The server hasn't been added.</exception>
	private static TEndpoint Find<TEndpoint>(IEndpointRouteBuilder endpoints)
		where TEndpoint : IppEndpoint
	{
		return endpoints.ServiceProvider.GetService<TEndpoint>() ?? throw new InvalidOperationException(ExceptionMessages.ServerNotAdded);
	}

	/// <summary>
	/// Checks that there is an authorisation policy.
	/// </summary>
	/// <param name="endpoints">The application's endpoints.</param>
	/// <param name="name">The policy's name.</param>
	/// <param name="notAdded">What to say if this package's own hasn't been added, or <see langword="null"/> if the policy
	/// is the application's.</param>
	/// <exception cref="InvalidOperationException">There is no such policy.</exception>
	private static void CheckPolicy(IEndpointRouteBuilder endpoints, string name, string? notAdded)
	{
		// A policy's provider can be asynchronous, but this is done once, as the application starts
		if (endpoints.ServiceProvider.GetService<IAuthorizationPolicyProvider>()?.GetPolicyAsync(name).GetAwaiter().GetResult() is null)
		{
			throw new InvalidOperationException(notAdded ?? ExceptionMessages.FormatPolicyNotFound(name));
		}
	}
}
