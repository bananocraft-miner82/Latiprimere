using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Rendering;
using Latiprimere.Scanning.Dialogs.Avalonia.Pages;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Views;

/// <summary>
/// The frame around what is kept of a page, over its picture. The user drags its edges and corners, with a finger too; the
/// keyboard and a screen reader have the numbers beside it (ADR 0103, D1 and D8).
/// </summary>
internal sealed class CropFrame : Control, ICustomHitTest
{
	/// <summary>Defines the <see cref="Adjuster"/> property.</summary>
	public static readonly StyledProperty<PageAdjuster?> AdjusterProperty = AvaloniaProperty.Register<CropFrame, PageAdjuster?>(nameof(CropFrame.Adjuster));

	/// <summary>Defines the <see cref="Picture"/> property.</summary>
	public static readonly StyledProperty<PagePicture?> PictureProperty = AvaloniaProperty.Register<CropFrame, PagePicture?>(nameof(CropFrame.Picture));

	/// <summary>Defines the <see cref="HasLines"/> property.</summary>
	public static readonly StyledProperty<bool> HasLinesProperty = AvaloniaProperty.Register<CropFrame, bool>(nameof(CropFrame.HasLines));

	/// <summary>How many lines there are to straighten a page by, across its shorter side.</summary>
	private const int LineCount = 8;

	/// <summary>How far from an edge it can be taken hold of.</summary>
	private const double Reach = 12;

	/// <summary>How large the squares are that show where to drag.</summary>
	private const double GripSize = 9;

	/// <summary>What is cut off, darker.</summary>
	private static readonly IBrush Shade = new SolidColorBrush(Colors.Black, 0.5).ToImmutable();

	/// <summary>The dark line, which shows on a light page.</summary>
	private static readonly IPen DarkLine = new Pen(Brushes.Black).ToImmutable();

	/// <summary>The light line within it, which shows on a dark one.</summary>
	private static readonly IPen LightLine = new Pen(Brushes.White).ToImmutable();

	/// <summary>The edges the mouse is near, which its pointer shows.</summary>
	private PageEdges pointed;

	/// <summary>The edges held, or none.</summary>
	private PageEdges held;

	/// <summary>What they are held with, or <see langword="null"/>. Another finger on the screen has no say in them.</summary>
	private IPointer? holder;

	/// <summary>How far from them the pointer took hold.</summary>
	private Point offset;

	/// <summary>What was cut off before the drag.</summary>
	private PageCrop start;

	/// <summary>
	/// Initialises static members of the <see cref="CropFrame"/> class.
	/// </summary>
	static CropFrame()
	{
		AffectsRender<CropFrame>(CropFrame.AdjusterProperty, CropFrame.PictureProperty, CropFrame.HasLinesProperty, Visual.BoundsProperty);
	}

	/// <summary>Gets or sets the tools, or <see langword="null"/> while no page is adjusted.</summary>
	public PageAdjuster? Adjuster
	{
		get
		{
			return this.GetValue(CropFrame.AdjusterProperty);
		}
		set
		{
			this.SetValue(CropFrame.AdjusterProperty, value);
		}
	}

	/// <summary>Gets or sets the picture of the page, which has the same place as this.</summary>
	public PagePicture? Picture
	{
		get
		{
			return this.GetValue(CropFrame.PictureProperty);
		}
		set
		{
			this.SetValue(CropFrame.PictureProperty, value);
		}
	}

	/// <summary>Gets or sets a value indicating whether to draw thin lines over the page, to straighten it by.</summary>
	public bool HasLines
	{
		get
		{
			return this.GetValue(CropFrame.HasLinesProperty);
		}
		set
		{
			this.SetValue(CropFrame.HasLinesProperty, value);
		}
	}

	/// <summary>Gets a value indicating whether an edge is being dragged.</summary>
	public bool IsDragging
	{
		get
		{
			return this.held != PageEdges.None;
		}
	}

	/// <summary>
	/// Puts the frame back where it was before the drag.
	/// </summary>
	public void Cancel()
	{
		if (this.IsDragging)
		{
			this.LetGo();
			this.Adjuster?.SetCrop(this.start);
		}
	}

	/// <inheritdoc/>
	public bool HitTest(Point point)
	{
		return this.FindEdges(point) != PageEdges.None;
	}

