namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// What a drag on the canvas does.
/// </summary>
internal enum CanvasDragKind
{
	/// <summary>Moves a placed item in its panel.</summary>
	Move = 0,

	/// <summary>Sizes by a corner: the bottom right, or another with <see cref="CanvasDrag.FromLeft"/> and
	/// <see cref="CanvasDrag.FromTop"/>.</summary>
	Corner = 1,

	/// <summary>Sizes by the right edge, or the left with <see cref="CanvasDrag.FromLeft"/>.</summary>
	Right = 2,

	/// <summary>Sizes by the bottom edge, or the top with <see cref="CanvasDrag.FromTop"/>.</summary>
	Bottom = 3,

	/// <summary>Moves the edge between two of a table's columns.</summary>
	Column = 4,

	/// <summary>Moves an element, or a copy of it, to another place: in a column or a row, or in a panel with absolute
	/// positioning it comes into.</summary>
	Reorder = 5,

	/// <summary>A rectangle is drawn round elements, to choose them.</summary>
	Choose = 6
}
