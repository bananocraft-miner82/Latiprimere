using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// The canvas (ADR 0081, D6): the design's pages, laid out and drawn as they print, one after another, at a zoom from
/// 25% to 800% or fitted to the space; where each element landed, to choose one by a click; and the chosen and the
/// pointed-at elements, outlined over the pages.
/// </summary>
internal sealed partial class CanvasViewModel : ObservableObject
{
	/// <summary>The least zoom.</summary>
	public const double MinZoom = 0.25;

	/// <summary>The most zoom.</summary>
	public const double MaxZoom = 8;

	/// <summary>Room around and between the pages, in device-independent pixels.</summary>
	public const double Gap = 24;

	/// <summary>Device-independent pixels in a point, at 100%: 96 to the inch against 72.</summary>
	public const double PixelsPerPoint = 96.0 / 72.0;

	/// <summary>The zooms the buttons step through.</summary>
	private static readonly double[] Steps = [0.25, 0.33, 0.5, 0.67, 0.75, 0.9, 1, 1.1, 1.25, 1.5, 1.75, 2, 2.5, 3, 4, 5, 6, 8];

	/// <summary>Chooses and edits elements when they're clicked and dragged.</summary>
	private readonly ICanvasEditor editor;

	/// <summary>How long to wait after a change before drawing, so typing doesn't draw every key.</summary>
	private readonly TimeSpan delay;

	/// <summary>What to draw: the design, its model, and whether it's filled.</summary>
	private CanvasView view;

	/// <summary>The view as last laid out, kept while only the zoom changes.</summary>
	private (CanvasView View, CanvasLayout Layout)? laidOut;

	/// <summary>Stops the drawing in progress when another starts.</summary>
	private CancellationTokenSource? drawing;

	/// <summary>The space the pages are shown in, in device-independent pixels.</summary>
	private (double Width, double Height) viewport;

	/// <summary>
	/// The size the keyboard last asked for, of the chosen element's own box in points, so steps taken before the
	/// pages are drawn again add up rather than start from the old size.
	/// </summary>
	private (ElementPath Path, double Width, double Height)? stepped;

	/// <summary>Device pixels in a device-independent pixel, on the screen the canvas is on.</summary>
	private double renderScaling = 1;

	/// <summary>
	/// Initialises a new instance of the <see cref="CanvasViewModel"/> class.
	/// </summary>
	/// <param name="design">The design to draw.</param>
	/// <param name="editor">Chooses and edits elements when they're clicked and dragged.</param>
	/// <param name="delay">How long to wait after a change before drawing.</param>
	public CanvasViewModel(DesignDocument design, ICanvasEditor editor, TimeSpan delay)
	{
		ArgumentNullException.ThrowIfNull(design);
		ArgumentNullException.ThrowIfNull(editor);

		this.view = new CanvasView(design, null, Filled: false);
		this.editor = editor;
		this.delay = delay;
	}

	/// <summary>Gets the pages, drawn, or none before the first drawing or when the design can't be laid out.</summary>
	[ObservableProperty]
	public partial IReadOnlyList<CanvasPage> Pages { get; private set; } = [];

	/// <summary>Gets why the design can't be laid out, or <see langword="null"/>.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(HasError))]
	public partial string? Error { get; private set; }

	/// <summary>Gets or sets how the zoom is chosen: by the user, or to fit the space.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(Zoom), nameof(ZoomText))]
	public partial CanvasFit Fit { get; set; } = CanvasFit.Width;

	/// <summary>Gets the zoom the user chose, used when <see cref="Fit"/> is <see cref="CanvasFit.None"/>.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(Zoom), nameof(ZoomText))]
	public partial double ChosenZoom { get; private set; } = 1;

	/// <summary>Gets or sets the chosen element, outlined, or <see langword="null"/>.</summary>
	[ObservableProperty]
	public partial ElementPath? Selected { get; set; }

	/// <summary>Gets or sets the elements chosen with <see cref="Selected"/>, when there are several.</summary>
	[ObservableProperty]
	public partial IReadOnlyList<ElementPath> AlsoSelected { get; set; } = [];

	/// <summary>Gets or sets the row, column or cell chosen in the selected table, or <see langword="null"/> when the
	/// element itself is chosen.</summary>
	[ObservableProperty]
	public partial OutlineTarget? SelectedPart { get; set; }

	/// <summary>Gets or sets the element under the pointer, outlined faintly, or <see langword="null"/>.</summary>
	[ObservableProperty]
	public partial ElementPath? Hovered { get; set; }

	/// <summary>
	/// Gets or sets where an element dragged from the toolbox, a tile picked up, or the keyboard's placing would go,
	/// drawn while the canvas has no drag of its own, or <see langword="null"/>.
	/// </summary>
	[ObservableProperty]
	public partial CanvasDropTarget? Pending { get; set; }

	/// <summary>Gets or sets a value indicating whether <see cref="Pending"/> is the keyboard's, so the pages scroll to show it.</summary>
	public bool PendingFromKeyboard { get; set; }

	/// <summary>
	/// Gets or sets the status line's words: where a drop or the keyboard's placing would go, or why it can't, read
	/// out by screen readers as they change (ADR 0081, D12), or <see langword="null"/>.
	/// </summary>
	[ObservableProperty]
	public partial string? Status { get; set; }

	/// <summary>Gets what the toolbox's tile picked up would place, or <see langword="null"/>.</summary>
	public NewElementSource? Held
	{
		get
		{
			return this.editor.Held;
		}
	}

	/// <summary>Gets a value indicating whether the design can't be laid out.</summary>
	public bool HasError
	{
		get
		{
			return this.Error is not null;
		}
	}

	/// <summary>Gets the zoom the pages are shown at: 1 is their printed size.</summary>
	public double Zoom
	{
		get
		{
			(double width, double height) = this.LargestPage();

			if (this.Fit == CanvasFit.None || width <= 0 || this.viewport.Width <= 0)
			{
				return this.ChosenZoom;
			}

			double across = (this.viewport.Width - (2 * CanvasViewModel.Gap)) / (width * CanvasViewModel.PixelsPerPoint);
			double down = (this.viewport.Height - (2 * CanvasViewModel.Gap)) / (height * CanvasViewModel.PixelsPerPoint);
			double fitted = this.Fit == CanvasFit.Page ? Math.Min(across, down) : across;

			return Math.Clamp(fitted, CanvasViewModel.MinZoom, CanvasViewModel.MaxZoom);
		}
	}

