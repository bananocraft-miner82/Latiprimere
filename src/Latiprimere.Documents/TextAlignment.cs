namespace Latiprimere.Documents;

/// <summary>
/// Where the lines of a paragraph sit across the width they're given (ADR 0078, D4).
/// </summary>
public enum TextAlignment
{
	/// <summary>Against the left edge.</summary>
	Left = 0,

	/// <summary>Centred.</summary>
	Center = 1,

	/// <summary>Against the right edge.</summary>
	Right = 2,

	/// <summary>
	/// Against both edges, the spaces between words widened to fill each line, but for a paragraph's last line, which
	/// is set against the left.
	/// </summary>
	Justify = 3,
}
