namespace Latiprimere.Ipp.Documents;

/// <summary>
/// How the ends of a stroked line are drawn, PDF's line cap style (ISO 32000-1, 8.4.3.3).
/// </summary>
internal enum PdfLineCap
{
	/// <summary>Square, at the end of the line.</summary>
	Butt = 0,

	/// <summary>A half circle beyond the end.</summary>
	Round = 1,

	/// <summary>Square, half the line's width beyond the end.</summary>
	ProjectingSquare = 2,
}