	/// <summary>Gets the zoom as a percentage, such as "100%".</summary>
	public string ZoomText
	{
		get
		{
			return string.Format(CultureInfo.CurrentCulture, DesignerStrings.ZoomPercent, Math.Round(this.Zoom * 100));
		}
	}

	/// <summary>Gets the width the text being typed in can have, on the pages as last drawn, or <see langword="null"/>
	/// before they're drawn for it.</summary>
	public TypingRoom? TypingRoom { get; private set; }

	/// <summary>Gets what's drawn: the design, its model, and whether it's filled.</summary>
	public CanvasView View
	{
		get
		{
			return this.view;
		}
	}

	/// <summary>
	/// Draws another design, after the delay, as it's changed.
	/// </summary>
	/// <param name="changed">The design.</param>
	public void Show(DesignDocument changed)
	{
		ArgumentNullException.ThrowIfNull(changed);

		this.Show(this.view with { Design = changed });
	}

	/// <summary>
	/// Draws another view, after the delay: another design, model, or the design filled or not (ADR 0081, D10).
	/// </summary>
	/// <param name="changed">The view.</param>
	public void Show(CanvasView changed)
	{
		ArgumentNullException.ThrowIfNull(changed);

		if (changed.IsSameAs(this.view))
		{
			return;
		}

		// At once as typing starts and ends, when the words go from the page to the text box or back
		TimeSpan wait = Equals(changed.Typing, this.view.Typing) ? this.delay : TimeSpan.Zero;
		this.view = changed;
		this.OnPropertyChanged(nameof(this.View));
		_ = this.RedrawAsync(wait);
	}

	/// <summary>
	/// Tells the canvas the space it has and the screen's scaling, which change the zoom when fitted, and the pixels
	/// drawn.
	/// </summary>
	/// <param name="width">The space's width, in device-independent pixels.</param>
	/// <param name="height">Its height.</param>
	/// <param name="scaling">Device pixels in a device-independent pixel.</param>
	public void SetViewport(double width, double height, double scaling)
	{
		bool sized = Math.Abs(width - this.viewport.Width) > 0.5 || Math.Abs(height - this.viewport.Height) > 0.5;
		bool scaled = Math.Abs(scaling - this.renderScaling) > 0.001;

		if (!sized && !scaled)
		{
			return;
		}

		double before = this.Zoom;
		this.viewport = (width, height);
		this.renderScaling = scaling > 0 ? scaling : 1;
		this.OnPropertyChanged(nameof(this.Zoom));
		this.OnPropertyChanged(nameof(this.ZoomText));

		// Drawn first when the canvas is first given its space
		if (scaled || this.laidOut is null || Math.Abs(this.Zoom - before) > 0.001)
		{
			_ = this.RedrawAsync(this.delay);
		}
	}

	/// <summary>
	/// Lays the design out again if it changed, and draws its pages at the zoom.
	/// </summary>
	/// <param name="wait">How long to wait first, for further changes that would make this drawing wasted.</param>
	/// <returns>Completes when the pages are shown, or the drawing gives way to another.</returns>
	public async Task RedrawAsync(TimeSpan wait)
	{
		this.drawing?.Cancel();
		this.drawing?.Dispose();
		CancellationTokenSource source = new CancellationTokenSource();
		this.drawing = source;
		CancellationToken token = source.Token;
		CanvasView wanted = this.view;
		double pixels = this.Zoom * CanvasViewModel.PixelsPerPoint * this.renderScaling;
		(CanvasView View, CanvasLayout Layout)? cached = this.laidOut;

		try
		{
			if (wait > TimeSpan.Zero)
			{
				await Task.Delay(wait, token).ConfigureAwait(true);
			}

			// Laying out and drawing are blocking and CPU-bound, so they're done off the UI thread
			(CanvasLayout layout, IReadOnlyList<CanvasPage> pages) = await Task.Run(
				() =>
				{
					CanvasLayout made = cached is { } kept && kept.View.IsSameAs(wanted) ? kept.Layout : CanvasLayout.LayOut(wanted);

					return (made, PageDrawer.Draw(made, pixels, token));
				},
				token).ConfigureAwait(true);

			if (token.IsCancellationRequested)
			{
				return;
			}

			double before = this.Zoom;
			this.laidOut = (wanted, layout);
			this.Error = null;
			this.TypingRoom = layout.Room;
			this.Pages = pages;

			// A new largest page changes the zoom that fits it
			this.OnPropertyChanged(nameof(this.Zoom));
			this.OnPropertyChanged(nameof(this.ZoomText));

			if (Math.Abs(this.Zoom - before) > 0.001)
			{
				_ = this.RedrawAsync(TimeSpan.Zero);
			}
		}
		catch (OperationCanceledException) when (token.IsCancellationRequested)
		{
			// Another drawing took its place
		}
		catch (Exception exception) when (exception is DocumentLayoutException or Templates.DocumentTemplateException or ArgumentException or InvalidOperationException or NotSupportedException)
		{
			if (!token.IsCancellationRequested)
			{
				this.Error = string.Format(CultureInfo.CurrentCulture, DesignerStrings.CanvasFailed, exception.Message);

				// What's being typed may not fit yet; the pages stay as they last did, with the text box on them
				if (wanted.Typing is null)
				{
					this.Pages = [];
				}
			}
		}
	}

	/// <summary>
	/// Finds the element at a point on a page: the innermost one there.
	/// </summary>
	/// <param name="pageIndex">The page, from 0.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <returns>The element's path, or <see langword="null"/> where there's none.</returns>
	public ElementPath? ElementAt(int pageIndex, double x, double y)
	{
		if (pageIndex < 0 || pageIndex >= this.Pages.Count)
		{
			return null;
		}

		return this.Pages[pageIndex].Boxes
			.Where(box => box.Contains(x, y))
			.OrderByDescending(box => box.Path.Indexes.Length)
			.ThenBy(box => box.Width * box.Height)
			.Select(box => box.Path)
			.FirstOrDefault();
	}

	/// <summary>
	/// Opens what's at a point on a page, as a double-click does: a text to type in, a picture to choose or a barcode's
	/// data.
	/// </summary>
	/// <param name="pageIndex">The page, from 0.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <returns>Whether there was something to open.</returns>
	public bool OpenAt(int pageIndex, double x, double y)
	{
		return this.ElementAt(pageIndex, x, y) is ElementPath path
			&& this.editor.Open(path, this.Pages[pageIndex].Boxes.First(box => box.Path.Equals(path) && box.Contains(x, y)).Copy, (pageIndex, x, y));
	}

