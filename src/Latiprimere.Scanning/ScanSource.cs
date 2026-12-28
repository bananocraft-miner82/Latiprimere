namespace Latiprimere.Scanning;

/// <summary>
/// Enumerates where a scan is taken from.
/// </summary>
/// <remarks>
/// Later versions may add places, such as a camera above the paper. A scan system refuses one it doesn't know with
/// <see cref="NotSupportedException"/>.
/// </remarks>
public enum ScanSource
{
	/// <summary>
	/// The feeder if there is paper in it, or if both sides are asked for; otherwise the glass.
	/// </summary>
	Automatic = 0,

	/// <summary>
	/// The glass, one side of one sheet at a time.
	/// </summary>
	Flatbed = 1,

	/// <summary>
	/// The document feeder, every sheet in it.
	/// </summary>
	Feeder = 2
}
