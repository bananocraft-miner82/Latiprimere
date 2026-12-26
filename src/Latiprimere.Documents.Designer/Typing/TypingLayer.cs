using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.ViewModels;

namespace Latiprimere.Documents.Designer.Typing;

/// <summary>
/// Lies over the pages and holds the text box a text is typed in, where the text is (ADR 0081 as amended on 2026-12-26,
/// step 5), with the bar that styles it above, and the model's properties offered at the caret.
/// </summary>
internal sealed class TypingLayer : Panel
{
	/// <summary>How far the frame around the text box is from its words.</summary>
	private const double FrameGap = 3;

	/// <summary>The space between the bar and the text box.</summary>
	private const double BarGap = 8;

	/// <summary>The frame around the text box, which shows what's being typed in.</summary>
	private readonly Border frame = new Border
	{
		BorderBrush      = new ImmutableSolidColorBrush(Avalonia.Media.Color.FromRgb(0x1E, 0x88, 0xE5)),
		BorderThickness  = new Thickness(1.5),
		CornerRadius     = new CornerRadius(2),
		IsHitTestVisible = false,
		IsVisible        = false
	};

	/// <summary>The pages under it.</summary>
	private PageCanvas? pages;

	/// <summary>The designer.</summary>
	private DocumentDesignerViewModel? designer;

	/// <summary>The text box, while a text is typed in, and until the page shows its words again.</summary>
	private TypingBox? box;

	/// <summary>The bar above it.</summary>
	private Control? bar;

	/// <summary>The properties offered at the caret.</summary>
	private Popup? list;

	/// <summary>Whether the text box has been put where the text is, and the caret where it was clicked.</summary>
	private bool isPlaced;

	/// <summary>
	/// Initialises a new instance of the <see cref="TypingLayer"/> class.
	/// </summary>
	public TypingLayer()
	{
		this.Children.Add(this.frame);
	}

	/// <summary>Gets the text box, for the tests.</summary>
	internal TypingBox? Box
	{
		get
		{
			return this.box;
		}
	}

	/// <summary>Gets the bar, for the tests.</summary>
	internal Control? Bar
	{
		get
		{
			return this.bar;
		}
	}

	/// <summary>
	/// Watches a designer, whose texts are typed in over its pages.
	/// </summary>
	/// <param name="canvas">The pages.</param>
	/// <param name="viewModel">The designer.</param>
	/// <param name="makeBar">Makes the bar for a text being typed in.</param>
	/// <param name="makeList">Makes the list of properties for it.</param>
	public void Watch(PageCanvas canvas, DocumentDesignerViewModel viewModel, Func<TypingViewModel, Control> makeBar, Func<TypingViewModel, Control> makeList)
	{
		ArgumentNullException.ThrowIfNull(canvas);
		ArgumentNullException.ThrowIfNull(viewModel);

		this.pages = canvas;
		this.designer = viewModel;

		viewModel.PropertyChanged += (sender, e) =>
		{
			if (e.PropertyName == nameof(DocumentDesignerViewModel.Typing))
			{
				this.Follow(viewModel.Typing, makeBar, makeList);
			}
		};

		viewModel.Canvas.PropertyChanged += this.OnCanvasChanged;
	}

	/// <summary>
	/// Gets whether a control is the text box, the bar, or in a list or a picker opened from them.
	/// </summary>
	/// <param name="control">The control.</param>
	/// <returns>Whether it is.</returns>
	public bool Holds(object? control)
	{
		return control is ILogical logical && logical.GetSelfAndLogicalAncestors().Contains(this);
	}

	/// <inheritdoc/>
	protected override Size MeasureOverride(Size availableSize)
	{
		if (this.box is not null && this.Places() is { } places)
		{
			this.box.Measure(new Size(places.Room.Width, places.Tallest));
			this.bar?.Measure(Size.Infinity);
			this.frame.Measure(Size.Infinity);
		}
		else
		{
			this.box?.Measure(new Size(1, 1));
			this.bar?.Measure(Size.Infinity);
		}

		// The pages say how large the two are
		return default;
	}

