namespace Latiprimere;

/// <summary>
/// Enumerates the ways a printer can render colour.
/// </summary>
/// <remarks>
/// Later versions may add modes, as IPP has more, such as highlight colour. Treat one you don't know as
/// <see cref="PrinterDefault"/>, as print systems do. A printer's capabilities list the modes it takes.
/// </remarks>
public enum ColorMode
{
	/// <summary>
	/// Use the printer's default setting.
	/// </summary>
	PrinterDefault = 0,

	/// <summary>
	/// Print in shades of grey (or black only).
	/// </summary>
	Monochrome = 1,

	/// <summary>
	/// Print in colour.
	/// </summary>
	Color = 2,

	/// <summary>
	/// Print each page in colour or in shades of grey, as its content needs, so a page of black text uses no colour.
	/// </summary>
	/// <remarks>
	/// IPP's <c>auto</c>, which the printer carries out. On the Windows spooler, Latiprimere checks each page for
	/// colour itself and sets the driver to colour or monochrome for it.
	/// </remarks>
	Auto = 3,

	/// <summary>
	/// Print in black and white only, with no grey and no halftoning, so text, lines and barcodes have sharp edges.
	/// </summary>
	/// <remarks>
	/// IPP's <c>bi-level</c>, as label and receipt printers print. Where Latiprimere renders the pages itself, each
	/// pixel is black or white at half grey, not dithered, so photographs look stark: use
	/// <see cref="Monochrome"/> for them.
	/// </remarks>
	BiLevel = 4,
}
