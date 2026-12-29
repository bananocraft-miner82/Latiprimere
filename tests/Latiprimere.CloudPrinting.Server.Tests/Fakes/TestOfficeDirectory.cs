using System.Collections.Concurrent;

namespace Latiprimere.CloudPrinting.Server.Tests.Fakes;

/// <summary>
/// The offices that can sign in, which a test can change.
/// </summary>
internal sealed class TestOfficeDirectory : ICloudPrintOfficeDirectory
{
	private readonly ConcurrentDictionary<string, CloudPrintOffice> offices = new ConcurrentDictionary<string, CloudPrintOffice>(StringComparer.Ordinal); // By name

	/// <summary>
	/// Lets an office sign in.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <returns>Its secret.</returns>
	internal string Add(string officeId)
	{
		CloudPrintSecret secret = CloudPrintSecret.Create();
		this.offices[officeId] = new CloudPrintOffice { SecretHashes = [secret.Hash] };

		return secret.Secret;
	}

	/// <summary>
	/// Stops an office signing in.
	/// </summary>
	/// <param name="officeId">The office.</param>
	internal void Revoke(string officeId)
	{
		this.offices.TryRemove(officeId, out _);
	}

	/// <inheritdoc/>
	public Task<CloudPrintOffice?> FindOfficeAsync(string officeId, CancellationToken cancellationToken)
	{
		return Task.FromResult(this.offices.GetValueOrDefault(officeId));
	}
}