	/// <summary>
	/// Opens the chosen element, as Enter does.
	/// </summary>
	/// <returns>Whether there was something to open.</returns>
	public bool OpenSelected()
	{
		return this.AlsoSelected.Count == 0 && this.Selected is ElementPath path && this.editor.Open(path, 0, null);
	}

	/// <summary>
	/// Finds where the text being typed in is.
	/// </summary>
	/// <returns>The page it was opened on, or the first it's on, from 0, and its box there, or <see langword="null"/>
	/// when it isn't on the pages as last drawn.</returns>
	public (int Page, ElementBox Box)? TypingBox()
	{
		return this.view.Typing?.FindIn(this.Pages);
	}

	/// <summary>
	/// Chooses the element at a point on a page, if there's one.
	/// </summary>
	/// <param name="pageIndex">The page, from 0.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	public void ChooseAt(int pageIndex, double x, double y)
	{
		if (this.ElementAt(pageIndex, x, y) is not ElementPath path)
		{
			return;
		}

		// In a cell's padding, the innermost element is the table, and the cell is meant
		if (this.Pages[pageIndex].CellAt(x, y) is ElementBox cell && cell.Path.Parent().Equals(path))
		{
			this.editor.ChooseCell(cell.Path);
		}
		else
		{
			this.editor.Choose(path);
		}
	}

	/// <summary>
	/// Gets every chosen element.
	/// </summary>
	/// <returns>The one chosen last, then the others.</returns>
	public IEnumerable<ElementPath> AllSelected()
	{
		return this.Selected is ElementPath path ? this.AlsoSelected.Prepend(path) : [];
	}

	/// <summary>
	/// Adds what's at a point to what's chosen, or takes it out, as a click there with Ctrl or Shift does.
	/// </summary>
	/// <param name="pageIndex">The page, from 0.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	public void ToggleAt(int pageIndex, double x, double y)
	{
		if (this.ElementAt(pageIndex, x, y) is ElementPath innermost && this.editor.ToAdd(innermost) is ElementPath path)
		{
			this.editor.Toggle(path);
		}
	}

	/// <summary>
	/// Gets a value indicating whether a point is on blank space of a page: on no element, or only on a part's top
	/// panel.
	/// </summary>
	/// <param name="pageIndex">The page, from 0.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <returns>Whether it is.</returns>
	public bool IsBlank(int pageIndex, double x, double y)
	{
		return this.ElementAt(pageIndex, x, y) is not ElementPath path || this.editor.IsPart(path);
	}

	/// <summary>
	/// Finds the elements a rectangle over the pages chooses: a panel or a table that's wholly inside it, and anything
	/// else it touches, as a text is as wide as its panel however short its words are. They're the outermost ones, never
	/// a part's top panel, as everything on the page is in it.
	/// </summary>
	/// <param name="areas">The area, as its part of each page it's on, in points from the page's left and top.</param>
	/// <returns>The elements, in the document's order.</returns>
	public IReadOnlyList<ElementPath> ElementsIn(IEnumerable<(int Page, double Left, double Top, double Right, double Bottom)> areas)
	{
		ArgumentNullException.ThrowIfNull(areas);

		// A sliver for boxes that rounding puts just past an edge
		const double slack = 0.01;

		List<ElementPath> found = [];

		foreach ((int page, double left, double top, double right, double bottom) in areas)
		{
			foreach (ElementBox box in this.Pages[page].Boxes)
			{
				bool touched = box.X <= right && box.Y <= bottom && box.X + box.Width >= left && box.Y + box.Height >= top;

				if (!touched || !OutlineTarget.Element(box.Path).Exists(this.view.Design))
				{
					continue;
				}

				ElementPath path = Decorations.ElementOf(this.view.Design, box.Path);
				bool inside = box.X >= left - slack && box.Y >= top - slack && box.X + box.Width <= right + slack && box.Y + box.Height <= bottom + slack;

				if (!this.editor.IsPart(path) && (inside || ElementTree.Children(this.view.Design.Get(path)).Count == 0))
				{
					found.Add(path);
				}
			}
		}

		return ManyElements.Independent(found.Distinct());
	}

	/// <summary>
	/// Chooses elements together, as a rectangle dragged round them does.
	/// </summary>
	/// <param name="paths">The elements.</param>
	/// <param name="add">Whether they're added to those chosen.</param>
	public void ChooseAll(IReadOnlyList<ElementPath> paths, bool add)
	{
		this.editor.ChooseAll(paths, add);
	}

	/// <summary>
	/// Gets the mark an element has in the design view: whether it repeats, or shows only when a condition holds
	/// (ADR 0081, D10). A table is marked when one of its rows is.
	/// </summary>
	/// <param name="path">The element's path.</param>
	/// <returns>The mark, or <see langword="null"/> for none, or filled.</returns>
	public string? MarkOf(ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(path);

		if (this.view.Filled)
		{
			return null;
		}

		DocumentElement element;

		try
		{
			element = this.view.Design.Get(path);
		}
		catch (ArgumentException)
		{
			return null;
		}

		IEnumerable<(string? Repeat, string? When, string? Unless)> marked = element is TableElement table
			? new[] { TableSection.Header, TableSection.Body, TableSection.Footer }.SelectMany(section => ElementTree.Rows(table, section)).Select(row => (row.Repeat, row.When, row.Unless))
			: [];
		marked = marked.Prepend((element.Repeat, element.When, element.Unless)).ToList();
		bool repeats = marked.Any(found => found.Repeat is not null);
		bool conditional = marked.Any(found => found.When is not null || found.Unless is not null);

		return (repeats, conditional) switch
		{
			(true, true)  => "\u21BB ?",
			(true, false) => "\u21BB",
			(false, true) => "?",
			_             => null,
		};
	}

