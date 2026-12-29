using System.Net.Http.Headers;
using System.Security.Claims;
using Latiprimere.CloudPrinting.Server.Operations;
using Latiprimere.CloudPrinting.Server.Protocol;
using Latiprimere.CloudPrinting.Server.Queue;
using Latiprimere.Ipp.Raw;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Server.Hosting;

/// <summary>
/// Answers the HTTP requests of software that prints. The address gives the office and printer; the client, and which
/// printers it may use, come only from the sign-in.
/// </summary>
internal sealed class ClientEndpoint : IppEndpoint
{
	/// <summary>
	/// The route value that names the office.
	/// </summary>
	internal const string OfficeRouteValue = "office";

	/// <summary>
	/// The route value with a job's number, which is only in a job's own address.
	/// </summary>
	internal const string JobRouteValue = "job";

	private const int MaxLoggedClaim = 200;  // The most of a claim that is logged, in bytes

	private readonly ApplicationOperations operations;  // Answers what the requests ask
	private readonly RequestCounter uploads;            // How many documents each client is sending

	/// <summary>
	/// Initialises a new instance of the <see cref="ClientEndpoint"/> class.
	/// </summary>
	/// <param name="queue">The printers and jobs.</param>
	/// <param name="logger">Where to log.</param>
	internal ClientEndpoint(CloudPrintQueue queue, ILogger logger)
		: base(queue.Options, logger, queue.Options.ClientClaimType)
	{
		this.operations = new ApplicationOperations(queue);
		this.uploads = new RequestCounter(queue.Options.MaxUploadsPerClient);
	}

	/// <inheritdoc/>
	/// <remarks>Its document is measured as it is stored, so one that is too large gets an answer in IPP.</remarks>
	protected override long? MaxRequestBytes
	{
		get
		{
			return null;
		}
	}

	/// <inheritdoc/>
	protected override string? ReadCaller(string name)
	{
		return CloudNames.IsClientName(name) ? name : null;
	}

