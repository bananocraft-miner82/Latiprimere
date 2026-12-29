using System.Globalization;
using System.Security.Claims;
using Latiprimere.CloudPrinting.Server.Protocol;
using Latiprimere.Ipp.Raw;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace Latiprimere.CloudPrinting.Server.Hosting;

/// <summary>
/// Answers HTTP requests that hold IPP ones. The address gives the printer; who asks comes only from the sign-in.
/// </summary>
internal abstract class IppEndpoint
{
	/// <summary>
	/// The route value that names the printer.
	/// </summary>
	internal const string PrinterRouteValue = "printer";

	private readonly string callerClaimType;  // The claim that names who asks

	/// <summary>
	/// Initialises a new instance of the <see cref="IppEndpoint"/> class.
	/// </summary>
	/// <param name="options">The settings.</param>
	/// <param name="logger">Where to log.</param>
	/// <param name="callerClaimType">The claim that names who asks.</param>
	protected IppEndpoint(CloudPrintServerOptions options, ILogger logger, string callerClaimType)
	{
		this.Options = options;
		this.Logger = logger;
		this.callerClaimType = callerClaimType;
	}

	/// <summary>
	/// Gets the settings.
	/// </summary>
	protected CloudPrintServerOptions Options { get; }

	/// <summary>
	/// Gets where to log.
	/// </summary>
	protected ILogger Logger { get; }

	/// <summary>
	/// Gets the most bytes in a request, or <see langword="null"/> if its document is measured as it is read.
	/// </summary>
	protected abstract long? MaxRequestBytes { get; }

	/// <summary>
	/// Answers a request.
	/// </summary>
	/// <param name="context">The request, and its answer.</param>
	/// <returns>A task that completes once it is answered.</returns>
	internal async Task InvokeAsync(HttpContext context)
	{
		// The sign-in checks this too, but the application can have one of its own
		if (!context.Request.IsHttps && !this.Options.AllowHttp)
		{
			CloudPrintLog.NotEncrypted(this.Logger, context.Connection.RemoteIpAddress);
			context.Response.StatusCode = StatusCodes.Status403Forbidden;

			return;
		}

		if (this.FindCaller(context.User) is not { } caller)
		{
			CloudPrintLog.NoCaller(this.Logger, this.callerClaimType);
			context.Response.StatusCode = StatusCodes.Status403Forbidden;

			return;
		}

		if (CloudNames.Normalize(context.GetRouteValue(IppEndpoint.PrinterRouteValue) as string) is not { } printerName)
		{
			context.Response.StatusCode = StatusCodes.Status404NotFound;

			return;
		}

		if (context.Request.ContentType?.Split(';')[0].Trim().Equals(IppRawProtocol.ContentType, StringComparison.OrdinalIgnoreCase) != true)
		{
			context.Response.StatusCode = StatusCodes.Status415UnsupportedMediaType;

			return;
		}

		if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
		{
			limit.MaxRequestBodySize = this.MaxRequestBytes;
		}

		try
		{
			await this.AnswerAsync(context, caller, printerName).ConfigureAwait(false);
		}
		catch (FormatException exception)
		{
			CloudPrintLog.RequestUnreadable(this.Logger, caller, exception);
			context.Response.StatusCode = StatusCodes.Status400BadRequest;
		}
		catch (BadHttpRequestException exception) when (!context.Response.HasStarted)
		{
			context.Response.StatusCode = exception.StatusCode;
		}
		catch (Exception exception) when (exception is OperationCanceledException or IOException && context.RequestAborted.IsCancellationRequested)
		{
			// Whoever asked has gone, so there is nobody to answer
		}
	}

	/// <summary>
	/// Checks the name in the sign-in's claim.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>The name to use, or <see langword="null"/> if it isn't valid.</returns>
	protected abstract string? ReadCaller(string name);

	/// <summary>
	/// Reads the request and answers it.
	/// </summary>
	/// <param name="context">The request, and its answer.</param>
	/// <param name="caller">Who asks.</param>
	/// <param name="printerName">The printer.</param>
	/// <returns>A task that completes once it is answered.</returns>
	/// <exception cref="FormatException">The request can't be read.</exception>
	protected abstract Task AnswerAsync(HttpContext context, string caller, string printerName);

	/// <summary>
	/// Makes a printer's address, as whoever asks reaches it. The port is always in it, as IPP's own isn't HTTP's.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="path">The printer's path.</param>
	/// <returns>The address.</returns>
	protected static string ToPrinterUri(HttpRequest request, string path)
	{
		int port = request.Host.Port ?? (request.IsHttps ? 443 : 80);

		return string.Create(CultureInfo.InvariantCulture, $"{(request.IsHttps ? "ipps" : "ipp")}://{new HostString(request.Host.Host, port)}{request.PathBase}{path}");
	}

	/// <summary>
	/// Writes an answer, without its document.
	/// </summary>
	/// <param name="context">The request.</param>
	/// <param name="answer">The answer.</param>
	/// <param name="request">What was asked.</param>
	/// <param name="cancellationToken">Cancelled when whoever asked has gone.</param>
	/// <returns>A task that completes when it is written.</returns>
	protected static async Task WriteAsync(HttpContext context, CloudAnswer answer, CloudRequest request, CancellationToken cancellationToken)
	{
		byte[] bytes = await IppMessages.ToBytesAsync(answer, request).ConfigureAwait(false);
		context.Response.ContentType = IppRawProtocol.ContentType;
		context.Response.Headers.CacheControl = "no-store";

		// Without a length, a document follows
		context.Response.ContentLength = answer.Document is null ? bytes.Length : null;
		await context.Response.Body.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Finds who signed in.
	/// </summary>
	/// <param name="user">Who the request is from.</param>
	/// <returns>The name, or <see langword="null"/> if there isn't exactly one that is valid.</returns>
	private string? FindCaller(ClaimsPrincipal user)
	{
		string[] names = user.Identities
			.Where(identity => identity.IsAuthenticated)
			.SelectMany(identity => identity.FindAll(this.callerClaimType))
			.Select(claim => claim.Value)
			.Distinct(StringComparer.Ordinal)
			.ToArray();

		return names.Length == 1 ? this.ReadCaller(names[0]) : null;
	}
}
