using System.IO.Pipelines;
using System.Net;
using System.Net.Http.Headers;
using Latiprimere.CloudPrinting.Server.Operations;
using Latiprimere.CloudPrinting.Server.Protocol;
using Latiprimere.Ipp.Raw;

namespace Latiprimere.CloudPrinting.Server.Hosting;

/// <summary>
/// Answers the application's own IPP requests in this process, so nothing of them goes over a network, and offices have
/// no address at which to make them.
/// </summary>
internal sealed class LocalIppMessageHandler : HttpMessageHandler
{
	private const string UriPrefix = "ipp://cloud/";   // Never looked up

	private readonly ApplicationOperations operations; // Answers the requests

	/// <summary>
	/// Initialises a new instance of the <see cref="LocalIppMessageHandler"/> class.
	/// </summary>
	/// <param name="operations">Answers the requests.</param>
	internal LocalIppMessageHandler(ApplicationOperations operations)
	{
		this.operations = operations;
	}

	/// <summary>
	/// Makes the address the application's requests to a printer name.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <returns>The address.</returns>
	internal static string ToPrinterUri(string officeId, string printerName)
	{
		return $"{LocalIppMessageHandler.UriPrefix}{officeId}/{printerName}";
	}

	/// <inheritdoc/>
	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		// The content writes itself, so it is read through a pipe, a little at a time: a document isn't held in memory
		Pipe pipe = new Pipe();
		using CancellationTokenSource writing = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		Task written = LocalIppMessageHandler.WriteAsync(request.Content, pipe.Writer, writing.Token);

		try
		{
			byte[] answer = await this.AnswerAsync(request.RequestUri, pipe.Reader.AsStream(), cancellationToken).ConfigureAwait(false);

			HttpResponseMessage response = new HttpResponseMessage(HttpStatusCode.OK)
			{
				Content        = new ByteArrayContent(answer),
				RequestMessage = request
			};

			response.Content.Headers.ContentType = new MediaTypeHeaderValue(IppRawProtocol.ContentType);

			return response;
		}
		finally
		{
			// Stops a document that was refused before it was read. Done before returning, as the stream is the caller's
			await writing.CancelAsync().ConfigureAwait(false);
			await pipe.Reader.CompleteAsync().ConfigureAwait(false);
			await written.ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Writes a request to the pipe. A failure, such as of the application's own document stream, reaches whoever reads
	/// it, as it was.
	/// </summary>
	/// <param name="content">The request.</param>
	/// <param name="writer">The pipe.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once it is written, or has failed.</returns>
	private static async Task WriteAsync(HttpContent? content, PipeWriter writer, CancellationToken cancellationToken)
	{
		Exception? failure = null;

		try
		{
			if (content is not null)
			{
				await content.CopyToAsync(writer.AsStream(leaveOpen: true), cancellationToken).ConfigureAwait(false);
			}
		}
#pragma warning disable CA1031 // Passed on through the pipe
		catch (Exception exception)
#pragma warning restore CA1031
		{
			failure = exception;
		}

		await writer.CompleteAsync(failure).ConfigureAwait(false);
	}

	/// <summary>
	/// Answers a request.
	/// </summary>
	/// <param name="uri">Its address.</param>
	/// <param name="body">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The answer.</returns>
	private async Task<byte[]> AnswerAsync(Uri? uri, Stream body, CancellationToken cancellationToken)
	{
		string[] names = (uri?.AbsolutePath ?? string.Empty).Trim('/').Split('/');
		CloudRequest request = await IppMessages.ReadRequestAsync(body, cancellationToken).ConfigureAwait(false);
		request = request with
		{
			OfficeId    = names[0],
			PrinterName = names[^1],
			PrinterUri  = LocalIppMessageHandler.ToPrinterUri(names[0], names[^1])
		};

		try
		{
			return await IppMessages.ToBytesAsync(await this.operations.AnswerAsync(request, cancellationToken).ConfigureAwait(false), request).ConfigureAwait(false);
		}
		catch (JobRefusedException refusal)
		{
			throw new PrintException(refusal.Message, refusal);
		}
	}
}