	/// <inheritdoc/>
	public override void Render(DrawingContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		if (this.Find() is not (Rect page, Rect frame))
		{
			return;
		}

		if (this.HasLines)
		{
			CropFrame.DrawLines(context, page);
		}

		context.FillRectangle(CropFrame.Shade, new Rect(page.TopLeft, new Point(page.Right, frame.Top)));
		context.FillRectangle(CropFrame.Shade, new Rect(new Point(page.Left, frame.Bottom), page.BottomRight));
		context.FillRectangle(CropFrame.Shade, new Rect(new Point(page.Left, frame.Top), frame.BottomLeft));
		context.FillRectangle(CropFrame.Shade, new Rect(frame.TopRight, new Point(page.Right, frame.Bottom)));
		context.DrawRectangle(CropFrame.DarkLine, frame.Deflate(0.5));
		context.DrawRectangle(CropFrame.LightLine, frame.Deflate(1.5));

		foreach (double x in new[] { frame.Left, frame.Center.X, frame.Right })
		{
			foreach (double y in new[] { frame.Top, frame.Center.Y, frame.Bottom })
			{
				if (new Point(x, y) != frame.Center)
				{
					// Within the picture, or half of it wouldn't be seen
					double left = Math.Clamp(x - (CropFrame.GripSize / 2), page.Left, Math.Max(page.Right - CropFrame.GripSize, page.Left));
					double top = Math.Clamp(y - (CropFrame.GripSize / 2), page.Top, Math.Max(page.Bottom - CropFrame.GripSize, page.Top));
					context.DrawRectangle(Brushes.White, CropFrame.DarkLine, new Rect(left, top, CropFrame.GripSize, CropFrame.GripSize).Deflate(0.5));
				}
			}
		}
	}

	/// <inheritdoc/>
	protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
	{
		ArgumentNullException.ThrowIfNull(change);
		base.OnPropertyChanged(change);

		if (change.Property == CropFrame.AdjusterProperty)
		{
			(PageAdjuster? before, PageAdjuster? now) = change.GetOldAndNewValue<PageAdjuster?>();
			this.LetGo();
			before?.PropertyChanged -= this.Adjuster_PropertyChanged;
			now?.PropertyChanged += this.Adjuster_PropertyChanged;
		}
	}

	/// <inheritdoc/>
	protected override void OnPointerPressed(PointerPressedEventArgs e)
	{
		ArgumentNullException.ThrowIfNull(e);
		base.OnPointerPressed(e);
		Point position = e.GetPosition(this);
		PageEdges edges = this.FindEdges(position);

		if (this.IsDragging || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || edges == PageEdges.None || this.Find() is not (_, Rect frame))
		{
			return;
		}

		this.start = this.Adjuster?.Crop ?? default;

		this.offset = position - new Point
		(
			edges.HasFlag(PageEdges.Left) ? frame.Left : frame.Right,
			edges.HasFlag(PageEdges.Top) ? frame.Top : frame.Bottom
		);

		e.Pointer.Capture(this);
		this.held = edges;
		this.holder = e.Pointer;
		e.Handled = true;
	}

	/// <inheritdoc/>
	protected override void OnPointerMoved(PointerEventArgs e)
	{
		ArgumentNullException.ThrowIfNull(e);
		base.OnPointerMoved(e);

		if (!this.IsDragging)
		{
			this.ShowCursor(this.FindEdges(e.GetPosition(this)));
		}
		else if (ReferenceEquals(e.Pointer, this.holder) && this.Adjuster is PageAdjuster adjuster && this.Find() is (Rect page, _))
		{
			Point position = e.GetPosition(this) - this.offset - page.TopLeft;
			adjuster.Move(this.held, position.X / page.Width * adjuster.Width, position.Y / page.Height * adjuster.Height);
			e.Handled = true;
		}
	}

	/// <inheritdoc/>
	protected override void OnPointerReleased(PointerReleasedEventArgs e)
	{
		ArgumentNullException.ThrowIfNull(e);
		base.OnPointerReleased(e);

		if (this.IsDragging && ReferenceEquals(e.Pointer, this.holder))
		{
			// Before the pointer is let go of, which would put the frame back
			this.LetGo();
			e.Handled = true;
		}
	}

	/// <inheritdoc/>
	protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
	{
		ArgumentNullException.ThrowIfNull(e);
		base.OnPointerCaptureLost(e);

		if (ReferenceEquals(e.Pointer, this.holder))
		{
			this.Cancel();
		}
	}

