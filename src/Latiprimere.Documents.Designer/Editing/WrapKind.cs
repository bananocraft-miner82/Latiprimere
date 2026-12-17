namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The decorations an element can be wrapped in (ADR 0081, D7).
/// </summary>
internal enum WrapKind
{
	/// <summary>Space around it.</summary>
	Padding = 0,

	/// <summary>A border around it.</summary>
	Border = 1,

	/// <summary>A colour behind it.</summary>
	Background = 2,

	/// <summary>A width or height for it.</summary>
	Size = 3,

	/// <summary>Its alignment in its space.</summary>
	Align = 4,

	/// <summary>Kept on one page.</summary>
	KeepTogether = 5,

	/// <summary>Shown on the first page only.</summary>
	ShowOnce = 6,

	/// <summary>A text style for the text in it.</summary>
	TextStyle = 7,
}
