using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Changes a panel's mode, giving its items the placement the new mode uses (ADR 0081, D7 as amended on 2026-12-20,
/// the Panel): to absolute positioning, where they are on the page, and from it in reading order, with their sizes. Items
/// that flow keep a width as a size of their own, as stacked ones do.
/// </summary>
internal static class PanelModes
{
	/// <summary>
	/// Changes a panel's mode.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The panel.</param>
	/// <param name="mode">Its new mode.</param>
	/// <param name="page">Measures things on the pages, or <see langword="null"/>.</param>
	/// <returns>The document with the panel in the mode.</returns>
	/// <exception cref="InvalidOperationException">The items are to be placed, and they aren't all on one page.</exception>
	public static DesignDocument Set(DesignDocument document, ElementPath path, PanelMode mode, PageMeasures? page)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		PanelElement panel = (PanelElement)document.Get(path);

		return panel.Mode == mode ? document
			: mode == PanelMode.Absolute ? PanelModes.WithOneSizeEach(document.With(path, panel with { Mode = mode, Items = PanelModes.Placed(document, path, panel, page) }), path, panel.Items.Count)
			: PanelModes.Stacked(document, path, panel, mode, page);
	}

	/// <summary>
	/// Gives each placed item the size its element came in.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The panel.</param>
	/// <param name="count">How many items it has.</param>
	/// <returns>The document.</returns>
	private static DesignDocument WithOneSizeEach(DesignDocument document, ElementPath path, int count)
	{
		return Enumerable.Range(0, count).Aggregate(document, (changed, index) => Panels.WithOneSize(changed, path.Child(index)));
	}

	/// <summary>
	/// Places a stacked panel's items where they are on the page, as big as they are there, so nothing moves. A height is
	/// kept only for what stretches to its row's, so that text can still grow.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The panel.</param>
	/// <param name="panel">It.</param>
	/// <param name="page">Measures things on the pages, or <see langword="null"/>.</param>
	/// <returns>The items.</returns>
	private static List<PanelItem> Placed(DesignDocument document, ElementPath path, PanelElement panel, PageMeasures? page)
	{
		if (panel.Items.Count == 0)
		{
			return [];
		}

		IReadOnlyList<(double X, double Y, double Width, double Height)?> places = page?.Places(path)
			?? throw new InvalidOperationException(DesignerStrings.EditNotOnOnePage);

		List<PanelItem> items = new List<PanelItem>();
		double below = 0;

		for (int index = 0; index < panel.Items.Count; index++)
		{
			DocumentElement content = panel.Items[index].Content;

			if (places[index] is not (double x, double y, double width, double height))
			{
				// Shown on no page, as when its condition hides it: under the one before it
				items.Add(new PanelItem { X = Length.Zero, Y = PanelModes.Rounded(below), Content = content });

				continue;
			}

			below = Math.Max(below, y + height);

			items.Add(new PanelItem
			{
				X       = PanelModes.Rounded(x),
				Y       = PanelModes.Rounded(y),
				Width   = PanelModes.RoundedUp(width) is Length wide ? ItemWidth.Fixed(wide) : ItemWidth.Auto(),
				Height  = Panels.IsAcross(panel) && PanelModes.Stretches(document, path.Child(index)) ? PanelModes.RoundedUp(height) : null,
				Content = content,
			});
		}

		return items;
	}

	/// <summary>
	/// Stacks a panel's items: placed ones in reading order, their heights kept as sizes, and their widths as the item's
	/// when side by side, or else as sizes.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The panel.</param>
	/// <param name="panel">It.</param>
	/// <param name="mode">Its new mode.</param>
	/// <param name="page">Measures things on the pages, or <see langword="null"/>.</param>
	/// <returns>The document with the panel in the mode.</returns>
	private static DesignDocument Stacked(DesignDocument document, ElementPath path, PanelElement panel, PanelMode mode, PageMeasures? page)
	{
		bool across = mode == PanelMode.StackHorizontally;
		double? whole = page?.Size(path)?.Width;

		// An item as wide as the panel fills it, and goes on filling the space it has
		List<PanelItem> items = (panel.Mode == PanelMode.Absolute ? PanelModes.InReadingOrder(path, panel, page) : panel.Items)
			.Select(item => item.Fill || PanelModes.Spans(item, whole) ? new PanelItem { Content = item.Content } : item)
			.ToList();

		// A panel that starts to flow has its lines as far apart as its items, until it's given another space
		bool startsToFlow = mode is PanelMode.FlowHorizontally or PanelMode.FlowVertically && !Panels.IsFlowing(panel) && panel.LineSpacing == Length.Zero;

		DesignDocument changed = document.With(path, panel with
		{
			Mode  = mode,
			LineSpacing = startsToFlow ? panel.Spacing : panel.LineSpacing,
			Items = items.Select(item => new PanelItem { Width = across ? PanelModes.WidthAcross(item) : null, Content = item.Content }).ToList(),
		});

		for (int index = 0; index < items.Count; index++)
		{
			Length? width = across ? null : Panels.PlacedWidthOf(items[index]);
			Length? height = items[index].Height;

			if (width is not null || height is not null)
			{
				changed = Decorations.Set(changed, path.Child(index), DecorationSlot.Size, decoration =>
				{
					SizeElement size = decoration as SizeElement ?? new SizeElement { Content = Decorations.Nothing };

					return size with { Width = size.Width ?? width, Height = size.Height ?? height };
				}).Document;
			}
		}

		return changed;
	}

	/// <summary>
	/// Gets the width of an item that goes side by side with others: the one it had; fitting its content
	/// where that has a width of its own; or a share of what's left.
	/// </summary>
	/// <param name="item">The item.</param>
	/// <returns>The width, or <see langword="null"/> for a share.</returns>
	private static ItemWidth? WidthAcross(PanelItem item)
	{
		if (item.Width is ItemWidth width)
		{
			return width;
		}

		for (DocumentElement element = item.Content; element is DecorationElement decoration; element = decoration.Content)
		{
			if (element is SizeElement { Width: not null })
			{
				return ItemWidth.Auto();
			}
		}

		return null;
	}

	/// <summary>
	/// Puts placed items in the order they're read: line by line down the panel, and left to right in each. What fills
	/// the panel comes first.
	/// </summary>
	/// <param name="path">The panel.</param>
	/// <param name="panel">It.</param>
	/// <param name="page">Measures things on the pages, or <see langword="null"/>.</param>
	/// <returns>The items.</returns>
	private static List<PanelItem> InReadingOrder(ElementPath path, PanelElement panel, PageMeasures? page)
	{
		List<PanelItem> ordered = panel.Items.Where(item => item.Fill).ToList();

		List<(PanelItem Item, double X, double Y, double Height)> placed = panel.Items
			.Select((item, index) => (Item: item, X: (item.X ?? Length.Zero).Points, Y: (item.Y ?? Length.Zero).Points, Height: item.Height?.Points ?? page?.Size(path.Child(index))?.Height ?? 0))
			.Where(item => !item.Item.Fill)
			.OrderBy(item => item.Y)
			.ThenBy(item => item.X)
			.ToList();

		while (placed.Count > 0)
		{
			// Beside the first, not under it: their tops are within half the height of the shorter of the two
			(PanelItem Item, double X, double Y, double Height) first = placed[0];
			List<(PanelItem Item, double X, double Y, double Height)> line = placed.Where(item => item.Y - first.Y <= Math.Min(first.Height, item.Height) / 2).ToList();
			ordered.AddRange(line.OrderBy(item => item.X).Select(item => item.Item));
			placed.RemoveAll(line.Contains);
		}

		return ordered;
	}

	/// <summary>
	/// Gets whether a placed item goes from the panel's left to its right.
	/// </summary>
	/// <param name="item">The item.</param>
	/// <param name="whole">The panel's width, in points, or <see langword="null"/> where it isn't known.</param>
	/// <returns>Whether it does.</returns>
	private static bool Spans(PanelItem item, double? whole)
	{
		return item.Height is null && item.X is Length x && Math.Abs(x.Millimeters) < 0.2
			&& Panels.PlacedWidthOf(item) is Length width && whole is double points
			&& width.Millimeters > Length.FromPoints(points).Millimeters - 0.2;
	}

	/// <summary>
	/// Gets whether an element is drawn as tall as its row, whatever is in it: a shape, or one with a border, a
	/// background or a place down its space.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The item.</param>
	/// <returns>Whether it is.</returns>
	private static bool Stretches(DesignDocument document, ElementPath path)
	{
		DecorationRun run = Decorations.Read(document, path);

		return run[DecorationSlot.Border] is not null || run[DecorationSlot.Background] is not null
			|| document.Get(run.Element) is ShapeElement or LineElement { Direction: LineDirection.Vertical }
			|| Alignments.Down(document, run.Element) != VerticalAlignment.Top;
	}

	/// <summary>
	/// Rounds a place to the tenth of a millimetre.
	/// </summary>
	/// <param name="points">It, in points.</param>
	/// <returns>The place.</returns>
	private static Length Rounded(double points)
	{
		return Length.FromMillimeters(Math.Round(Length.FromPoints(points).Millimeters, 1));
	}

	/// <summary>
	/// Rounds a size up to the tenth of a millimetre, so a line of text that just fits still does.
	/// </summary>
	/// <param name="points">It, in points.</param>
	/// <returns>The size, or <see langword="null"/> for none.</returns>
	private static Length? RoundedUp(double points)
	{
		double tenths = Math.Ceiling((Length.FromPoints(points).Millimeters * 10) - 0.01);

		return tenths > 0 ? Length.FromMillimeters(tenths / 10) : null;
	}
}
