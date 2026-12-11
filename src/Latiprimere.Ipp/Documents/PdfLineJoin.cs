namespace Latiprimere.Ipp.Documents;

/// <summary>
/// How the corners of a stroked path are drawn, PDF's line join style (ISO 32000-1, 8.4.3.4).
/// </summary>
internal enum PdfLineJoin
{
	/// <summary>A sharp corner.</summary>
	Miter = 0,

	/// <summary>A rounded corner.</summary>
	Round = 1,

	/// <summary>A corner cut off.</summary>
	Bevel = 2,
}
