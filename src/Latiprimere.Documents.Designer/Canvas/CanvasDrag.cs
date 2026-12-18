using Avalonia;
using Avalonia.Input;
using Latiprimere.Documents.Designer.ViewModels;

namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// A drag on the canvas while it's under way: where it started, where the pointer is now, and what it does when
/// it's let go (ADR 0081, D7). Until then only an outline of where the element would go is drawn, so the document
/// changes once, as one step to undo.
/// </summary>
/// <param name="kind">What the drag does.</param>
/// <param name="start">Where it started, on the canvas.</param>
/// <param name="box">The element's box, on the canvas.</param>
/// <param name="scale">Device-independent pixels in a point.</param>
internal sealed class CanvasDrag(CanvasDragKind kind, Point start, Rect box, double scale)
{
	/// <summary>Where the drag started, on the canvas.</summary>
	private readonly Point from = start;

	/// <summary>Gets what the drag does.</summary>
	public CanvasDragKind Kind { get; } = kind;

	/// <summary>Gets or sets where the pointer is now, on the canvas.</summary>
	public Point Now { get; set; } = start;

	/// <summary>Gets the edge of a table's columns dragged: after the column of this index.</summary>
	public int Edge { get; init; }

	/// <summary>Gets where that edge is, on the canvas.</summary>
	public double EdgeX { get; init; }

	/// <summary>Gets the table's columns' widths as laid out, in points.</summary>
	public IReadOnlyList<double> Widths { get; init; } = [];

	/// <summary>Gets or sets where a flowing element would go if let go now, or <see langword="null"/> where it can't.</summary>
	public CanvasDropTarget? Target { get; set; }

	/// <summary>Gets or sets a value indicating whether a flowing element is copied rather than moved.</summary>
	public bool Copying { get; set; }

	/// <summary>
	/// Gets where on a page the press was, when it was on the chosen element and a click there, with no drag, chooses
	/// the innermost element under it, as a click does; otherwise <see langword="null"/>.
	/// </summary>
	public (int Page, double X, double Y)? ChooseOnClick { get; init; }

	/// <summary>Gets the pointer's shape for the drag.</summary>
	public Cursor Cursor
	{
		get
		{
			return new Cursor(this.Kind switch
			{
				CanvasDragKind.Reorder when this.Target is null => StandardCursorType.No,
				CanvasDragKind.Reorder when this.Copying        => StandardCursorType.DragCopy,
				CanvasDragKind.Reorder                          => StandardCursorType.DragMove,
				CanvasDragKind.Move                             => StandardCursorType.SizeAll,
				CanvasDragKind.Corner                           => StandardCursorType.BottomRightCorner,
				CanvasDragKind.Bottom                           => StandardCursorType.SizeNorthSouth,
				_                                               => StandardCursorType.SizeWestEast,
			});
		}
	}

	/// <summary>Gets how far the pointer has moved across, on the canvas.</summary>
	private double Across
	{
		get
		{
			return this.Now.X - this.from.X;
		}
	}

	/// <summary>Gets how far it has moved down.</summary>
	private double Down
	{
		get
		{
			return this.Now.Y - this.from.Y;
		}
	}

	/// <summary>
	/// Gets a value indicating whether the pointer has moved far enough for a drag, not a click.
	/// </summary>
	/// <param name="distance">How far, in pixels.</param>
	/// <returns>Whether it has.</returns>
	public bool HasMoved(double distance)
	{
		return Math.Abs(this.Across) >= distance || Math.Abs(this.Down) >= distance;
	}

	/// <summary>
	/// Gets where the element, or the column's edge, would go if let go now.
	/// </summary>
	/// <param name="bounds">The canvas's bounds, which a dragged edge's line spans no further than.</param>
	/// <returns>The outline to draw.</returns>
	public Rect? Ghost(Rect bounds)
	{
		return this.Kind switch
		{
			CanvasDragKind.Move or CanvasDragKind.Reorder => box.Translate(new Vector(this.Across, this.Down)),
			CanvasDragKind.Corner => new Rect(box.X, box.Y, Math.Max(1, box.Width + this.Across), Math.Max(1, box.Height + this.Down)),
			CanvasDragKind.Right  => new Rect(box.X, box.Y, Math.Max(1, box.Width + this.Across), box.Height),
			CanvasDragKind.Bottom => new Rect(box.X, box.Y, box.Width, Math.Max(1, box.Height + this.Down)),
			_                     => new Rect(Math.Clamp(this.EdgeX + this.Across, bounds.Left, bounds.Right), box.Y, 1, box.Height),
		};
	}

	/// <summary>
	/// Makes the edit the drag stands for.
	/// </summary>
	/// <param name="canvas">The canvas.</param>
	/// <param name="snap">Whether to snap to the grid and the other items.</param>
	public void Finish(CanvasViewModel canvas, bool snap)
	{
		ArgumentNullException.ThrowIfNull(canvas);

		double across = this.Across / scale;
		double down = this.Down / scale;
		double width = box.Width / scale;
		double height = box.Height / scale;

		switch (this.Kind)
		{
			case CanvasDragKind.Move:
				canvas.MoveSelected(across, down, snap);
				break;

			case CanvasDragKind.Corner:
				canvas.SizeSelected(width + across, height + down, snap);
				break;

			case CanvasDragKind.Right:
				canvas.SizeSelected(width + across, null, snap);
				break;

			case CanvasDragKind.Bottom:
				canvas.SizeSelected(null, height + down, snap);
				break;

			case CanvasDragKind.Column:
				canvas.MoveSelectedColumnEdge(this.Widths, this.Edge, across);
				break;

			case CanvasDragKind.Reorder when this.Target is CanvasDropTarget target:
				canvas.ReorderSelected(target, this.Copying);
				break;
		}
	}
}
