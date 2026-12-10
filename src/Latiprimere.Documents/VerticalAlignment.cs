namespace Latiprimere.Documents;

/// <summary>
/// Where an element shorter than its space sits up and down it, such as in a row whose other items are taller, or in
/// a box of a fixed height (ADR 0078, D1).
/// </summary>
public enum VerticalAlignment
{
	/// <summary>At the top.</summary>
	Top = 0,

	/// <summary>In the middle.</summary>
	Middle = 1,

	/// <summary>At the bottom.</summary>
	Bottom = 2,
}
