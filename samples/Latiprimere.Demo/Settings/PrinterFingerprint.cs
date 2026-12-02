namespace Latiprimere.Demo.Settings;

/// <summary>
/// A certificate trusted at one printer's address only: its SHA-256 fingerprint, by printer URI.
/// </summary>
/// <remarks>
/// The properties have setters for the JSON reader, as <see cref="PrintSystemSettings"/> explains.
/// </remarks>
internal sealed record PrinterFingerprint
{
	/// <summary>Gets or sets the printer's URI.</summary>
	public string PrinterUri { get; set; } = string.Empty;

	/// <summary>Gets or sets the certificate's SHA-256 fingerprint, in hexadecimal.</summary>
	public string Fingerprint { get; set; } = string.Empty;
}
