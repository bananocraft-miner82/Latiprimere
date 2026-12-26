using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.ViewModels;

namespace Latiprimere.Documents.Designer;

/// <summary>
/// Draws the design's pages one after another, in a scroll viewer, with the chosen element outlined over them and the
/// one under the pointer outlined faintly; a click chooses the element under it, and Ctrl with the mouse wheel zooms
/// (ADR 0081, D6).
/// </summary>
[SuppressMessage(
	"Reliability",
	"CA1001:Types that own disposable fields should be disposable",
	Justification = "Avalonia never disposes controls: the bitmaps are disposed when the pages change and when the control leaves the window.")]
internal sealed class PageCanvas : Control
{
	/// <summary>The canvas's view model.</summary>
	public static readonly StyledProperty<CanvasViewModel?> ViewModelProperty =
		AvaloniaProperty.Register<PageCanvas, CanvasViewModel?>(nameof(ViewModel));

	/// <summary>The resolution a drawn page's bitmap claims; its size on screen is set when it's drawn.</summary>
	private const double Dpi = 96;

	/// <summary>The page's edge.</summary>
	private static readonly IPen PagePen = new Pen(new SolidColorBrush(Avalonia.Media.Color.FromArgb(0x60, 0, 0, 0)), 1);

	/// <summary>The chosen element's outline.</summary>
	private static readonly IPen SelectedPen = new Pen(new SolidColorBrush(Avalonia.Media.Color.FromRgb(0x1E, 0x88, 0xE5)), 2);

