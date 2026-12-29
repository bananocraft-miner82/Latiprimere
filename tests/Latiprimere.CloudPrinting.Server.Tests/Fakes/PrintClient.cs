using Latiprimere.Ipp.Raw;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Server.Tests.Fakes;

/// <summary>
/// Software that prints with IPP, which sends exactly what a test says.
/// </summary>
internal sealed class PrintClient : IDisposable
{
	/// <summary>
	/// The address clients print at.
	/// </summary>
	internal const string Root = "ipp/cloud";

	private readonly OfficeClient sender;  // Sends the requests, as an office's are sent

	/// <summary>
	/// Initialises a new instance of the <see cref="PrintClient"/> class.
	/// </summary>
	/// <param name="address">The server.</param>
	/// <param name="name">The client's name, or <see langword="null"/> to send no credentials.</param>
	/// <param name="secret">Its secret.</param>
	internal PrintClient(Uri address, string? name, string secret)
	{
		this.sender = new OfficeClient(address, name, secret, root: PrintClient.Root);
	}

	/// <summary>
	/// Gets the connection.
	/// </summary>
	internal HttpClient Http
	{
		get
		{
			return this.sender.Http;
		}
	}

	/// <summary>
	/// Sends a request without a document.
	/// </summary>
	/// <param name="operation">What to ask.</param>
	/// <param name="printer">The office and printer, such as <c>amsterdam/labels</c>.</param>
	/// <param name="more">More operation attributes.</param>
	/// <param name="job">The job attributes.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The answer.</returns>
	internal Task<OfficeAnswer> SendAsync(IppOperation operation, string printer, IppAttributeSet? more = null, IppAttributeSet? job = null, CancellationToken cancellationToken = default)
	{
		return this.sender.SendAsync(operation, printer, more, job, hasDevice: false, cancellationToken: cancellationToken);
	}

	/// <summary>
	/// Sends bytes as they are.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="printer">The office and printer.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The answer.</returns>
	internal Task<OfficeAnswer> SendAsync(byte[] request, string printer, CancellationToken cancellationToken = default)
	{
		return this.sender.SendAsync(request, printer, cancellationToken);
	}

	/// <summary>
	/// Prints a document.
	/// </summary>
	/// <param name="printer">The office and printer.</param>
	/// <param name="more">More operation attributes. Without a format, it is said to be a PDF.</param>
	/// <param name="job">The job attributes.</param>
	/// <param name="document">The document, or <see langword="null"/> for a small PDF.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The answer.</returns>
	internal async Task<OfficeAnswer> PrintAsync(string printer = "amsterdam/labels", IppAttributeSet? more = null, IppAttributeSet? job = null, byte[]? document = null, CancellationToken cancellationToken = default)
	{
		byte[] request = await this.CreatePrintAsync(printer, more ?? PrintClient.Format("application/pdf"), job, document).ConfigureAwait(false);

		return await this.sender.SendAsync(request, printer, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Makes the request that prints a document.
	/// </summary>
	/// <param name="printer">The office and printer.</param>
	/// <param name="more">More operation attributes.</param>
	/// <param name="job">The job attributes.</param>
	/// <param name="document">The document, or <see langword="null"/> for a small PDF.</param>
	/// <returns>The request, with the document after it.</returns>
	internal async Task<byte[]> CreatePrintAsync(string printer, IppAttributeSet more, IppAttributeSet? job = null, byte[]? document = null)
	{
		return [.. await this.sender.CreateAsync(IppOperation.PrintJob, printer, more, job, hasDevice: false).ConfigureAwait(false), .. document ?? CloudTestHost.Pdf];
	}

	/// <summary>
	/// Says what a document is.
	/// </summary>
	/// <param name="mimeType">Its MIME type.</param>
	/// <returns>The attributes, to add others to.</returns>
	internal static IppAttributeSet Format(string mimeType)
	{
		return new IppAttributeSet().Add(Tag.MimeMediaType, "document-format", mimeType);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.sender.Dispose();
	}
}