	/// <inheritdoc/>
	protected override Size ArrangeOverride(Size finalSize)
	{
		if (this.box is null)
		{
			return finalSize;
		}

		if (this.Places() is not { } places)
		{
			// Not drawn yet: it takes the keys already, out of sight where the pages are being looked at
			Vector offset = this.FindAncestorOfType<ScrollViewer>()?.Offset ?? default;
			this.box.Opacity = 0;
			this.box.Arrange(new Rect(offset.X, offset.Y, 1, 1));

			if (this.bar is not null)
			{
				this.bar.Opacity = 0;
				this.bar.Arrange(new Rect(new Point(offset.X, offset.Y), this.bar.DesiredSize));
			}

			return finalSize;
		}

		Size wanted = this.box.DesiredSize;
		double width = places.Grows is null ? places.Room.Width : Math.Clamp(wanted.Width, 2, places.Room.Width);

		double left = places.Grows switch
		{
			TextAlignment.Right  => places.Room.Right - width,
			TextAlignment.Center => places.Room.Center.X - (width / 2),
			_                    => places.Room.X
		};

		Rect at = new Rect(left, places.Room.Y, width, Math.Min(wanted.Height, places.Tallest));
		this.box.Opacity = 1;
		this.box.Arrange(at);
		this.frame.Arrange(at.Inflate(TypingLayer.FrameGap));

		if (this.bar is not null)
		{
			this.ArrangeBar(this.bar, at, finalSize);
		}

		if (!this.isPlaced)
		{
			this.isPlaced = true;
			this.frame.IsVisible = true;
			Dispatcher.UIThread.Post(this.StartTyping, DispatcherPriority.Loaded);
		}

		return finalSize;
	}

	/// <summary>
	/// Puts the bar above the text box, or below it where there's no room above, in the part of the pages in sight.
	/// </summary>
	/// <param name="shown">The bar.</param>
	/// <param name="at">Where the text box is.</param>
	/// <param name="size">The layer's size.</param>
	private void ArrangeBar(Control shown, Rect at, Size size)
	{
		Rect seen = this.FindAncestorOfType<ScrollViewer>() is ScrollViewer scroller ? new Rect(new Point(scroller.Offset.X, scroller.Offset.Y), scroller.Viewport) : new Rect(size);
		Size wanted = shown.DesiredSize;
		double above = at.Y - TypingLayer.BarGap - wanted.Height;
		double x = Math.Max(seen.X + 4, Math.Min(at.X - TypingLayer.FrameGap, seen.Right - wanted.Width - 4));

		shown.Opacity = 1;
		shown.Arrange(new Rect(new Point(x, above >= seen.Y ? above : at.Bottom + TypingLayer.BarGap), wanted));
	}

	/// <summary>
	/// Finds where the text goes.
	/// </summary>
	/// <returns>The widest it can be, which way it grows to that, and how tall it can be before it scrolls, or
	/// <see langword="null"/> before the pages are drawn with it.</returns>
	private (Rect Room, TextAlignment? Grows, double Tallest)? Places()
	{
		if (this.pages is not { ViewModel: CanvasViewModel canvas } || this.box is null || canvas.TypingRoom is not TypingRoom room || canvas.TypingBox() is not (int page, ElementBox place))
		{
			return null;
		}

		IReadOnlyList<Rect> all = PageCanvas.PlacePages(canvas.Pages, canvas.Zoom, this.pages.Bounds.Width);
		double scale = canvas.Zoom * CanvasViewModel.PixelsPerPoint;
		this.SetScale(scale);
		Rect sheet = all[page];

		TextAlignment? grows = room.Grows switch
		{
			null                           => null,
			Documents.TextAlignment.Right  => TextAlignment.Right,
			Documents.TextAlignment.Center => TextAlignment.Center,
			_                              => TextAlignment.Left
		};

		double top = sheet.Y + (place.Y * scale);

		return (new Rect(sheet.X + (room.X * scale), top, Math.Max(room.Width * scale, 2), place.Height * scale), grows, Math.Max(sheet.Bottom - top, 24));
	}

