using CommunityToolkit.Mvvm.Input;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <content>
/// Aligning and spacing the chosen elements, and where placed items snap to as they're dragged, in their panel and into
/// another (ADR 0081 as amended on 2026-12-26, steps 3 and 4).
/// </content>
internal sealed partial class DocumentDesignerViewModel
{
	/// <summary>Where the elements of a document land, for the last one asked about, as a drag asks many times.</summary>
	private (DesignDocument Document, IReadOnlyList<CanvasPage> Pages)? measured;

	/// <summary>The last answer to how elements would land in a panel, as a drag asks many times.</summary>
	private (DesignDocument Document, IReadOnlyList<ElementPath> Moving, ElementPath Primary, ElementPath Into, bool Copying, Landing? Landing, string? Why)? landed;

	/// <summary>Gets a value indicating whether what's chosen can be aligned, so the toolbar shows how.</summary>
	public bool CanBeAligned
	{
		get
		{
			return this.CanArrange(Arrangement.Left);
		}
	}

	/// <summary>Gets a value indicating whether what's chosen can be made the same size, or spaced once there are
	/// enough, so the toolbar shows how.</summary>
	public bool CanBeSpaced
	{
		get
		{
			return this.CanArrange(Arrangement.SameWidth);
		}
	}

	/// <inheritdoc/>
	public CanvasPreview? PreviewMove(ElementPath path, double across, double down)
	{
		ArgumentNullException.ThrowIfNull(path);

		return this.Moved(path, across, down, snap: true) is (double x, double y, IReadOnlyList<SnapGuide> guides)
			? this.Preview(path, new PlacedBox(x, y, 0, 0), new PlacedBox(0, 0, 0, 0), guides)
			: null;
	}

	/// <inheritdoc/>
	public CanvasPreview? PreviewSize(ElementPath path, double? width, double? height, double left, double top)
	{
		ArgumentNullException.ThrowIfNull(path);

		return this.Sized(path, width, height, snap: true, left, top) is (PlacedBox sized, IReadOnlyList<SnapGuide> guides)
			? this.Preview(path, sized, this.BoxOf(path), guides)
			: null;
	}

	/// <inheritdoc/>
	public (CanvasLanding? Landing, string? Why) LandingAt(ElementPath path, CanvasDropTarget target, (int Page, double X, double Y) from, bool copying, bool snap)
	{
		ArgumentNullException.ThrowIfNull(path);
		ArgumentNullException.ThrowIfNull(target);

		(Landing? landing, string? why) = this.LandingIn(path, target, copying);

		if (landing is null)
		{
			return (null, why);
		}

		(double left, double top) = (target.Container.X, target.Container.Y);
		(IReadOnlyList<PlacedBox?> places, IReadOnlyList<SnapGuide> guides) = landing.At(target.X1 - left, target.Y1 - top, from, snap);

		return (new CanvasLanding(
			landing,
			places,
			places.OfType<PlacedBox>().Select(box => (left + points(box.X), top + points(box.Y), points(box.Width), points(box.Height))).ToList(),
			guides.Select(guide => guide.IsUpright
				? new SnapGuide(true, left + points(guide.At), top + points(guide.From), top + points(guide.To))
				: new SnapGuide(false, top + points(guide.At), left + points(guide.From), left + points(guide.To))).ToList()), null);

		static double points(double millimetres)
		{
			return Length.FromMillimeters(millimetres).Points;
		}
	}

	/// <inheritdoc/>
	public void Land(CanvasLanding landing)
	{
		ArgumentNullException.ThrowIfNull(landing);

		this.EditOnPages(_ => landing.Elements.Put(landing.Places));
	}

