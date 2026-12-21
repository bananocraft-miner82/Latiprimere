using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Tells panels apart by mode, and reads their items' placements with the mode's defaults (ADR 0078, D1 as amended on
/// 2026-12-20, one Panel, with modes). Until VD-7g names them in the designer, a panel stacked vertically is shown as a
/// column, one stacked horizontally as a row, one whose items all fill it as layers, and other panels placing their
/// items absolutely as placed items.
/// </summary>
internal static class Panels
{
	/// <summary>The width a new placed item is given.</summary>
	public static readonly Length PlacedWidth = Length.FromMillimeters(30);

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
	/// Gets a value indicating whether an element is a panel placing its items absolutely, each over the whole of it, as
	/// layers.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>Whether it is.</returns>
	public static bool IsLayers(DocumentElement? element)
	{
		return element is PanelElement { Mode: PanelMode.Absolute } panel && panel.Items.Count > 0 && panel.Items.All(item => item.Fill);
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

		return panel.Mode != PanelMode.Absolute ? new PanelItem { Content = element }
			: Panels.IsLayers(panel) ? new PanelItem { Fill = true, Content = element }
			: new PanelItem { X = Length.Zero, Y = Length.Zero, Width = ItemWidth.Fixed(Panels.PlacedWidth), Content = element };
	}
}
