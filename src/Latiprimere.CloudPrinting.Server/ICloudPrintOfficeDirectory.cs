namespace Latiprimere.CloudPrinting.Server;

/// <summary>
/// The application's record of which offices can sign in, and with what.
/// </summary>
public interface ICloudPrintOfficeDirectory
{
	/// <summary>
	/// Finds an office. It is asked for every request, so an office that is removed, or a secret whose hash is no longer
	/// given, stops working at its next request.
	/// </summary>
	/// <param name="officeId">The office's name, in lower case, as the office gave it. It may be one that doesn't
	/// exist.</param>
	/// <param name="cancellationToken">A token to cancel the lookup.</param>
	/// <returns>The office, or <see langword="null"/> if there is no such office, or it may no longer sign in.</returns>
	Task<CloudPrintOffice?> FindOfficeAsync(string officeId, CancellationToken cancellationToken);
}
