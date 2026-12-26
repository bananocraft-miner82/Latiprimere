namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// What the align and spacing buttons do to the chosen elements (ADR 0081 as amended on 2026-12-26, step 3).
/// </summary>
internal enum Arrangement
{
	/// <summary>To the left.</summary>
	Left = 0,

	/// <summary>To the centre, across.</summary>
	Centre = 1,

	/// <summary>To the right.</summary>
	Right = 2,

	/// <summary>Filling its space across; not for placed items, which have a width.</summary>
	Fill = 3,

	/// <summary>To the top.</summary>
	Top = 4,

	/// <summary>To the middle, down.</summary>
	Middle = 5,

	/// <summary>To the bottom.</summary>
	Bottom = 6,

	/// <summary>With the same space between each and the next across.</summary>
	SpaceAcross = 7,

	/// <summary>With the same space between each and the next down.</summary>
	SpaceDown = 8,

	/// <summary>As wide as the widest.</summary>
	SameWidth = 9,

	/// <summary>As tall as the tallest.</summary>
	SameHeight = 10
}
