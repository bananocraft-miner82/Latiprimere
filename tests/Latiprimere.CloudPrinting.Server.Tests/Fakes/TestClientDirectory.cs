using System.Collections.Concurrent;

namespace Latiprimere.CloudPrinting.Server.Tests.Fakes;

/// <summary>
/// The clients that can sign in, as an application's database would hold them. A name is found in any case, as many
/// databases do.
/// </summary>
internal sealed class TestClientDirectory : ICloudPrintClientDirectory
{
	private readonly ConcurrentDictionary<string, CloudPrintClient> clients = new ConcurrentDictionary<string, CloudPrintClient>(StringComparer.OrdinalIgnoreCase); // By name

	/// <summary>
	/// Adds a client, or gives one that is there a new secret and other printers.
	/// </summary>
	/// <param name="name">The client's name.</param>
	/// <param name="printers">The printers it can use.</param>
	/// <returns>Its secret.</returns>
	internal string Add(string name, params string[] printers)
	{
		CloudPrintSecret secret = CloudPrintSecret.Create();
		this.clients[name] = new CloudPrintClient { Name = name, SecretHashes = [secret.Hash], Printers = printers };

		return secret.Secret;
	}

	/// <summary>
	/// Stops a client signing in.
	/// </summary>
	/// <param name="name">The client's name.</param>
	internal void Revoke(string name)
	{
		this.clients.TryRemove(name, out _);
	}

	/// <inheritdoc/>
	public Task<CloudPrintClient?> FindClientAsync(string name, CancellationToken cancellationToken)
	{
		return Task.FromResult(this.clients.GetValueOrDefault(name));
	}
}
