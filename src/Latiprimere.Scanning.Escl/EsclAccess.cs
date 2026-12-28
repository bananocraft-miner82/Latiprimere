using System.Net;
using System.Net.Http.Headers;
using Latiprimere.Scanning.Escl.Resources;

namespace Latiprimere.Scanning.Escl;

/// <summary>
/// How scanners may be reached: which certificates are trusted, whether every request must be encrypted, and the user
/// names and passwords sent (ADR 0091, S4, as for printers in ADR 0037 and ADR 0058).
/// </summary>
internal sealed class EsclAccess
{
	private readonly NetworkCredential? credentials;                               // For every scanner, or null
	private readonly Dictionary<string, NetworkCredential> scannerCredentials;     // For particular ones, by host and port

	/// <summary>
	/// Initialises a new instance of the <see cref="EsclAccess"/> class.
	/// </summary>
	/// <param name="options">The application's options.</param>
	/// <exception cref="ArgumentException">A fingerprint isn't one, a URI isn't a scanner's or has a user name in it, a
	/// user name can't be sent, or a plain URI is configured while encryption is required.</exception>
	internal EsclAccess(EsclOptions options)
	{
		EsclAccess.ValidateUris(options.ScannerUris, "EsclOptions.ScannerUris", nameof(options));
		EsclAccess.ValidateUris(options.ScannerCredentials.Keys, "EsclOptions.ScannerCredentials", nameof(options));
		EsclAccess.ValidateUris(options.ScannerCertificateFingerprints.Keys, "EsclOptions.ScannerCertificateFingerprints", nameof(options));

		foreach (NetworkCredential credential in options.ScannerCredentials.Values.Prepend(options.Credentials).OfType<NetworkCredential>())
		{
			BasicAuthentication.ValidateCredentials(credential, ExceptionMessages.CredentialsWithoutUserName, ExceptionMessages.CredentialsUserNameHasColon);
		}

		// A plain address configured alongside required encryption could only ever be refused, so say so now
		if (options.RequireEncryption && options.ScannerUris.FirstOrDefault(uri => uri.Scheme == "http") is Uri plain)
		{
			throw new ArgumentException(ExceptionMessages.FormatPlainUriConfigured(plain), nameof(options));
		}

		this.RequiresEncryption = options.RequireEncryption;
		this.credentials = options.Credentials;
		this.scannerCredentials = new Dictionary<string, NetworkCredential>(StringComparer.Ordinal);

		foreach (KeyValuePair<Uri, NetworkCredential> scanner in options.ScannerCredentials)
		{
			this.scannerCredentials[EsclAddress.ToHostPort(scanner.Key)] = scanner.Value;
		}

		// With a password for every scanner, a certificate the system trusts is enough only for hosts the application
		// named: anyone can announce a scanner at a host of their own that has one
		IEnumerable<string>? systemTrustHosts = options.Credentials is null
			? null
			: options.ScannerUris.Concat(options.ScannerCredentials.Keys).Select(uri => uri.IdnHost).ToList();

		this.Trust = new CertificateTrust
		(
			options.TrustedCertificateFingerprints,
			options.ScannerCertificateFingerprints.Select(scanner => new KeyValuePair<string, string>(scanner.Key.IdnHost, scanner.Value)),
			options.ServerCertificateValidationCallback,
			systemTrustHosts
		);
	}

	/// <summary>Gets the check of scanners' certificates.</summary>
	internal CertificateTrust Trust { get; }

	/// <summary>Gets a value indicating whether every request must be encrypted.</summary>
	internal bool RequiresEncryption { get; }

	/// <summary>
	/// Gets a value indicating whether a scanner's HTTPS address is tried before its plain one: only when its certificate
	/// could be trusted, as nearly every scanner made its own.
	/// </summary>
	internal bool PrefersHttps
	{
		get
		{
			return this.RequiresEncryption || this.Trust.TrustsBeyondSystem;
		}
	}

	/// <summary>
	/// Tells whether there is a user name and password for a scanner, sent or not.
	/// </summary>
	/// <param name="uri">The scanner's address, or any at it.</param>
	/// <returns>Whether there is.</returns>
	internal bool HasCredentials(Uri uri)
	{
		return this.FindCredentials(uri) is not null;
	}

	/// <summary>
	/// Creates the header to send with a request, never one over plain HTTP.
	/// </summary>
	/// <param name="uri">The request's address.</param>
	/// <returns>The header, or <see langword="null"/> to send none.</returns>
	internal AuthenticationHeaderValue? CreateHeader(Uri uri)
	{
		return uri.Scheme == "https" ? BasicAuthentication.CreateHeader(this.FindCredentials(uri)) : null;
	}

	/// <summary>
	/// Finds a scanner's user name and password.
	/// </summary>
	/// <param name="uri">The scanner's address, or any at it.</param>
	/// <returns>Its own, or the ones for every scanner, or <see langword="null"/>.</returns>
	private NetworkCredential? FindCredentials(Uri uri)
	{
		return this.scannerCredentials.GetValueOrDefault(EsclAddress.ToHostPort(uri)) ?? this.credentials;
	}

	/// <summary>
	/// Refuses configured URIs that aren't scanners', or that carry a user name or password: those are never sent, and
	/// would show wherever the scanner is named.
	/// </summary>
	/// <param name="uris">The URIs.</param>
	/// <param name="optionName">The option they are in.</param>
	/// <param name="parameterName">The parameter the options came in.</param>
	/// <exception cref="ArgumentException">One is.</exception>
	private static void ValidateUris(IEnumerable<Uri> uris, string optionName, string parameterName)
	{
		foreach (Uri uri in uris)
		{
			if (!EsclAddress.IsScannerUri(uri))
			{
				throw new ArgumentException(ExceptionMessages.FormatScannerUriInvalid(uri, optionName), parameterName);
			}

			if (uri.UserInfo.Length > 0)
			{
				throw new ArgumentException(ExceptionMessages.FormatScannerUriHasUserInfo(EsclAddress.WithoutUserInfo(uri), optionName), parameterName);
			}
		}
	}
}
