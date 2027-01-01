using Latiprimere.Cups.Resources;
using Latiprimere.Ipp;
using SharpIpp.Models.Requests;
using SharpIpp.Models.Responses;
using SharpIpp.Protocol.Models;

namespace Latiprimere.Cups;

/// <summary>
/// The IPP client of a CUPS print system whose <c>CUPS_SERVER</c> isn't a valid server, or can't be used, as with
/// Kerberos on and an IP address without a principal: every request fails with a <see cref="PrintException"/> that
/// says so.
/// </summary>
/// <remarks>
/// Failing each request, rather than failing to build the print system, lets the printer catalog skip CUPS and
/// still offer the other print systems' printers (ADR 0008), while the reason stays visible.
/// </remarks>
internal sealed class InvalidServerIppClient : IIppClient
{
	private readonly string message; // What every request reports

	/// <summary>
	/// Initialises a new instance of the <see cref="InvalidServerIppClient"/> class.
	/// </summary>
	/// <param name="server">The invalid <c>CUPS_SERVER</c> value.</param>
	/// <param name="message">Why it can't be used, or <see langword="null"/> to say it isn't a valid server.</param>
	public InvalidServerIppClient(string server, string? message = null)
	{
		this.message = message ?? ExceptionMessages.FormatInvalidCupsServerFromEnvironment(server);
	}

	/// <inheritdoc/>
	public Task<CUPSGetPrintersResponse> GetCupsPrintersAsync(CUPSGetPrintersRequest request, CancellationToken cancellationToken)
	{
		return Task.FromException<CUPSGetPrintersResponse>(this.CreateException());
	}

	/// <inheritdoc/>
	public Task<string?> GetCupsDefaultPrinterNameAsync(Uri serverUri, string requestingUserName, CancellationToken cancellationToken)
	{
		return Task.FromException<string?>(this.CreateException());
	}

	/// <inheritdoc/>
	public Task<GetPrinterAttributesResponse> GetPrinterAttributesAsync(GetPrinterAttributesRequest request, CancellationToken cancellationToken)
	{
		return Task.FromException<GetPrinterAttributesResponse>(this.CreateException());
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<IppAttribute>> GetPrinterAttributeListAsync(GetPrinterAttributesRequest request, CancellationToken cancellationToken)
	{
		return Task.FromException<IReadOnlyList<IppAttribute>>(this.CreateException());
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<string>> ValidateJobAsync(ValidateJobRequest request, IppVendorAttributes vendorAttributes, CancellationToken cancellationToken)
	{
		return Task.FromException<IReadOnlyList<string>>(this.CreateException());
	}

	/// <inheritdoc/>
	public Task<PrintJobResponse> PrintJobAsync(PrintJobRequest request, IppVendorAttributes vendorAttributes, CancellationToken cancellationToken)
	{
		return Task.FromException<PrintJobResponse>(this.CreateException());
	}

	/// <inheritdoc/>
	public Task<CreateJobResponse> CreateJobAsync(CreateJobRequest request, IppVendorAttributes vendorAttributes, CancellationToken cancellationToken)
	{
		return Task.FromException<CreateJobResponse>(this.CreateException());
	}

	/// <inheritdoc/>
	public Task<SendDocumentResponse> SendDocumentAsync(SendDocumentRequest request, CancellationToken cancellationToken)
	{
		return Task.FromException<SendDocumentResponse>(this.CreateException());
	}

	/// <inheritdoc/>
	public Task<GetJobAttributesResponse> GetJobAttributesAsync(GetJobAttributesRequest request, CancellationToken cancellationToken)
	{
		return Task.FromException<GetJobAttributesResponse>(this.CreateException());
	}

	/// <inheritdoc/>
	public Task<GetJobsResponse> GetJobsAsync(GetJobsRequest request, CancellationToken cancellationToken)
	{
		return Task.FromException<GetJobsResponse>(this.CreateException());
	}

	/// <inheritdoc/>
	public Task<CancelJobResponse> CancelJobAsync(CancelJobRequest request, CancellationToken cancellationToken)
	{
		return Task.FromException<CancelJobResponse>(this.CreateException());
	}

	/// <inheritdoc/>
	public Task<HoldJobResponse> HoldJobAsync(HoldJobRequest request, CancellationToken cancellationToken)
	{
		return Task.FromException<HoldJobResponse>(this.CreateException());
	}

	/// <inheritdoc/>
	public Task<ReleaseJobResponse> ReleaseJobAsync(ReleaseJobRequest request, CancellationToken cancellationToken)
	{
		return Task.FromException<ReleaseJobResponse>(this.CreateException());
	}

#pragma warning disable CS0618 // Restart-Job is deprecated by RFC 8011, but CUPS supports it (ADR 0077)
	/// <inheritdoc/>
	public Task<RestartJobResponse> RestartJobAsync(RestartJobRequest request, CancellationToken cancellationToken)
	{
		return Task.FromException<RestartJobResponse>(this.CreateException());
	}
#pragma warning restore CS0618

	/// <inheritdoc/>
	public Task<SetJobAttributesResponse> SetJobAttributesAsync(SetJobAttributesRequest request, CancellationToken cancellationToken)
	{
		return Task.FromException<SetJobAttributesResponse>(this.CreateException());
	}

	/// <inheritdoc/>
	public Task<IdentifyPrinterResponse> IdentifyPrinterAsync(IdentifyPrinterRequest request, CancellationToken cancellationToken)
	{
		return Task.FromException<IdentifyPrinterResponse>(this.CreateException());
	}

	/// <summary>
	/// Creates the failure every request reports.
	/// </summary>
	/// <returns>The exception.</returns>
	private PrintException CreateException()
	{
		return new PrintException(this.message);
	}
}
