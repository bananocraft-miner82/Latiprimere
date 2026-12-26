namespace Latiprimere.Documents.Fonts;

/// <summary>
/// How a font's glyphs are drawn (ADR 0089, D1).
/// </summary>
internal enum FontOutlines
{
	/// <summary>TrueType's quadratic outlines, in <c>glyf</c> and <c>loca</c>.</summary>
	TrueType,

	/// <summary>CFF's cubic outlines, in the <c>CFF </c> table, as an OpenType font with the signature <c>OTTO</c>
	/// has.</summary>
	Cff
}
