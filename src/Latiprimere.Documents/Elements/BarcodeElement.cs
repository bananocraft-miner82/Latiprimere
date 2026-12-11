namespace Latiprimere.Documents.Elements;

/// <summary>
/// A barcode, drawn as filled rectangles in whole multiples of its module width, with its symbology's quiet zone kept
/// clear around it, so it scans from any printer (ADR 0078, D8). It doesn't split across pages.
/// </summary>
/// <remarks>
/// Without a module width, the symbol is fitted to its space's width, its quiet zone included: put it in a row's
/// item, or give it a width, to make it smaller. A linear symbol's bars are as tall as <see cref="Height"/>, with its
/// human-readable line under them in the text style around it; a two-dimensional symbol's modules are square, a
/// PDF417 row three modules tall.
/// </remarks>
public sealed record BarcodeElement : DocumentElement
{
	/// <summary>
	/// Gets the symbology.
	/// </summary>
	public required BarcodeKind Kind { get; init; }

	/// <summary>
	/// Gets the data, checked when the document is made, as Latiprimere.Documents.Commands checks it; empty in a
	/// template whose <see cref="DataPlaceholder"/> gives it.
	/// </summary>
	public string Data { get; init; } = string.Empty;

	/// <summary>
	/// Gets the placeholder for the data, in a template: a value in its model, formatted as text (ADR 0079, T3). A
	/// missing value, without a default, shows no barcode. <see langword="null"/> for data of its own.
	/// </summary>
	public Placeholder? DataPlaceholder { get; init; }

	/// <summary>
	/// Gets the width of the narrowest bar, or of a module, or <see langword="null"/> to fit the symbol to its space.
	/// </summary>
	public Length? ModuleWidth { get; init; }

	/// <summary>
	/// Gets a linear symbol's bars' height, without its human-readable line: 15 mm unless given.
	/// </summary>
	public Length? Height { get; init; }

	/// <summary>
	/// Gets a value indicating whether a linear symbol has its human-readable line under it: on unless turned off.
	/// </summary>
	public bool ShowText { get; init; } = true;

	/// <summary>
	/// Gets a QR code's error correction: <see cref="QrErrorCorrection.Medium"/> unless given.
	/// </summary>
	public QrErrorCorrection QrErrorCorrection { get; init; } = QrErrorCorrection.Medium;

	/// <summary>
	/// Gets a PDF417 symbol's error correction level, 0 to 8, or <see langword="null"/> for the level ISO/IEC 15438
	/// recommends for the data's length.
	/// </summary>
	public int? Pdf417ErrorCorrectionLevel { get; init; }

	/// <summary>
	/// Gets a PDF417 symbol's data columns, 1 to 30, or <see langword="null"/> for a symbol about three times as wide
	/// as it is tall.
	/// </summary>
	public int? Pdf417Columns { get; init; }
}