	/// <summary>
	/// Gets what dragging can do to the chosen element.
	/// </summary>
	/// <returns>Its handles; none when nothing is chosen.</returns>
	public CanvasHandles SelectedHandles()
	{
		// Several are only moved together: freely when they're all placed, and to another place whatever they are
		if (this.AlsoSelected.Count > 0)
		{
			return this.HasError || this.view.Filled ? CanvasHandles.None
				: this.AllSelected().Aggregate(CanvasHandles.Move | CanvasHandles.Reorder, (all, chosen) => all & this.editor.HandlesOf(chosen));
		}

		// Filled, an element may be shown many times, or not at all, so it's dragged in the design view
		CanvasHandles handles = this.Selected is ElementPath path && !this.HasError && !this.view.Filled ? this.editor.HandlesOf(path) : CanvasHandles.None;

		// With a table's row, column or cell chosen, the columns' edges can be dragged, but not the table
		return this.SelectedPart is null ? handles : handles & CanvasHandles.Columns;
	}

	/// <summary>
	/// Gets where the chosen table's columns, or row's items, are on a page.
	/// </summary>
	/// <param name="pageIndex">The page, from 0.</param>
	/// <returns>Each column's left and width, in points, or <see langword="null"/> when a table isn't chosen, isn't
	/// on the page, or a column can't be found.</returns>
	public IReadOnlyList<(double Left, double Width)>? SelectedColumns(int pageIndex)
	{
		if (this.Selected is not ElementPath path || pageIndex < 0 || pageIndex >= this.Pages.Count
			|| this.laidOut is not { } laid || !laid.View.IsSameAs(this.view) || this.view.Filled)
		{
			return null;
		}

		try
		{
			return this.view.Design.Get(path) switch
			{
				TableElement table => TableColumns.On(table, path, this.Pages[pageIndex].Cells),
				PanelElement { Mode: PanelMode.StackHorizontally } row => RowItems.On(row, path, this.Pages[pageIndex].Boxes),
				_                  => null,
			};
		}
		catch (ArgumentException)
		{
			return null;
		}
	}

	/// <summary>
	/// Moves the chosen placed item by a little, as the arrow keys do: half a millimetre, or a tenth with Shift
	/// (ADR 0081, D12).
	/// </summary>
	/// <param name="across">How far right, in millimetres.</param>
	/// <param name="down">How far down, in millimetres.</param>
	/// <returns>Whether a placed item is chosen, and so was moved.</returns>
	public bool NudgeSelected(double across, double down)
	{
		if (!this.SelectedHandles().HasFlag(CanvasHandles.Move))
		{
			return false;
		}

		this.MoveSelected(Length.FromMillimeters(across).Points, Length.FromMillimeters(down).Points, snap: false);

		return true;
	}

	/// <summary>
	/// Moves the chosen placed item by a distance dragged.
	/// </summary>
	/// <param name="across">How far right, in points.</param>
	/// <param name="down">How far down, in points.</param>
	/// <param name="snap">Whether to snap to the grid and the other items.</param>
	public void MoveSelected(double across, double down, bool snap)
	{
		if (this.Selected is ElementPath path)
		{
			this.editor.Move(path, across, down, snap);
		}
	}

	/// <summary>
	/// Gets where the chosen placed item would snap to, moved by a distance.
	/// </summary>
	/// <param name="across">How far right, in points.</param>
	/// <param name="down">How far down, in points.</param>
	/// <returns>Where, and what it lines up with, or <see langword="null"/> when it isn't placed.</returns>
	public CanvasPreview? PreviewMove(double across, double down)
	{
		return this.Selected is ElementPath path ? this.FromChosen(path, this.editor.PreviewMove(path, across, down)) : null;
	}

	/// <summary>
	/// Gets what the chosen placed item would snap to, sized as <see cref="SizeSelected"/> does.
	/// </summary>
	/// <param name="width">Its new width, in points, or <see langword="null"/> to keep it.</param>
	/// <param name="height">Its new height, in points, or <see langword="null"/> to keep it.</param>
	/// <param name="left">How far its left edge moves, in points.</param>
	/// <param name="top">How far its top edge moves, in points.</param>
	/// <returns>Where, and what it lines up with, or <see langword="null"/> when it isn't placed.</returns>
	public CanvasPreview? PreviewSize(double? width, double? height, double left, double top)
	{
		if (this.Selected is not ElementPath path)
		{
			return null;
		}

		(double wider, double taller) = this.AroundBy(path);

		return this.FromChosen(path, this.editor.PreviewSize(path, width + wider, height + taller, left, top));
	}

	/// <summary>
	/// Sizes the chosen placed item or size element as dragged.
	/// </summary>
	/// <param name="width">Its new width, in points, or <see langword="null"/> to keep it.</param>
	/// <param name="height">Its new height, in points, or <see langword="null"/> to keep it.</param>
	/// <param name="snap">Whether to snap.</param>
	/// <param name="left">How far its left edge moved, in points, as a placed item's does from a left handle.</param>
	/// <param name="top">How far its top edge moved, in points.</param>
	public void SizeSelected(double? width, double? height, bool snap, double left = 0, double top = 0)
	{
		if (this.Selected is not ElementPath path)
		{
			return;
		}

		(double wider, double taller) = this.AroundBy(path);

		this.editor.Size(path, width + wider, height + taller, snap, left, top);
	}

	/// <summary>
	/// Gets how much bigger what's sized is than the chosen element. The handles are on the element's box; the size
	/// element around it may hold decorations as well, such as padding, so it changes by as much.
	/// </summary>
	/// <param name="path">The chosen element.</param>
	/// <returns>How much wider and taller, in points.</returns>
	private (double Wider, double Taller) AroundBy(ElementPath path)
	{
		ElementPath sized = this.editor.SizedBy(path);

		return !sized.Equals(path) && this.BoxesOf(path, sized) is (ElementBox chosen, ElementBox around)
			? (around.Width - chosen.Width, around.Height - chosen.Height)
			: (0, 0);
	}

	/// <summary>
	/// Counts a preview's lines from the chosen element's box, not the box of its decorations around it.
	/// </summary>
	/// <param name="path">The chosen element.</param>
	/// <param name="preview">The preview, or <see langword="null"/>.</param>
	/// <returns>It, with its lines moved.</returns>
	private CanvasPreview? FromChosen(ElementPath path, CanvasPreview? preview)
	{
		ElementPath wrapped = EditCommands.Wrapped(this.view.Design, path);

		if (preview is null || wrapped.Equals(path) || this.BoxesOf(path, wrapped) is not (ElementBox chosen, ElementBox around))
		{
			return preview;
		}

		(double x, double y) = (around.X - chosen.X, around.Y - chosen.Y);

		return preview with
		{
			Guides = preview.Guides.Select(guide => guide.IsUpright
				? guide with { At = guide.At + x, From = guide.From + y, To = guide.To + y }
				: guide with { At = guide.At + y, From = guide.From + x, To = guide.To + x }).ToList(),
		};
	}

