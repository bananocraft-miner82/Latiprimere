using System.Net;
using System.Net.Security;
using Latiprimere.Ipp.Resources;

namespace Latiprimere.Ipp.Connections;

/// <summary>
/// Creates the <see cref="CertificateTrust"/> that checks printers' TLS certificates, from fingerprints pinned by
/// printer URI (ADR 0058).
/// </summary>
internal static class IppCertificateTrust
{
	/// <summary>
	/// Creates a check with certificates pinned at any host and at particular printers' hosts (ADR 0058).
	/// </summary>
	/// <param name="pinnedFingerprints">SHA-256 fingerprints of certificates to trust at any host.</param>
	/// <param name="printerFingerprints">SHA-256 fingerprints of certificates to trust only at the host of each
	/// printer URI.</param>
	/// <param name="callback">The application's check for certificates the system's trust and the pins don't accept,
	/// or <see langword="null"/>.</param>
	/// <param name="systemTrustHosts">The hosts for which a certificate the system trusts is enough, or
	/// <see langword="null"/> for every host.</param>
	/// <returns>The check.</returns>
	/// <exception cref="ArgumentException">A fingerprint isn't 32 bytes in hexadecimal, or a printer URI isn't an
	/// absolute ipp or ipps URI.</exception>
	internal static CertificateTrust Create
	(
		IEnumerable<string>                    pinnedFingerprints,
		IEnumerable<KeyValuePair<Uri, string>> printerFingerprints,
		RemoteCertificateValidationCallback?   callback,
		IEnumerable<string>?                   systemTrustHosts
	)
	{
		ArgumentNullException.ThrowIfNull(printerFingerprints);

		// Checked one by one as the trust reads them, so the first of the settings that's wrong is the one reported
		IEnumerable<KeyValuePair<string, string>> hostFingerprints = printerFingerprints.Select
		(
			printer => IppConnectionSecurity.IsPrinterCredentialsUri(printer.Key)
				? new KeyValuePair<string, string>(printer.Key.IdnHost, printer.Value)
				: throw new ArgumentException(ExceptionMessages.FormatIppPrinterFingerprintUriInvalid(printer.Key), nameof(printerFingerprints))
		);

		return new CertificateTrust(pinnedFingerprints, hostFingerprints, callback, systemTrustHosts);
	}

	/// <summary>
	/// Creates the check direct IPP uses for printers' certificates (ADR 0037). With a shared password, the system's
	/// trust is enough only for the hosts the application named: a printer found on the network could be announced at
	/// any host, including one with a certificate from a public authority, so its certificate must be pinned or
	/// accepted by the callback before the password goes to it.
	/// </summary>
	/// <param name="pinnedFingerprints">SHA-256 fingerprints of certificates to trust at any host.</param>
	/// <param name="printerFingerprints">SHA-256 fingerprints of certificates to trust at one printer's host.</param>
	/// <param name="callback">The application's check, or <see langword="null"/>.</param>
	/// <param name="sharedCredentials">The credentials for every printer, or <see langword="null"/>.</param>
	/// <param name="configuredUris">The printer URIs the application named; relative ones are left out.</param>
	/// <returns>The check.</returns>
	/// <exception cref="ArgumentException">A fingerprint isn't 32 bytes in hexadecimal, or a printer URI isn't an
	/// absolute ipp or ipps URI.</exception>
	internal static CertificateTrust CreateForPrinters
	(
		IEnumerable<string>                    pinnedFingerprints,
		IEnumerable<KeyValuePair<Uri, string>> printerFingerprints,
		RemoteCertificateValidationCallback?   callback,
		NetworkCredential?                     sharedCredentials,
		IEnumerable<Uri?>                      configuredUris
	)
	{
		ArgumentNullException.ThrowIfNull(configuredUris);

		IEnumerable<string>? systemTrustHosts = sharedCredentials is null
			? null
			: configuredUris
				.Where(uri => uri is { IsAbsoluteUri: true })
				.Select(uri => uri!.IdnHost)
				.ToList();

		return IppCertificateTrust.Create(pinnedFingerprints, printerFingerprints, callback, systemTrustHosts);
	}
}
