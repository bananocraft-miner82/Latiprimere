namespace Latiprimere.CloudPrinting.Server;

/// <summary>
/// An office that can share its printers and collect their jobs.
/// </summary>
public sealed class CloudPrintOffice
{
	/// <summary>
	/// Gets the <see cref="CloudPrintSecret.Hash"/> of each secret the office can sign in with. Two let it change its
	/// secret without a break.
	/// </summary>
	public required IReadOnlyList<string> SecretHashes { get; init; }
}