	/// <summary>
	/// Describes the size the chosen element would have, for the status line and beside the pointer while a handle is
	/// dragged (ADR 0081, D7 as amended on 2026-12-19): what's sized, and its width, height or both.
	/// </summary>
	/// <param name="width">The chosen element's own new width, in points, or <see langword="null"/> if it keeps it.</param>
	/// <param name="height">Its new height, in points, or <see langword="null"/>.</param>
	/// <param name="snap">Whether it snaps, so the size is shown to the millimetre.</param>
	/// <returns>The description, such as "Size around Image: 40 × 25 mm", or <see langword="null"/> when nothing's
	/// chosen.</returns>
	public string? DescribeSize(double? width, double? height, bool snap)
	{
		if (this.Selected is not ElementPath path || (width is null && height is null))
		{
			return null;
		}

		DesignDocument design = this.view.Design;
		ElementPath sized = this.editor.SizedBy(path);
		(double wider, double taller) = this.AroundBy(path);
		width += wider;
		height += taller;

		string label = DropPlaces.Label(design.Get(path));
		bool own = design.Get(sized) is SizeElement || Panels.HoldsPlaced(design, path);

		string what = !sized.Equals(path)
			? DesignerStrings.FormatSizingAround(label)
			: own ? label : DesignerStrings.FormatSizingNew(label);

		string millimetres(double points)
		{
			double value = Length.FromPoints(points).Millimeters;

			return (snap ? Math.Round(value) : Math.Round(value, 1)).ToString("0.#", CultureInfo.CurrentCulture);
		}

		// A row's height is the least it has
		bool least = Panels.IsRow(design.Get(path));

		return (width, height) switch
		{
			(double across, double down) => least ? DesignerStrings.FormatSizingBothLeast(what, millimetres(across), millimetres(down)) : DesignerStrings.FormatSizingBoth(what, millimetres(across), millimetres(down)),
			(double across, null)        => DesignerStrings.FormatSizingWidth(what, millimetres(across)),
			(null, double down)          => least ? DesignerStrings.FormatSizingLeast(what, millimetres(down)) : DesignerStrings.FormatSizingHeight(what, millimetres(down)),
			_                            => null,
		};
	}

	/// <summary>
	/// Sizes the chosen element by a little, as Ctrl+Shift with the arrow keys does (ADR 0081, D12): its own box
	/// grows or shrinks, and the status line says the size it now has.
	/// </summary>
	/// <param name="wider">How much wider, in millimetres; negative for narrower.</param>
	/// <param name="taller">How much taller, in millimetres.</param>
	/// <returns>Whether the chosen element can be sized so, and was.</returns>
	public bool StepSizeSelected(double wider, double taller)
	{
		CanvasHandles handles = this.SelectedHandles();

		if (this.Selected is not ElementPath path
			|| (wider != 0 && !handles.HasFlag(CanvasHandles.Width))
			|| (taller != 0 && !handles.HasFlag(CanvasHandles.Height)))
		{
			return false;
		}

		// A fit-inside image is sized in proportion: Up and Down by its height, which its width follows
		double? proportions = this.SelectedProportions();

		if (proportions is double tall && taller != 0)
		{
			wider = taller / tall;
			taller = 0;
		}

		// Until the pages are drawn again, the size last asked for is the one to step from
		bool drawn = this.laidOut is { } laid && laid.View.IsSameAs(this.view);

		(double Width, double Height)? from = this.stepped is { } last && last.Path.Equals(path) && !drawn
			? (last.Width, last.Height)
			: this.Pages.SelectMany(page => page.Boxes).FirstOrDefault(box => box.Path.Equals(path)) is ElementBox box ? (box.Width, box.Height) : null;

		if (from is not (double width, double height))
		{
			return false;
		}

		// The width stops where there's no more room, and says so
		(double leastWidth, double mostWidth) = this.SelectedWidthRange();
		double? newWidth = wider != 0 ? Math.Clamp(width + Length.FromMillimeters(wider).Points, leastWidth, Math.Max(leastWidth, mostWidth)) : null;
		double? newHeight = taller != 0 ? Math.Max(Length.FromMillimeters(1).Points, height + Length.FromMillimeters(taller).Points) : null;

		if (newWidth is double stopped && Math.Abs(stopped - width) < 0.01)
		{
			this.Status = wider > 0 ? DesignerStrings.SizingNoWider : DesignerStrings.SizingNoNarrower;

			return true;
		}

		string? said = this.DescribeSize(newWidth, proportions is double ratio && newWidth is double across ? across * ratio : newHeight, snap: false);
		this.SizeSelected(newWidth, newHeight, snap: false);

		// A new size element around it moves the element one level down, where it's chosen still
		this.stepped = (this.Selected ?? path, newWidth ?? width, newHeight ?? height);
		this.Status = said;

		return true;
	}

	/// <summary>
	/// Gets how far an edge between the chosen table's columns, or row's items, can go before either side is narrower
	/// than what's in it needs.
	/// </summary>
	/// <param name="widths">Each column's or item's width as laid out, in points.</param>
	/// <param name="edge">The edge, after the one of this index.</param>
	/// <returns>How far left, as a negative distance, and right, in points, or <see langword="null"/> when a table
	/// or row isn't chosen.</returns>
	public (double Left, double Right)? SelectedEdgeRange(IReadOnlyList<double> widths, int edge)
	{
		ArgumentNullException.ThrowIfNull(widths);

		double[]? least = this.Selected is ElementPath path ? this.view.Design.Get(path) switch
		{
			PanelElement { Mode: PanelMode.StackHorizontally } row => WidthLimits.OfItems(row),
			TableElement table => WidthLimits.OfColumns(table),
			_                  => null,
		} : null;

		return least is not null && least.Length == widths.Count && edge >= 0 && edge < widths.Count - 1
			? WidthLimits.EdgeRange(widths, least, edge)
			: null;
	}

