namespace Latiprimere.Scanning;

/// <summary>
/// A scan system a listing of scanners left out because it failed.
/// </summary>
public sealed record SkippedScanSystem
{
	/// <summary>
	/// Gets the scan system's name, as <see cref="IScanSystem.Name"/> gives it.
	/// </summary>
	public required string ScanSystemName { get; init; }

	/// <summary>
	/// Gets why it failed. Its message says what went wrong, in a sentence that can be shown to people.
	/// </summary>
	public required ScanException Exception { get; init; }
}
