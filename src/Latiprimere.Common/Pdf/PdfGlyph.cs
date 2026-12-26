namespace Latiprimere;

/// <summary>
/// A glyph of a line of text in an embedded font, as PDF's <c>TJ</c> operator shows it: the glyph, the character it
/// shows, for copying and searching, and how far to move back after it, as kerning does (ISO 32000-1, 9.4.3).
/// </summary>
/// <param name="Glyph">The glyph, by its index in the font.</param>
/// <param name="Character">The character it shows, a Unicode code point, written in the font's <c>ToUnicode</c> map
/// the first time the document uses the glyph.</param>
/// <param name="AdjustmentAfter">How far to move left after it, in thousandths of the font's size; negative moves
/// right. 0 for none.</param>
internal readonly record struct PdfGlyph(ushort Glyph, int Character, double AdjustmentAfter);