	/// <summary>
	/// Gets the least and most width the chosen element's own box can be sized to: what's in the size around it
	/// needs, and the space that size is in, as far as the canvas knows it (ADR 0081, D7 as amended on 2026-12-19).
	/// </summary>
	/// <returns>The widths, in points; the most is infinite where the space isn't known, as in a table's cell or for a
	/// placed item.</returns>
	public (double Least, double Most) SelectedWidthRange()
	{
		double least = Length.FromMillimeters(1).Points;

		if (this.Selected is not ElementPath path || Panels.HoldsPlaced(this.view.Design, path))
		{
			return (least, double.PositiveInfinity);
		}

		DesignDocument design = this.view.Design;
		ElementPath sized = this.editor.SizedBy(path);
		double around = !sized.Equals(path) && this.BoxesOf(path, sized) is (ElementBox chosen, ElementBox box) ? box.Width - chosen.Width : 0;

		// The size's least is what's in it needs; when there's no size yet, one is made around the element
		DocumentElement content = design.Get(sized) is SizeElement size ? size.Content : design.Get(path);
		double leastSized = Math.Max(least, WidthLimits.Of(content));
		double mostSized = this.SpaceOf(sized) ?? double.PositiveInfinity;

		return (Math.Max(least, leastSized - around), Math.Max(least, mostSized - around));
	}

	/// <summary>
	/// Takes the chosen element's width or height away, as a double-click on its handle does.
	/// </summary>
	/// <param name="width">Whether to take its width away.</param>
	/// <param name="height">Whether to take its height away.</param>
	/// <returns>Whether it had any of them.</returns>
	public bool UnsizeSelected(bool width, bool height)
	{
		return this.Selected is ElementPath path
			&& this.editor.Unsize(path, width, height);
	}

	/// <summary>
	/// Gets what stays put as the chosen element is sized, across and down: 0 its left or top edge, 1 its right or
	/// bottom, ½ its middle. An element that flows keeps to its alignment, filling its space counting as the left; a
	/// placed item has a place of its own, so the edge opposite the handle stays put (ADR 0081, D7 as amended on
	/// 2026-12-20).
	/// </summary>
	/// <param name="fromLeft">Whether the handle is on the left.</param>
	/// <param name="fromTop">Whether the handle is on the top.</param>
	/// <returns>What stays put.</returns>
	public (double X, double Y) SelectedAnchor(bool fromLeft, bool fromTop)
	{
		if (this.Selected is not ElementPath path || this.SelectedHandles().HasFlag(CanvasHandles.Move))
		{
			return (fromLeft ? 1 : 0, fromTop ? 1 : 0);
		}

		DesignDocument design = this.view.Design;

		double across = Alignments.Across(design, path) switch
		{
			ElementAlignment.Centre => 0.5,
			ElementAlignment.Right  => 1,
			_                       => 0,
		};

		double down = Alignments.Down(design, path) switch
		{
			VerticalAlignment.Middle => 0.5,
			VerticalAlignment.Bottom => 1,
			_                        => 0,
		};

		return (across, down);
	}

	/// <summary>
	/// Gets the chosen element's proportions, height over width, when it's a fit-inside image with a picture, which
	/// its corners keep (ADR 0081, D7 as amended on 2026-12-20).
	/// </summary>
	/// <returns>The proportions, or <see langword="null"/>.</returns>
	public double? SelectedProportions()
	{
		return this.Selected is ElementPath path
			&& this.view.Design.Get(path) is ImageElement { Image: DocumentImage picture } image
			&& DocumentDesignerViewModel.KeepsProportions(image)
			? (double)picture.PixelHeight / picture.PixelWidth
			: null;
	}

	/// <summary>
	/// Gets an element's size on the first page it's on.
	/// </summary>
	/// <param name="path">The element.</param>
	/// <returns>Its width and height, in points, or <see langword="null"/> where it isn't laid out.</returns>
	public (double Width, double Height)? SizeOf(ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(path);

		return this.Pages.SelectMany(page => page.Boxes).FirstOrDefault(box => box.Path.Equals(path)) is ElementBox box ? (box.Width, box.Height) : null;
	}

	/// <summary>
	/// Gets where each of a panel's items is, on the first page the panel is on (ADR 0081, D7 as amended on 2026-12-20,
	/// the Panel). An item repeated is all its repetitions there.
	/// </summary>
	/// <param name="path">The panel.</param>
	/// <returns>Each item's left and top from the panel's, and its width and height, in points, <see langword="null"/>
	/// for one shown on no page; or <see langword="null"/> where the panel isn't laid out, or an item is only on another
	/// page.</returns>
	public IReadOnlyList<(double X, double Y, double Width, double Height)?>? PlacesIn(ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(path);

		if (this.view.Design.Get(path) is not PanelElement panel
			|| this.Pages.FirstOrDefault(page => page.Boxes.Any(box => box.Path.Equals(path))) is not CanvasPage page)
		{
			return null;
		}

		ElementBox whole = page.Boxes.First(box => box.Path.Equals(path));
		(double X, double Y, double Width, double Height)?[] places = new (double, double, double, double)?[panel.Items.Count];

		for (int index = 0; index < places.Length; index++)
		{
			ElementPath item = path.Child(index);

			// Only in this one, where the panel itself is repeated
			ElementBox[] boxes = page.Boxes
				.Where(box => box.Path.Equals(item) && box.X >= whole.X - 0.01 && box.Y >= whole.Y - 0.01 && box.Y <= whole.Y + whole.Height + 0.01 && box.X <= whole.X + whole.Width + 0.01)
				.ToArray();

			if (boxes.Length > 0)
			{
				double left = boxes.Min(box => box.X);
				double top = boxes.Min(box => box.Y);
				places[index] = (left - whole.X, top - whole.Y, boxes.Max(box => box.X + box.Width) - left, boxes.Max(box => box.Y + box.Height) - top);
			}
			else if (this.Pages.Any(other => other.Boxes.Any(box => box.Path.Equals(item))))
			{
				return null;
			}
		}

		return places;
	}

	/// <summary>
	/// Gets how wide an element's item is on the page, where it's in a row (ADR 0081, VD-8 step 1).
	/// </summary>
	/// <param name="path">The element, with its decorations.</param>
	/// <returns>The width, in points, or <see langword="null"/> where it isn't in a row or isn't laid out.</returns>
	public double? WidthInRow(ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(path);

		return !path.IsRoot && Panels.IsRow(this.view.Design.Get(path.Parent())) ? this.SpaceOf(path) : null;
	}

