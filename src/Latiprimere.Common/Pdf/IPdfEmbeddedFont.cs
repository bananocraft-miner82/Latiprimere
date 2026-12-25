namespace Latiprimere;

/// <summary>
/// A TrueType or OpenType face a <see cref="PdfDocumentWriter"/> embeds, as a Type0 font with <c>Identity-H</c>
/// encoding (ISO 32000-1, 9.7; ADR 0089, D3): its names, metrics and widths, and its font program, made for the glyphs
/// a document used when it ends.
/// </summary>
/// <remarks>
/// The writer hands out the codes, one for each glyph as a document first uses it, so the same face can be written in
/// several documents at once. Measurements are in thousandths of the font's size.
/// </remarks>
internal interface IPdfEmbeddedFont
{
	/// <summary>Gets its PostScript name, which the PDF's <c>BaseFont</c> is made from.</summary>
	string PostScriptName { get; }

	/// <summary>Gets how its glyphs are drawn, which decides the PDF font's subtype.</summary>
	PdfFontOutlines Outlines { get; }

	/// <summary>Gets a value indicating whether every glyph has the same width.</summary>
	bool IsFixedPitch { get; }

	/// <summary>Gets a value indicating whether it's italic or oblique.</summary>
	bool IsItalic { get; }

	/// <summary>Gets its italic angle, in degrees anticlockwise from upright: negative for text leaning right.</summary>
	double ItalicAngle { get; }

	/// <summary>Gets how far its tallest letters rise above the baseline.</summary>
	double Ascender { get; }

	/// <summary>Gets how far its descenders fall below the baseline, as a negative number.</summary>
	double Descender { get; }

	/// <summary>Gets the height of its capital letters.</summary>
	double CapHeight { get; }

	/// <summary>Gets the thickness of its vertical stems, which PDF readers that substitute a font go by.</summary>
	double StemWidth { get; }

	/// <summary>Gets the box every glyph fits in.</summary>
	(double XMin, double YMin, double XMax, double YMax) Bounds { get; }

	/// <summary>
	/// Gets a glyph's width.
	/// </summary>
	/// <param name="glyph">The glyph, by its index in the font.</param>
	/// <returns>Its advance width.</returns>
	double GetWidth(ushort glyph);

	/// <summary>
	/// Makes the font program to embed.
	/// </summary>
	/// <param name="glyphs">The glyphs the document used, by their indexes in the font, in the order of their codes:
	/// the first, code 0, is always glyph 0, the missing glyph.</param>
	/// <returns>The program, a subset whose glyph <c>n</c> is code <c>n</c>'s, or the whole font where its licence
	/// forbids subsetting.</returns>
	PdfFontProgram CreateProgram(IReadOnlyList<ushort> glyphs);
}
