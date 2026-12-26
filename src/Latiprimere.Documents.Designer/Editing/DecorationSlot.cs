namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Where a decoration goes in the run around an element, outermost first (ADR 0081, D7 as amended on 2026-12-20,
/// decorations as properties). The align is outside the size so the element is placed at its width; the size outside
/// the margin so the size handles size what's drawn; the background inside the border so the border is drawn around
/// it.
/// </summary>
internal enum DecorationSlot
{
	/// <summary>Shown once, on the first page it would be on.</summary>
	ShowOnce = 0,

	/// <summary>Kept together on one page.</summary>
	KeepTogether = 1,

	/// <summary>Its alignment across and down.</summary>
	Align = 2,

	/// <summary>Its width and height.</summary>
	Size = 3,

	/// <summary>Space outside its border and background: padding with a border or a background inside it.</summary>
	Margin = 4,

	/// <summary>Its border.</summary>
	Border = 5,

	/// <summary>Its background.</summary>
	Background = 6,

	/// <summary>Space inside its border and background, or padding with neither.</summary>
	Padding = 7,

	/// <summary>The text style for what's inside it.</summary>
	TextStyle = 8,
}