	/// <summary>
	/// Gets how wide a table's column is on the page.
	/// </summary>
	/// <param name="path">The table.</param>
	/// <param name="column">The column's index.</param>
	/// <returns>The width, in points, or <see langword="null"/> where it isn't laid out.</returns>
	public double? WidthOfColumn(ElementPath path, int column)
	{
		ArgumentNullException.ThrowIfNull(path);

		return this.view.Design.Get(path) is TableElement table && column < table.Columns.Count
			? this.Pages.Select(page => TableColumns.On(table, path, page.Cells)).FirstOrDefault(columns => columns is not null)?[column].Width
			: null;
	}

	/// <summary>
	/// Finds where the chosen row, column or cell of a table is on a page.
	/// </summary>
	/// <param name="pageIndex">The page.</param>
	/// <returns>Its places.</returns>
	public IReadOnlyList<ElementBox> SelectedPartOn(int pageIndex)
	{
		return this.SelectedPart is OutlineTarget part && part.Exists(this.view.Design)
			? TableParts.On((TableElement)this.view.Design.Get(part.Path!), part, this.Pages[pageIndex])
			: [];
	}

	/// <summary>
	/// Gets the width of the space an element is laid out in: its row item's, or what holds it, less any padding or
	/// border.
	/// </summary>
	/// <param name="path">The element.</param>
	/// <returns>The width, in points, or <see langword="null"/> where the canvas doesn't know it, as for a part's top
	/// element, one in a table's cell or a placed item.</returns>
	private double? SpaceOf(ElementPath path)
	{
		if (path.IsRoot)
		{
			return null;
		}

		ElementPath parentPath = path.Parent();
		DocumentElement parent = this.view.Design.Get(parentPath);

		foreach (CanvasPage page in this.Pages)
		{
			if (page.Boxes.FirstOrDefault(box => box.Path.Equals(parentPath)) is not ElementBox box)
			{
				continue;
			}

			return parent switch
			{
				PanelElement { Mode: PanelMode.StackHorizontally } row when RowItems.On(row, parentPath, page.Boxes) is { } items => items[path.Indexes[^1]].Width,
				PanelElement { Mode: PanelMode.StackHorizontally }                        => null,
				TableElement or PanelElement { Mode: PanelMode.Absolute }                 => null,
				PanelElement flow when Panels.IsFlowing(flow)                             => Panels.PlacedWidthOf(flow.Items[path.Indexes[^1]])?.Points ?? box.Width,
				PaddingElement padding                                                    => box.Width - padding.Padding.Horizontal.Points,
				BorderElement border                                                      => box.Width - border.Thickness.Horizontal.Points,
				_                                                                         => box.Width,
			};
		}

		return null;
	}

	/// <summary>
	/// Gets two elements' boxes on the first page that shows both.
	/// </summary>
	/// <param name="path">The one element.</param>
	/// <param name="other">The other.</param>
	/// <returns>Their boxes, or <see langword="null"/> when no page shows both.</returns>
	private (ElementBox Box, ElementBox Other)? BoxesOf(ElementPath path, ElementPath other)
	{
		foreach (CanvasPage page in this.Pages)
		{
			if (page.Boxes.FirstOrDefault(box => box.Path.Equals(path)) is ElementBox box
				&& page.Boxes.FirstOrDefault(found => found.Path.Equals(other)) is ElementBox found)
			{
				return (box, found);
			}
		}

		return null;
	}

	/// <summary>
	/// Finds where the chosen elements would go if dropped at a point: to a place in the tree (ADR 0081, D7 as amended
	/// on 2026-12-18), or into a panel with absolute positioning, where they're let go (step 4 of 2026-12-26).
	/// </summary>
	/// <param name="pageIndex">The page, from 0.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <param name="copying">Whether a copy would go there, so the element's own place counts.</param>
	/// <param name="edge">How near an element's edge counts as beside it, in points.</param>
	/// <param name="from">Where the drag started: the page, and in points from its left and top.</param>
	/// <param name="snap">Whether what goes into a panel with absolute positioning snaps.</param>
	/// <returns>Where they would go, or <see langword="null"/> with why, if there's something to say; both
	/// <see langword="null"/> when what's chosen can't be dragged elsewhere, or while the pages shown are of the design
	/// before an edit.</returns>
	public (CanvasDropTarget? Target, string? Why) DropAt(int pageIndex, double x, double y, bool copying, double edge, (int Page, double X, double Y) from = default, bool snap = true)
	{
		if (this.Selected is not ElementPath path || !this.SelectedHandles().HasFlag(CanvasHandles.Reorder)
			|| this.laidOut is not { } laid || !laid.View.IsSameAs(this.view))
		{
			return (null, null);
		}

		List<ElementPath> dragged = this.Dragged();

		if (DropFinder.FindMoved(this.view.Design, this.Pages, pageIndex, x, y, dragged, copying, edge) is not CanvasDropTarget target)
		{
			return (null, DropFinder.Refusal(this.view.Design, this.Pages, pageIndex, x, y, dragged));
		}

		if (target.Kind != CanvasDropKind.At)
		{
			return (target, null);
		}

		(CanvasLanding? landing, string? why) = this.editor.LandingAt(path, target, from, copying, snap);

		return landing is null ? (null, why) : (target with { Landing = landing }, null);
	}

	/// <summary>
	/// Gets a value indicating whether the chosen placed items, dragged to a point, stay in their panel, where they move
	/// freely, rather than going somewhere else.
	/// </summary>
	/// <param name="pageIndex">The page the point is on, from 0.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <returns>Whether they stay.</returns>
	public bool StaysInPanel(int pageIndex, double x, double y)
	{
		// Of several in different panels, the pointer may be holding any one
		return this.laidOut is not { } laid
			|| !laid.View.IsSameAs(this.view)
			|| this.AllSelected().Any(path => !Panels.HoldsPlaced(this.view.Design, path) || DropFinder.Stays(this.view.Design, this.Pages, pageIndex, x, y, path));
	}

	/// <summary>
	/// Gets what a drag of the chosen elements moves.
	/// </summary>
	/// <returns>Them, with their decorations.</returns>
	private List<ElementPath> Dragged()
	{
		return this.AllSelected().Select(path => EditCommands.Wrapped(this.view.Design, path)).ToList();
	}