	/// <summary>
	/// Measures elements dragged into a panel with absolute positioning, once for each panel they're over.
	/// </summary>
	/// <param name="path">The element dragged.</param>
	/// <param name="target">The panel.</param>
	/// <param name="copying">Whether they're copied.</param>
	/// <returns>Them, or <see langword="null"/> with why they can't go there.</returns>
	private (Landing? Landing, string? Why) LandingIn(ElementPath path, CanvasDropTarget target, bool copying)
	{
		IReadOnlyList<ElementPath> moving = this.MovedWith(path);

		if (this.landed is { } last && ReferenceEquals(last.Document, this.Document) && last.Copying == copying && last.Into.Equals(target.Into)
			&& last.Primary.Equals(path) && last.Moving.SequenceEqual(moving))
		{
			return (last.Landing, last.Why);
		}

		Landing? landing = null;
		string? why;

		try
		{
			landing = new Landing(this.Document, moving, path, target.Into, target.Index, copying, this.MeasuredPages());
			why = landing.WhyNot;
		}
		catch (Exception exception) when (exception is ArgumentException or FormatException or InvalidOperationException)
		{
			why = exception.Message;
		}

		landing = why is null ? landing : null;
		this.landed = (this.Document, moving, path, target.Into, copying, landing, why);

		return (landing, why);
	}

	/// <summary>
	/// Gets the words for elements arranged in a way.
	/// </summary>
	/// <param name="arrangement">The way.</param>
	/// <param name="name">The element's name, or how many there are.</param>
	/// <returns>The words.</returns>
	private static string Said(Arrangement arrangement, string name)
	{
		return arrangement switch
		{
			Arrangement.Left        => DesignerStrings.FormatArrangedLeft(name),
			Arrangement.Centre      => DesignerStrings.FormatArrangedCentre(name),
			Arrangement.Right       => DesignerStrings.FormatArrangedRight(name),
			Arrangement.Fill        => DesignerStrings.FormatArrangedFill(name),
			Arrangement.Top         => DesignerStrings.FormatArrangedTop(name),
			Arrangement.Middle      => DesignerStrings.FormatArrangedMiddle(name),
			Arrangement.Bottom      => DesignerStrings.FormatArrangedBottom(name),
			Arrangement.SpaceAcross => DesignerStrings.FormatArrangedSpaceAcross(name),
			Arrangement.SpaceDown   => DesignerStrings.FormatArrangedSpaceDown(name),
			Arrangement.SameWidth   => DesignerStrings.FormatArrangedSameWidth(name),
			_                       => DesignerStrings.FormatArrangedSameHeight(name)
		};
	}

	/// <summary>
	/// Gets whether what's chosen can be arranged in a way.
	/// </summary>
	/// <param name="arrangement">The way.</param>
	/// <returns>Whether it can.</returns>
	private bool CanArrange(Arrangement arrangement)
	{
		// While the outline takes in an edit, it may still say something is chosen that's gone
		return this.AreElementsChosen() && this.ChosenElements.All(path => OutlineTarget.Element(path).Exists(this.Document)) && Arranging.Can(this.Document, this.ChosenElements, arrangement);
	}

	/// <summary>
	/// Aligns, spaces or sizes the chosen elements, and says so on the status line.
	/// </summary>
	/// <param name="arrangement">The way.</param>
	[RelayCommand(CanExecute = nameof(CanArrange))]
	private void Arrange(Arrangement arrangement)
	{
		if (!this.CanArrange(arrangement))
		{
			return;
		}

		IReadOnlyList<ElementPath> chosen = this.ChosenElements;
		ElementPath primary = this.ChosenTarget.Path!;
		string name = this.ChosenName();

		string? error = this.EditOnPages(document => Arranging.Arrange(document, chosen, primary, arrangement, this.PanelAt));

		// Why not is said there too, as the pages themselves don't change
		this.EditError = null;
		this.Canvas.Status = error ?? DocumentDesignerViewModel.Said(arrangement, name);
	}

