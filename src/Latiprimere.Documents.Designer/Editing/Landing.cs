using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Elements moved or copied together into a panel with absolute positioning: how big each is there, and where they go
/// (ADR 0081 as amended on 2026-12-26, step 4). They keep their places among each other and the sizes they had. Text
/// with no width of its own is as wide as its words, as a line of it is as wide as the page and could go nowhere else.
/// </summary>
/// <remarks>
/// The sizes come from laying the document out once with them in the panel, so they're right whatever text style is
/// used there. A drag then asks only for places.
/// </remarks>
internal sealed class Landing
{
	/// <summary>The document they're moved in.</summary>
	private readonly DesignDocument document;

	/// <summary>The elements, in order.</summary>
	private readonly IReadOnlyList<ElementPath> paths;

	/// <summary>The one dragged, or chosen last.</summary>
	private readonly ElementPath primary;

	/// <summary>The panel they go into.</summary>
	private readonly ElementPath into;

	/// <summary>Where in its drawing order.</summary>
	private readonly int index;

	/// <summary>Whether they're copied.</summary>
	private readonly bool copy;

	/// <summary>The panel as it is.</summary>
	private readonly PlacedPanel panel;

	/// <summary>The indexes of those that are in the panel already.</summary>
	private readonly int[] moving;

	/// <summary>How tall the pages before each are together, in points.</summary>
	private readonly double[] above;

	/// <summary>What each gets in the panel, or <see langword="null"/> for one that fills it and stays.</summary>
	private readonly List<Arrival?> arrivals = [];

	/// <summary>Where each is on the pages now, as big as it will be, in millimetres from the top left of the first page.</summary>
	private readonly PlacedBox[] now;

	/// <summary>Where each is on the pages now, as big as it is now, as it's held by the pointer.</summary>
	private readonly PlacedBox[] was;

	/// <summary>
	/// Measures elements in the panel.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="paths">The elements, in order.</param>
	/// <param name="primary">The one dragged, or chosen last.</param>
	/// <param name="into">The panel.</param>
	/// <param name="index">Where in its drawing order.</param>
	/// <param name="copy">Whether they're copied.</param>
	/// <param name="pages">The document's pages as laid out.</param>
	/// <exception cref="InvalidOperationException">They can't go there.</exception>
	/// <exception cref="ArgumentException">The document wouldn't be valid with them there.</exception>
	public Landing(DesignDocument document, IReadOnlyList<ElementPath> paths, ElementPath primary, ElementPath into, int index, bool copy, IReadOnlyList<CanvasPage> pages)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(paths);
		ArgumentNullException.ThrowIfNull(primary);
		ArgumentNullException.ThrowIfNull(into);
		ArgumentNullException.ThrowIfNull(pages);

		this.document = document;
		this.paths = paths;
		this.primary = primary;
		this.into = into;
		this.index = index;
		this.copy = copy;
		this.panel = PlacedPanel.Of(document, into, pages);
		this.above = Enumerable.Range(0, pages.Count).Select(page => pages.Take(page).Sum(before => before.Height)).ToArray();
		this.now = new PlacedBox[paths.Count];

		List<int> staying = new List<int>();

		for (int at = 0; at < paths.Count; at++)
		{
			DecorationRun run = Decorations.Read(document, paths[at]);
			PanelElement? holder = run.Outermost.IsRoot ? null : document.Get(run.Outermost.Parent()) as PanelElement;
			PanelItem? item = holder?.Items[run.Outermost.Indexes[^1]];
			bool wasPlaced = Panels.IsPlaced(holder);

			// An alignment in the space it had doesn't come with it, so it's as big as it's drawn
			this.now[at] = this.BoxOf(!wasPlaced && run[DecorationSlot.Align] is ElementPath align ? align.Child(0) : run.Outermost, pages);

			if (!copy && holder is not null && run.Outermost.Parent().Equals(into))
			{
				staying.Add(run.Outermost.Indexes[^1]);
				this.arrivals.Add(item!.Fill ? null : new Arrival(Length.Zero, Length.Zero, item.Width, item.Height, WasPlaced: true));
			}
			else
			{
				this.arrivals.Add(this.Arriving(run, holder, item, this.now[at]));
			}
		}