	/// <summary>
	/// Shows the text box's words at the pages' zoom.
	/// </summary>
	/// <param name="scale">Device-independent pixels in a point.</param>
	private void SetScale(double scale)
	{
		if (this.box is not null && Math.Abs(this.box.Scale - scale) > 0.0001)
		{
			this.box.Scale = scale;
			this.box.Words?.ShowAgain();
		}
	}

	/// <summary>
	/// Shows the text box for a text, or takes it away once the page shows the words again.
	/// </summary>
	/// <param name="typing">The text, or <see langword="null"/> when typing is finished.</param>
	/// <param name="makeBar">Makes its bar.</param>
	/// <param name="makeList">Makes its list of properties.</param>
	private void Follow(TypingViewModel? typing, Func<TypingViewModel, Control> makeBar, Func<TypingViewModel, Control> makeList)
	{
		if (typing is null)
		{
			bool hadFocus = this.IsKeyboardFocusWithin;
			this.TakeAway(keepWords: true);

			if (hadFocus)
			{
				this.pages?.Focus();
			}

			return;
		}

		this.TakeAway(keepWords: false);
		this.box = new TypingBox(typing);
		this.bar = makeBar(typing);

		this.list = new Popup
		{
			PlacementTarget         = this.box,
			Placement               = PlacementMode.AnchorAndGravity,
			PlacementAnchor         = Avalonia.Controls.Primitives.PopupPositioning.PopupAnchor.BottomLeft,
			PlacementGravity        = Avalonia.Controls.Primitives.PopupPositioning.PopupGravity.BottomRight,
			IsLightDismissEnabled   = false,
			Child                   = makeList(typing)
		};

		this.isPlaced = false;

		typing.Changed += (sender, e) => this.box?.ShowTyping();
		typing.PropertyChanged += this.OnTypingChanged;

		this.Children.Add(this.box);
		this.Children.Add(this.bar);
		this.Children.Add(this.list);
		this.box.Focus();
		this.InvalidateMeasure();
	}

	/// <summary>
	/// Takes the text box away.
	/// </summary>
	/// <param name="keepWords">Whether its words stay until the page is drawn with them again, so they don't
	/// flicker.</param>
	private void TakeAway(bool keepWords)
	{
		if (this.list is not null)
		{
			this.list.IsOpen = false;
			this.Children.Remove(this.list);
			this.list = null;
		}

		if (this.bar is not null)
		{
			this.Children.Remove(this.bar);
			this.bar = null;
		}

		if (this.box is null)
		{
			return;
		}

		this.box.Typing.PropertyChanged -= this.OnTypingChanged;

		if (keepWords && this.isPlaced && this.designer?.Canvas.Pages.Count > 0)
		{
			this.box.IsHitTestVisible = false;
			this.box.Focusable = false;
		}
		else
		{
			this.Children.Remove(this.box);
			this.box = null;
		}

		this.frame.IsVisible = false;
	}

