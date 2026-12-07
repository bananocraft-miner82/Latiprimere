namespace Latiprimere.Documents.Commands;

/// <summary>
/// How an <see cref="EscPosReceipt"/>'s linear barcode is printed: its height, bar width and text.
/// </summary>
public sealed record EscPosBarcodeOptions
{
	/// <summary>
	/// Gets the options used when none are given.
	/// </summary>
	public static EscPosBarcodeOptions Default { get; } = new EscPosBarcodeOptions();

	/// <summary>
	/// Gets the bars' height in dots, 1 to 255 (<c>GS h</c>). Defaults to 80, 10 mm at 203 dpi.
	/// </summary>
	public int HeightDots { get; init; } = 80;

	/// <summary>
	/// Gets the narrowest bar's width, 2 to 6 dots (<c>GS w</c>). Defaults to 3.
	/// </summary>
	public int ModuleWidth { get; init; } = 3;

	/// <summary>
	/// Gets where the data is printed as text. Defaults to <see cref="EscPosTextPosition.Below"/>.
	/// </summary>
	public EscPosTextPosition TextPosition { get; init; } = EscPosTextPosition.Below;
}
