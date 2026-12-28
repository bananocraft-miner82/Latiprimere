namespace Latiprimere.Scanning;

/// <summary>
/// Enumerates the reasons a scan ends without everything scanned that call for something different to be done.
/// </summary>
/// <remarks>
/// Later versions may add reasons. Treat one you don't know as <see cref="Unknown"/>, and show the exception's message.
/// </remarks>
public enum ScanFailureReason
{
	/// <summary>
	/// None of the others, or the scanner didn't say. The exception's message says what is known.
	/// </summary>
	Unknown = 0,

	/// <summary>
	/// The scanner is doing something else. Try again once it has finished.
	/// </summary>
	ScannerBusy = 1,

	/// <summary>
	/// There is no paper in the feeder. Put some in.
	/// </summary>
	FeederEmpty = 2,

	/// <summary>
	/// Paper is stuck in the feeder. Clear it, and scan again the sheets that had not come through.
	/// </summary>
	FeederJam = 3,

	/// <summary>
	/// The scanner is stopped, with a fault or something else it needs a person for. Its panel usually says what.
	/// </summary>
	ScannerStopped = 4,

	/// <summary>
	/// The scan was cancelled, by the application or at the scanner. Nothing is wrong, but pages may be missing.
	/// </summary>
	Canceled = 5
}
