namespace Latiprimere.Demo.Settings;

/// <summary>
/// The demo's settings for scanning (ADR 0091): the scanners to add to those found on the network, and the
/// certificates to trust.
/// </summary>
/// <remarks>
/// The properties have setters for the JSON reader, as <see cref="PrintSystemSettings"/> explains.
/// </remarks>
internal sealed record ScanningSettings
{
	/// <summary>Gets or sets the addresses of scanners, such as <c>http://192.168.1.20/eSCL</c>.</summary>
	public IReadOnlyList<string> Scanners { get; set; } = [];

	/// <summary>Gets or sets the SHA-256 fingerprints of scanners' certificates to trust.</summary>
	public IReadOnlyList<string> TrustedCertificateFingerprints { get; set; } = [];
}
