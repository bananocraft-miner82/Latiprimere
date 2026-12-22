namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// What an item in the outline stands for.
/// </summary>
internal enum OutlineTargetKind
{
	/// <summary>The document itself: its page, details and default text style.</summary>
	Document = 0,

	/// <summary>An element.</summary>
	Element = 1,

	/// <summary>A table's row, between the table and its cells.</summary>
	TableRow = 2,

	/// <summary>A table's cell, between its row and what's in it.</summary>
	TableCell = 3,

	/// <summary>A table's column.</summary>
	TableColumn = 4,
}
