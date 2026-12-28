namespace Latiprimere.Scanning;

/// <summary>
/// The scanners found, with the scan systems left out because they failed, from
/// <see cref="IScannerCatalog.GetScannerListingAsync"/>.
/// </summary>
public sealed record ScannerListing
{
	/// <summary>
	/// Gets the scanners found, from every scan system that answered. Empty if none has any, or every one failed.
	/// </summary>
	public required IReadOnlyList<ScannerInfo> Scanners { get; init; }

	/// <summary>
	/// Gets the scan systems left out because they failed, with why. Empty if none failed.
	/// </summary>
	public IReadOnlyList<SkippedScanSystem> SkippedScanSystems { get; init; } = [];
}
