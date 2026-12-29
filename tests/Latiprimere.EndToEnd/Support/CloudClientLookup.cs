using System.Diagnostics.CodeAnalysis;
using Latiprimere.CloudPrinting.Server;

namespace Latiprimere.EndToEnd.Support;

/// <summary>
/// Knows <see cref="CloudEnd"/>'s one client.
/// </summary>
/// <param name="accounts">The secrets' hashes.</param>
[SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Created by dependency injection.")]
internal sealed class CloudClientLookup(CloudAccounts accounts) : ICloudPrintClientDirectory
{
	/// <inheritdoc/>
	public Task<CloudPrintClient?> FindClientAsync(string name, CancellationToken cancellationToken)
	{
		return Task.FromResult
		(
			name == CloudEnd.ClientName
				? new CloudPrintClient { Name = name, SecretHashes = [accounts.ClientHash], Printers = [CloudPrintServer.GetPrinterId(CloudEnd.OfficeId, CloudEnd.PrinterName)] }
				: null
		);
	}
}