	/// <summary>
	/// Places the text box again as the pages change, and takes away one finished with once they're drawn.
	/// </summary>
	/// <param name="sender">The canvas.</param>
	/// <param name="e">What changed.</param>
	private void OnCanvasChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName is not (nameof(CanvasViewModel.Pages) or nameof(CanvasViewModel.Zoom)) || this.box is null)
		{
			return;
		}

		if (this.designer?.Typing is null)
		{
			this.TakeAway(keepWords: false);
		}

		this.InvalidateMeasure();
		this.InvalidateArrange();
	}

	/// <summary>
	/// Opens and closes the list of properties at the caret.
	/// </summary>
	/// <param name="sender">What's typed.</param>
	/// <param name="e">What changed.</param>
	private void OnTypingChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName != nameof(TypingViewModel.Suggestions) || sender is not TypingViewModel typing || this.list is null)
		{
			return;
		}

		if (typing.HasSuggestions)
		{
			// Once the words are laid out with what was just typed
			Dispatcher.UIThread.Post(() => this.OpenList(typing), DispatcherPriority.Loaded);
		}
		else
		{
			this.list.IsOpen = false;
		}
	}

	/// <summary>
	/// Opens the list of properties under the caret.
	/// </summary>
	/// <param name="typing">What's typed.</param>
	private void OpenList(TypingViewModel typing)
	{
		if (this.list is null || this.box?.Words is not TypingPresenter words || !typing.HasSuggestions || this.designer?.Typing != typing)
		{
			return;
		}

		Rect caret = words.TextLayout.HitTestTextPosition(this.box.CaretIndex);
		Point at = words.TranslatePoint(caret.TopLeft, this.box) ?? default;

		this.list.PlacementRect = new Rect(at, new Size(1, caret.Height + 2));
		this.list.IsOpen = true;
	}

	/// <summary>
	/// Finds how much of a text split over pages comes before the page it was clicked on: the text box has all of it,
	/// from the first line.
	/// </summary>
	/// <param name="typed">The text box.</param>
	/// <param name="words">Its words.</param>
	/// <param name="pages">The pages.</param>
	/// <param name="page">The page it was clicked on, from 0.</param>
	/// <returns>How tall that is in the text box, or 0 for a text that's whole on the page, as a header is on
	/// each.</returns>
	private static double Before(TypingBox typed, TypingPresenter words, IReadOnlyList<CanvasPage> pages, int page)
	{
		TypedCopy copy = typed.Typing.Copy;
		double line = words.TextLayout.TextLines.Count == 0 ? 0 : words.TextLayout.TextLines[0].Height;
		bool isWhole = copy.BoxOn(pages[page]) is not ElementBox here || (here.Height * typed.Scale) + (line / 2) >= words.TextLayout.Height;

		return isWhole ? 0 : pages.Take(page).Sum(earlier => copy.BoxOn(earlier)?.Height ?? 0) * typed.Scale;
	}

	/// <summary>
	/// Puts the caret where the text was clicked, and brings it into sight.
	/// </summary>
	private void StartTyping()
	{
		if (this.box is not TypingBox typed || this.pages is null || this.designer?.Typing != typed.Typing)
		{
			return;
		}

		if (typed.Typing is { Start: TypingStart.Point, At: (int page, double x, double y) } && typed.Words is TypingPresenter words && this.designer is { } shown)
		{
			IReadOnlyList<Rect> all = PageCanvas.PlacePages(shown.Canvas.Pages, shown.Canvas.Zoom, this.pages.Bounds.Width);

			if (page < all.Count && this.TranslatePoint(new Point(all[page].X + (x * typed.Scale), all[page].Y + (y * typed.Scale)), words) is Point point)
			{
				typed.CaretIndex = words.TextLayout.HitTestPoint(point + new Point(0, TypingLayer.Before(typed, words, shown.Canvas.Pages, page))).TextPosition;
			}
		}

		if (!this.IsKeyboardFocusWithin)
		{
			typed.Focus();
		}

		// The box, and then its words, which may be at the far side of a box wider than what's in sight, and the caret
		this.BringIntoView(typed.Bounds.Inflate(24));

		if (typed.Words is TypingPresenter written && written.TranslatePoint(default, this) is Point origin)
		{
			Vector to = origin - default(Point);
			Rect line = written.TextLayout.HitTestTextRange(0, Math.Max(1, typed.Text?.Length ?? 0)).Aggregate(default(Rect), (all, part) => all == default ? part : all.Union(part));
			this.BringIntoView(line.Translate(to).Inflate(24));
			this.BringIntoView(written.TextLayout.HitTestTextPosition(typed.CaretIndex).Translate(to).Inflate(24));
		}
	}
}
