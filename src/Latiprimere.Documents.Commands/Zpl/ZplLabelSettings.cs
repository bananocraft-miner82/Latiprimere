namespace Latiprimere.Documents.Commands;

/// <summary>
/// A <see cref="ZplLabel"/>'s size, the printer's resolution, and how its text and images are encoded.
/// </summary>
/// <remarks>
/// Give the size in dots or in millimetres, not both. Without a size, the printer uses the label size it is set to,
/// and fields can't be checked against it.
/// </remarks>
public sealed record ZplLabelSettings
{
	/// <summary>
	/// Gets the settings used when none are given: 203 dpi, the printer's own label size, UTF-8 and Z64.
	/// </summary>
	public static ZplLabelSettings Default { get; } = new ZplLabelSettings();

	/// <summary>
	/// Gets the printer's resolution in dots per inch, which converts millimetres to dots: 203, 300 or 600 for most
	/// Zebra printers. Defaults to 203.
	/// </summary>
	public int Dpi { get; init; } = 203;

	/// <summary>
	/// Gets the label's width in dots (<c>^PW</c>), or <see langword="null"/>.
	/// </summary>
	public int? WidthDots { get; init; }

	/// <summary>
	/// Gets the label's length in dots (<c>^LL</c>), or <see langword="null"/>.
	/// </summary>
	public int? LengthDots { get; init; }

	/// <summary>
	/// Gets the label's width in millimetres, converted to dots at <see cref="Dpi"/>, or <see langword="null"/>.
	/// </summary>
	public double? WidthMillimeters { get; init; }

	/// <summary>
	/// Gets the label's length in millimetres, converted to dots at <see cref="Dpi"/>, or <see langword="null"/>.
	/// </summary>
	public double? LengthMillimeters { get; init; }

	/// <summary>
	/// Gets how text is encoded. Defaults to <see cref="ZplEncoding.Utf8"/>.
	/// </summary>
	public ZplEncoding Encoding { get; init; } = ZplEncoding.Utf8;

	/// <summary>
	/// Gets how images are written. Defaults to <see cref="ZplImageEncoding.Z64"/>.
	/// </summary>
	public ZplImageEncoding ImageEncoding { get; init; } = ZplImageEncoding.Z64;

	/// <summary>
	/// Gets where the label's origin is, in dots from the left (<c>^LH</c>), which every field's position is from.
	/// Defaults to 0.
	/// </summary>
	public int HomeX { get; init; }

	/// <summary>
	/// Gets where the label's origin is, in dots from the top (<c>^LH</c>). Defaults to 0.
	/// </summary>
	public int HomeY { get; init; }
}
