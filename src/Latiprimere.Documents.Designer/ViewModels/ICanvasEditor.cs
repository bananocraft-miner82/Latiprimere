using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// What the canvas asks of the designer when it's clicked or dragged on (ADR 0081, D7), so the canvas holds no
/// editing of its own.
/// </summary>
internal interface ICanvasEditor
{
	/// <summary>
	/// Chooses an element, as if it were chosen in the outline.
	/// </summary>
	/// <param name="path">The element.</param>
	void Choose(ElementPath path);

	/// <summary>
	/// Gets what dragging can do to an element.
	/// </summary>
	/// <param name="path">The element.</param>
	/// <returns>Its handles.</returns>
	CanvasHandles HandlesOf(ElementPath path);

	/// <summary>
	/// Moves a placed item by a distance, snapping to a millimetre grid and to the other items' edges.
	/// </summary>
	/// <param name="path">The item's content.</param>
	/// <param name="across">How far right, in points.</param>
	/// <param name="down">How far down, in points.</param>
	/// <param name="snap">Whether to snap.</param>
	void Move(ElementPath path, double across, double down, bool snap);

	/// <summary>
	/// Sizes a placed item or a size element, snapping its far edges as moving does.
	/// </summary>
	/// <param name="path">The element.</param>
	/// <param name="width">Its new width, in points, or <see langword="null"/> to keep it.</param>
	/// <param name="height">Its new height, in points, or <see langword="null"/> to keep it.</param>
	/// <param name="snap">Whether to snap.</param>
	void Size(ElementPath path, double? width, double? height, bool snap);

	/// <summary>
	/// Moves the edge between two of a table's columns.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="widths">Each column's width as laid out, in points.</param>
	/// <param name="edge">The edge, after the column of this index.</param>
	/// <param name="by">How far, in points, to the right when positive.</param>
	void MoveColumnEdge(ElementPath table, IReadOnlyList<double> widths, int edge, double by);

	/// <summary>
	/// Moves an element, or puts a copy of it, into a column's or a row's list, as dragging it there on the canvas
	/// does (ADR 0081, D7 as amended on 2026-12-18).
	/// </summary>
	/// <param name="path">The element.</param>
	/// <param name="into">The column or row.</param>
	/// <param name="index">Where in its list, counted before a moved element is taken from where it was.</param>
	/// <param name="copy">Whether to put a copy there, leaving the element where it is.</param>
	void Reorder(ElementPath path, ElementPath into, int index, bool copy);
}