	/// <inheritdoc/>
	protected override async Task AnswerAsync(HttpContext context, string caller, string printerName)
	{
		if (CloudNames.Normalize(context.GetRouteValue(ClientEndpoint.OfficeRouteValue) as string) is not { } officeId)
		{
			context.Response.StatusCode = StatusCodes.Status404NotFound;

			return;
		}

		CancellationToken cancellationToken = context.RequestAborted;
		CloudRequest request = await IppMessages.ReadRequestAsync(context.Request.Body, cancellationToken).ConfigureAwait(false);

		request = request with
		{
			ClientId       = caller,
			Authentication = ClientEndpoint.ReadAuthentication(context),
			OfficeId       = officeId,
			PrinterName    = printerName,
			PrinterUri     = IppEndpoint.ToPrinterUri(context.Request, ClientEndpoint.ReadPrinterPath(context))
		};

		CloudAnswer answer = await this.CreateAnswerAsync(context.User, request, cancellationToken).ConfigureAwait(false);
		CloudPrintLog.ClientAnswered(this.Logger, caller, request.Operation, officeId, printerName, answer.Status);

		await IppEndpoint.WriteAsync(context, answer, request, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Reads how a client signed in from the request itself, as the application chooses the sign-in.
	/// </summary>
	/// <param name="context">The request.</param>
	/// <returns>IPP's keyword for it (RFC 8011, 5.4.2, and PWG 5100.23 for access tokens).</returns>
	private static string ReadAuthentication(HttpContext context)
	{
		if (!AuthenticationHeaderValue.TryParse(context.Request.Headers.Authorization, out AuthenticationHeaderValue? header))
		{
			return context.Connection.ClientCertificate is null ? "none" : "certificate";
		}

		return header.Scheme.ToUpperInvariant() switch
		{
			"BASIC"     => "basic",
			"DIGEST"    => "digest",
			"NEGOTIATE" => "negotiate",
			"BEARER"    => "oauth",
			_           => "none"
		};
	}

	/// <summary>
	/// Gets the path of the printer that was asked. A job's own address is its printer's with the job's number after it.
	/// </summary>
	/// <param name="context">The request.</param>
	/// <returns>The path.</returns>
	private static string ReadPrinterPath(HttpContext context)
	{
		string path = (context.Request.Path.Value ?? string.Empty).TrimEnd('/');

		return context.GetRouteValue(ClientEndpoint.JobRouteValue) is null ? path : path[..path.LastIndexOf('/')];
	}

	/// <summary>
	/// Checks that a request names what it is about, as every IPP request must, and that it is the printer it was sent to.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <returns>Whether it is.</returns>
	private static bool HasTarget(CloudRequest request)
	{
		if (request.OperationAttributes.Has("printer-uri"))
		{
			return true;
		}

		// A job is found by its number at the printer in the address, so one of another printer mustn't be taken for it
		return request.OperationAttributes.GetText("job-uri") is { } job
			&& job.LastIndexOf('/') is int slash and > 0
			&& job[..slash].EndsWith($"/{request.OfficeId}/{request.PrinterName}", StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// Reads the claims that name printers whoever signed in may use.
	/// </summary>
	/// <param name="user">Who the request is from.</param>
	/// <param name="request">The request.</param>
	/// <returns>What they say.</returns>
	private IEnumerable<string> ReadPrinterClaims(ClaimsPrincipal user, CloudRequest request)
	{
		return user.Identities
			.Where(identity => identity.IsAuthenticated && identity.HasClaim(this.Options.ClientClaimType, request.ClientId ?? string.Empty))
			.SelectMany(identity => identity.FindAll(this.Options.PrinterClaimType))
			.Select(claim => claim.Value);
	}

	/// <summary>
	/// Checks whether whoever signed in may use a printer.
	/// </summary>
	/// <param name="user">Who the request is from.</param>
	/// <param name="request">The request.</param>
	/// <returns>Whether they may.</returns>
	private bool MayUse(ClaimsPrincipal user, CloudRequest request)
	{
		return this.ReadPrinterClaims(user, request)
			.Any
			(
				value => CloudNames.TryParseAllowed(value, out string? officeId, out string? printerName)
					&& officeId == request.OfficeId
					&& (printerName is null || printerName == request.PrinterName)
			);
	}

	/// <summary>
	/// Logs why a client was told there is no such printer, with any of its claims that can't be one, as a mistake there
	/// is found nowhere else.
	/// </summary>
	/// <param name="user">Who the request is from.</param>
	/// <param name="request">The request.</param>
	private void LogNotAllowed(ClaimsPrincipal user, CloudRequest request)
	{
		CloudPrintLog.PrinterNotAllowed(this.Logger, request.ClientId, request.OfficeId, request.PrinterName, this.Options.PrinterClaimType);

		foreach (string value in this.ReadPrinterClaims(user, request).Where(value => !CloudNames.TryParseAllowed(value, out _, out _)))
		{
			CloudPrintLog.PrinterClaimNotValid(this.Logger, request.ClientId, IppText.Clean(value, ClientEndpoint.MaxLoggedClaim));
		}
	}

	/// <summary>
	/// Answers a request that was read.
	/// </summary>
	/// <param name="user">Who it is from.</param>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">Cancelled when the client has gone.</param>
	/// <returns>The answer.</returns>
	private async Task<CloudAnswer> CreateAnswerAsync(ClaimsPrincipal user, CloudRequest request, CancellationToken cancellationToken)
	{
		// The same answer as for a printer that doesn't exist, so it doesn't say which there are
		if (!this.MayUse(user, request))
		{
			this.LogNotAllowed(user, request);

			return ApplicationOperations.PrinterNotFound();
		}

		// Another version can say it otherwise, so that is refused for what it is
		if (request.HasKnownVersion && !ClientEndpoint.HasTarget(request))
		{
			return new CloudAnswer(IppStatusCode.ClientErrorBadRequest, "The request doesn't name this printer or a job of it.");
		}

		bool isUpload = request.Operation == IppOperation.PrintJob;

		// Each holds a file and memory for as long as the client takes to send it
		if (isUpload && !this.uploads.TryEnter(request.ClientId!))
		{
			return new CloudAnswer(IppStatusCode.ServerErrorBusy, "This client is sending as many documents as it can.");
		}

		try
		{
			return await this.operations.AnswerAsync(request, cancellationToken).ConfigureAwait(false);
		}
		catch (JobRefusedException refusal)
		{
			return new CloudAnswer(refusal.Status, refusal.ClientMessage, refusal.Attribute);
		}
		finally
		{
			if (isUpload)
			{
				this.uploads.Leave(request.ClientId!);
			}
		}
	}
}
