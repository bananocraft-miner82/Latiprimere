using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Latiprimere.CloudPrinting.Server;

/// <summary>
/// A secret an office, or a client that prints, signs in with. Create one for each, give them its <see cref="Secret"/>, and
/// keep only its <see cref="Hash"/>.
/// </summary>
public sealed class CloudPrintSecret
{
	private const int SecretBytes = 32;           // 256 random bits, so guessing isn't possible and one hash is enough
	private const string HashPrefix = "sha256.";  // Which hash it is, so another can be used later

	/// <summary>
	/// Initialises a new instance of the <see cref="CloudPrintSecret"/> class.
	/// </summary>
	/// <param name="secret">The secret.</param>
	private CloudPrintSecret(string secret)
	{
		this.Secret = secret;
		this.Hash = CloudPrintSecret.ComputeHash(secret);
	}

	/// <summary>
	/// Gets the secret, which is signed in with as the password. It can't be found again from the hash.
	/// </summary>
	public string Secret { get; }

	/// <summary>
	/// Gets the secret's hash, for the application to keep and give from
	/// <see cref="CloudPrintOffice.SecretHashes"/> or in <see cref="CloudPrintClient.SecretHashes"/>.
	/// </summary>
	public string Hash { get; }

	/// <summary>
	/// Creates a new random secret.
	/// </summary>
	/// <returns>The secret and its hash.</returns>
	public static CloudPrintSecret Create()
	{
		return new CloudPrintSecret(Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(CloudPrintSecret.SecretBytes)));
	}

	/// <summary>
	/// Names the class, without the secret, so it doesn't reach a log.
	/// </summary>
	/// <returns>The class's name.</returns>
	public override string ToString()
	{
		return nameof(CloudPrintSecret);
	}

	/// <summary>
	/// Checks a secret against the hashes that can be signed in with. Every hash is compared, in a time that doesn't
	/// depend on where they differ.
	/// </summary>
	/// <param name="secret">The secret given.</param>
	/// <param name="hashes">The hashes.</param>
	/// <returns>Whether it is one of them.</returns>
	internal static bool Matches(string secret, IReadOnlyList<string> hashes)
	{
		byte[] given = Encoding.UTF8.GetBytes(CloudPrintSecret.ComputeHash(secret));
		bool isMatch = false;

		foreach (string hash in hashes)
		{
			isMatch |= CryptographicOperations.FixedTimeEquals(given, Encoding.UTF8.GetBytes(hash));
		}

		return isMatch;
	}

	/// <summary>
	/// Hashes a secret.
	/// </summary>
	/// <param name="secret">The secret.</param>
	/// <returns>Its hash.</returns>
	private static string ComputeHash(string secret)
	{
		return CloudPrintSecret.HashPrefix + Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
	}
}
