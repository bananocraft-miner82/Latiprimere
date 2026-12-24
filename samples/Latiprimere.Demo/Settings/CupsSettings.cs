using Latiprimere.Cups;

namespace Latiprimere.Demo.Settings;

/// <summary>
/// The demo's settings for CUPS: every property of <see cref="CupsOptions"/> but the password, which is held for the
/// session only, and the certificate check, which the demo makes from <see cref="TrustedCertificateFingerprints"/>.
/// </summary>
/// <remarks>
/// The properties have setters for the JSON reader, as <see cref="PrintSystemSettings"/> explains.
/// </remarks>
internal sealed record CupsSettings
{
	/// <summary>Gets or sets the server, or null for <c>CUPS_SERVER</c> or the local scheduler.</summary>
	public string? Server { get; set; }

	/// <summary>Gets or sets the name sent as <c>requesting-user-name</c>, or null for the operating system's.</summary>
	public string? UserName { get; set; }

	/// <summary>Gets or sets the user name to sign in to the server with, or null for none.</summary>
	public string? SignInUserName { get; set; }

	/// <summary>Gets or sets a value indicating whether a Kerberos ticket goes with every request to the server.</summary>
	public bool UseKerberos { get; set; }

	/// <summary>Gets or sets the server's Kerberos principal, or null for <c>HTTP/</c> and its host name.</summary>
	public string? KerberosPrincipal { get; set; }

	/// <summary>Gets or sets when connections to the server are encrypted.</summary>
	public CupsEncryption Encryption { get; set; } = CupsEncryption.Automatic;

	/// <summary>Gets or sets a value indicating whether a PDF's password may be sent over plain IPP.</summary>
	public bool AllowDocumentPasswordOverPlainIpp { get; set; }

	/// <summary>Gets or sets the longest wait for a connection to open.</summary>
	public TimeSpan ConnectTimeout { get; set; } = CupsOptions.DefaultConnectTimeout;

	/// <summary>Gets or sets the SHA-256 fingerprints of server certificates the demo trusts (ADR 0068, DA-5, decision 1).</summary>
	public IReadOnlyList<string> TrustedCertificateFingerprints { get; set; } = [];
}
