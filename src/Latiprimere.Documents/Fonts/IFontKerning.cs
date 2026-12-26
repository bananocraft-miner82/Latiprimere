namespace Latiprimere.Documents.Fonts;

/// <summary>
/// A font's kerning between pairs of glyphs, from GPOS or the <c>kern</c> table (ADR 0089, D5).
/// </summary>
internal interface IFontKerning
{
	/// <summary>
	/// Gets how much closer, or further apart, one glyph is set to the glyph before it.
	/// </summary>
	/// <param name="first">The first glyph.</param>
	/// <param name="second">The glyph after it.</param>
	/// <returns>The adjustment in the font's units: negative brings them closer; 0 for none.</returns>
	int GetAdjustment(ushort first, ushort second);
}
