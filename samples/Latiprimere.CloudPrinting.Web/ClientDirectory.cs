using System.Threading;
using System.Threading.Tasks;
using Latiprimere.CloudPrinting.Server;
using Microsoft.Extensions.Configuration;

namespace LatiprimereCloudPrintingWeb;

/// <summary>
/// The software that may print here, and on which printers, from the app's settings.
/// </summary>
/// <param name="configuration">The app's settings.</param>
internal sealed class ClientDirectory(IConfiguration configuration) : ICloudPrintClientDirectory
{
	/// <inheritdoc/>
	public Task<CloudPrintClient?> FindClientAsync(string name, CancellationToken cancellationToken)
	{
		IConfigurationSection? found = Settings.Find(configuration.GetSection("Clients"), name);

		return Task.FromResult
		(
			found is null
				? null
				: new CloudPrintClient { Name = found.Key, SecretHashes = Settings.ReadList(found, "SecretHashes"), Printers = Settings.ReadList(found, "Printers") }
		);
	}
}
