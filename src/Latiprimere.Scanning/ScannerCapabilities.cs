namespace Latiprimere.Scanning;

/// <summary>
/// What a scanner can do. The glass and the feeder are apart, as many scanners do less from the feeder: a lower
/// resolution, for one.
/// </summary>
public sealed record ScannerCapabilities
{
	/// <summary>
	/// Gets what the scanner can do from the glass, or <see langword="null"/> if it has none.
	/// </summary>
	public ScanSourceCapabilities? Flatbed { get; init; }

	/// <summary>
	/// Gets what the scanner can do from the feeder, scanning one side of each sheet, or <see langword="null"/> if it
	/// has no feeder.
	/// </summary>
	public ScanSourceCapabilities? Feeder { get; init; }

	/// <summary>
	/// Gets what the scanner can do from the feeder, scanning both sides of each sheet, or <see langword="null"/> if
	/// it can't.
	/// </summary>
	public ScanSourceCapabilities? FeederDuplex { get; init; }

	/// <summary>
	/// Gets how many sheets the feeder holds, or <see langword="null"/> if the scanner doesn't say.
	/// </summary>
	public int? FeederCapacity { get; init; }

	/// <summary>
	/// Gets a value indicating whether the scanner scans both sides of each sheet in its feeder.
	/// </summary>
	public bool SupportsDuplex
	{
		get
		{
			return this.FeederDuplex is not null;
		}
	}
}
