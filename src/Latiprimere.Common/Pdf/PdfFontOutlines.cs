namespace Latiprimere;

/// <summary>
/// How an embedded font's glyphs are drawn, which decides its PDF font's subtype (ISO 32000-1, 9.7.4).
/// </summary>
internal enum PdfFontOutlines
{
	/// <summary>TrueType's quadratic outlines: a <c>CIDFontType2</c>, its program in <c>FontFile2</c>.</summary>
	TrueType,

	/// <summary>CFF's cubic outlines: a <c>CIDFontType0</c>, its program a CID-keyed CFF in <c>FontFile3</c>.</summary>
	Cff
}
