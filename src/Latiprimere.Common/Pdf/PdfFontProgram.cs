namespace Latiprimere;

/// <summary>
/// An embedded font's program, as its <c>FontFile2</c> or <c>FontFile3</c> stream holds it.
/// </summary>
/// <param name="Data">The program: an sfnt for TrueType, a bare CFF for CFF.</param>
/// <param name="IsSubset">Whether it's a subset whose glyph <c>n</c> is code <c>n</c>'s, so codes are glyphs; or the
/// whole font, whose codes the writer maps to its glyphs.</param>
internal readonly record struct PdfFontProgram(byte[] Data, bool IsSubset);
