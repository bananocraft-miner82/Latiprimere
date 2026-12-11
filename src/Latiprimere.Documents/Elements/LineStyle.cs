namespace Latiprimere.Documents.Elements;

/// <summary>
/// How a line is drawn (ADR 0078, D5).
/// </summary>
public enum LineStyle
{
	/// <summary>Unbroken.</summary>
	Solid = 0,

	/// <summary>Dashes three times as long as the line is thick, with gaps as long.</summary>
	Dashed = 1,

	/// <summary>Dots as long as the line is thick, with gaps as long; round when the line's ends are.</summary>
	Dotted = 2,
}
