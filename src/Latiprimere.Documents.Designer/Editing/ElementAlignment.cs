namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Where an element is placed across the space it's in (ADR 0081, D7 as amended on 2026-12-20).
/// </summary>
internal enum ElementAlignment
{
	/// <summary>At the left, as wide as it is.</summary>
	Left = 0,

	/// <summary>In the middle, as wide as it is.</summary>
	Centre = 1,

	/// <summary>At the right, as wide as it is.</summary>
	Right = 2,

	/// <summary>As wide as the space, with no width of its own, so it stretches with it.</summary>
	Fill = 3,
}
