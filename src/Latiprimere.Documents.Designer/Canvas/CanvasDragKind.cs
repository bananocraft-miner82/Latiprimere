namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// What a drag on the canvas does.
/// </summary>
internal enum CanvasDragKind
{
	/// <summary>Moves a placed item.</summary>
	Move = 0,

	/// <summary>Sizes by the bottom right corner.</summary>
	Corner = 1,

	/// <summary>Sizes by the right edge.</summary>
	Right = 2,

	/// <summary>Sizes by the bottom edge.</summary>
	Bottom = 3,

	/// <summary>Moves the edge between two of a table's columns.</summary>
	Column = 4,

	/// <summary>Moves a flowing element, or a copy of it, to another place in a column or a row.</summary>
	Reorder = 5,
}