	/// <summary>The chosen element's fill, faint, so what's under it shows.</summary>
	private static readonly IBrush SelectedBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(0x18, 0x1E, 0x88, 0xE5));

	/// <summary>The outline of the element under the pointer.</summary>
	private static readonly IPen HoveredPen = new Pen(new SolidColorBrush(Avalonia.Media.Color.FromArgb(0xA0, 0x1E, 0x88, 0xE5)), 1, new DashStyle([3, 3], 0));

	/// <summary>The fill of the mark on an element that repeats or has a condition.</summary>
	private static readonly IBrush MarkBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(0xD0, 0x15, 0x65, 0xC0));

	/// <summary>The mark's text.</summary>
	private static readonly IBrush MarkText = Brushes.White;

	/// <summary>The handles' fill.</summary>
	private static readonly IBrush HandleBrush = Brushes.White;

	/// <summary>Where a dragged element would go.</summary>
	private static readonly IPen GhostPen = new Pen(new SolidColorBrush(Avalonia.Media.Color.FromRgb(0x1E, 0x88, 0xE5)), 1, new DashStyle([4, 2], 0));

	/// <summary>The lines showing what a dragged item lines up with.</summary>
	private static readonly IPen GuidePen = new Pen(new SolidColorBrush(Avalonia.Media.Color.FromRgb(0xD8, 0x1B, 0x60)), 1);

	/// <summary>How far, in pixels, such a line goes past what's on it.</summary>
	private const double GuideOverhang = 6;

	/// <summary>The line where a dragged flowing element would go: thick, with marks at its ends, so it isn't shown by
	/// colour alone.</summary>
	private static readonly IPen DropPen = new Pen(new SolidColorBrush(Avalonia.Media.Color.FromRgb(0x0D, 0x47, 0xA1)), 3, lineCap: PenLineCap.Round);

	/// <summary>The outline of the column or row it would go into.</summary>
	private static readonly IPen DropContainerPen = new Pen(new SolidColorBrush(Avalonia.Media.Color.FromRgb(0x0D, 0x47, 0xA1)), 1.5, new DashStyle([2, 2], 0));

	/// <summary>Half a handle's size, and how near the pointer must be to an edge to drag it, in pixels.</summary>
	private const double Grip = 4;

	/// <summary>How far, in pixels, the pointer moves before a press is a drag.</summary>
	private const double DragDistance = 3;

	/// <summary>How near an element's edge, in pixels, a dragged flowing element goes beside it rather than into it.</summary>
	private const double DropEdge = 8;

	/// <summary>Half the length of the marks at the ends of the drop line, in pixels.</summary>
	private const double DropMark = 6;

	/// <summary>How near the edge of the space, in pixels, a drag scrolls the pages.</summary>
	private const double ScrollEdge = 32;

	/// <summary>The most a drag scrolls at a time, in pixels, when the pointer is at or past the space's edge.</summary>
	private const double ScrollStep = 18;

	/// <summary>The pages' bitmaps, made once for each set of pages.</summary>
	private readonly List<Bitmap?> bitmaps = new List<Bitmap?>();

	/// <summary>The pages the bitmaps were made for.</summary>
	private IReadOnlyList<CanvasPage>? drawnFor;

	/// <summary>The scroll viewer the canvas is in, whose viewport is the space it has.</summary>
	private ScrollViewer? scroller;

	/// <summary>The drag under way, or <see langword="null"/>.</summary>
	private CanvasDrag? drag;

	/// <summary>Where the pages were pressed with Ctrl or Shift, which adds what's there to what's chosen when it's let
	/// go, unless it's dragged first.</summary>
	private (Point At, bool Shift)? adding;

	/// <summary>Where a double-click's second press was, which opens what's there when it's let go undragged: a text to
	/// type in, a picture to choose or a barcode's data.</summary>
	private (int Page, double X, double Y)? opening;

	/// <summary>The pointer the drag has captured, to let it go when Esc cancels the drag.</summary>
	private IPointer? dragPointer;

	/// <summary>Scrolls the pages while a drag is near the edge of the space they're shown in.</summary>
	private DispatcherTimer? scrollTimer;

	/// <summary>Where the pointer is in the scroll viewer during a drag, and the keys held.</summary>
	private (Point At, KeyModifiers Keys) dragPointerAt;

	/// <summary>
	/// Initialises static members of the <see cref="PageCanvas"/> class.
	/// </summary>
	static PageCanvas()
	{
		Control.AffectsMeasure<PageCanvas>(PageCanvas.ViewModelProperty);
		Control.AffectsRender<PageCanvas>(PageCanvas.ViewModelProperty);
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="PageCanvas"/> class.
	/// </summary>
	public PageCanvas()
	{
		this.ClipToBounds = true;
		this.Focusable = true;

		// A PNG or a JPEG dropped from the system's file manager becomes an image there (ADR 0081, D7 as amended on
		// 2026-12-20)
		DragDrop.SetAllowDrop(this, true);

		this.AddHandler(DragDrop.DragOverEvent, this.OnFileDragOver);
		this.AddHandler(DragDrop.DragLeaveEvent, this.OnFileDragLeave);
		this.AddHandler(DragDrop.DropEvent, this.OnFileDrop);
	}

	/// <summary>
	/// Gets the first PNG or JPEG among files being dragged.
	/// </summary>
	/// <param name="e">The drag.</param>
	/// <returns>The file, or <see langword="null"/>.</returns>
	private static IStorageFile? ImageIn(DragEventArgs e)
	{
		return e.DataTransfer.TryGetFiles()?.OfType<IStorageFile>().FirstOrDefault(file => ImageFiles.IsImage(file.Name));
	}

	/// <summary>
	/// Shows where a picture dragged over the pages would go, or why it can't go there.
	/// </summary>
	/// <param name="sender">The canvas.</param>
	/// <param name="e">The drag.</param>
	private void OnFileDragOver(object? sender, DragEventArgs e)
	{
		if (this.ViewModel is not CanvasViewModel canvas || PageCanvas.ImageIn(e) is null)
		{
			e.DragEffects = DragDropEffects.None;

			return;
		}

		CanvasDropTarget? target = this.NewDropAt(canvas, NewElementKind.Image, e.GetPosition(this));

		canvas.PendingFromKeyboard = false;
		canvas.Pending = target;

		e.DragEffects = target is null ? DragDropEffects.None : DragDropEffects.Copy;
		e.Handled = true;
	}

	/// <summary>
	/// Clears where a picture dragged off the pages would have gone.
	/// </summary>
	/// <param name="sender">The canvas.</param>
	/// <param name="e">The drag.</param>
	private void OnFileDragLeave(object? sender, DragEventArgs e)
	{
		if (this.ViewModel is CanvasViewModel canvas && !canvas.PendingFromKeyboard)
		{
			canvas.Pending = null;
			canvas.Status = null;
		}
	}

	/// <summary>
	/// Puts a picture dropped on the pages there, as a new image with the picture embedded.
	/// </summary>
	/// <param name="sender">The canvas.</param>
	/// <param name="e">The drop.</param>
	private void OnFileDrop(object? sender, DragEventArgs e)
	{
		if (this.ViewModel is not CanvasViewModel canvas || PageCanvas.ImageIn(e) is not IStorageFile file)
		{
			return;
		}

		e.Handled = true;
		CanvasDropTarget? target = this.NewDropAt(canvas, NewElementKind.Image, e.GetPosition(this));
		canvas.Pending = null;

		if (target is not null)
		{
			_ = PageCanvas.PlaceDroppedAsync(canvas, () => ImageFiles.ReadAsync(file), target, snap: !e.KeyModifiers.HasFlag(KeyModifiers.Alt));
		}
	}

	/// <summary>
	/// Reads a picture dropped on the pages and puts it where it was dropped, or says why it can't be used.
	/// </summary>
	/// <param name="canvas">The canvas.</param>
	/// <param name="read">Reads the file's bytes, or <see langword="null"/> when it holds too many.</param>
	/// <param name="target">Where it goes.</param>
	/// <param name="snap">Whether a placed item snaps.</param>
	/// <returns>A task for it.</returns>
	internal static async Task PlaceDroppedAsync(CanvasViewModel canvas, Func<Task<byte[]?>> read, CanvasDropTarget target, bool snap)
	{
		ArgumentNullException.ThrowIfNull(canvas);
		ArgumentNullException.ThrowIfNull(read);
		ArgumentNullException.ThrowIfNull(target);

		try
		{
			byte[]? bytes = await read().ConfigureAwait(true);
			string? why = null;
			DocumentImage? picture = bytes is null ? null : DocumentDesignerViewModel.Picture(bytes, out why);

			if (picture is null)
			{
				canvas.Status = why ?? DesignerStrings.ImageTooLarge;

				return;
			}

			canvas.PlaceNew(NewElementKind.Image, target, snap, picture);
		}
		catch (IOException exception)
		{
			canvas.Status = DesignerStrings.FormatImageUnreadable(exception.Message);
		}
		catch (UnauthorizedAccessException exception)
		{
			canvas.Status = DesignerStrings.FormatImageUnreadable(exception.Message);
		}
	}

	/// <summary>Gets or sets the canvas's view model.</summary>
	public CanvasViewModel? ViewModel
	{
		get
		{
			return this.GetValue(PageCanvas.ViewModelProperty);
		}

		set
		{
			this.SetValue(PageCanvas.ViewModelProperty, value);
		}
	}

	/// <summary>
	/// Finds where each page is drawn, one under another, centred in the space.
	/// </summary>
	/// <param name="pages">The pages.</param>
	/// <param name="zoom">The zoom.</param>
	/// <param name="width">The space's width, in device-independent pixels.</param>
	/// <returns>Each page's place.</returns>
	internal static IReadOnlyList<Rect> PlacePages(IReadOnlyList<CanvasPage> pages, double zoom, double width)
	{
		ArgumentNullException.ThrowIfNull(pages);

		double scale = zoom * CanvasViewModel.PixelsPerPoint;
		double widest = pages.Count == 0 ? 0 : pages.Max(page => page.Width) * scale;
		double across = Math.Max(width, widest + (2 * CanvasViewModel.Gap));
		double top = CanvasViewModel.Gap;
		List<Rect> places = new List<Rect>(pages.Count);

		foreach (CanvasPage page in pages)
		{
			double pageWidth = page.Width * scale;
			double pageHeight = page.Height * scale;
			places.Add(new Rect((across - pageWidth) / 2, top, pageWidth, pageHeight));
			top += pageHeight + CanvasViewModel.Gap;
		}

		return places;
	}

	/// <inheritdoc/>
	public override void Render(DrawingContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		base.Render(context);

		if (this.ViewModel is not CanvasViewModel canvas)
		{
			return;
		}

		IReadOnlyList<CanvasPage> pages = canvas.Pages;
		this.MakeBitmaps(pages);
		IReadOnlyList<Rect> places = PageCanvas.PlacePages(pages, canvas.Zoom, this.Bounds.Width);
		double scale = canvas.Zoom * CanvasViewModel.PixelsPerPoint;

		// A rectangle that chooses anew shows what it would choose in place of what's chosen
		// Nor is anything shown as chosen while a text is typed in, which has a frame of its own
		bool choosing = canvas.View.Typing is not null || (this.drag is { Kind: CanvasDragKind.Choose, Adds: false } rectangle && rectangle.HasMoved(PageCanvas.DragDistance));

		for (int index = 0; index < pages.Count; index++)
		{
			Rect place = places[index];
			context.DrawRectangle(Brushes.White, PageCanvas.PagePen, place);

			if (this.bitmaps[index] is Bitmap bitmap)
			{
				context.DrawImage(bitmap, new Rect(bitmap.Size), place);
			}

			foreach (ElementBox box in pages[index].Boxes)
			{
				if (this.drag?.Inside.Contains(box.Path) == true || (!choosing && canvas.AlsoSelected.Contains(box.Path)))
				{
					context.DrawRectangle(PageCanvas.SelectedBrush, PageCanvas.SelectedPen, PageCanvas.Place(box, place, scale));
				}
				else if (!choosing && canvas.Selected is ElementPath selected && box.Path.Equals(selected))
				{
					// A row, column or cell chosen in a table is outlined itself, the table only lightly
					bool whole = canvas.SelectedPart is null;
					context.DrawRectangle(whole ? PageCanvas.SelectedBrush : null, whole ? PageCanvas.SelectedPen : PageCanvas.HoveredPen, PageCanvas.Place(box, place, scale));
				}
				else if (canvas.Hovered is ElementPath hovered && box.Path.Equals(hovered))
				{
					context.DrawRectangle(null, PageCanvas.HoveredPen, PageCanvas.Place(box, place, scale));
				}
			}

			PageCanvas.DrawMarks(context, canvas, index, place, scale);

			if (choosing)
			{
				continue;
			}

			foreach (ElementBox part in canvas.SelectedPartOn(index))
			{
				context.DrawRectangle(PageCanvas.SelectedBrush, PageCanvas.SelectedPen, PageCanvas.Place(part, place, scale));
			}

			PageCanvas.DrawHandles(context, canvas, index, place, scale);
		}

		if (this.drag is { } dragging && dragging.Target?.Landing is null && dragging.Ghost(this.Bounds) is Rect ghost)
		{
			context.DrawRectangle(dragging.Kind == CanvasDragKind.Choose ? PageCanvas.SelectedBrush : null, PageCanvas.GhostPen, ghost);

			foreach (Rect other in dragging.OtherGhosts())
			{
				context.DrawRectangle(null, PageCanvas.GhostPen, other);
			}

			foreach ((Point from, Point to) in dragging.Guides())
			{
				PageCanvas.DrawGuide(context, from, to);
			}

			// A size being dragged says what it is beside the pointer, as the status line does
			if (dragging.Size() is not null && canvas.Status is string size)
			{
				FormattedText text = new FormattedText(size, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Typeface.Default, 11, PageCanvas.MarkText);
				Rect badge = new Rect(dragging.Now.X + 14, dragging.Now.Y + 14, text.Width + 8, text.Height + 4);

				context.DrawRectangle(PageCanvas.MarkBrush, null, badge, 3, 3);
				context.DrawText(text, new Point(badge.X + 4, badge.Y + 2));
			}
		}

		if (this.drag is { Kind: CanvasDragKind.Reorder, Target: CanvasDropTarget target } && target.Page < places.Count)
		{
			PageCanvas.DrawDrop(context, target, places[target.Page], scale);
		}
		else if (this.drag is null && canvas.Pending is CanvasDropTarget pending && pending.Page < places.Count)
		{
			PageCanvas.DrawDrop(context, pending, places[pending.Page], scale);
		}
	}

	/// <inheritdoc/>
	protected override Size MeasureOverride(Size availableSize)
	{
		if (this.ViewModel is not CanvasViewModel canvas || canvas.Pages.Count == 0)
		{
			return default;
		}

		double width = double.IsFinite(availableSize.Width) ? availableSize.Width : 0;
		IReadOnlyList<Rect> places = PageCanvas.PlacePages(canvas.Pages, canvas.Zoom, width);
		double widest = places.Max(place => place.Width) + (2 * CanvasViewModel.Gap);

		return new Size(widest, places[^1].Bottom + CanvasViewModel.Gap);
	}

	/// <inheritdoc/>
	protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
	{
		ArgumentNullException.ThrowIfNull(change);

		base.OnPropertyChanged(change);

		if (change.Property == PageCanvas.ViewModelProperty)
		{
			if (change.OldValue is CanvasViewModel old)
			{
				old.PropertyChanged -= this.OnCanvasChanged;
			}

			if (change.NewValue is CanvasViewModel canvas)
			{
				canvas.PropertyChanged += this.OnCanvasChanged;
				this.TellViewport();
			}
		}
	}

	/// <inheritdoc/>
	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);

		this.scroller = this.FindAncestorOfType<ScrollViewer>();

		if (this.scroller is not null)
		{
			this.scroller.PropertyChanged += this.OnScrollerChanged;
		}

		this.TellViewport();
	}

	/// <inheritdoc/>
	protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnDetachedFromVisualTree(e);

		if (this.scroller is not null)
		{
			this.scroller.PropertyChanged -= this.OnScrollerChanged;
			this.scroller = null;
		}

		// Made again from the pages if the control comes back
		this.DisposeBitmaps();
	}

	/// <inheritdoc/>
	protected override void OnPointerPressed(PointerPressedEventArgs e)
	{
		ArgumentNullException.ThrowIfNull(e);

		base.OnPointerPressed(e);

		// Whatever an earlier press was to open, had it been let go, isn't opened by this one
		this.opening = null;

		if (this.ViewModel is not CanvasViewModel canvas)
		{
			return;
		}

		// A right-click chooses what's under the pointer, for the menu the designer opens when it's let go
		if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed)
		{
			this.Focus();
			canvas.PutDown();

			// On one of several chosen, the menu is for them all
			if (this.Locate(e.GetPosition(this)) is (int at, double atX, double atY) && (canvas.AlsoSelected.Count == 0 || this.ChosenAt(canvas, e.GetPosition(this)) is null))
			{
				canvas.ChooseAt(at, atX, atY);
			}

			return;
		}

		if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
		{
			return;
		}

		this.Focus();
		Point point = e.GetPosition(this);

		// A tile picked up in the toolbox is put down where the click is, if it can go there (WCAG 2.5.7)
		if (canvas.Held is NewElementSource held)
		{
			if (this.HeldDrop(canvas, held, point) is CanvasDropTarget place)
			{
				canvas.PlaceNew(held, place, snap: !e.KeyModifiers.HasFlag(KeyModifiers.Alt));
			}

			e.Handled = true;

			return;
		}

		// A handle of what's chosen first, then the chosen element itself when it flows, which a click still chooses
		// the innermost element in; otherwise the element under the pointer is chosen, and can be dragged straight away
		CanvasDrag? started = this.HandleAt(canvas, point);

		// A double-click on a size handle takes that size away again; with none to take, it's one on what's there, as on
		// the first letter of a text
		if (e.ClickCount >= 2 && started is { Kind: CanvasDragKind.Corner or CanvasDragKind.Right or CanvasDragKind.Bottom }
			&& canvas.UnsizeSelected(width: started.Kind != CanvasDragKind.Bottom, height: started.Kind != CanvasDragKind.Right))
		{
			e.Handled = true;

			return;
		}

		// A double-click opens what's under the pointer once it's let go, as pressed again and dragged it's a drag
		this.opening = e.ClickCount == 2 && e.KeyModifiers == KeyModifiers.None && started?.Kind != CanvasDragKind.Column ? this.Locate(point) : null;

		// Ctrl or Shift adds what's here to what's chosen, once it's let go; dragged first, Ctrl copies what's here and
		// Shift draws a rectangle, so a copy is never of more than was pressed on
		if (started is null or { Kind: CanvasDragKind.Move } && (DocumentDesigner.IsCopying(e.KeyModifiers) || e.KeyModifiers.HasFlag(KeyModifiers.Shift)))
		{
			this.adding = (point, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
			this.dragPointer = e.Pointer;
			e.Pointer.Capture(this);
			e.Handled = true;

			return;
		}

		this.StartDrag(started ?? this.PressedOn(canvas, point, adds: false), e.Pointer);

		e.Handled = true;
	}

	/// <inheritdoc/>
	protected override void OnPointerMoved(PointerEventArgs e)
	{
		ArgumentNullException.ThrowIfNull(e);

		base.OnPointerMoved(e);

		if (this.ViewModel is not CanvasViewModel canvas)
		{
			return;
		}

		Point point = e.GetPosition(this);

		if (this.adding is (Point pressed, bool shift))
		{
			if (Math.Abs(point.X - pressed.X) < PageCanvas.DragDistance && Math.Abs(point.Y - pressed.Y) < PageCanvas.DragDistance)
			{
				return;
			}

			this.adding = null;
			this.StartDrag(shift ? PageCanvas.RectangleFrom(pressed, adds: true) : this.HandleAt(canvas, pressed, moveOnly: true) ?? this.PressedOn(canvas, pressed, adds: true), e.Pointer);
		}

		if (this.drag is CanvasDrag dragging)
		{
			dragging.Now = point;

			if (dragging.Kind == CanvasDragKind.Choose)
			{
				this.FindInside(canvas, dragging);
				this.ScrollNearEdge(e);
				this.Cursor = dragging.HasMoved(PageCanvas.DragDistance) ? dragging.Cursor : Cursor.Default;
			}
			else if (dragging.Moves)
			{
				this.FindDrop(canvas, dragging, e.KeyModifiers);
				this.ScrollNearEdge(e);
				this.Cursor = dragging.HasMoved(PageCanvas.DragDistance) ? dragging.Cursor : Cursor.Default;
			}
			else if (dragging.HasMoved(PageCanvas.DragDistance))
			{
				bool snap = !e.KeyModifiers.HasFlag(KeyModifiers.Alt);
				dragging.FindPreview(canvas, snap);

				if (dragging.SizeShown() is { } size)
				{
					// The size it would have, on the status line and beside the pointer; one snapped to something may not
					// be whole millimetres
					canvas.Status = canvas.DescribeSize(size.Width, size.Height, snap && dragging.Preview is null);
				}
			}
			else
			{
				dragging.Preview = null;
			}

			this.InvalidateVisual();

			return;
		}

		if (canvas.Held is NewElementSource held)
		{
			this.Cursor = new Cursor(this.HeldDrop(canvas, held, point) is null ? StandardCursorType.No : StandardCursorType.DragCopy);

			return;
		}

		canvas.Hovered = this.Locate(point) is (int page, double x, double y) ? canvas.ElementAt(page, x, y) : null;
		this.Cursor = this.HandleAt(canvas, point)?.Cursor ?? Cursor.Default;
	}

	/// <inheritdoc/>
	protected override void OnPointerReleased(PointerReleasedEventArgs e)
	{
		ArgumentNullException.ThrowIfNull(e);

		base.OnPointerReleased(e);

		if (this.adding is (Point pressed, _))
		{
			this.EndDrag();

			if (this.ViewModel is CanvasViewModel adder && this.Locate(pressed) is (int at, double atX, double atY))
			{
				adder.ToggleAt(at, atX, atY);
			}

			e.Handled = true;

			return;
		}

		if (this.opening is (int over, double overX, double overY) && this.drag?.HasMoved(PageCanvas.DragDistance) != true && this.ViewModel?.OpenAt(over, overX, overY) == true)
		{
			this.EndDrag();
			e.Handled = true;

			return;
		}

		if (this.drag is not CanvasDrag dragging || this.ViewModel is not CanvasViewModel canvas)
		{
			return;
		}

		this.EndDrag();
		dragging.Now = e.GetPosition(this);

		// Alt drops it where it is, off the grid; a click that didn't move isn't a drag, and on the chosen element
		// chooses what's innermost under it, as any click does
		bool snap = !e.KeyModifiers.HasFlag(KeyModifiers.Alt);

		if (dragging.HasMoved(PageCanvas.DragDistance))
		{
			if (dragging.Moves)
			{
				this.FindDrop(canvas, dragging, e.KeyModifiers);
			}
			else if (dragging.Kind == CanvasDragKind.Choose)
			{
				this.FindInside(canvas, dragging);
			}

			canvas.Status = null;

			dragging.Finish(canvas, snap);
		}
		else if (dragging.ChooseOnClick is (int page, double x, double y))
		{
			canvas.ChooseAt(page, x, y);
		}

		e.Handled = true;
	}

	/// <inheritdoc/>
	protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
	{
		base.OnPointerCaptureLost(e);

		this.opening = null;
		this.drag = null;
		this.adding = null;
		this.dragPointer = null;
		this.scrollTimer?.Stop();
		this.Cursor = Cursor.Default;
		this.InvalidateVisual();
	}

	/// <inheritdoc/>
	protected override void OnKeyDown(KeyEventArgs e)
	{
		ArgumentNullException.ThrowIfNull(e);

		base.OnKeyDown(e);

		// Esc stops a drag, leaving everything as it was
		if (e.Key == Key.Escape && (this.drag is not null || this.adding is not null))
		{
			this.EndDrag();

			if (this.ViewModel is CanvasViewModel stopped)
			{
				stopped.Status = null;
			}

			e.Handled = true;

			return;
		}

		if (e.Handled || this.ViewModel is not CanvasViewModel canvas)
		{
			return;
		}

		if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && canvas.OpenSelected())
		{
			e.Handled = true;

			return;
		}

		bool control = e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta);

		// Ctrl+Shift with the arrow keys sizes the chosen element by a millimetre, or a tenth with Alt as well; Right
		// and Down make it larger (ADR 0081, D12)
		if (control && e.KeyModifiers.HasFlag(KeyModifiers.Shift))
		{
			double by = e.KeyModifiers.HasFlag(KeyModifiers.Alt) ? 0.1 : 1;

			(double wider, double taller) = e.Key switch
			{
				Key.Left  => (-by, 0.0),
				Key.Right => (by, 0.0),
				Key.Up    => (0.0, -by),
				Key.Down  => (0.0, by),
				_         => (0.0, 0.0),
			};

			if ((wider != 0 || taller != 0) && canvas.StepSizeSelected(wider, taller))
			{
				e.Handled = true;
			}

			return;
		}

		if (e.KeyModifiers.HasFlag(KeyModifiers.Alt) || control)
		{
			return;
		}

		// The arrow keys move a placed item half a millimetre, or a tenth with Shift (ADR 0081, D12)
		double step = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? 0.1 : 0.5;

		(double across, double down) = e.Key switch
		{
			Key.Left  => (-step, 0.0),
			Key.Right => (step, 0.0),
			Key.Up    => (0.0, -step),
			Key.Down  => (0.0, step),
			_         => (0.0, 0.0),
		};

		if ((across != 0 || down != 0) && canvas.NudgeSelected(across, down))
		{
			e.Handled = true;
		}
	}

	/// <inheritdoc/>
	protected override void OnPointerExited(PointerEventArgs e)
	{
		base.OnPointerExited(e);

		if (this.ViewModel is { Held: not null, PendingFromKeyboard: false } held)
		{
			held.Pending = null;
		}

		this.ViewModel?.Hovered = null;
	}

	/// <inheritdoc/>
	protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
	{
		ArgumentNullException.ThrowIfNull(e);

		// Ctrl with the wheel zooms; the wheel alone scrolls, which the scroll viewer does
		if (this.ViewModel is CanvasViewModel canvas && e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Delta.Y != 0)
		{
			if (e.Delta.Y > 0)
			{
				canvas.ZoomInCommand.Execute(null);
			}
			else
			{
				canvas.ZoomOutCommand.Execute(null);
			}

			e.Handled = true;

			return;
		}

		base.OnPointerWheelChanged(e);
	}

	/// <summary>
	/// Marks, in the design view, each element that repeats or shows only when a condition holds, at its top right
	/// corner, as the design view shows it once and whatever the data (ADR 0081, D10).
	/// </summary>
	/// <param name="context">The drawing context.</param>
	/// <param name="canvas">The canvas.</param>
	/// <param name="pageIndex">The page.</param>
	/// <param name="page">Where the page is drawn.</param>
	/// <param name="scale">Device-independent pixels in a point.</param>
	private static void DrawMarks(DrawingContext context, CanvasViewModel canvas, int pageIndex, Rect page, double scale)
	{
		if (canvas.View.Filled)
		{
			return;
		}

		foreach (ElementBox box in canvas.Pages[pageIndex].Boxes)
		{
			if (canvas.MarkOf(box.Path) is not string mark)
			{
				continue;
			}

			Rect place = PageCanvas.Place(box, page, scale);
			FormattedText text = new FormattedText(mark, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Typeface.Default, 10, PageCanvas.MarkText);
			Rect badge = new Rect(place.Right - text.Width - 6, place.Top, text.Width + 6, text.Height + 2);
			context.DrawRectangle(PageCanvas.MarkBrush, null, badge, 3, 3);
			context.DrawText(text, new Point(badge.X + 3, badge.Y + 1));
		}
	}

	/// <summary>
	/// Draws the chosen element's handles on a page: a square at a placed item's or a size's corner and edges, and a
	/// line on each edge between a table's columns.
	/// </summary>
	/// <param name="context">The drawing context.</param>
	/// <param name="canvas">The canvas.</param>
	/// <param name="pageIndex">The page.</param>
	/// <param name="page">Where the page is drawn.</param>
	/// <param name="scale">Device-independent pixels in a point.</param>
	private static void DrawHandles(DrawingContext context, CanvasViewModel canvas, int pageIndex, Rect page, double scale)
	{
		CanvasHandles handles = canvas.SelectedHandles();

		if (handles == CanvasHandles.None)
		{
			return;
		}

		foreach (ElementBox box in canvas.Pages[pageIndex].Boxes.Where(box => box.Path.Equals(canvas.Selected)))
		{
			Rect place = PageCanvas.Place(box, page, scale);

			foreach (Point at in PageCanvas.Grips(place, handles))
			{
				context.DrawRectangle(PageCanvas.HandleBrush, PageCanvas.SelectedPen, new Rect(at.X - PageCanvas.Grip, at.Y - PageCanvas.Grip, 2 * PageCanvas.Grip, 2 * PageCanvas.Grip));
			}

			if (handles.HasFlag(CanvasHandles.Columns) && canvas.SelectedColumns(pageIndex) is { } columns)
			{
				foreach ((double left, double width) in columns.Take(columns.Count - 1))
				{
					double x = page.X + ((left + width) * scale);
					context.DrawLine(PageCanvas.SelectedPen, new Point(x, place.Top), new Point(x, place.Bottom));
				}
			}
		}
	}

	/// <summary>
	/// Finds the chosen element's handle under a point, and starts the drag it would make.
	/// </summary>
	/// <param name="canvas">The canvas.</param>
	/// <param name="point">The point, on the canvas.</param>
	/// <param name="moveOnly">Whether only moving the whole item counts, as just after choosing it.</param>
	/// <returns>The drag, or <see langword="null"/> where there's no handle.</returns>
	private CanvasDrag? HandleAt(CanvasViewModel canvas, Point point, bool moveOnly = false)
	{
		CanvasHandles handles = canvas.SelectedHandles();

		if (handles == CanvasHandles.None)
		{
			return null;
		}

		IReadOnlyList<Rect> pages = PageCanvas.PlacePages(canvas.Pages, canvas.Zoom, this.Bounds.Width);
		double scale = canvas.Zoom * CanvasViewModel.PixelsPerPoint;

		for (int index = 0; index < pages.Count; index++)
		{
			foreach (ElementBox box in canvas.Pages[index].Boxes.Where(box => box.Path.Equals(canvas.Selected)))
			{
				Rect place = PageCanvas.Place(box, pages[index], scale);

				// Over something inside the chosen element, a handle reaches only outwards, so a click there still
				// chooses what's inside, as text at the top of a row taller than it
				bool overInside = canvas.Pages[index].Boxes.Any(inner => PageCanvas.IsInside(inner.Path, box.Path) && PageCanvas.Place(inner, pages[index], scale).Contains(point));

				if (!moveOnly && PageCanvas.SizeHandleAt(canvas, handles, place, point, scale, overInside) is CanvasDrag sizing)
				{
					return sizing;
				}

				if (!moveOnly && handles.HasFlag(CanvasHandles.Columns) && canvas.SelectedColumns(index) is { } columns && point.Y >= place.Top && point.Y <= place.Bottom)
				{
					for (int edge = 0; edge < columns.Count - 1; edge++)
					{
						double x = pages[index].X + ((columns[edge].Left + columns[edge].Width) * scale);

						if (Math.Abs(point.X - x) <= PageCanvas.Grip)
						{
							List<double> widths = columns.Select(column => column.Width).ToList();
							(double Left, double Right) range = canvas.SelectedEdgeRange(widths, edge) ?? (double.NegativeInfinity, double.PositiveInfinity);

							return new CanvasDrag(CanvasDragKind.Column, point, place, scale)
							{
								Edge      = edge,
								EdgeX     = x,
								Widths    = widths,
								EdgeRange = PageCanvas.Scaled(range, scale),
							};
						}
					}
				}

			}
		}

		return handles.HasFlag(CanvasHandles.Move) && this.ChosenAt(canvas, point) is Rect chosen
			? new CanvasDrag(CanvasDragKind.Move, point, chosen, scale)
			{
				Others        = this.OtherBoxes(canvas, chosen),
				From          = this.Locate(point) ?? default,
				ChooseOnClick = canvas.AlsoSelected.Count > 0 ? this.Locate(point) : null
			}
			: null;
	}

	/// <summary>
	/// Starts dragging the chosen element to another place in the tree, when it flows and the point is on it (ADR 0081,
	/// D7 as amended on 2026-12-18).
	/// </summary>
	/// <param name="canvas">The canvas.</param>
	/// <param name="point">The point, on the canvas.</param>
	/// <param name="chooseOnClick">Where on its page the point is, for a click with no drag to choose the innermost
	/// element there; <see langword="null"/> when the element under it was just chosen.</param>
	/// <returns>The drag, or <see langword="null"/>.</returns>
	private CanvasDrag? ReorderAt(CanvasViewModel canvas, Point point, (int Page, double X, double Y)? chooseOnClick)
	{
		return canvas.SelectedHandles().HasFlag(CanvasHandles.Reorder) && this.ChosenAt(canvas, point) is Rect chosen
			? new CanvasDrag(CanvasDragKind.Reorder, point, chosen, canvas.Zoom * CanvasViewModel.PixelsPerPoint)
			{
				ChooseOnClick = chooseOnClick,
				From          = this.Locate(point) ?? default,
				Others        = this.OtherBoxes(canvas, chosen)
			}
			: null;
	}

	/// <summary>
	/// Starts a drag, taking the pointer.
	/// </summary>
	/// <param name="started">The drag, or <see langword="null"/> when there's nothing to drag.</param>
	/// <param name="pointer">The pointer.</param>
	private void StartDrag(CanvasDrag? started, IPointer pointer)
	{
		if (started is not null)
		{
			this.drag = started;
			this.dragPointer = pointer;
			pointer.Capture(this);
		}
	}

	/// <summary>
	/// Finds what a press on no handle starts: dragging what's chosen, when it's on that; a rectangle, on a page's blank
	/// space or beside the pages; or else choosing the element there and dragging it straight away.
	/// </summary>
	/// <param name="canvas">The view model.</param>
	/// <param name="point">Where the press is, in pixels.</param>
	/// <param name="adds">Whether a rectangle adds to what's chosen, which a press on blank space then leaves.</param>
	/// <returns>The drag, or <see langword="null"/> for none.</returns>
	private CanvasDrag? PressedOn(CanvasViewModel canvas, Point point, bool adds)
	{
		if (this.Locate(point) is not (int page, double x, double y))
		{
			return PageCanvas.RectangleFrom(point, adds);
		}

		if (this.ReorderAt(canvas, point, (page, x, y)) is CanvasDrag reorder)
		{
			return reorder;
		}

		if (canvas.IsBlank(page, x, y))
		{
			// The blank space itself is chosen by a click, so what's chosen stays while a rectangle is drawn
			return PageCanvas.RectangleFrom(point, adds, adds ? null : (page, x, y));
		}

		canvas.ChooseAt(page, x, y);

		return this.HandleAt(canvas, point, moveOnly: true) ?? this.ReorderAt(canvas, point, null);
	}

	/// <summary>
	/// Starts a rectangle round elements to choose.
	/// </summary>
	/// <param name="point">Its first corner, in pixels.</param>
	/// <param name="adds">Whether they're added to those chosen.</param>
	/// <param name="chooseOnClick">Where on its page it starts, for a click there or a rectangle round nothing to choose.</param>
	/// <returns>The drag.</returns>
	private static CanvasDrag RectangleFrom(Point point, bool adds, (int Page, double X, double Y)? chooseOnClick = null)
	{
		return new CanvasDrag(CanvasDragKind.Choose, point, new Rect(point, default(Size)), 1) { Adds = adds, ChooseOnClick = chooseOnClick };
	}

	/// <summary>
	/// Finds the elements a rectangle is round, outlined while it's drawn, so it's seen what letting go will choose.
	/// </summary>
	/// <param name="canvas">The view model.</param>
	/// <param name="dragging">The rectangle.</param>
	private void FindInside(CanvasViewModel canvas, CanvasDrag dragging)
	{
		IReadOnlyList<Rect> pages = PageCanvas.PlacePages(canvas.Pages, canvas.Zoom, this.Bounds.Width);
		double scale = canvas.Zoom * CanvasViewModel.PixelsPerPoint;
		Rect area = dragging.Area;

		dragging.Inside = canvas.ElementsIn(Enumerable.Range(0, pages.Count)
			.Where(index => pages[index].Intersects(area))
			.Select(index => (index, (area.X - pages[index].X) / scale, (area.Y - pages[index].Y) / scale, (area.Right - pages[index].X) / scale, (area.Bottom - pages[index].Y) / scale)));
	}

	/// <summary>
	/// Finds the box of the chosen element under a point.
	/// </summary>
	/// <param name="canvas">The view model.</param>
	/// <param name="point">The point, in pixels.</param>
	/// <returns>Its box, or <see langword="null"/> when none is there.</returns>
	private Rect? ChosenAt(CanvasViewModel canvas, Point point)
	{
		return this.ChosenBoxes(canvas).Where(box => box.Contains(point)).Select(box => (Rect?)box).FirstOrDefault();
	}

	/// <summary>
	/// Gets the boxes of the other elements chosen, when several are, to show dragged with the one under the pointer.
	/// </summary>
	/// <param name="canvas">The view model.</param>
	/// <param name="dragged">The box of the one under the pointer.</param>
	/// <returns>The boxes.</returns>
	private List<Rect> OtherBoxes(CanvasViewModel canvas, Rect dragged)
	{
		return canvas.AlsoSelected.Count == 0 ? [] : this.ChosenBoxes(canvas).Where(box => box != dragged).ToList();
	}

	/// <summary>
	/// Gets the boxes of every chosen element, on every page.
	/// </summary>
	/// <param name="canvas">The view model.</param>
	/// <returns>The boxes, in pixels.</returns>
	private IEnumerable<Rect> ChosenBoxes(CanvasViewModel canvas)
	{
		HashSet<ElementPath> chosen = canvas.AllSelected().ToHashSet();
		IReadOnlyList<Rect> pages = PageCanvas.PlacePages(canvas.Pages, canvas.Zoom, this.Bounds.Width);
		double scale = canvas.Zoom * CanvasViewModel.PixelsPerPoint;

		for (int index = 0; index < pages.Count; index++)
		{
			foreach (ElementBox box in canvas.Pages[index].Boxes.Where(box => chosen.Contains(box.Path)))
			{
				yield return PageCanvas.Place(box, pages[index], scale);
			}
		}
	}


	/// <summary>
	/// Finds where a dragged element would go if let go now, once the pointer has moved far enough. A placed item moves
	/// freely in its panel until the pointer leaves it; copied, it always goes where it's let go.
	/// </summary>
	/// <param name="canvas">The canvas.</param>
	/// <param name="dragging">The drag.</param>
	/// <param name="keys">The keys held: Ctrl, or Cmd on macOS, copies, and Alt turns snapping off.</param>
	private void FindDrop(CanvasViewModel canvas, CanvasDrag dragging, KeyModifiers keys)
	{
		dragging.Copying = DocumentDesigner.IsCopying(keys);
		double scale = canvas.Zoom * CanvasViewModel.PixelsPerPoint;

		bool snap = !keys.HasFlag(KeyModifiers.Alt);
		bool moved = dragging.HasMoved(PageCanvas.DragDistance);
		(int Page, double X, double Y)? at = moved ? this.Locate(dragging.Now) : null;

		if (dragging.IsPlaced && (at is not (int overPage, double overX, double overY) || (!dragging.Copying && canvas.StaysInPanel(overPage, overX, overY))))
		{
			if (dragging.Kind == CanvasDragKind.Reorder)
			{
				// Back in its panel, what was said of the place it was over no longer holds
				canvas.Status = null;
			}

			dragging.Kind = CanvasDragKind.Move;
			dragging.Target = null;
			dragging.FindPreview(canvas, snap && moved);

			return;
		}

		dragging.Kind = CanvasDragKind.Reorder;
		dragging.Preview = null;

		if (at is not (int page, double x, double y))
		{
			dragging.Target = null;

			return;
		}

		(dragging.Target, string? why) = canvas.DropAt(page, x, y, dragging.Copying, PageCanvas.DropEdge / scale, dragging.From, snap);
		canvas.Status = dragging.Target is CanvasDropTarget target ? canvas.Describe(target) : why;
	}

	/// <summary>
	/// Finds where a tile picked up in the toolbox would go if put down at a point, drawing it there and saying where,
	/// or why it can't go there.
	/// </summary>
	/// <param name="canvas">The canvas.</param>
	/// <param name="source">What it's made from: a kind of element, or a saved block.</param>
	/// <param name="point">The point, on the canvas.</param>
	/// <returns>Where it would go, or <see langword="null"/>.</returns>
	private CanvasDropTarget? HeldDrop(CanvasViewModel canvas, NewElementSource source, Point point)
	{
		CanvasDropTarget? target = this.NewDropAt(canvas, source, point);
		canvas.PendingFromKeyboard = false;
		canvas.Pending = target;

		return target;
	}

	/// <summary>
	/// Finds where a new element would go if dropped at a point, saying where on the status line, or why it can't go
	/// there. A tile dragged from the toolbox, or picked up, uses it.
	/// </summary>
	/// <param name="canvas">The canvas.</param>
	/// <param name="source">What it's made from: a kind of element, or a saved block.</param>
	/// <param name="point">The point, on the canvas.</param>
	/// <returns>Where it would go, or <see langword="null"/>.</returns>
	internal CanvasDropTarget? NewDropAt(CanvasViewModel canvas, NewElementSource source, Point point)
	{
		ArgumentNullException.ThrowIfNull(canvas);

		if (this.Locate(point) is not (int page, double x, double y))
		{
			return null;
		}

		double scale = canvas.Zoom * CanvasViewModel.PixelsPerPoint;
		(CanvasDropTarget? target, string? why) = canvas.NewDropAt(source, page, x, y, PageCanvas.DropEdge / scale);
		canvas.Status = target is not null ? canvas.Describe(target) : why ?? canvas.Status;

		return target;
	}

	/// <summary>
	/// Scrolls the pages a step when a point on them is near the edge of the space they're shown in, as a tile dragged
	/// from the toolbox nears it.
	/// </summary>
	/// <param name="point">The point, on the canvas.</param>
	internal void ScrollNear(Point point)
	{
		if (this.scroller is not ScrollViewer scroller || this.TranslatePoint(point, scroller) is not Point at)
		{
			return;
		}

		scroller.Offset = new Vector
		(
			scroller.Offset.X + PageCanvas.ScrollSpeed(at.X, scroller.Viewport.Width),
			scroller.Offset.Y + PageCanvas.ScrollSpeed(at.Y, scroller.Viewport.Height)
		);
	}

	/// <summary>
	/// Notes where the pointer is in the space the pages are shown in, and scrolls them while it's near its edge.
	/// </summary>
	/// <param name="e">The pointer's move.</param>
	private void ScrollNearEdge(PointerEventArgs e)
	{
		if (this.scroller is not ScrollViewer scroller)
		{
			return;
		}

		this.dragPointerAt = (e.GetPosition(scroller), e.KeyModifiers);
		this.scrollTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(30), DispatcherPriority.Input, this.OnScrollTick);

		if (!this.scrollTimer.IsEnabled)
		{
			this.scrollTimer.Start();
		}
	}

	/// <summary>
	/// Scrolls the pages a little while a drag is near the edge of their space, faster nearer it, and finds where the
	/// element would go under the pointer then.
	/// </summary>
	/// <param name="sender">The timer.</param>
	/// <param name="e">Nothing.</param>
	private void OnScrollTick(object? sender, EventArgs e)
	{
		if (this.drag is not CanvasDrag dragging || this.scroller is not ScrollViewer scroller || this.ViewModel is not CanvasViewModel canvas)
		{
			this.scrollTimer?.Stop();

			return;
		}

		(Point at, KeyModifiers keys) = this.dragPointerAt;
		Vector before = scroller.Offset;

		scroller.Offset = new Vector
		(
			before.X + PageCanvas.ScrollSpeed(at.X, scroller.Viewport.Width),
			before.Y + PageCanvas.ScrollSpeed(at.Y, scroller.Viewport.Height)
		);

		Vector moved = scroller.Offset - before;

		if (moved == default)
		{
			return;
		}

		// The pointer stays where it is in the space, so it's over another part of the pages
		dragging.Now += moved;

		if (dragging.Kind == CanvasDragKind.Choose)
		{
			this.FindInside(canvas, dragging);
		}
		else
		{
			this.FindDrop(canvas, dragging, keys);
		}

		this.InvalidateVisual();
	}

	/// <summary>
	/// Gets how far to scroll along one direction for where the pointer is.
	/// </summary>
	/// <param name="at">The pointer's place, along it, in the space.</param>
	/// <param name="size">The space's size, along it.</param>
	/// <returns>How far, in pixels, back when negative.</returns>
	private static double ScrollSpeed(double at, double size)
	{
		if (at < PageCanvas.ScrollEdge)
		{
			return -PageCanvas.ScrollStep * Math.Min(1, (PageCanvas.ScrollEdge - at) / PageCanvas.ScrollEdge);
		}

		if (at > size - PageCanvas.ScrollEdge)
		{
			return PageCanvas.ScrollStep * Math.Min(1, (at - (size - PageCanvas.ScrollEdge)) / PageCanvas.ScrollEdge);
		}

		return 0;
	}

	/// <summary>
	/// Stops the drag under way without changing anything, and lets the pointer go.
	/// </summary>
	private void EndDrag()
	{
		IPointer? pointer = this.dragPointer;
		this.opening = null;
		this.drag = null;
		this.adding = null;
		this.dragPointer = null;
		this.scrollTimer?.Stop();
		this.Cursor = Cursor.Default;
		pointer?.Capture(null);
		this.InvalidateVisual();
	}

	/// <summary>
	/// Draws a line showing what an item lines up with, a little past what's on it.
	/// </summary>
	/// <param name="context">The drawing context.</param>
	/// <param name="from">Where it starts, on the canvas.</param>
	/// <param name="to">Where it ends.</param>
	private static void DrawGuide(DrawingContext context, Point from, Point to)
	{
		// In the middle of a pixel, so it's sharp
		bool upright = Math.Abs(from.X - to.X) < 0.001;
		Vector past = upright ? new Vector(0, PageCanvas.GuideOverhang) : new Vector(PageCanvas.GuideOverhang, 0);
		Vector sharp = upright ? new Vector(Math.Floor(from.X) + 0.5 - from.X, 0) : new Vector(0, Math.Floor(from.Y) + 0.5 - from.Y);
		context.DrawLine(PageCanvas.GuidePen, from - past + sharp, to + past + sharp);
	}

	/// <summary>
	/// Draws where a dragged element would go: the column or row outlined, and a line between its elements,
	/// with a mark across each end.
	/// </summary>
	/// <param name="context">The drawing context.</param>
	/// <param name="target">Where it would go.</param>
	/// <param name="page">Where the page is drawn.</param>
	/// <param name="scale">Device-independent pixels in a point.</param>
	private static void DrawDrop(DrawingContext context, CanvasDropTarget target, Rect page, double scale)
	{
		Rect container = PageCanvas.Place(target.Container, page, scale);
		context.DrawRectangle(null, PageCanvas.DropContainerPen, container);

		switch (target.Kind)
		{
			case CanvasDropKind.At when target.Landing is CanvasLanding landing:
				foreach ((double x, double y, double width, double height) in landing.Boxes)
				{
					context.DrawRectangle(null, PageCanvas.GhostPen, new Rect(page.X + (x * scale), page.Y + (y * scale), width * scale, height * scale));
				}

				foreach (SnapGuide guide in landing.Guides)
				{
					Point start = guide.IsUpright ? new Point(guide.At, guide.From) : new Point(guide.From, guide.At);
					Point end = guide.IsUpright ? new Point(guide.At, guide.To) : new Point(guide.To, guide.At);
					PageCanvas.DrawGuide(context, page.TopLeft + (new Vector(start.X, start.Y) * scale), page.TopLeft + (new Vector(end.X, end.Y) * scale));
				}

				return;

			case CanvasDropKind.At:
				// A cross where the new item's top left goes, its arms marked at their ends
				Point corner = new Point(page.X + (target.X1 * scale), page.Y + (target.Y1 * scale));
				Vector arm = new Vector(PageCanvas.DropMark * 2, 0);
				Vector leg = new Vector(0, PageCanvas.DropMark * 2);
				context.DrawLine(PageCanvas.DropPen, corner - arm, corner + arm);
				context.DrawLine(PageCanvas.DropPen, corner - leg, corner + leg);
				context.DrawEllipse(null, PageCanvas.DropPen, corner, PageCanvas.DropMark / 2, PageCanvas.DropMark / 2);

				return;

			case CanvasDropKind.InCell:
				// In a cell: the whole of it, in the line's pen, with a mark in each corner
				context.DrawRectangle(null, PageCanvas.DropPen, container.Deflate(1.5));

				return;
		}

		Point from = new Point(page.X + (target.X1 * scale), page.Y + (target.Y1 * scale));
		Point to = new Point(page.X + (target.X2 * scale), page.Y + (target.Y2 * scale));
		context.DrawLine(PageCanvas.DropPen, from, to);
		Vector across = target.IsUpright ? new Vector(PageCanvas.DropMark, 0) : new Vector(0, PageCanvas.DropMark);

		foreach (Point end in new[] { from, to })
		{
			context.DrawLine(PageCanvas.DropPen, end - across, end + across);
		}
	}

	/// <summary>
	/// Gets where the handles of a box are drawn.
	/// </summary>
	/// <param name="place">The box, on the canvas.</param>
	/// <param name="handles">What can be dragged.</param>
	/// <returns>The handles' centres.</returns>
	private static IEnumerable<Point> Grips(Rect place, CanvasHandles handles)
	{
		// A fit-inside image is sized only from its corners, in proportion
		bool edges = !handles.HasFlag(CanvasHandles.Proportional);

		if (edges && handles.HasFlag(CanvasHandles.Width))
		{
			yield return new Point(place.Left, place.Center.Y);
			yield return new Point(place.Right, place.Center.Y);
		}

		if (edges && handles.HasFlag(CanvasHandles.Height))
		{
			yield return new Point(place.Center.X, place.Top);
			yield return new Point(place.Center.X, place.Bottom);
		}

		if (handles.HasFlag(CanvasHandles.Width | CanvasHandles.Height))
		{
			yield return place.TopLeft;
			yield return place.TopRight;
			yield return place.BottomLeft;
			yield return place.BottomRight;
		}
	}

	/// <summary>
	/// Gets whether one element is inside another, at any depth.
	/// </summary>
	/// <param name="inner">The one maybe inside.</param>
	/// <param name="outer">The other.</param>
	/// <returns>Whether it is.</returns>
	private static bool IsInside(ElementPath inner, ElementPath outer)
	{
		return inner.Part == outer.Part
			&& inner.Indexes.Length > outer.Indexes.Length
			&& inner.Indexes.Take(outer.Indexes.Length).SequenceEqual(outer.Indexes);
	}

	/// <summary>
	/// Finds the size handle under the pointer, on any of the chosen element's corners or edges (ADR 0081, D7 as
	/// amended on 2026-12-20). A handle reaches its whole grip outside the box, but only a quarter of the way into a
	/// small one, so the middle of a line of text still drags it rather than sizes it.
	/// </summary>
	/// <param name="canvas">The canvas.</param>
	/// <param name="handles">The chosen element's handles.</param>
	/// <param name="place">Where its box is drawn.</param>
	/// <param name="point">The pointer.</param>
	/// <param name="scale">Device-independent pixels in a point.</param>
	/// <param name="outwardsOnly">Whether a handle reaches only outwards from its edge, the pointer being over
	/// something inside the element.</param>
	/// <returns>The drag it starts, or <see langword="null"/> when there's no size handle there.</returns>
	private static CanvasDrag? SizeHandleAt(CanvasViewModel canvas, CanvasHandles handles, Rect place, Point point, double scale, bool outwardsOnly)
	{
		double inX = outwardsOnly ? 0 : Math.Min(PageCanvas.Grip, place.Width / 4);
		double inY = outwardsOnly ? 0 : Math.Min(PageCanvas.Grip, place.Height / 4);
		bool nearLeft = point.X >= place.Left - PageCanvas.Grip && point.X <= place.Left + inX;
		bool nearRight = point.X <= place.Right + PageCanvas.Grip && point.X >= place.Right - inX;
		bool nearTop = point.Y >= place.Top - PageCanvas.Grip && point.Y <= place.Top + inY;
		bool nearBottom = point.Y <= place.Bottom + PageCanvas.Grip && point.Y >= place.Bottom - inY;
		bool across = point.X >= place.Left && point.X <= place.Right;
		bool down = point.Y >= place.Top && point.Y <= place.Bottom;
		bool edges = !handles.HasFlag(CanvasHandles.Proportional);
		(double Least, double Most) widths = PageCanvas.Scaled(canvas.SelectedWidthRange(), scale);

		CanvasDrag drag(CanvasDragKind kind, bool fromLeft, bool fromTop)
		{
			(double anchorX, double anchorY) = canvas.SelectedAnchor(fromLeft, fromTop);

			return new CanvasDrag(kind, point, place, scale)
			{
				FromLeft    = fromLeft,
				FromTop     = fromTop,
				AnchorX     = anchorX,
				AnchorY     = anchorY,
				WidthRange  = widths,
				Proportions = kind == CanvasDragKind.Corner ? canvas.SelectedProportions() : null,
			};
		}

		if (handles.HasFlag(CanvasHandles.Width | CanvasHandles.Height) && (nearLeft || nearRight) && (nearTop || nearBottom))
		{
			return drag(CanvasDragKind.Corner, fromLeft: nearLeft && !nearRight, fromTop: nearTop && !nearBottom);
		}

		if (edges && handles.HasFlag(CanvasHandles.Width) && (nearLeft || nearRight) && down)
		{
			return drag(CanvasDragKind.Right, fromLeft: nearLeft && !nearRight, fromTop: false);
		}

		if (edges && handles.HasFlag(CanvasHandles.Height) && (nearTop || nearBottom) && across)
		{
			return drag(CanvasDragKind.Bottom, fromLeft: false, fromTop: nearTop && !nearBottom);
		}

		return null;
	}

	/// <summary>
	/// Finds where a box is drawn on its page.
	/// </summary>
	/// <param name="box">The box, in points.</param>
	/// <param name="page">Where the page is drawn.</param>
	/// <param name="scale">Device-independent pixels in a point.</param>
	/// <returns>The box's place, at least a pixel across, so an empty element still shows.</returns>
	private static Rect Place(ElementBox box, Rect page, double scale)
	{
		return new Rect(page.X + (box.X * scale), page.Y + (box.Y * scale), Math.Max(1, box.Width * scale), Math.Max(1, box.Height * scale));
	}

	/// <summary>
	/// Gets where the chosen element is drawn, on its first page, for the menu opened from the keyboard.
	/// </summary>
	/// <returns>Its place on the canvas, or <see langword="null"/> when nothing chosen is drawn.</returns>
	internal Rect? SelectedPlace()
	{
		if (this.ViewModel is not CanvasViewModel canvas || canvas.Selected is null)
		{
			return null;
		}

		IReadOnlyList<Rect> pages = PageCanvas.PlacePages(canvas.Pages, canvas.Zoom, this.Bounds.Width);
		double scale = canvas.Zoom * CanvasViewModel.PixelsPerPoint;

		for (int index = 0; index < pages.Count; index++)
		{
			if (canvas.Pages[index].Boxes.FirstOrDefault(box => box.Path.Equals(canvas.Selected)) is ElementBox box)
			{
				return PageCanvas.Place(box, pages[index], scale);
			}
		}

		return null;
	}

	/// <summary>
	/// Finds the page under a point, and where on it the point is.
	/// </summary>
	/// <param name="point">The point, on the canvas.</param>
	/// <returns>The page, from 0, and the point on it in points, or <see langword="null"/> off the pages.</returns>
	internal (int Page, double X, double Y)? Locate(Point point)
	{
		if (this.ViewModel is not CanvasViewModel canvas)
		{
			return null;
		}

		IReadOnlyList<Rect> places = PageCanvas.PlacePages(canvas.Pages, canvas.Zoom, this.Bounds.Width);
		double scale = canvas.Zoom * CanvasViewModel.PixelsPerPoint;

		for (int index = 0; index < places.Count; index++)
		{
			if (places[index].Contains(point))
			{
				return (index, (point.X - places[index].X) / scale, (point.Y - places[index].Y) / scale);
			}
		}

		return null;
	}

	/// <summary>
	/// Redraws, and measures again when the pages or the zoom change.
	/// </summary>
	/// <param name="sender">The view model.</param>
	/// <param name="e">Which property changed.</param>
	private void OnCanvasChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName is nameof(CanvasViewModel.Pages) or nameof(CanvasViewModel.Zoom))
		{
			this.InvalidateMeasure();
		}

		// The keyboard's place is scrolled into sight, with some of what's around it
		if (e.PropertyName == nameof(CanvasViewModel.Pending) && this.ViewModel is { PendingFromKeyboard: true, Pending: CanvasDropTarget pending } canvas)
		{
			IReadOnlyList<Rect> places = PageCanvas.PlacePages(canvas.Pages, canvas.Zoom, this.Bounds.Width);

			if (pending.Page < places.Count)
			{
				double scale = canvas.Zoom * CanvasViewModel.PixelsPerPoint;
				Rect page = places[pending.Page];
				Rect line = new Rect(new Point(page.X + (pending.X1 * scale), page.Y + (pending.Y1 * scale)), new Point(page.X + (pending.X2 * scale), page.Y + (pending.Y2 * scale)));
				this.BringIntoView(line.Inflate(48));
			}
		}

		this.InvalidateVisual();
	}

	/// <summary>
	/// Tells the view model the space it has when the scroll viewer's viewport changes.
	/// </summary>
	/// <param name="sender">The scroll viewer.</param>
	/// <param name="e">Which property changed.</param>
	private void OnScrollerChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
	{
		if (e.Property == ScrollViewer.ViewportProperty)
		{
			this.TellViewport();
		}
	}

	/// <summary>
	/// Tells the view model the space the pages are shown in, and the screen's scaling.
	/// </summary>
	private void TellViewport()
	{
		if (this.ViewModel is CanvasViewModel canvas && this.scroller is ScrollViewer scroller && scroller.Viewport.Width > 0)
		{
			double scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
			canvas.SetViewport(scroller.Viewport.Width, scroller.Viewport.Height, scaling);
		}
	}

	/// <summary>
	/// Makes the pages' bitmaps from their pixels, once for each set of pages.
	/// </summary>
	/// <param name="pages">The pages.</param>
	private void MakeBitmaps(IReadOnlyList<CanvasPage> pages)
	{
		if (ReferenceEquals(pages, this.drawnFor))
		{
			return;
		}

		this.DisposeBitmaps();
		this.drawnFor = pages;

		foreach (CanvasPage page in pages)
		{
			if (page.Pixels is not byte[] pixels || page.PixelWidth <= 0 || page.PixelHeight <= 0)
			{
				this.bitmaps.Add(null);
				continue;
			}

			// The pixels are copied into the bitmap, so they're pinned only while it's made
			GCHandle pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);

			try
			{
				this.bitmaps.Add(new Bitmap(
					PixelFormat.Bgra8888,
					AlphaFormat.Opaque,
					pinned.AddrOfPinnedObject(),
					new PixelSize(page.PixelWidth, page.PixelHeight),
					new Vector(PageCanvas.Dpi, PageCanvas.Dpi),
					page.PixelWidth * 4));
			}
			finally
			{
				pinned.Free();
			}
		}
	}

	/// <summary>
	/// Disposes of the pages' bitmaps.
	/// </summary>
	private void DisposeBitmaps()
	{
		foreach (Bitmap? bitmap in this.bitmaps)
		{
			bitmap?.Dispose();
		}

		this.bitmaps.Clear();
		this.drawnFor = null;
	}

	/// <summary>
	/// Scales a range of lengths in points to the canvas.
	/// </summary>
	/// <param name="range">The range, in points.</param>
	/// <param name="scale">Device-independent pixels in a point.</param>
	/// <returns>The range, on the canvas.</returns>
	private static (double, double) Scaled((double From, double To) range, double scale)
	{
		return (range.From * scale, range.To * scale);
	}
}
