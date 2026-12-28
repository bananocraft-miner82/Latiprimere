namespace Latiprimere.Scanning;

/// <summary>
/// Describes a scanner known to a scan system.
/// </summary>
public sealed record ScannerInfo
{
	/// <summary>
	/// Gets the identifier used to look up the scanner. Unique within the scanner catalog.
	/// </summary>
	/// <remarks>
	/// Treat it as opaque: store it and pass it to <see cref="IScannerCatalog.GetScannerAsync"/> later, even after a
	/// restart, but don't parse it. It isn't a printer's identifier, even for a device that does both.
	/// </remarks>
	public required string Id { get; init; }

	/// <summary>
	/// Gets the scanner's display name.
	/// </summary>
	public required string Name { get; init; }

	/// <summary>
	/// Gets the scanner's location, if it gives one.
	/// </summary>
	public string? Location { get; init; }

	/// <summary>
	/// Gets the scanner's make and model, if it gives them.
	/// </summary>
	public string? MakeAndModel { get; init; }

	/// <summary>
	/// Gets the name of the scan system the scanner belongs to, such as "eSCL", as <see cref="IScanSystem.Name"/>
	/// gives it; or <see langword="null"/> when the scanner didn't come from the <see cref="IScannerCatalog"/>.
	/// </summary>
	public string? ScanSystemName { get; init; }
}
