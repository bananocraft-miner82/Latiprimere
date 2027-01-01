namespace Latiprimere.CloudPrinting.Server;

/// <summary>
/// Software that can print to the cloud's printers, such as a separate print service.
/// </summary>
public sealed class CloudPrintClient
{
	/// <summary>
	/// Gets the client's name: 1 to 255 characters. Its jobs are kept under this name, and only a client that signs in
	/// with the same name, in the same case, can see and cancel them. The office sees it as the job's user.
	/// </summary>
	public required string Name { get; init; }

	/// <summary>
	/// Gets the <see cref="CloudPrintSecret.Hash"/> of each secret the client can sign in with. Two let it change its
	/// secret without a break.
	/// </summary>
	public required IReadOnlyList<string> SecretHashes { get; init; }

	/// <summary>
	/// Gets the printers the client can use: <c>amsterdam/labels</c> for one, or <c>amsterdam</c> for all of an office's,
	/// also those it shares later. A printer's ID, as <see cref="CloudPrintServer.GetPrinterId"/> gives it, does as well.
	/// Any other printer is as if it didn't exist.
	/// </summary>
	public required IReadOnlyList<string> Printers { get; init; }
}
