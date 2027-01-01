using System.Diagnostics.CodeAnalysis;
using Latiprimere.CloudPrinting.Server;

namespace Latiprimere.EndToEnd.Support;

/// <summary>
/// Knows <see cref="CloudEnd"/>'s one office.
/// </summary>
/// <param name="accounts">The secrets' hashes.</param>
[SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Created by dependency injection.")]
internal sealed class CloudOfficeLookup(CloudAccounts accounts) : ICloudPrintOfficeDirectory
{
	/// <inheritdoc/>
	public Task<CloudPrintOffice?> FindOfficeAsync(string officeId, CancellationToken cancellationToken)
	{
		return Task.FromResult(officeId == CloudEnd.OfficeId ? new CloudPrintOffice { SecretHashes = [accounts.OfficeHash] } : null);
	}
}
