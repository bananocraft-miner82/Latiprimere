namespace Latiprimere.Documents.Elements;

/// <summary>
/// How a line's ends, and its dashes' and dots' ends, are drawn (ADR 0078, D5).
/// </summary>
public enum LineCap
{
	/// <summary>Cut square where the line ends.</summary>
	Butt = 0,

	/// <summary>Rounded, half the line's thickness beyond its end.</summary>
	Round = 1,

	/// <summary>Cut square, half the line's thickness beyond its end.</summary>
	Square = 2,
}
