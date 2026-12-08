namespace Latiprimere.AppSocket;

/// <summary>
/// A printer reached over AppSocket: its address, and how it is shown to people.
/// </summary>
/// <remarks>
/// The protocol says nothing about the printer, so its name, location, make and model are only what is given here.
/// </remarks>
public sealed record AppSocketPrinterSettings
{
	/// <summary>
	/// Gets the printer's address, a <c>socket://host[:port]</c> URI, such as <c>socket://192.168.1.30</c> or
	/// <c>socket://labels.example.com:9101</c>. Without a port, <see cref="AppSocketOptions.DefaultPort"/>, 9100, is
	/// used.
	/// </summary>
	/// <remarks>
	/// The printer's identifier is this address with the port written out, such as <c>socket://192.168.1.30:9100</c>.
	/// </remarks>
	public required Uri Address { get; init; }

	/// <summary>
	/// Gets the name to show for the printer, such as "Dock 3 labels". Without one, its host and port are shown.
	/// </summary>
	public string? Name { get; init; }

	/// <summary>
	/// Gets where the printer is, such as "Warehouse, dock 3".
	/// </summary>
	public string? Location { get; init; }

	/// <summary>
	/// Gets the printer's make and model, such as "Zebra ZD421".
	/// </summary>
	public string? MakeAndModel { get; init; }
}
