namespace Latiprimere.Documents.Commands;

/// <summary>
/// How a <see cref="ZplLabel"/>'s images are written in <c>^GF</c>.
/// </summary>
public enum ZplImageEncoding
{
	/// <summary>
	/// Zebra's Z64: the dots compressed with Deflate, in Base64, with a CRC. Usually far smaller than
	/// <see cref="Hex"/> for a label's mostly white images.
	/// </summary>
	Z64 = 0,

	/// <summary>Two hexadecimal digits for each byte of dots, for printers and emulations that don't take Z64.</summary>
	Hex = 1,
}
