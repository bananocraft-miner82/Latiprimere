namespace Latiprimere.CloudPrinting.Server;

/// <summary>
/// An office's printer, as an <see cref="ICloudPrintStore"/> keeps it.
/// </summary>
public sealed record StoredCloudPrinter
{
	/// <summary>
	/// Gets the office the printer is in.
	/// </summary>
	public required string OfficeId { get; init; }

	/// <summary>
	/// Gets the printer's name, which is its own within the office.
	/// </summary>
	public required string PrinterName { get; init; }

	/// <summary>
	/// Gets the version that was stored, which goes up each time the printer is saved; 0 if it isn't stored yet.
	/// </summary>
	public int Version { get; init; }

	/// <summary>
	/// Gets what is known of the printer, encrypted.
	/// </summary>
	public required ReadOnlyMemory<byte> Data { get; init; }
}
