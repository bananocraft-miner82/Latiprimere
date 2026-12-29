using System.Threading;
using System.Threading.Tasks;
using Latiprimere.CloudPrinting.Server;
using Microsoft.Extensions.Configuration;

namespace LatiprimereCloudPrintingWeb;

/// <summary>
/// The offices that may collect jobs, from the app's settings. An app with many would look them up in its database.
/// </summary>
/// <param name="configuration">The app's settings.</param>
internal sealed class OfficeDirectory(IConfiguration configuration) : ICloudPrintOfficeDirectory
{
	/// <inheritdoc/>
	public Task<CloudPrintOffice?> FindOfficeAsync(string officeId, CancellationToken cancellationToken)
	{
		IConfigurationSection? found = Settings.Find(configuration.GetSection("Offices"), officeId);

		return Task.FromResult(found is null ? null : new CloudPrintOffice { SecretHashes = Settings.ReadList(found, "SecretHashes") });
	}
}
