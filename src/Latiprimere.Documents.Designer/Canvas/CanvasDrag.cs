using Avalonia;
using Avalonia.Input;
using Latiprimere.Documents.Designer.Editing;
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

	/// <summary>Gets or sets what the drag does. A placed item's changes as it leaves its panel and comes back.</summary>
	public CanvasDragKind Kind { get; set; } = kind;

	/// <summary>Gets a value indicating whether the drag moves elements, freely in their panel or to another place.</summary>
	public bool Moves { get; } = kind is CanvasDragKind.Move or CanvasDragKind.Reorder;

	/// <summary>Gets a value indicating whether what's dragged was placed, so it moves freely in its panel.</summary>
	public bool IsPlaced { get; } = kind == CanvasDragKind.Move;

	/// <summary>Gets where on a page the drag started, in points from its left and top.</summary>
	public (int Page, double X, double Y) From { get; init; }

	/// <summary>Gets or sets where the pointer is now, on the canvas.</summary>
	public Point Now { get; set; } = start;

	/// <summary>Gets the proportions, height over width, an image's corner keeps, or <see langword="null"/>.</summary>
	public double? Proportions { get; init; }

	/// <summary>Gets or sets where a placed item snaps to now, or <see langword="null"/> when it's where the pointer is,
	/// as with Alt, or for one that flows.</summary>
	public CanvasPreview? Preview { get; set; }

	/// <summary>Gets the edge of a table's columns dragged: after the column of this index.</summary>
	public int Edge { get; init; }

	/// <summary>Gets where that edge is, on the canvas.</summary>
	public double EdgeX { get; init; }

	/// <summary>Gets the table's columns' widths as laid out, in points.</summary>
	public IReadOnlyList<double> Widths { get; init; } = [];

	/// <summary>
	/// Gets how far an edge between columns or items can go, on the canvas: left, as a negative distance, and right,
	/// before either side is narrower than it can be.
	/// </summary>
	public (double Left, double Right) EdgeRange { get; init; } = (double.NegativeInfinity, double.PositiveInfinity);

	/// <summary>
	/// Gets the least and most width the element's box can be sized to, on the canvas: what's in it needs the one, and
	/// the space it's in gives the other.
	/// </summary>
	public (double Least, double Most) WidthRange { get; init; } = (1, double.PositiveInfinity);

	/// <summary>Gets a value indicating whether a size handle is on the element's left, rather than its right.</summary>
	public bool FromLeft { get; init; }

	/// <summary>Gets a value indicating whether a size handle is on the element's top, rather than its bottom.</summary>
	public bool FromTop { get; init; }

	/// <summary>
	/// Gets what stays put across as the element is sized: 0 its left edge, 1 its right, ½ its middle, which moves its
	/// edges both ways, so the width changes by twice as much and the handle stays under the pointer. A placed item's
	/// opposite edge stays put; an element that flows keeps to its alignment (ADR 0081, D7 as amended on 2026-12-20).
	/// </summary>
	public double AnchorX { get; init; }

	/// <summary>Gets what stays put down as the element is sized, as <see cref="AnchorX"/> does across.</summary>
	public double AnchorY { get; init; }

	/// <summary>Gets or sets where what's dragged would go if let go now, or <see langword="null"/> where it can't, or
	/// while a placed item moves in its panel.</summary>
	public CanvasDropTarget? Target { get; set; }

	/// <summary>Gets or sets a value indicating whether what's dragged is copied rather than moved.</summary>
	public bool Copying { get; set; }

	/// <summary>
	/// Gets where on a page the press was, when it was on the chosen element and a click there, with no drag, chooses
	/// the innermost element under it, as a click does; otherwise <see langword="null"/>.
	/// </summary>
	public (int Page, double X, double Y)? ChooseOnClick { get; init; }

	/// <summary>Gets the boxes of the other elements dragged with this one, or this one's on other pages.</summary>
	public IReadOnlyList<Rect> Others { get; init; } = [];

	/// <summary>Gets a value indicating whether what a rectangle is drawn round is added to what's chosen.</summary>
	public bool Adds { get; init; }

	/// <summary>Gets or sets the elements a rectangle is round now.</summary>
	public IReadOnlyList<ElementPath> Inside { get; set; } = [];

	/// <summary>Gets the rectangle from where the drag started to the pointer.</summary>
	public Rect Area
	{
		get
		{
			return new Rect(this.from, this.Now).Normalize();
		}
	}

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
				CanvasDragKind.Choose                           => StandardCursorType.Cross,
				CanvasDragKind.Corner when this.FromLeft == this.FromTop => this.FromLeft ? StandardCursorType.TopLeftCorner : StandardCursorType.BottomRightCorner,
				CanvasDragKind.Corner                           => this.FromLeft ? StandardCursorType.BottomLeftCorner : StandardCursorType.TopRightCorner,
				CanvasDragKind.Bottom                           => StandardCursorType.SizeNorthSouth,
				_                                               => StandardCursorType.SizeWestEast
			});
		}
	}

	/// <summary>Gets how far the pointer has moved across, on the canvas.</summary>
	private double Across
	{
		get
		{
			// An edge stops where there's no more room on either side of it
			double across = this.Now.X - this.from.X;

			return this.Kind == CanvasDragKind.Column ? Math.Clamp(across, this.EdgeRange.Left, this.EdgeRange.Right) : across;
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
	/// Gets how much wider a size handle makes the box, on the canvas: the pointer's way across, the other way from
	/// the left, and twice as much when the box's middle stays put.
	/// </summary>
	private double Wider
	{
		get
		{
			return (this.FromLeft ? -this.Across : this.Across) * (this.AnchorX == 0.5 ? 2 : 1);
		}
	}

	/// <summary>Gets how much taller a size handle makes the box, on the canvas, as <see cref="Wider"/> does wider.</summary>
	private double Taller
	{
		get
		{
			return (this.FromTop ? -this.Down : this.Down) * (this.AnchorY == 0.5 ? 2 : 1);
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
		return this.Preview is CanvasPreview snapped
			? new Rect(box.TopLeft + (new Vector(snapped.Left, snapped.Top) * scale), box.BottomRight + (new Vector(snapped.Right, snapped.Bottom) * scale))
			: this.Unsnapped(bounds);
	}

	/// <summary>
	/// Gets the lines showing what a placed item lines up with.
	/// </summary>
	/// <returns>Each line's ends, on the canvas.</returns>
	public IEnumerable<(Point From, Point To)> Guides()
	{
		return (this.Preview?.Guides ?? []).Select(guide => guide.IsUpright
			? (box.TopLeft + (new Vector(guide.At, guide.From) * scale), box.TopLeft + (new Vector(guide.At, guide.To) * scale))
			: (box.TopLeft + (new Vector(guide.From, guide.At) * scale), box.TopLeft + (new Vector(guide.To, guide.At) * scale)));
	}

	/// <summary>
	/// Finds where a placed item being moved or sized snaps to, for the pages to show.
	/// </summary>
	/// <param name="canvas">The canvas.</param>
	/// <param name="snap">Whether it snaps.</param>
	public void FindPreview(CanvasViewModel canvas, bool snap)
	{
		ArgumentNullException.ThrowIfNull(canvas);

		if (!snap)
		{
			this.Preview = null;
		}
		else if (this.Kind == CanvasDragKind.Move)
		{
			this.Preview = canvas.PreviewMove(this.Across / scale, this.Down / scale);
		}
		else if (this.Size() is { } size)
		{
			(double left, double top) = this.Shift();
			this.Preview = canvas.PreviewSize(size.Width, size.Height, left, top);
		}
	}

	/// <summary>
	/// Gets the size a placed item snaps to, or else the size its handle is dragged to.
	/// </summary>
	/// <returns>Its width and height in points, each <see langword="null"/> where the handle keeps it; or
	/// <see langword="null"/> when the drag doesn't size.</returns>
	public (double? Width, double? Height)? SizeShown()
	{
		return this.Size() is not { } size ? null
			: this.Preview is not CanvasPreview snapped ? size
			: (size.Width is null ? null : (box.Width / scale) + snapped.Right - snapped.Left, size.Height is null ? null : (box.Height / scale) + snapped.Bottom - snapped.Top);
	}

	/// <summary>
	/// Gets where the element would go by the pointer alone.
	/// </summary>
	/// <param name="bounds">The canvas's bounds.</param>
	/// <returns>The outline.</returns>
	private Rect Unsnapped(Rect bounds)
	{
		return this.Kind switch
		{
			CanvasDragKind.Move or CanvasDragKind.Reorder => box.Translate(new Vector(this.Across, this.Down)),
			CanvasDragKind.Choose => this.Area,
			CanvasDragKind.Corner => this.Placed(this.Corner()),
			CanvasDragKind.Right  => this.Placed(new Size(this.Width(box.Width + this.Wider), box.Height)),
			CanvasDragKind.Bottom => this.Placed(new Size(box.Width, Math.Max(1, box.Height + this.Taller))),
			_                     => new Rect(Math.Clamp(this.EdgeX + this.Across, bounds.Left, bounds.Right), box.Y, 1, box.Height)
		};
	}

	/// <summary>
	/// Gets where the other elements dragged would be.
	/// </summary>
	/// <returns>Their boxes, moved as this one's is.</returns>
	public IEnumerable<Rect> OtherGhosts()
	{
		Vector by = this.Preview is CanvasPreview snapped ? new Vector(snapped.Left, snapped.Top) * scale : new Vector(this.Across, this.Down);

		return this.Others.Select(other => other.Translate(by));
	}

	/// <summary>
	/// Gets the size a size handle is dragged to, of the element's own box.
	/// </summary>
	/// <returns>Its width and height in points, each <see langword="null"/> where the handle keeps it; or
	/// <see langword="null"/> when the drag doesn't size.</returns>
	public (double? Width, double? Height)? Size()
	{
		return this.Kind switch
		{
			CanvasDragKind.Corner => (this.Corner().Width / scale, this.Corner().Height / scale),
			CanvasDragKind.Right  => (this.Width(box.Width + this.Wider) / scale, null),
			CanvasDragKind.Bottom => (null, Math.Max(1, box.Height + this.Taller) / scale),
			_                     => null,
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
		switch (this.Kind)
		{
			case CanvasDragKind.Move:
				canvas.MoveSelected(across, down, snap);
				break;

			case CanvasDragKind.Corner or CanvasDragKind.Right or CanvasDragKind.Bottom:
				(double? newWidth, double? newHeight) = this.Size()!.Value;
				(double left, double top) = this.Shift();
				canvas.SizeSelected(newWidth, newHeight, snap, left, top);
				break;

			case CanvasDragKind.Column:
				canvas.MoveSelectedColumnEdge(this.Widths, this.Edge, across);
				break;

			case CanvasDragKind.Choose when this.Inside.Count == 0 && this.ChooseOnClick is (int page, double x, double y):
				// Round nothing, it's a click on the blank space it started from
				canvas.ChooseAt(page, x, y);
				break;

			case CanvasDragKind.Choose:
				canvas.ChooseAll(this.Inside, this.Adds);
				break;

			case CanvasDragKind.Reorder when this.Target is CanvasDropTarget target:
				canvas.ReorderSelected(target, this.Copying);
				break;
		}
	}

	/// <summary>
	/// Gets how far a size handle moves the box's left and top.
	/// </summary>
	/// <returns>How far, in points.</returns>
	private (double Left, double Top) Shift()
	{
		Rect ghost = this.Unsnapped(default);

		return ((ghost.X - box.X) / scale, (ghost.Y - box.Y) / scale);
	}

	/// <summary>
	/// Gets the box the corner is dragged to: kept in its proportions when it has some, by whichever way the pointer
	/// went further.
	/// </summary>
	/// <returns>The size, on the canvas.</returns>
	private Size Corner()
	{
		double width = Math.Max(1, box.Width + this.Wider);
		double height = Math.Max(1, box.Height + this.Taller);
		bool keeps = this.Proportions is not null;

		if (keeps && width / box.Width < height / box.Height)
		{
			width = height / this.Proportions!.Value;
		}

		// The width stops where there's no more room, and the height with it when it keeps its proportions
		width = this.Width(width);

		if (keeps)
		{
			height = Math.Max(1, width * this.Proportions!.Value);
		}

		return new Size(width, height);
	}

	/// <summary>
	/// Places a size on the canvas, keeping to what stays put.
	/// </summary>
	/// <param name="size">The size, on the canvas.</param>
	/// <returns>The box.</returns>
	private Rect Placed(Size size)
	{
		return new Rect(box.X + ((box.Width - size.Width) * this.AnchorX), box.Y + ((box.Height - size.Height) * this.AnchorY), size.Width, size.Height);
	}

	/// <summary>
	/// Keeps a width the box is sized to within what it can be.
	/// </summary>
	/// <param name="width">The width dragged to, on the canvas.</param>
	/// <returns>The width, from the least it can be to the most, and a pixel at least.</returns>
	private double Width(double width)
	{
		double least = Math.Max(1, this.WidthRange.Least);

		return Math.Clamp(width, least, Math.Max(least, this.WidthRange.Most));
	}
}