	/// <summary>
	/// Reads a panel with absolute positioning, its items as big as they're laid out.
	/// </summary>
	/// <param name="path">The panel.</param>
	/// <returns>The panel.</returns>
	private PlacedPanel PanelAt(ElementPath path)
	{
		return PlacedPanel.Of(this.Document, path, this.MeasuredPages());
	}

	/// <summary>
	/// Gets where the document's elements land, laying it out once for each edit.
	/// </summary>
	/// <returns>Its pages, or none when it can't be laid out.</returns>
	private IReadOnlyList<CanvasPage> MeasuredPages()
	{
		if (this.measured is not { } known || !ReferenceEquals(known.Document, this.Document))
		{
			known = (this.Document, CanvasLayout.Measure(this.Document));
			this.measured = known;
		}

		return known.Pages;
	}

	/// <summary>
	/// Gets where a placed item is in its panel.
	/// </summary>
	/// <param name="path">The item's element.</param>
	/// <returns>Its box.</returns>
	private PlacedBox BoxOf(ElementPath path)
	{
		ElementPath wrapped = EditCommands.Wrapped(this.Document, path);

		return this.PanelAt(wrapped.Parent()).Items[wrapped.Indexes[^1]]!.Value;
	}

	/// <summary>
	/// Finds how far a placed item dragged moves, with every item chosen with it. Together they snap as one item would,
	/// by the outside and the centre of those in the same panel as it, and none goes past its panel's left or top.
	/// </summary>
	/// <param name="path">The item dragged.</param>
	/// <param name="across">How far right it's dragged, in points.</param>
	/// <param name="down">How far down.</param>
	/// <param name="snap">Whether it snaps.</param>
	/// <returns>How far right and down it goes, in millimetres, and what it lines up with there; or
	/// <see langword="null"/> when they aren't all placed.</returns>
	private (double Across, double Down, IReadOnlyList<SnapGuide> Guides)? Moved(ElementPath path, double across, double down, bool snap)
	{
		IReadOnlyList<ElementPath> chosen = this.AreSeveralChosen ? this.ChosenElements : [path];

		if (chosen.Any(other => this.PlacedItem(other) is null))
		{
			return null;
		}

		double x = Length.FromPoints(across).Millimeters;
		double y = Length.FromPoints(down).Millimeters;

		if (!snap)
		{
			return (x, y, []);
		}

		ElementPath panelPath = EditCommands.Wrapped(this.Document, path).Parent();
		PlacedPanel panel = this.PanelAt(panelPath);
		int[] moving = chosen.Select(other => EditCommands.Wrapped(this.Document, other)).Where(other => other.Parent().Equals(panelPath)).Select(other => other.Indexes[^1]).ToArray();
		PlacedBox box = PlacedBox.Around(moving.Select(index => panel.Items[index]!.Value).ToArray());
		PlacedBox[] all = chosen.Select(this.BoxOf).ToArray();

		x = Snapping.Start(box.X + x, box.Width, panel.Edges(moving, across: true), panel.Centres(moving, across: true)) - box.X;
		y = Snapping.Start(box.Y + y, box.Height, panel.Edges(moving, across: false), panel.Centres(moving, across: false)) - box.Y;
		x = Math.Max(x, -all.Min(other => other.X));
		y = Math.Max(y, -all.Min(other => other.Y));

		PlacedBox moved = box with { X = box.X + x, Y = box.Y + y };

		return (x, y, [.. panel.Guides(moved, moving, across: true), .. panel.Guides(moved, moving, across: false)]);
	}

