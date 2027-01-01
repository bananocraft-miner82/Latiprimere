using SharpIpp.Models.Requests;
using SharpIpp.Models.Responses;
using SharpIpp.Protocol.Models;

namespace Latiprimere.Ipp;

/// <summary>
/// The IPP operations Latiprimere uses. Keeps the rest of the code independent of how requests are sent, and lets
/// tests substitute canned responses.
/// </summary>
/// <remarks>
/// Implementations translate transport and protocol failures into <see cref="PrintException"/>.
/// </remarks>
internal interface IIppClient
{
	/// <summary>
	/// Sends a CUPS-Get-Printers request.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The response, without printers if the server has no queues.</returns>
	/// <exception cref="PrintException">The request failed or was rejected.</exception>
	Task<CUPSGetPrintersResponse> GetCupsPrintersAsync(CUPSGetPrintersRequest request, CancellationToken cancellationToken);

	/// <summary>
	/// Sends a CUPS-Get-Default request and reads the default queue's name.
	/// </summary>
	/// <param name="serverUri">The base URI of the CUPS server.</param>
	/// <param name="requestingUserName">The user name to send.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The default queue's name, or <see langword="null"/> if no default is set.</returns>
	/// <exception cref="PrintException">The request failed or was rejected.</exception>
	Task<string?> GetCupsDefaultPrinterNameAsync(Uri serverUri, string requestingUserName, CancellationToken cancellationToken);

	/// <summary>
	/// Sends a Get-Printer-Attributes request.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The response.</returns>
	/// <exception cref="PrintException">The request failed or was rejected.</exception>
	Task<GetPrinterAttributesResponse> GetPrinterAttributesAsync(GetPrinterAttributesRequest request, CancellationToken cancellationToken);

	/// <summary>
	/// Sends a Get-Printer-Attributes request whose answer may hold more attributes than others are allowed, as
	/// <c>media-col-database</c> does, though no more bytes (ADR 0061).
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The response.</returns>
	/// <exception cref="PrintException">The request failed or was rejected, or its answer was still too
	/// large.</exception>
	/// <remarks>
	/// The default implementation sends it as <see cref="GetPrinterAttributesAsync"/> does.
	/// </remarks>
	Task<GetPrinterAttributesResponse> GetLargePrinterAttributesAsync(GetPrinterAttributesRequest request, CancellationToken cancellationToken)
	{
		return this.GetPrinterAttributesAsync(request, cancellationToken);
	}

	/// <summary>
	/// Sends a Get-Printer-Attributes request and returns every printer attribute as it was encoded, with its tag:
	/// including those the typed response leaves out, such as vendor and job template attributes (ADR 0032).
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The attributes in the order received; each value of a set is its own entry.</returns>
	/// <exception cref="PrintException">The request failed or was rejected.</exception>
	Task<IReadOnlyList<IppAttribute>> GetPrinterAttributeListAsync(GetPrinterAttributesRequest request, CancellationToken cancellationToken);

	/// <summary>
	/// Sends a Validate-Job request: the job's attributes, vendor attributes included, without its document
	/// (ADR 0033).
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="vendorAttributes">Attributes to add to the request's groups.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The names of the attributes the printer accepted the job without, as it says it doesn't support them or
	/// the values asked for; empty when it took them all.</returns>
	/// <exception cref="PrintException">The request failed, or the printer refused the attributes.</exception>
	Task<IReadOnlyList<string>> ValidateJobAsync(ValidateJobRequest request, IppVendorAttributes vendorAttributes, CancellationToken cancellationToken);

	/// <summary>
	/// Sends a Print-Job request.
	/// </summary>
	/// <param name="request">The request, including the document.</param>
	/// <param name="vendorAttributes">Attributes to send beside the request's own, from
	/// <see cref="PrintOptions.VendorOptions"/>.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The response.</returns>
	/// <exception cref="PrintException">The request failed or was rejected.</exception>
	Task<PrintJobResponse> PrintJobAsync(PrintJobRequest request, IppVendorAttributes vendorAttributes, CancellationToken cancellationToken);

	/// <summary>
	/// Sends a Create-Job request: a job with its attributes and no document yet, for its documents to follow by
	/// <see cref="SendDocumentAsync"/> (ADR 0087).
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="vendorAttributes">Attributes to send beside the request's own, from
	/// <see cref="PrintOptions.VendorOptions"/>.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The response, with the job's ID.</returns>
	/// <exception cref="PrintException">The request failed or was rejected.</exception>
	Task<CreateJobResponse> CreateJobAsync(CreateJobRequest request, IppVendorAttributes vendorAttributes, CancellationToken cancellationToken);

	/// <summary>
	/// Sends a Send-Document request: one of a created job's documents, the last saying so (ADR 0087).
	/// </summary>
	/// <param name="request">The request, including the document.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The response.</returns>
	/// <exception cref="PrintException">The request failed or was rejected.</exception>
	Task<SendDocumentResponse> SendDocumentAsync(SendDocumentRequest request, CancellationToken cancellationToken);

	/// <summary>
	/// Sends a Get-Job-Attributes request.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The response.</returns>
	/// <exception cref="PrintException">The request failed or was rejected.</exception>
	Task<GetJobAttributesResponse> GetJobAttributesAsync(GetJobAttributesRequest request, CancellationToken cancellationToken);

	/// <summary>
	/// Sends a Get-Jobs request.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The response, with each job that has no <c>job-state-message</c> given its
	/// <c>job-printer-state-message</c>, as for Get-Job-Attributes.</returns>
	/// <exception cref="PrintException">The request failed or was rejected.</exception>
	Task<GetJobsResponse> GetJobsAsync(GetJobsRequest request, CancellationToken cancellationToken);

	/// <summary>
	/// Sends a Cancel-Job request.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The response.</returns>
	/// <exception cref="PrintException">The request failed or was rejected.</exception>
	Task<CancelJobResponse> CancelJobAsync(CancelJobRequest request, CancellationToken cancellationToken);

	/// <summary>
	/// Sends a Hold-Job request.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The response.</returns>
	/// <exception cref="PrintException">The request failed or was rejected.</exception>
	Task<HoldJobResponse> HoldJobAsync(HoldJobRequest request, CancellationToken cancellationToken);

	/// <summary>
	/// Sends a Release-Job request.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The response.</returns>
	/// <exception cref="PrintException">The request failed or was rejected.</exception>
	Task<ReleaseJobResponse> ReleaseJobAsync(ReleaseJobRequest request, CancellationToken cancellationToken);

#pragma warning disable CS0618 // Restart-Job is deprecated by RFC 8011, but CUPS supports it (ADR 0077)
	/// <summary>
	/// Sends a Restart-Job request.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The response.</returns>
	/// <exception cref="PrintException">The request failed or was rejected.</exception>
	Task<RestartJobResponse> RestartJobAsync(RestartJobRequest request, CancellationToken cancellationToken);
#pragma warning restore CS0618

	/// <summary>
	/// Sends a Set-Job-Attributes request (RFC 3380).
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The response.</returns>
	/// <exception cref="PrintException">The request failed or was rejected.</exception>
	Task<SetJobAttributesResponse> SetJobAttributesAsync(SetJobAttributesRequest request, CancellationToken cancellationToken);

	/// <summary>
	/// Sends an Identify-Printer request (PWG 5100.13).
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The response.</returns>
	/// <exception cref="PrintException">The request failed or was rejected.</exception>
	Task<IdentifyPrinterResponse> IdentifyPrinterAsync(IdentifyPrinterRequest request, CancellationToken cancellationToken);
}
