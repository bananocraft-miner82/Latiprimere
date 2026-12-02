using System.Globalization;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Latiprimere.Demo.Printing;

/// <summary>
/// Checks a CUPS server's certificate for the demo: <c>CupsOptions</c> has no list of trusted fingerprints, only
/// <c>ServerCertificateValidationCallback</c>, and a refused certificate comes back as a plain
/// <see cref="PrintException"/>, without its fingerprint. So the demo's callback trusts a certificate whose
/// SHA-256 fingerprint the settings hold, and records the one it refused, for the prompt to offer to trust
/// (ADR 0068, "DA-5 in detail", decision 1).
/// </summary>
internal sealed class CupsCertificateTrust
{
	private const int FingerprintBytes = 32; // A SHA-256 hash

	private readonly Lock gate = new Lock(); // Guards the certificate refused last
	private string? refused;                 // The fingerprint of the certificate refused last, or null

	/// <summary>Gets the fingerprint of the certificate refused last, as colon-separated hexadecimal, or null.</summary>
	public string? LastRefused
	{
		get
		{
			lock (this.gate)
			{
				return this.refused;
			}
		}
	}

	/// <summary>
	/// Makes the check for a server's certificate: one the system trusts, or one whose fingerprint is given.
	/// </summary>
	/// <param name="trustedFingerprints">The fingerprints to trust, in hexadecimal, with or without colons.</param>
	/// <returns>The check, for <c>CupsOptions.ServerCertificateValidationCallback</c>.</returns>
	public RemoteCertificateValidationCallback CreateCallback(IReadOnlyList<string> trustedFingerprints)
	{
		ArgumentNullException.ThrowIfNull(trustedFingerprints);

		HashSet<string> trusted = trustedFingerprints.Select(CupsCertificateTrust.Normalize).ToHashSet(StringComparer.Ordinal);

		return (sender, certificate, chain, errors) =>
		{
			if (errors == SslPolicyErrors.None)
			{
				return true;
			}

			if (certificate == null)
			{
				return false;
			}

			string fingerprint = CupsCertificateTrust.FingerprintOf(certificate);

			if (trusted.Contains(CupsCertificateTrust.Normalize(fingerprint)))
			{
				return true;
			}

			// Refused: remembered, so the prompt can show it
			lock (this.gate)
			{
				this.refused = fingerprint;
			}

			return false;
		};
	}

	/// <summary>
	/// Gives a certificate's SHA-256 fingerprint, as colon-separated pairs of hexadecimal digits, as Latiprimere's
	/// own <c>PrintCertificateException.CertificateFingerprint</c> gives it.
	/// </summary>
	/// <param name="certificate">The certificate.</param>
	/// <returns>Its fingerprint.</returns>
	public static string FingerprintOf(X509Certificate certificate)
	{
		ArgumentNullException.ThrowIfNull(certificate);

		byte[] hash = SHA256.HashData(certificate.GetRawCertData());

		return string.Join(':', hash.Select(value => value.ToString("X2", CultureInfo.InvariantCulture)));
	}

	/// <summary>
	/// Says whether text is a SHA-256 fingerprint: 32 bytes in hexadecimal, with or without colons between them.
	/// </summary>
	/// <param name="fingerprint">The text.</param>
	/// <returns>Whether it is.</returns>
	public static bool IsFingerprint(string fingerprint)
	{
		ArgumentNullException.ThrowIfNull(fingerprint);

		string normalized = CupsCertificateTrust.Normalize(fingerprint);

		return normalized.Length == CupsCertificateTrust.FingerprintBytes * 2 && normalized.All(char.IsAsciiHexDigit);
	}

	/// <summary>
	/// Puts a fingerprint in one form, to compare: upper case, without colons or spaces.
	/// </summary>
	/// <param name="fingerprint">The fingerprint.</param>
	/// <returns>The fingerprint in that form.</returns>
	internal static string Normalize(string fingerprint)
	{
		StringBuilder normalized = new StringBuilder(fingerprint.Length);

		foreach (char character in fingerprint)
		{
			if (character != ':' && !char.IsWhiteSpace(character))
			{
				normalized.Append(char.ToUpperInvariant(character));
			}
		}

		return normalized.ToString();
	}
}