	/// <summary>
	/// Lets go of the frame where it is.
	/// </summary>
	private void LetGo()
	{
		this.held = PageEdges.None;
		this.holder = null;
	}

	/// <summary>
	/// Shows the pointer that says which way an edge goes.
	/// </summary>
	/// <param name="edges">The edges, or none for the usual pointer.</param>
	private void ShowCursor(PageEdges edges)
	{
		if (edges == this.pointed)
		{
			return;
		}

		this.pointed = edges;
		Cursor? before = this.Cursor;

		StandardCursorType? type = edges switch
		{
			PageEdges.Left or PageEdges.Right => StandardCursorType.SizeWestEast,
			PageEdges.Top or PageEdges.Bottom => StandardCursorType.SizeNorthSouth,
			PageEdges.Left | PageEdges.Top => StandardCursorType.TopLeftCorner,
			PageEdges.Right | PageEdges.Top => StandardCursorType.TopRightCorner,
			PageEdges.Left | PageEdges.Bottom => StandardCursorType.BottomLeftCorner,
			PageEdges.Right | PageEdges.Bottom => StandardCursorType.BottomRightCorner,
			_ => null
		};

		this.Cursor = type is StandardCursorType chosen ? new Cursor(chosen) : null;
		before?.Dispose();
	}

	/// <summary>
	/// Draws lines across and down the page, each dark and light, so they show on any page.
	/// </summary>
	/// <param name="context">Where to draw.</param>
	/// <param name="page">Where the page is.</param>
	private static void DrawLines(DrawingContext context, Rect page)
	{
		double step = Math.Min(page.Width, page.Height) / CropFrame.LineCount;

		using (context.PushOpacity(0.5))
		{
			for (double x = page.Left + step; x < page.Right - 1; x += step)
			{
				context.DrawLine(CropFrame.DarkLine, new Point(x, page.Top), new Point(x, page.Bottom));
				context.DrawLine(CropFrame.LightLine, new Point(x + 1, page.Top), new Point(x + 1, page.Bottom));
			}

			for (double y = page.Top + step; y < page.Bottom - 1; y += step)
			{
				context.DrawLine(CropFrame.DarkLine, new Point(page.Left, y), new Point(page.Right, y));
				context.DrawLine(CropFrame.LightLine, new Point(page.Left, y + 1), new Point(page.Right, y + 1));
			}
		}
	}

	/// <summary>
	/// Draws the frame where it is now.
	/// </summary>
	/// <param name="sender">The tools.</param>
	/// <param name="e">What changed.</param>
	private void Adjuster_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(PageAdjuster.Crop))
		{
			this.InvalidateVisual();
		}
	}

	/// <summary>
	/// Finds where the page and the frame are.
	/// </summary>
	/// <returns>Their places, or <see langword="null"/> if no page is adjusted or there is no room for it.</returns>
	private (Rect Page, Rect Frame)? Find()
	{
		if (this.Adjuster is not PageAdjuster adjuster || this.Picture?.FindWhole() is not { Width: > 0, Height: > 0 } page)
		{
			return null;
		}

		PageCrop crop = adjuster.Crop;
		(double across, double down) = (page.Width / adjuster.Width, page.Height / adjuster.Height);

		return
		(
			page,
			new Rect
			(
				new Point(page.Left + (crop.Left * across), page.Top + (crop.Top * down)),
				new Point(page.Right - (crop.Right * across), page.Bottom - (crop.Bottom * down))
			)
		);
	}

	/// <summary>
	/// Finds which edges are near a place.
	/// </summary>
	/// <param name="point">The place.</param>
	/// <returns>The edges: one, two at a corner, or none.</returns>
	private PageEdges FindEdges(Point point)
	{
		if (this.Find() is not (_, Rect frame) || !frame.Inflate(CropFrame.Reach).Contains(point))
		{
			return PageEdges.None;
		}

		return choose(point.X - frame.Left, frame.Right - point.X, PageEdges.Left, PageEdges.Right)
			| choose(point.Y - frame.Top, frame.Bottom - point.Y, PageEdges.Top, PageEdges.Bottom);

		// The nearer of the two, as a small frame has both within reach
		static PageEdges choose(double toFirst, double toSecond, PageEdges first, PageEdges second)
		{
			return Math.Min(Math.Abs(toFirst), Math.Abs(toSecond)) > CropFrame.Reach ? PageEdges.None
				: Math.Abs(toFirst) <= Math.Abs(toSecond) ? first : second;
		}
	}
}