	/// <summary>
	/// Finds where a new element dropped at a point would go, or why it can't go there.
	/// </summary>
	/// <param name="source">What it's made from: a kind of element, or a saved block.</param>
	/// <param name="pageIndex">The page the point is on, from 0.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <param name="edge">How near an element's edge counts as beside it, in points.</param>
	/// <returns>Where, or <see langword="null"/> with why; both <see langword="null"/> off every element, and while the
	/// pages shown are of the design before an edit.</returns>
	public (CanvasDropTarget? Target, string? Why) NewDropAt(NewElementSource source, int pageIndex, double x, double y, double edge)
	{
		if (this.laidOut is not { } laid || !laid.View.IsSameAs(this.view))
		{
			return (null, null);
		}

		if (DropFinder.FindNew(this.view.Design, this.Pages, pageIndex, x, y, edge) is not CanvasDropTarget target)
		{
			return (null, DropFinder.Refusal(this.view.Design, this.Pages, pageIndex, x, y, []));
		}

		return this.editor.WhyNotNew(source, target) is string why ? (null, why) : (target, null);
	}

	/// <summary>
	/// Says where a drop goes, for the status line.
	/// </summary>
	/// <param name="target">Where.</param>
	/// <returns>The words.</returns>
	public string Describe(CanvasDropTarget target)
	{
		ArgumentNullException.ThrowIfNull(target);

		return DropPlaces.Describe(this.view.Design, target.Into, target.Index, atPoint: target.Kind == CanvasDropKind.At);
	}

	/// <summary>
	/// Finds where to draw a place in the tree, for the keyboard's placing.
	/// </summary>
	/// <param name="into">The container.</param>
	/// <param name="index">Where in its list.</param>
	/// <returns>The target, or <see langword="null"/> when it isn't drawn, or the pages are of an earlier design.</returns>
	public CanvasDropTarget? Show(ElementPath into, int index)
	{
		return this.laidOut is { } laid && laid.View.IsSameAs(this.view) ? DropFinder.Show(this.view.Design, this.Pages, into, index) : null;
	}

	/// <summary>
	/// Puts a new element where a drop goes, as a tile dragged from the toolbox, or picked up and clicked here, does.
	/// </summary>
	/// <param name="source">What it's made from: a kind of element, or a saved block.</param>
	/// <param name="target">Where.</param>
	/// <param name="snap">Whether a placed item snaps.</param>
	/// <param name="picture">A new image's picture, as a file dropped on the pages gives, or <see langword="null"/>.</param>
	/// <returns>Whether it was put there.</returns>
	public bool PlaceNew(NewElementSource source, CanvasDropTarget target, bool snap, DocumentImage? picture = null)
	{
		ArgumentNullException.ThrowIfNull(target);

		return this.editor.PlaceNew(source, target, snap, picture);
	}

	/// <summary>
	/// Puts down the toolbox's tile picked up, placing nothing.
	/// </summary>
	public void PutDown()
	{
		this.editor.PutDown();
	}

	/// <summary>
	/// Moves the chosen element, or puts a copy of it, where a drop goes.
	/// </summary>
	/// <param name="target">Where.</param>
	/// <param name="copy">Whether to copy it.</param>
	public void ReorderSelected(CanvasDropTarget target, bool copy)
	{
		ArgumentNullException.ThrowIfNull(target);

		if (target.Landing is CanvasLanding landing)
		{
			this.editor.Land(landing);
		}
		else if (this.Selected is ElementPath path)
		{
			this.editor.Reorder(path, target.Into, target.Index, copy);
		}
	}

	/// <summary>
	/// Moves the edge between two of the chosen table's columns, or row's items, as dragged.
	/// </summary>
	/// <param name="widths">Each column's width as laid out, in points.</param>
	/// <param name="edge">The edge, after the column of this index.</param>
	/// <param name="by">How far, in points.</param>
	public void MoveSelectedColumnEdge(IReadOnlyList<double> widths, int edge, double by)
	{
		if (this.Selected is ElementPath path)
		{
			this.editor.MoveColumnEdge(path, widths, edge, by);
		}
	}

	/// <summary>
	/// Zooms in to the next step.
	/// </summary>
	[RelayCommand]
	private void ZoomIn()
	{
		double zoom = this.Zoom;
		this.SetZoom(CanvasViewModel.Steps.FirstOrDefault(step => step > zoom + 0.001, CanvasViewModel.MaxZoom));
	}

	/// <summary>
	/// Zooms out to the step before.
	/// </summary>
	[RelayCommand]
	private void ZoomOut()
	{
		double zoom = this.Zoom;
		this.SetZoom(CanvasViewModel.Steps.LastOrDefault(step => step < zoom - 0.001, CanvasViewModel.MinZoom));
	}

	/// <summary>
	/// Shows the pages at their printed size.
	/// </summary>
	[RelayCommand]
	private void ActualSize()
	{
		this.SetZoom(1);
	}

	/// <summary>
	/// Fits the widest page's width to the space, as the space changes.
	/// </summary>
	[RelayCommand]
	private void FitWidth()
	{
		this.Fit = CanvasFit.Width;
		_ = this.RedrawAsync(TimeSpan.Zero);
	}

	/// <summary>
	/// Fits the largest page in the space, as the space changes.
	/// </summary>
	[RelayCommand]
	private void FitPage()
	{
		this.Fit = CanvasFit.Page;
		_ = this.RedrawAsync(TimeSpan.Zero);
	}

	/// <summary>
	/// Sets the zoom the user chose, within its limits, and draws the pages at it.
	/// </summary>
	/// <param name="zoom">The zoom.</param>
	private void SetZoom(double zoom)
	{
		this.ChosenZoom = Math.Clamp(zoom, CanvasViewModel.MinZoom, CanvasViewModel.MaxZoom);
		this.Fit = CanvasFit.None;
		_ = this.RedrawAsync(TimeSpan.Zero);
	}

	/// <summary>
	/// Gets the size of the widest and of the tallest page, in points.
	/// </summary>
	/// <returns>The largest width and height, or zeros before the first drawing.</returns>
	private (double Width, double Height) LargestPage()
	{
		if (this.Pages.Count > 0)
		{
			return (this.Pages.Max(page => page.Width), this.Pages.Max(page => page.Height));
		}

		PageSettings page = this.view.Design.Page;

		// How long a roll's page is isn't known until it's laid out, so it's square until then
		return (page.Width.Points, page.IsRoll ? page.Width.Points : page.Height.Points);
	}
}
