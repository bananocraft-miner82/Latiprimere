using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Latiprimere.Scanning.Dialogs.Avalonia.Pages;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Views;

/// <summary>
/// Lets the user drag a page to another place in the list, with the mouse or a pen. A line shows where it would go. A
/// finger scrolls the list instead, and has the buttons.
/// </summary>
internal sealed class PageDragger
{
	/// <summary>How far the pointer goes before it is dragging, rather than a click.</summary>
	private const double Threshold = 5;

	/// <summary>How near the list's top or bottom it scrolls.</summary>
	private const double EdgeSize = 32;

	/// <summary>How far it scrolls each time.</summary>
	private const double ScrollStep = 12;

	/// <summary>The list.</summary>
	private readonly ListBox list;

	/// <summary>The line, over the list at its top.</summary>
	private readonly Control line;

	/// <summary>The pages.</summary>
	private readonly PageList pages;

	/// <summary>Scrolls while the page is held near an edge.</summary>
	private readonly DispatcherTimer scrolling;

	/// <summary>The page pressed, or <see langword="null"/>.</summary>
	private PageItem? held;

	/// <summary>Where it was pressed.</summary>
	private Point start;

	/// <summary>Where the pointer is now.</summary>
	private Point position;

	/// <summary>
	/// Initialises a new instance of the <see cref="PageDragger"/> class.
	/// </summary>
	/// <param name="list">The list, whose items are the pages.</param>
	/// <param name="line">The line, over the list at its top.</param>
	/// <param name="pages">The pages.</param>
	public PageDragger(ListBox list, Control line, PageList pages)
	{
		ArgumentNullException.ThrowIfNull(list);
		ArgumentNullException.ThrowIfNull(line);
		ArgumentNullException.ThrowIfNull(pages);

		this.list = list;
		this.line = line;
		this.pages = pages;
		this.scrolling = new DispatcherTimer(TimeSpan.FromMilliseconds(30), DispatcherPriority.Input, (_, _) => this.Scroll());
		this.scrolling.Stop();

		// The list has the press itself, to choose the page
		list.AddHandler(InputElement.PointerPressedEvent, this.List_PointerPressed, RoutingStrategies.Tunnel);
		list.AddHandler(InputElement.PointerMovedEvent, this.List_PointerMoved, RoutingStrategies.Bubble, handledEventsToo: true);
		list.AddHandler(InputElement.PointerReleasedEvent, this.List_PointerReleased, RoutingStrategies.Bubble, handledEventsToo: true);
		list.PointerCaptureLost += (_, _) => this.Cancel();
	}

	/// <summary>Gets a value indicating whether a page is being dragged.</summary>
	public bool IsDragging { get; private set; }

	/// <summary>
	/// Leaves the page where it was.
	/// </summary>
	public void Cancel()
	{
		this.held = null;
		this.IsDragging = false;
		this.line.IsVisible = false;
		this.scrolling.Stop();
	}

	/// <summary>
	/// Takes hold of a page.
	/// </summary>
	/// <param name="sender">The list.</param>
	/// <param name="e">Where.</param>
	private void List_PointerPressed(object? sender, PointerPressedEventArgs e)
	{
		this.Cancel();

		if (!this.pages.IsLocked && e.Pointer.Type != PointerType.Touch && e.GetCurrentPoint(this.list).Properties.IsLeftButtonPressed)
		{
			this.held = (e.Source as StyledElement)?.DataContext as PageItem;
			this.start = e.GetPosition(this.list);
		}
	}

	/// <summary>
	/// Shows where the page would go.
	/// </summary>
	/// <param name="sender">The list.</param>
	/// <param name="e">Where.</param>
	private void List_PointerMoved(object? sender, PointerEventArgs e)
	{
		if (this.held is null)
		{
			return;
		}

		this.position = e.GetPosition(this.list);

		if (!this.IsDragging)
		{
			if (Math.Abs(this.position.Y - this.start.Y) < PageDragger.Threshold)
			{
				return;
			}

			// The page's own item goes when the list scrolls past it, and the pointer with it
			PageItem page = this.held;
			e.Pointer.Capture(this.list);
			this.held = page;
			this.IsDragging = true;
			this.scrolling.Start();
		}

		this.ShowLine();
	}

	/// <summary>
	/// Puts the page where the line is.
	/// </summary>
	/// <param name="sender">The list.</param>
	/// <param name="e">Where.</param>
	private void List_PointerReleased(object? sender, PointerReleasedEventArgs e)
	{
		(PageItem? page, bool isDropped) = (this.held, this.IsDragging);
		this.position = e.GetPosition(this.list);
		int gap = this.FindGap().Index;
		this.Cancel();

		if (!isDropped || page is null)
		{
			return;
		}

		// Once it is taken out, those after it are one place earlier
		int from = this.pages.Items.IndexOf(page);
		this.pages.Move(page, gap > from ? gap - 1 : gap);
		e.Handled = true;
	}

	/// <summary>
	/// Scrolls the list while the page is held near its top or bottom, or past it.
	/// </summary>
	private void Scroll()
	{
		double by = this.position.Y < PageDragger.EdgeSize ? -PageDragger.ScrollStep
			: this.position.Y > this.list.Bounds.Height - PageDragger.EdgeSize ? PageDragger.ScrollStep
			: 0;

		if (by != 0 && this.list.Scroll is { } scroll)
		{
			double most = Math.Max(scroll.Extent.Height - scroll.Viewport.Height, 0);
			scroll.Offset = scroll.Offset.WithY(Math.Clamp(scroll.Offset.Y + by, 0, most));
			this.ShowLine();
		}
	}

	/// <summary>
	/// Shows the line where the page would go.
	/// </summary>
	private void ShowLine()
	{
		double top = this.FindGap().Top;
		this.line.Margin = new Thickness(0, Math.Clamp(top, 0, Math.Max(this.list.Bounds.Height - this.line.Height, 0)), 0, 0);
		this.line.IsVisible = true;
	}

	/// <summary>
	/// Finds the place between two pages nearest the pointer.
	/// </summary>
	/// <returns>How many pages are before it, and how far down the list it is.</returns>
	private (int Index, double Top) FindGap()
	{
		(int Index, double Top)? gap = null;

		foreach (Control item in this.list.GetRealizedContainers().OrderBy(this.list.IndexFromContainer))
		{
			int index = this.list.IndexFromContainer(item);
			double top = item.TranslatePoint(default, this.list)?.Y ?? 0;
			gap ??= (index, top);

			if (this.position.Y > top + (item.Bounds.Height / 2))
			{
				gap = (index + 1, top + item.Bounds.Height);
			}
		}

		return gap ?? (0, 0);
	}
}
