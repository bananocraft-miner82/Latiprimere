namespace Latiprimere.Scanning;

/// <summary>
/// Enumerates the formats a scan can come in.
/// </summary>
/// <remarks>
/// Later versions may add formats. A scan comes in the one asked for, so an application meets a new one only by asking for
/// it, or in a scanner's capabilities, where one you don't know can be left out.
/// </remarks>
public enum ScanFormat
{
	/// <summary>
	/// A JPEG image for each side of paper.
	/// </summary>
	Jpeg = 0,

	/// <summary>
	/// A PDF the scanner makes itself, usually one with every page.
	/// </summary>
	Pdf = 1
}
