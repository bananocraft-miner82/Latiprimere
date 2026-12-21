namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// What dragging can do to an element on the canvas (ADR 0081, D7): only where the layout keeps what's dragged, as a
/// flowing element would go back where the flow puts it.
/// </summary>
[Flags]
internal enum CanvasHandles
{
	/// <summary>Nothing: it flows.</summary>
	None = 0,

	/// <summary>It can be moved: an item of placed items.</summary>
	Move = 1,

	/// <summary>Its width can be dragged: a placed item, or a size element.</summary>
	Width = 2,

	/// <summary>Its height can be dragged.</summary>
	Height = 4,

	/// <summary>Its columns' edges can be dragged: a table.</summary>
	Columns = 8,

	/// <summary>
	/// It flows, and can be dragged to another place in a column or a row (ADR 0081, D7 as amended on 2026-12-18):
	/// any element but a part's top one and a placed item.
	/// </summary>
	Reorder = 16,

	/// <summary>
	/// Sized only from its corners, keeping its proportions, as a fit-inside image with a picture is (ADR 0081, D7 as
	/// amended on 2026-12-20).
	/// </summary>
	Proportional = 32,
}
