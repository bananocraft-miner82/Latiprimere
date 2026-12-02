namespace Latiprimere.Demo.Settings;

/// <summary>
/// The user name for one printer, by printer URI. Its password is never saved: it is held for the session only
/// (ADR 0068, D5).
/// </summary>
/// <remarks>
/// The properties have setters for the JSON reader, as <see cref="PrintSystemSettings"/> explains.
/// </remarks>
internal sealed record PrinterSignIn
{
	/// <summary>Gets or sets the printer's URI.</summary>
	public string PrinterUri { get; set; } = string.Empty;

	/// <summary>Gets or sets the user name.</summary>
	public string UserName { get; set; } = string.Empty;
}
