namespace Latiprimere.Scanning;

/// <summary>
/// Enumerates the states a scanner's document feeder can report.
/// </summary>
/// <remarks>
/// Later versions may add states. Treat one you don't know as <see cref="Unknown"/>.
/// </remarks>
public enum ScanFeederState
{
	/// <summary>
	/// The scanner has no feeder, or didn't report its state, or reported one Latiprimere doesn't recognise.
	/// </summary>
	Unknown = 0,

	/// <summary>
	/// There is no paper in the feeder.
	/// </summary>
	Empty = 1,

	/// <summary>
	/// There is paper in the feeder, ready to scan.
	/// </summary>
	Loaded = 2,

	/// <summary>
	/// The feeder is feeding paper.
	/// </summary>
	Processing = 3,

	/// <summary>
	/// The feeder says paper is stuck in it, and is stopped until someone clears it. Some scanners also say so after
	/// they were asked to scan from an empty feeder.
	/// </summary>
	Jammed = 4
}