	/// <summary>
	/// Finds the box a placed item is sized to. From a left or top handle the far edge stays put and the near one snaps;
	/// otherwise the far one snaps.
	/// </summary>
	/// <param name="path">The item's element.</param>
	/// <param name="width">Its new width, in points, or <see langword="null"/> to keep it.</param>
	/// <param name="height">Its new height, in points, or <see langword="null"/> to keep it.</param>
	/// <param name="snap">Whether it snaps.</param>
	/// <param name="left">How far its left edge moves, in points.</param>
	/// <param name="top">How far its top edge moves, in points.</param>
	/// <returns>The box, to a tenth of a millimetre, and what the edges moved line up with; or <see langword="null"/>
	/// when it isn't placed.</returns>
	private (PlacedBox Box, IReadOnlyList<SnapGuide> Guides)? Sized(ElementPath path, double? width, double? height, bool snap, double left, double top)
	{
		if (this.PlacedItem(path) is not (_, int index))
		{
			return null;
		}

		PlacedPanel panel = this.PanelAt(EditCommands.Wrapped(this.Document, path).Parent());
		PlacedBox was = panel.Items[index]!.Value;
		double? proportions = Panels.ProportionsOf(this.Document.Get(path));
		double x = was.X + Length.FromPoints(left).Millimeters;
		double y = was.Y + Length.FromPoints(top).Millimeters;
		double wide = width is double newWidth ? Length.FromPoints(newWidth).Millimeters : was.Width;
		double tall = height is double newHeight ? Length.FromPoints(newHeight).Millimeters : was.Height;
		double right = x + wide;
		double bottom = y + tall;

		// Only the edges the handle moves snap; an image's height follows its width
		bool movesAcross = width is not null && Math.Abs(wide - was.Width) > 0.001;
		bool movesDown = height is not null && proportions is null && Math.Abs(tall - was.Height) > 0.001;

		if (snap && movesAcross)
		{
			x = left != 0 ? Math.Min(Snapping.Start(x, 0, panel.Edges([index], across: true)), right - 1) : x;
			right = left == 0 ? Snapping.Start(right, 0, panel.Edges([index], across: true)) : right;
		}

		if (snap && movesDown)
		{
			y = top != 0 ? Math.Min(Snapping.Start(y, 0, panel.Edges([index], across: false)), bottom - 1) : y;
			bottom = top == 0 ? Snapping.Start(bottom, 0, panel.Edges([index], across: false)) : bottom;
		}

		if (proportions is double keeps)
		{
			tall += (right - x - wide) * keeps;
			y = top != 0 ? bottom - tall : y;
			bottom = y + tall;
		}

		x = Math.Round(x, 1);
		y = Math.Round(y, 1);
		PlacedBox sized = new PlacedBox(x, y, Math.Max(1, Math.Round(right - x, 1)), Math.Max(1, Math.Round(bottom - y, 1)));

		return (sized, snap
			?
			[
				.. movesAcross ? panel.Guides(sized, [index], across: true, start: left != 0, end: left == 0) : [],
				.. movesDown ? panel.Guides(sized, [index], across: false, start: top != 0, end: top == 0) : []
			]
			: []);
	}

	/// <summary>
	/// Makes what the pages show of where a placed item snaps to.
	/// </summary>
	/// <param name="path">The item's element.</param>
	/// <param name="now">Its box there.</param>
	/// <param name="was">Its box as it is, or both counted from there.</param>
	/// <param name="guides">What it lines up with, in the panel.</param>
	/// <returns>What to show, counted from the item's top left as it is.</returns>
	private CanvasPreview Preview(ElementPath path, PlacedBox now, PlacedBox was, IReadOnlyList<SnapGuide> guides)
	{
		PlacedBox from = this.BoxOf(path);

		return new CanvasPreview(
			points(now.X - was.X),
			points(now.Y - was.Y),
			points(now.Right - was.Right),
			points(now.Bottom - was.Bottom),
			guides.Select(guide => guide.IsUpright
				? new SnapGuide(true, points(guide.At - from.X), points(guide.From - from.Y), points(guide.To - from.Y))
				: new SnapGuide(false, points(guide.At - from.Y), points(guide.From - from.X), points(guide.To - from.X))).ToList());

		static double points(double millimetres)
		{
			return Length.FromMillimeters(millimetres).Points;
		}
	}
}
