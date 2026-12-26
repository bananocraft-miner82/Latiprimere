using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Tells panels apart by mode, and reads their items' placements with the mode's defaults (ADR 0078, D1 as amended on
/// 2026-12-20, one Panel, with modes). In what follows, a stack is a panel stacked vertically and a row one stacked
/// horizontally.
/// </summary>
internal static class Panels
{
	/// <summary>The width a new placed item is given.</summary>
	public static readonly Length PlacedWidth = Length.FromMillimeters(30);

	/// <summary>How wide a new placed item of elements beside each other is.</summary>
	public static readonly Length PlacedWidthBeside = Length.FromMillimeters(80);

	/// <summary>
	/// Gets a value indicating whether an element is a panel stacked vertically.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>Whether it is.</returns>
	public static bool IsStack(DocumentElement? element)
	{
		return element is PanelElement { Mode: PanelMode.StackVertically };
	}

	/// <summary>
	/// Gets a value indicating whether an element is a panel stacked horizontally.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>Whether it is.</returns>
	public static bool IsRow(DocumentElement? element)
	{
		return element is PanelElement { Mode: PanelMode.StackHorizontally };
	}

	/// <summary>
	/// Gets a value indicating whether an element is a panel placing its items absolutely.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>Whether it is.</returns>
	public static bool IsPlaced(DocumentElement? element)
	{
		return element is PanelElement { Mode: PanelMode.Absolute };
	}

	/// <summary>
	/// Gets a value indicating whether an element is a panel whose items flow on to new lines or columns.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>Whether it is.</returns>
	public static bool IsFlowing(DocumentElement? element)
	{
		return element is PanelElement { Mode: PanelMode.FlowHorizontally or PanelMode.FlowVertically };
	}

	/// <summary>
	/// Gets a value indicating whether an element is a panel whose items go from left to right.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>Whether it is.</returns>
	public static bool IsAcross(DocumentElement? element)
	{
		return element is PanelElement { Mode: PanelMode.StackHorizontally or PanelMode.FlowHorizontally };
	}

	/// <summary>
	/// Gets whether an element, with its decorations, is an item of a panel placing its items absolutely.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	/// <returns>Whether it is.</returns>
	public static bool HoldsPlaced(DesignDocument document, ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		ElementPath wrapped = EditCommands.Wrapped(document, path);

		return !wrapped.IsRoot && Panels.IsPlaced(document.Get(wrapped.Parent()));
	}

	/// <summary>
	/// Finds a placed item's panel, and the item's index in it: an item of a panel placing its items absolutely that
	/// doesn't fill it.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The item's element.</param>
	/// <returns>The panel and the index, or <see langword="null"/> if the element isn't placed.</returns>
	public static (PanelElement Absolute, int Index)? PlacedItem(DesignDocument document, ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		// An item holds an element with its decorations
		ElementPath wrapped = EditCommands.Wrapped(document, path);

		return !wrapped.IsRoot && document.Get(wrapped.Parent()) is PanelElement { Mode: PanelMode.Absolute } absolute && !absolute.Items[wrapped.Indexes[^1]].Fill
			? (absolute, wrapped.Indexes[^1])
			: null;
	}

	/// <summary>
	/// Gets the proportions an element keeps when it's sized: a fit-inside image's with a picture (ADR 0081, D7 as
	/// amended on 2026-12-20).
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>Its height over its width, or <see langword="null"/> when it keeps none.</returns>
	public static double? ProportionsOf(DocumentElement element)
	{
		return element is ImageElement { Fit: ImageFit.Contain, Image: { PixelWidth: > 0, PixelHeight: > 0 } picture } ? (double)picture.PixelHeight / picture.PixelWidth : null;
	}

	/// <summary>
	/// Gives a placed item the size its element comes in, in place of that size, so there's one width and one height to
	/// set. A size with a least or most, one that's aligned in its item, and one of an item filling the panel are kept.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The item, or any element.</param>
	/// <returns>The document, as it was when there's no such size.</returns>
	public static DesignDocument WithOneSize(DesignDocument document, ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		DecorationRun run = Decorations.Read(document, path);

		if (!Panels.HoldsPlaced(document, path) || !run.InOrder || run[DecorationSlot.Align] is not null || run[DecorationSlot.Size] is not ElementPath at
			|| document.Get(at) is not SizeElement { MinWidth: null, MaxWidth: null, MinHeight: null, MaxHeight: null, Repeat: null, When: null, Unless: null } size)
		{
			return document;
		}

		ElementPath panelPath = run.Outermost.Parent();
		PanelElement panel = (PanelElement)document.Get(panelPath);
		List<PanelItem> items = panel.Items.ToList();
		PanelItem item = items[run.Outermost.Indexes[^1]];

		if (item.Fill)
		{
			return document;
		}

		items[run.Outermost.Indexes[^1]] = item with
		{
			Width  = size.Width is Length width ? ItemWidth.Fixed(width) : item.Width,
			Height = size.Height ?? item.Height,
		};

		return Decorations.Set(document.With(panelPath, panel with { Items = items }), run.Element, DecorationSlot.Size, _ => null).Document;
	}

	/// <summary>
	/// Gets how wide a new placed item is: as wide as the size its element comes in, or as its placed items reach, or
	/// else 30 mm, or 80 mm for elements beside each other.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>The width.</returns>
	public static Length WidthPlaced(DocumentElement element)
	{
		while (element is DecorationElement around)
		{
			if (around is SizeElement { Width: Length width })
			{
				return width;
			}

			element = around.Content;
		}

		if (element is PanelElement { Mode: PanelMode.Absolute } absolute && absolute.Items.Any(item => !item.Fill))
		{
			return absolute.Items.Where(item => !item.Fill).Max(item => (item.X ?? Length.Zero) + (Panels.PlacedWidthOf(item) ?? Panels.WidthPlaced(item.Content)));
		}

		return element is PanelElement { Mode: PanelMode.StackHorizontally } ? Panels.PlacedWidthBeside : Panels.PlacedWidth;
	}

	/// <summary>
	/// Gets an item's width in a panel stacked horizontally: its own, or a share of 1.
	/// </summary>
	/// <param name="item">The item.</param>
	/// <returns>Its width.</returns>
	public static ItemWidth RowWidth(PanelItem item)
	{
		ArgumentNullException.ThrowIfNull(item);

		return item.Width ?? ItemWidth.Relative(1);
	}

	/// <summary>
	/// Gets a placed item's fixed width, or <see langword="null"/> for none.
	/// </summary>
	/// <param name="item">The item.</param>
	/// <returns>Its width.</returns>
	public static Length? PlacedWidthOf(PanelItem item)
	{
		ArgumentNullException.ThrowIfNull(item);

		return item.Width is { Sizing: ItemSizing.Fixed } width ? width.FixedWidth : null;
	}

	/// <summary>
	/// Puts an element in a row so the other items stay as wide as they were (ADR 0081, VD-8 step 1): with the fixed
	/// or fitting width it had as an item, if it had one; fitting its content if it's sized across; otherwise with half
	/// the share of the shared item it's put beside, before it if that one shares, so the two split that item's width
	/// and nothing else changes; and fitting its content when neither item beside it shares.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="index">Where among its items the element goes.</param>
	/// <param name="element">The element.</param>
	/// <param name="from">The item it was in, if it comes from or copies one, or <see langword="null"/>.</param>
	/// <returns>The row with the element in it.</returns>
	public static PanelElement Arrive(PanelElement row, int index, DocumentElement element, PanelItem? from)
	{
		ArgumentNullException.ThrowIfNull(row);
		ArgumentNullException.ThrowIfNull(element);

		List<PanelItem> items = row.Items.ToList();
		ItemWidth width;

		if (from is { Width: { Sizing: ItemSizing.Fixed or ItemSizing.Auto } own })
		{
			width = own;
		}
		else if (element is SizeElement { Width: not null })
		{
			width = ItemWidth.Auto();
		}
		else if ((Panels.Shared(items, index - 1) ?? Panels.Shared(items, index)) is int beside)
		{
			double share = Panels.RowWidth(items[beside]).Share;
			double half = Math.Round(share / 2, 2);
			items[beside] = items[beside] with { Width = ItemWidth.Relative(share - half) };
			width = ItemWidth.Relative(half);
		}
		else
		{
			width = ItemWidth.Auto();
		}

		items.Insert(index, new PanelItem { Width = width, Content = element });

		return row with { Items = items };
	}

	/// <summary>
	/// Takes an item out of a row so the other items stay as wide as they were (ADR 0081, VD-8 step 1): a share it had
	/// goes to the nearest shared item before it, or after it when there's none before.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="index">The item's index.</param>
	/// <returns>The row without it.</returns>
	public static PanelElement Leave(PanelElement row, int index)
	{
		ArgumentNullException.ThrowIfNull(row);

		List<PanelItem> items = row.Items.ToList();
		ItemWidth leaving = Panels.RowWidth(items[index]);
		items.RemoveAt(index);

		if (leaving.Sizing == ItemSizing.Relative)
		{
			int? before = Enumerable.Range(0, index).Reverse().Cast<int?>().FirstOrDefault(at => Panels.Shared(items, at!.Value) is not null);
			int? after = Enumerable.Range(index, items.Count - index).Cast<int?>().FirstOrDefault(at => Panels.Shared(items, at!.Value) is not null);

			if ((before ?? after) is int taker)
			{
				items[taker] = items[taker] with { Width = ItemWidth.Relative(Math.Round(Panels.RowWidth(items[taker]).Share + leaving.Share, 10)) };
			}
		}

		return row with { Items = items };
	}

	/// <summary>
	/// Gives an item's index if it shares its row's width.
	/// </summary>
	/// <param name="items">The row's items.</param>
	/// <param name="index">The index, which may be outside them.</param>
	/// <returns>The index, or <see langword="null"/> if there's no item there or it doesn't share.</returns>
	private static int? Shared(List<PanelItem> items, int index)
	{
		return index >= 0 && index < items.Count && Panels.RowWidth(items[index]).Sizing == ItemSizing.Relative ? index : null;
	}

	/// <summary>
	/// Makes the item an element goes in, in a panel: with no placement when stacked, and when placed, over the whole
	/// panel if its items all are, otherwise at its top left, <see cref="PlacedWidth"/> wide.
	/// </summary>
	/// <param name="panel">The panel.</param>
	/// <param name="element">The element.</param>
	/// <returns>The item.</returns>
	public static PanelItem NewItem(PanelElement panel, DocumentElement element)
	{
		ArgumentNullException.ThrowIfNull(panel);
		ArgumentNullException.ThrowIfNull(element);

		return panel.Mode == PanelMode.Absolute
			? new PanelItem { X = Length.Zero, Y = Length.Zero, Width = ItemWidth.Fixed(Panels.WidthPlaced(element)), Content = element }
			: new PanelItem { Content = element };
	}
}
