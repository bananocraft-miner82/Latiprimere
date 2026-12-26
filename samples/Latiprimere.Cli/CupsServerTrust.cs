using System.Globalization;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Latiprimere.Cli.Resources;

namespace Latiprimere.Cli;

/// <summary>
/// Checks the CUPS server's certificate: one the computer trusts, or one whose SHA-256 thumbprint is listed. CUPS
/// makes a self-signed certificate for itself unless given another, and CUPS_SERVER is often an IP address, so
/// a listed certificate is trusted whatever name it carries.
/// </summary>
internal sealed class CupsServerTrust
{
	/// <summary>The listed thumbprints, as 64 upper-case hexadecimal digits.</summary>
	private readonly HashSet<string> thumbprints;

	/// <summary>The thumbprint of the last certificate refused and not yet reported, or null.</summary>
	private string? refusedThumbprint;

	/// <summary>
	/// Initialises a new instance of the <see cref="CupsServerTrust"/> class.
	/// </summary>
	/// <param name="variable">The environment variable the thumbprints were read from, for the message.</param>
	/// <param name="value">The thumbprints, comma-separated, with or without colons, spaces or dashes, in either
	/// case; or <see langword="null"/> for none.</param>
	/// <exception cref="ArgumentException">A thumbprint isn't 32 bytes in hexadecimal.</exception>
	public CupsServerTrust(string variable, string? value)
	{
		this.thumbprints = new HashSet<string>(StringComparer.Ordinal);

		foreach (string text in (value ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			string thumbprint = CupsServerTrust.Normalize(text);

			if (thumbprint.Length != 64 || !thumbprint.All(char.IsAsciiHexDigit))
			{
				throw new ArgumentException(CliMessages.FormatCupsFingerprintInvalid(variable, text));
			}

			this.thumbprints.Add(thumbprint);
		}
	}

	/// <summary>
	/// Takes the thumbprint of the certificate a failure refused, so the failure can say what to check: only for a
	/// failure to open the encrypted connection, and only once, so a later failure of another kind isn't given it.
	/// </summary>
	/// <param name="failure">The failure being reported.</param>
	/// <returns>The thumbprint, or <see langword="null"/> when the failure wasn't the certificate's.</returns>
	public string? TakeRefusedThumbprint(Exception failure)
	{
		return CupsServerTrust.IsSecureConnectionFailure(failure)
			? Interlocked.Exchange(ref this.refusedThumbprint, null)
			: null;
	}

	/// <summary>
	/// Checks a certificate the server presented, as <see cref="RemoteCertificateValidationCallback"/>.
	/// </summary>
	/// <param name="sender">The connection.</param>
	/// <param name="certificate">The server's certificate.</param>
	/// <param name="chain">Its chain.</param>
	/// <param name="errors">What the standard check found wrong with it.</param>
	/// <returns><see langword="true"/> if the computer trusts it or its thumbprint is listed.</returns>
	public bool Validate(object sender, X509Certificate? certificate, X509Chain? chain, SslPolicyErrors errors)
	{
		if (errors == SslPolicyErrors.None)
		{
			return true;
		}

		if (certificate is null)
		{
			return false;
		}

		string thumbprint = certificate.GetCertHashString(HashAlgorithmName.SHA256);

		if (this.thumbprints.Contains(thumbprint))
		{
			return true;
		}

		// The catalog may ask several print systems at once, so this may run on any thread
		Volatile.Write(ref this.refusedThumbprint, thumbprint);

		return false;
	}

	/// <summary>
	/// Checks whether a failure was the TLS handshake's, however the library wrapped it.
	/// </summary>
	/// <param name="failure">The failure.</param>
	/// <returns><see langword="true"/> when the encrypted connection couldn't be opened.</returns>
	private static bool IsSecureConnectionFailure(Exception failure)
	{
		for (Exception? current = failure; current is not null; current = current.InnerException)
		{
			if (current is HttpRequestException { HttpRequestError: HttpRequestError.SecureConnectionError })
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Removes the separators a thumbprint is often written with, and puts it in upper case.
	/// </summary>
	/// <param name="text">The thumbprint as given.</param>
	/// <returns>The digits alone.</returns>
	private static string Normalize(string text)
	{
		return new string(text.Where(character => character is not (':' or ' ' or '-')).ToArray()).ToUpper(CultureInfo.InvariantCulture);
	}
}
