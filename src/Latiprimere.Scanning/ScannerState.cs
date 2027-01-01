namespace Latiprimere.Scanning;

/// <summary>
/// Enumerates the states a scanner can report.
/// </summary>
public enum ScannerState
{
	/// <summary>
	/// The scanner didn't report a state, or reported one Latiprimere doesn't recognise.
	/// </summary>
	Unknown = 0,

	/// <summary>
	/// The scanner is ready to scan.
	/// </summary>
	Idle = 1,

	/// <summary>
	/// The scanner is busy, with a scan or something else.
	/// </summary>
	Processing = 2,

	/// <summary>
	/// The scanner is stopped and needs attention.
	/// </summary>
	Stopped = 3
}
