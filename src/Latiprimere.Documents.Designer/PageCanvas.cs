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
using Avalonia.VisualTree;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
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

	/// <summary>Half a handle's size, and how near the pointer must be to an edge to drag it, in pixels.</summary>
	private const double Grip = 4;

	/// <summary>How far, in pixels, the pointer moves before a press is a drag.</summary>
	private const double DragDistance = 3;

	/// <summary>The pages' bitmaps, made once for each set of pages.</summary>
	private readonly List<Bitmap?> bitmaps = new List<Bitmap?>();

	/// <summary>The pages the bitmaps were made for.</summary>
	private IReadOnlyList<CanvasPage>? drawnFor;

	/// <summary>The scroll viewer the canvas is in, whose viewport is the space it has.</summary>
	private ScrollViewer? scroller;

	/// <summary>The drag under way, or <see langword="null"/>.</summary>
	private CanvasDrag? drag;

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
				if (canvas.Selected is ElementPath selected && box.Path.Equals(selected))
				{
					context.DrawRectangle(PageCanvas.SelectedBrush, PageCanvas.SelectedPen, PageCanvas.Place(box, place, scale));
				}
				else if (canvas.Hovered is ElementPath hovered && box.Path.Equals(hovered))
				{
					context.DrawRectangle(null, PageCanvas.HoveredPen, PageCanvas.Place(box, place, scale));
				}
			}

			PageCanvas.DrawMarks(context, canvas, index, place, scale);
			PageCanvas.DrawHandles(context, canvas, index, place, scale);
		}

		if (this.drag is { } dragging && dragging.Ghost(this.Bounds) is Rect ghost)
		{
			context.DrawRectangle(null, PageCanvas.GhostPen, ghost);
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

		if (this.ViewModel is not CanvasViewModel canvas)
		{
			return;
		}

		// A right-click chooses what's under the pointer, for the menu the designer opens when it's let go
		if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed)
		{
			this.Focus();

			if (this.Locate(e.GetPosition(this)) is (int at, double atX, double atY))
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

		// A handle of what's chosen first; otherwise the element under the pointer is chosen, and a placed item can be
		// dragged straight away
		CanvasDrag? started = this.HandleAt(canvas, point);

		if (started is null && this.Locate(point) is (int page, double x, double y))
		{
			canvas.ChooseAt(page, x, y);
			started = this.HandleAt(canvas, point, moveOnly: true);
		}

		if (started is not null)
		{
			this.drag = started;
			e.Pointer.Capture(this);
		}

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

		if (this.drag is CanvasDrag dragging)
		{
			dragging.Now = point;
			this.InvalidateVisual();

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

		if (this.drag is not CanvasDrag dragging || this.ViewModel is not CanvasViewModel canvas)
		{
			return;
		}

		this.drag = null;
		e.Pointer.Capture(null);
		dragging.Now = e.GetPosition(this);
		this.InvalidateVisual();

		// Alt drops it where it is, off the grid; a click that didn't move isn't a drag
		bool snap = !e.KeyModifiers.HasFlag(KeyModifiers.Alt);

		if (dragging.HasMoved(PageCanvas.DragDistance))
		{
			dragging.Finish(canvas, snap);
		}

		e.Handled = true;
	}

	/// <inheritdoc/>
	protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
	{
		base.OnPointerCaptureLost(e);

		this.drag = null;
		this.InvalidateVisual();
	}

	/// <inheritdoc/>
	protected override void OnKeyDown(KeyEventArgs e)
	{
		ArgumentNullException.ThrowIfNull(e);

		base.OnKeyDown(e);

		if (e.Handled || this.ViewModel is not CanvasViewModel canvas || e.KeyModifiers.HasFlag(KeyModifiers.Alt) || e.KeyModifiers.HasFlag(KeyModifiers.Control))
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

				if (!moveOnly && PageCanvas.Near(point, place.BottomRight) && handles.HasFlag(CanvasHandles.Width | CanvasHandles.Height))
				{
					return new CanvasDrag(CanvasDragKind.Corner, point, place, scale);
				}

				if (!moveOnly && handles.HasFlag(CanvasHandles.Width) && Math.Abs(point.X - place.Right) <= PageCanvas.Grip && point.Y >= place.Top && point.Y <= place.Bottom)
				{
					return new CanvasDrag(CanvasDragKind.Right, point, place, scale);
				}

				if (!moveOnly && handles.HasFlag(CanvasHandles.Height) && Math.Abs(point.Y - place.Bottom) <= PageCanvas.Grip && point.X >= place.Left && point.X <= place.Right)
				{
					return new CanvasDrag(CanvasDragKind.Bottom, point, place, scale);
				}

				if (!moveOnly && handles.HasFlag(CanvasHandles.Columns) && canvas.SelectedColumns(index) is { } columns && point.Y >= place.Top && point.Y <= place.Bottom)
				{
					for (int edge = 0; edge < columns.Count - 1; edge++)
					{
						double x = pages[index].X + ((columns[edge].Left + columns[edge].Width) * scale);

						if (Math.Abs(point.X - x) <= PageCanvas.Grip)
						{
							return new CanvasDrag(CanvasDragKind.Column, point, place, scale)
							{
								Edge   = edge,
								EdgeX  = x,
								Widths = columns.Select(column => column.Width).ToList(),
							};
						}
					}
				}

				if (handles.HasFlag(CanvasHandles.Move) && place.Contains(point))
				{
					return new CanvasDrag(CanvasDragKind.Move, point, place, scale);
				}
			}
		}

		return null;
	}

	/// <summary>
	/// Gets where the handles of a box are drawn.
	/// </summary>
	/// <param name="place">The box, on the canvas.</param>
	/// <param name="handles">What can be dragged.</param>
	/// <returns>The handles' centres.</returns>
	private static IEnumerable<Point> Grips(Rect place, CanvasHandles handles)
	{
		if (handles.HasFlag(CanvasHandles.Width))
		{
			yield return new Point(place.Right, place.Center.Y);
		}

		if (handles.HasFlag(CanvasHandles.Height))
		{
			yield return new Point(place.Center.X, place.Bottom);
		}

		if (handles.HasFlag(CanvasHandles.Width | CanvasHandles.Height))
		{
			yield return place.BottomRight;
		}
	}

	/// <summary>
	/// Gets a value indicating whether a point is on a handle.
	/// </summary>
	/// <param name="point">The point.</param>
	/// <param name="handle">The handle's centre.</param>
	/// <returns>Whether it's within the handle.</returns>
	private static bool Near(Point point, Point handle)
	{
		return Math.Abs(point.X - handle.X) <= PageCanvas.Grip + 1 && Math.Abs(point.Y - handle.Y) <= PageCanvas.Grip + 1;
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
}
