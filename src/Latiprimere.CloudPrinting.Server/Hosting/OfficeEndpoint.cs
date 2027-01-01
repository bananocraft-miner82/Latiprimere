using Latiprimere.CloudPrinting.Server.Operations;
using Latiprimere.CloudPrinting.Server.Protocol;
using Latiprimere.CloudPrinting.Server.Queue;
using Latiprimere.Ipp.Raw;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Server.Hosting;

/// <summary>
/// Answers offices' HTTP requests. The address gives the printer; the office comes only from the sign-in.
/// </summary>
internal sealed class OfficeEndpoint : IppEndpoint
{
	private const int DocumentsPerPrinter = 2;     // One, and one whose connection was lost and hasn't ended yet

	private readonly OfficeOperations operations;  // Answers what the requests ask
	private readonly RequestCounter documents;     // How many documents each office is collecting

	/// <summary>
	/// Initialises a new instance of the <see cref="OfficeEndpoint"/> class.
	/// </summary>
	/// <param name="queue">The printers and jobs.</param>
	/// <param name="logger">Where to log.</param>
	/// <param name="stopping">A token that is cancelled when the application stops.</param>
	internal OfficeEndpoint(CloudPrintQueue queue, ILogger logger, CancellationToken stopping)
		: base(queue.Options, logger, queue.Options.OfficeClaimType)
	{
		this.operations = new OfficeOperations(queue, logger, stopping);
		this.documents = new RequestCounter(queue.Options.MaxPrintersPerOffice * OfficeEndpoint.DocumentsPerPrinter);
	}

	/// <inheritdoc/>
	/// <remarks>An office never sends a document.</remarks>
	protected override long? MaxRequestBytes
	{
		get
		{
			return IppRawProtocol.MaxMessageBytes;
		}
	}

	/// <inheritdoc/>
	protected override string? ReadCaller(string name)
	{
		return CloudNames.Normalize(name);
	}

	/// <inheritdoc/>
	protected override async Task AnswerAsync(HttpContext context, string caller, string printerName)
	{
		CancellationToken cancellationToken = context.RequestAborted;
		CloudRequest request = await IppMessages.ReadRequestAsync(context.Request.Body, cancellationToken).ConfigureAwait(false);
		request = request with
		{
			OfficeId    = caller,
			PrinterName = printerName,
			PrinterUri  = IppEndpoint.ToPrinterUri(context.Request, context.Request.Path)
		};

		if (request.Operation != IppOperation.FetchDocument)
		{
			await this.AnswerAsync(context, request, cancellationToken).ConfigureAwait(false);

			return;
		}

		// Each holds a file and memory for as long as the office takes to read it
		if (!this.documents.TryEnter(caller))
		{
			await IppEndpoint.WriteAsync(context, new CloudAnswer(IppStatusCode.ServerErrorBusy, "The office is collecting as many documents as it can."), request, cancellationToken).ConfigureAwait(false);

			return;
		}

		try
		{
			await this.AnswerAsync(context, request, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			this.documents.Leave(caller);
		}
	}

	/// <summary>
	/// Answers a request that was read, with its document if it has one.
	/// </summary>
	/// <param name="context">The request, and its answer.</param>
	/// <param name="request">What was asked.</param>
	/// <param name="cancellationToken">Cancelled when the office has gone.</param>
	/// <returns>A task that completes once it is answered.</returns>
	private async Task AnswerAsync(HttpContext context, CloudRequest request, CancellationToken cancellationToken)
	{
		CloudAnswer answer = await this.operations.AnswerAsync(request, cancellationToken).ConfigureAwait(false);

		using Stream? document = answer.Document;
		CloudPrintLog.RequestAnswered(this.Logger, request.OfficeId, request.PrinterName, request.Operation, answer.Status);

		await IppEndpoint.WriteAsync(context, answer, request, cancellationToken).ConfigureAwait(false);

		if (document is null)
		{
			return;
		}

		try
		{
			await document.CopyToAsync(context.Response.Body, cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			// The answer has started, so breaking it off is the only way to say that the document isn't whole
			CloudPrintLog.DocumentFailed(this.Logger, request.OfficeId, request.PrinterName, exception);
			context.Abort();
		}
	}
}
