namespace Latiprimere.Ipp.Documents;

/// <summary>
/// A piece of a line of text, as PDF's <c>TJ</c> operator shows it: bytes in the font's encoding, then how far to move
/// back before the next piece, as kerning does (ISO 32000-1, 9.4.3).
/// </summary>
/// <param name="Text">The bytes, in the font's encoding.</param>
/// <param name="AdjustmentAfter">How far to move left after them, in thousandths of the font's size; negative moves
/// right. 0 for none.</param>
internal readonly record struct PdfTextSegment(ReadOnlyMemory<byte> Text, double AdjustmentAfter);
