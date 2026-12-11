namespace Latiprimere.Demo.Settings;

/// <summary>
/// A printer on port 9100, as the Settings page lists it.
/// </summary>
/// <remarks>
/// The properties have setters for the JSON reader, as <see cref="PrintSystemSettings"/> explains.
/// </remarks>
internal sealed record SocketPrinter
{
	/// <summary>Gets or sets its address, such as <c>socket://192.168.1.30</c>.</summary>
	public string Address { get; set; } = string.Empty;

	/// <summary>Gets or sets its name, or null to show its address.</summary>
	public string? Name { get; set; }
}
