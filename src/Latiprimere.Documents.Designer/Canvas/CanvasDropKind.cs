namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// How a drop puts an element into its container (ADR 0081, D7 as amended on 2026-12-18).
/// </summary>
internal enum CanvasDropKind
{
	/// <summary>Between a column's or a row's elements, where the line is drawn.</summary>
	Between = 0,

	/// <summary>Into placed items, where the drop is: a new element only.</summary>
	At = 1,

	/// <summary>In a table's cell, in place of empty text or below what's there.</summary>
	InCell = 2,
}
