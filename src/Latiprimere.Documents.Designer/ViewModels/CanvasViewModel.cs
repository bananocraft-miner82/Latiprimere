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

	/// <summary>Gets or sets the element under the pointer, outlined faintly, or <see langword="null"/>.</summary>
	[ObservableProperty]
	public partial ElementPath? Hovered { get; set; }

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

		this.view = changed;
		this.OnPropertyChanged(nameof(this.View));
		_ = this.RedrawAsync(this.delay);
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
				this.Pages = [];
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
	/// Chooses the element at a point on a page, if there's one.
	/// </summary>
	/// <param name="pageIndex">The page, from 0.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	public void ChooseAt(int pageIndex, double x, double y)
	{
		if (this.ElementAt(pageIndex, x, y) is ElementPath path)
		{
			this.editor.Choose(path);
		}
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
		// Filled, an element may be shown many times, or not at all, so it's dragged in the design view
		return this.Selected is ElementPath path && !this.HasError && !this.view.Filled ? this.editor.HandlesOf(path) : CanvasHandles.None;
	}

	/// <summary>
	/// Gets where the chosen table's columns are on a page.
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
			return this.view.Design.Get(path) is TableElement table ? TableColumns.On(table, path, this.Pages[pageIndex].Boxes) : null;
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
	/// Sizes the chosen placed item or size element as dragged.
	/// </summary>
	/// <param name="width">Its new width, in points, or <see langword="null"/> to keep it.</param>
	/// <param name="height">Its new height, in points, or <see langword="null"/> to keep it.</param>
	/// <param name="snap">Whether to snap.</param>
	public void SizeSelected(double? width, double? height, bool snap)
	{
		if (this.Selected is ElementPath path)
		{
			this.editor.Size(path, width, height, snap);
		}
	}

	/// <summary>
	/// Finds where the chosen element would go in the tree if dropped at a point, as dragging a flowing element on the
	/// canvas does (ADR 0081, D7 as amended on 2026-12-18).
	/// </summary>
	/// <param name="pageIndex">The page, from 0.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <param name="copying">Whether a copy would go there, so the element's own place counts.</param>
	/// <param name="edge">How near an element's edge counts as beside it, in points.</param>
	/// <returns>Where it would go, or <see langword="null"/> where it can't, when the chosen element doesn't flow,
	/// or while the pages shown are of the design before an edit.</returns>
	public CanvasDropTarget? DropAt(int pageIndex, double x, double y, bool copying, double edge)
	{
		if (this.Selected is not ElementPath path || !this.SelectedHandles().HasFlag(CanvasHandles.Reorder)
			|| this.laidOut is not { } laid || !laid.View.IsSameAs(this.view))
		{
			return null;
		}

		return DropFinder.Find(this.view.Design, this.Pages, pageIndex, x, y, path, copying, edge);
	}

	/// <summary>
	/// Moves the chosen element, or puts a copy of it, where a drop goes.
	/// </summary>
	/// <param name="target">Where.</param>
	/// <param name="copy">Whether to copy it.</param>
	public void ReorderSelected(CanvasDropTarget target, bool copy)
	{
		ArgumentNullException.ThrowIfNull(target);

		if (this.Selected is ElementPath path)
		{
			this.editor.Reorder(path, target.Into, target.Index, copy);
		}
	}

	/// <summary>
	/// Moves the edge between two of the chosen table's columns as dragged.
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

		return (this.view.Design.Page.Width.Points, this.view.Design.Page.Height.Points);
	}
}
