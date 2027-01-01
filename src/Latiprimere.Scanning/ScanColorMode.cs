namespace Latiprimere.Scanning;

/// <summary>
/// Enumerates the colours a scan can have.
/// </summary>
/// <remarks>
/// Later versions may add modes, such as more bits for each dot. An application meets a new one only by asking for it, or
/// in a scanner's capabilities, where one you don't know can be left out.
/// </remarks>
public enum ScanColorMode
{
	/// <summary>
	/// Colour if the scanner has it, otherwise greyscale, otherwise black and white.
	/// </summary>
	Automatic = 0,

	/// <summary>
	/// Black and white only, with no greys: one bit for each dot.
	/// </summary>
	BlackAndWhite = 1,

	/// <summary>
	/// Shades of grey: 8 bits for each dot.
	/// </summary>
	Grayscale = 2,

	/// <summary>
	/// Full colour: 24 bits for each dot.
	/// </summary>
	Color = 3
}
