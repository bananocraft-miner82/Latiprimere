using Latiprimere.Documents.Designer.Canvas;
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
	/// Chooses a table's cell.
	/// </summary>
	/// <param name="content">Where what's in the cell is.</param>
	void ChooseCell(ElementPath content);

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
	/// Sizes a placed item, snapping its far edges as moving does, or any other element through the size element that
	/// sizes it, which is made when there's none.
	/// </summary>
	/// <param name="path">The element.</param>
	/// <param name="width">The new width, in points, of what <see cref="SizedBy"/> gives, or <see langword="null"/>
	/// to keep it.</param>
	/// <param name="height">Its new height, in points, or <see langword="null"/> to keep it.</param>
	/// <param name="snap">Whether to snap.</param>
	/// <param name="left">How far a placed item's left edge moves, in points, as it does from a left handle, its right
	/// edge staying put; an element that flows has no place of its own, so it's sized only.</param>
	/// <param name="top">How far a placed item's top edge moves, in points.</param>
	void Size(ElementPath path, double? width, double? height, bool snap, double left = 0, double top = 0);

	/// <summary>
	/// Gets the element whose box <see cref="Size"/> sizes: the size element around an element, or the element
	/// itself when it's placed, is a size element, or has none yet.
	/// </summary>
	/// <param name="path">The element.</param>
	/// <returns>The element sized.</returns>
	ElementPath SizedBy(ElementPath path);

	/// <summary>
	/// Takes an element's width or height away, as a double-click on its handle does; a placed item's stays.
	/// </summary>
	/// <param name="path">The element.</param>
	/// <param name="width">Whether to take its width away.</param>
	/// <param name="height">Whether to take its height away.</param>
	void Unsize(ElementPath path, bool width, bool height);

	/// <summary>
	/// Moves the edge between two of a table's columns, or two of a row's items.
	/// </summary>
	/// <param name="table">The table or row.</param>
	/// <param name="widths">Each column's or item's width as laid out, in points.</param>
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

	/// <summary>Gets the kind of element the toolbox's tile picked up would place, or <see langword="null"/>.</summary>
	NewElementKind? Held { get; }

	/// <summary>
	/// Puts down the toolbox's tile picked up, placing nothing.
	/// </summary>
	void PutDown();

	/// <summary>
	/// Gets why a new element can't go where a drop would put it, as an edit there would be refused, such as a page
	/// break in a row.
	/// </summary>
	/// <param name="kind">The kind of element.</param>
	/// <param name="target">Where.</param>
	/// <returns>Why, or <see langword="null"/> where it can go.</returns>
	string? WhyNotNew(NewElementKind kind, CanvasDropTarget target);

	/// <summary>
	/// Puts a new element where a drop goes: between elements, at its point in placed items, snapped unless told not
	/// to, or on top of layers (ADR 0081, D7 as amended on 2026-12-18).
	/// </summary>
	/// <param name="kind">The kind of element.</param>
	/// <param name="target">Where.</param>
	/// <param name="snap">Whether a placed item snaps to the grid and the other items' edges.</param>
	/// <param name="picture">A new image's picture, as a file dropped on the pages gives, or <see langword="null"/>.</param>
	/// <returns>Whether it was put there.</returns>
	bool PlaceNew(NewElementKind kind, CanvasDropTarget target, bool snap, DocumentImage? picture = null);
}
