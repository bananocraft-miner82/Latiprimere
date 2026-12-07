namespace Latiprimere.Documents.Commands;

/// <summary>
/// How a <see cref="ZplLabel"/>'s linear barcode is drawn: its bar width, turn and human-readable line.
/// </summary>
public sealed record ZplBarcodeOptions
{
	/// <summary>
	/// Gets the options used when none are given.
	/// </summary>
	public static ZplBarcodeOptions Default { get; } = new ZplBarcodeOptions();

	/// <summary>
	/// Gets the width of the narrowest bar, in dots, 1 to 10 (<c>^BY</c>). Defaults to 2. Scanners read bars of at
	/// least about 0.25 mm best: 2 dots at 203 dpi, 3 at 300.
	/// </summary>
	public int ModuleWidthDots { get; init; } = 2;

	/// <summary>
	/// Gets how much wider a wide bar is than a narrow one, 2.0 to 3.0, for Code 39 and interleaved 2 of 5
	/// (<c>^BY</c>). Defaults to 3.0.
	/// </summary>
	public double WideToNarrowRatio { get; init; } = 3.0;

	/// <summary>
	/// Gets how far the barcode is turned. Defaults to <see cref="ZplRotation.Normal"/>.
	/// </summary>
	public ZplRotation Rotation { get; init; } = ZplRotation.Normal;

	/// <summary>
	/// Gets a value indicating whether the data is printed as text with the barcode. Defaults to
	/// <see langword="true"/>.
	/// </summary>
	public bool PrintText { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether that text goes above the barcode rather than below it. Defaults to
	/// <see langword="false"/>.
	/// </summary>
	public bool TextAbove { get; init; }
}
