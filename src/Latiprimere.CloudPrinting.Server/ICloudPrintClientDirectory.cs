namespace Latiprimere.CloudPrinting.Server;

/// <summary>
/// The application's record of which clients can print to the cloud's printers, with what secret, and to which printers.
/// A client is any software that prints with IPP, such as a separate print service.
/// </summary>
public interface ICloudPrintClientDirectory
{
	/// <summary>
	/// Finds a client. It is asked for every request, so a client that is removed, or loses a printer, can't use it from
	/// its next request on.
	/// </summary>
	/// <param name="name">The client's name, as the client gave it. It may be one that doesn't exist.</param>
	/// <param name="cancellationToken">A token to cancel the lookup.</param>
	/// <returns>The client, or <see langword="null"/> if there is no such client, or it may no longer sign in.</returns>
	Task<CloudPrintClient?> FindClientAsync(string name, CancellationToken cancellationToken);
}