		this.moving = staying.ToArray();
		this.was = [.. this.now];
		this.Measure(pages.Count > 0);
	}

	/// <summary>Gets why the document can't be laid out with them there, or <see langword="null"/>.</summary>
	public string? WhyNot { get; private set; }

	/// <summary>
	/// Finds where they go when dragged with the pointer.
	/// </summary>
	/// <param name="x">Where the pointer is, in points from the panel's left.</param>
	/// <param name="y">And from its top.</param>
	/// <param name="from">Where it was when the drag started: the page, and in points from its left and top.</param>
	/// <param name="snap">Whether they snap.</param>
	/// <returns>Each one's box in the panel, or <see langword="null"/> for one that stays, and what they line up with.</returns>
	public (IReadOnlyList<PlacedBox?> Boxes, IReadOnlyList<SnapGuide> Guides) At(double x, double y, (int Page, double X, double Y) from, bool snap)
	{
		double pointerX = Length.FromPoints(x).Millimeters;
		double pointerY = Length.FromPoints(y).Millimeters;
		double heldX = Length.FromPoints(from.X).Millimeters;
		double heldY = Length.FromPoints(from.Y + this.above.ElementAtOrDefault(from.Page)).Millimeters;
		double across = pointerX - heldX;
		double down = pointerY - heldY;

		// The one held stays under the pointer when it gets smaller
		int at = Array.FindIndex(this.was, box => heldX >= box.X && heldX <= box.Right && heldY >= box.Y && heldY <= box.Bottom);
		PlacedBox held = this.now[at >= 0 ? at : Math.Max(0, this.IndexOfPrimary())];
		across += toReach(pointerX, held.X + across, held.Width);
		down += toReach(pointerY, held.Y + down, held.Height);

		PlacedBox around = this.Around();
		PlacedBox moved = around with { X = around.X + across, Y = around.Y + down };

		moved = snap
			? moved with
			{
				X = Snapping.Start(moved.X, moved.Width, this.panel.Edges(this.moving, across: true), this.panel.Centres(this.moving, across: true)),
				Y = Snapping.Start(moved.Y, moved.Height, this.panel.Edges(this.moving, across: false), this.panel.Centres(this.moving, across: false))
			}
			: moved;

		// Inside the panel, as far as they fit
		double most = this.panel.Width is double width && width > moved.Width ? width - moved.Width : double.PositiveInfinity;
		moved = moved with { X = Math.Clamp(moved.X, 0, most), Y = Math.Max(0, moved.Y) };

		return (this.Moved(moved.X - around.X, moved.Y - around.Y), snap
			? [.. this.panel.Guides(moved, this.moving, across: true), .. this.panel.Guides(moved, this.moving, across: false)]
			: []);

		static double toReach(double pointer, double start, double size)
		{
			return pointer < start ? pointer - start : pointer > start + size ? pointer - start - size : 0;
		}
	}

	/// <summary>
	/// Finds where they go at the panel's top left, as placing from the keyboard does.
	/// </summary>
	/// <returns>Each one's box in the panel, or <see langword="null"/> for one that stays.</returns>
	public IReadOnlyList<PlacedBox?> AtTopLeft()
	{
		PlacedBox around = this.Around();

		return this.Moved(-around.X, -around.Y);
	}

	/// <summary>
	/// Puts them there.
	/// </summary>
	/// <param name="boxes">Each one's box, from <see cref="At"/> or <see cref="AtTopLeft"/>.</param>
	/// <returns>The document with them, chosen.</returns>
	public EditResult Put(IReadOnlyList<PlacedBox?> boxes)
	{
		ArgumentNullException.ThrowIfNull(boxes);

		List<Arrival?> there = this.arrivals
			.Select((arrival, at) => arrival is not null && boxes[at] is PlacedBox box
				? arrival with { X = Length.FromMillimeters(Math.Round(box.X, 1)), Y = Length.FromMillimeters(Math.Round(box.Y, 1)) }
				: null)
			.ToList();

		return ManyElements.PlaceIn(this.document, this.paths, this.primary, this.into, this.index, there, this.copy).Result;
	}

	/// <summary>
	/// Gets what an element from elsewhere gets in the panel, before it has a place.
	/// </summary>
	/// <param name="run">The element with its decorations.</param>
	/// <param name="holder">The panel it's in, if it's in one.</param>
	/// <param name="item">Its item there.</param>
	/// <param name="laid">Its box as laid out, in millimetres.</param>
	/// <returns>It.</returns>
	private Arrival Arriving(DecorationRun run, PanelElement? holder, PanelItem? item, PlacedBox laid)
	{
		if (Panels.IsPlaced(holder) && !item!.Fill)
		{
			return new Arrival(Length.Zero, Length.Zero, item.Width, item.Height, WasPlaced: true);
		}

		bool isFramed = run[DecorationSlot.Border] is not null || run[DecorationSlot.Background] is not null;
		bool isSized = run[DecorationSlot.Size] is ElementPath size && this.document.Get(size) is SizeElement { Width: not null };
		bool fitsWords = run[DecorationSlot.Align] is not null || (this.document.Get(run.Element) is TextElement && !isFramed);
		bool isTall = item is { Fill: true } || (Panels.IsAcross(holder) && PanelModes.Stretches(this.document, run.Outermost));

		// What fills the space it has goes on being as wide as that was, or as the panel if that's less
		ItemWidth? width = isSized ? null
			: fitsWords || laid.Width <= 0 ? ItemWidth.Auto()
			: ItemWidth.Fixed(Landing.RoundedUp(Math.Min(laid.Width, this.panel.Width ?? laid.Width)));

		return new Arrival(Length.Zero, Length.Zero, width, isTall && laid.Height > 0 ? Landing.RoundedUp(laid.Height) : null, WasPlaced: false);
	}

	/// <summary>
	/// Lays the document out with them at the panel's top left, for how big each is there.
	/// </summary>
	/// <param name="laysOut">Whether the document lays out as it is.</param>
	private void Measure(bool laysOut)
	{
		(EditResult trial, IReadOnlyList<ElementPath> units) = ManyElements.PlaceIn(this.document, this.paths, this.primary, this.into, this.index, this.arrivals, this.copy);

		foreach (DesignPart part in Enum.GetValues<DesignPart>())
		{
			trial.Document.Validate(part);
		}

		IReadOnlyList<CanvasPage> pages = CanvasLayout.Measure(trial.Document);
		this.WhyNot = laysOut && pages.Count == 0 ? CanvasLayout.WhyNot(trial.Document) : null;
		PlacedPanel there = PlacedPanel.Of(trial.Document, units[0].Parent(), pages);

		for (int at = 0; at < this.paths.Count; at++)
		{
			if (this.arrivals[at] is not Arrival arrival || there.Items[units[at].Indexes[^1]] is not PlacedBox sized)
			{
				continue;
			}

			PlacedBox before = this.was[at];
			double width = sized.Width > 0 ? sized.Width : before.Width;
			double height = sized.Height > 0 ? sized.Height : before.Height;

			// Words at the right or in the middle of their line stay where they are on the page
			double share = arrival.Width is not { Sizing: ItemSizing.Auto } || this.document.Get(Decorations.ElementOf(this.document, this.paths[at])) is not TextElement text ? 0
				: text.Alignment switch
				{
					TextAlignment.Right  => 1,
					TextAlignment.Center => 0.5,
					_                    => 0
				};

			this.now[at] = new PlacedBox(before.X + (share * Math.Max(0, before.Width - width)), before.Y, width, height);
		}
	}

	/// <summary>
	/// Gets the box around all those that move.
	/// </summary>
	/// <returns>The box, in millimetres.</returns>
	private PlacedBox Around()
	{
		PlacedBox[] boxes = this.now.Where((_, at) => this.arrivals[at] is not null).ToArray();

		return boxes.Length == 0 ? default : PlacedBox.Around(boxes);
	}

	/// <summary>
	/// Moves them all by as much.
	/// </summary>
	/// <param name="across">How far right, in millimetres.</param>
	/// <param name="down">How far down.</param>
	/// <returns>Each one's box, or <see langword="null"/> for one that stays.</returns>
	private List<PlacedBox?> Moved(double across, double down)
	{
		return this.now.Select((box, at) => this.arrivals[at] is null ? (PlacedBox?)null : box with { X = box.X + across, Y = box.Y + down }).ToList();
	}

	/// <summary>
	/// Finds the element dragged among them.
	/// </summary>
	/// <returns>Its index, or -1.</returns>
	private int IndexOfPrimary()
	{
		return this.paths.ToList().FindIndex(path => path.Equals(this.primary));
	}

	/// <summary>
	/// Finds where an element is on the pages.
	/// </summary>
	/// <param name="path">The element.</param>
	/// <param name="pages">The pages.</param>
	/// <returns>Its box, in millimetres from the top left of the first page; empty when it's on none.</returns>
	private PlacedBox BoxOf(ElementPath path, IReadOnlyList<CanvasPage> pages)
	{
		for (int page = 0; page < pages.Count; page++)
		{
			if (pages[page].Boxes.FirstOrDefault(box => box.Path.Equals(path)) is ElementBox box)
			{
				return new PlacedBox(
					Length.FromPoints(box.X).Millimeters,
					Length.FromPoints(box.Y + this.above[page]).Millimeters,
					Length.FromPoints(box.Width).Millimeters,
					Length.FromPoints(box.Height).Millimeters);
			}
		}

		return default;
	}

	/// <summary>
	/// Rounds a size up to the tenth of a millimetre, so what just fits in it still does.
	/// </summary>
	/// <param name="millimetres">The size.</param>
	/// <returns>It, rounded.</returns>
	private static Length RoundedUp(double millimetres)
	{
		return Length.FromMillimeters(Math.Ceiling((millimetres * 10) - 0.01) / 10);
	}
}
