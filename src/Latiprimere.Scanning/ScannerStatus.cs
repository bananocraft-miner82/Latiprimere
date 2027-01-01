namespace Latiprimere.Scanning;

/// <summary>
/// Describes a scanner's state at a point in time.
/// </summary>
public sealed record ScannerStatus
{
	/// <summary>
	/// Gets the scanner's identifier, as <see cref="ScannerInfo.Id"/> gives it.
	/// </summary>
	public required string ScannerId { get; init; }

	/// <summary>
	/// Gets the scanner's state.
	/// </summary>
	public required ScannerState State { get; init; }

	/// <summary>
	/// Gets the document feeder's state, or <see cref="ScanFeederState.Unknown"/> for a scanner without one.
	/// </summary>
	public ScanFeederState FeederState { get; init; } = ScanFeederState.Unknown;

	/// <summary>
	/// Gets the time at which this status was read.
	/// </summary>
	public required DateTimeOffset Timestamp { get; init; }
}
