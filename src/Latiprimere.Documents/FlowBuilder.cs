using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents;

/// <summary>
/// Adds items to a panel that flows them, in reading order, each a place for one element that is never split (ADR 0078,
/// D1 as amended on 2026-12-20, one Panel, with modes).
/// </summary>
public sealed class FlowBuilder
{
	/// <summary>Each item's width, and its element once given; an item left empty holds nothing.</summary>
	private readonly List<(ItemWidth? Width, DocumentElement? Content)> items = new List<(ItemWidth? Width, DocumentElement? Content)>();

	/// <summary>
	/// Initialises a new instance of the <see cref="FlowBuilder"/> class.
	/// </summary>
	internal FlowBuilder()
	{
	}

	/// <summary>
	/// Adds an item as wide as its content, up to the panel's width.
	/// </summary>
	/// <returns>The place for its element.</returns>
	public ElementSlot Item()
	{
		return this.AddItem(null);
	}

	/// <summary>
	/// Adds an item of a fixed width, such as a card.
	/// </summary>
	/// <param name="width">The width.</param>
	/// <returns>The place for its element.</returns>
	public ElementSlot Item(Length width)
	{
		return this.AddItem(ItemWidth.Fixed(width));
	}

	/// <summary>
	/// Makes the panel.
	/// </summary>
	/// <param name="mode">Which way the items flow.</param>
	/// <param name="spacing">The space between items.</param>
	/// <param name="lineSpacing">The space between lines or columns.</param>
	/// <returns>The panel.</returns>
	internal PanelElement Build(PanelMode mode, Length spacing, Length lineSpacing)
	{
		return new PanelElement
		{
			Mode = mode,
			Items = this.items.Select(item => new PanelItem { Width = item.Width, Content = item.Content ?? new PanelElement() }).ToArray(),
			Spacing = spacing,
			LineSpacing = lineSpacing,
		};
	}

	/// <summary>
	/// Adds an item.
	/// </summary>
	/// <param name="width">Its width, or <see langword="null"/> for its content's.</param>
	/// <returns>The place for its element.</returns>
	private ElementSlot AddItem(ItemWidth? width)
	{
		int index = this.items.Count;
		this.items.Add((width, null));

		return new ElementSlot(element => this.items[index] = (width, element));
	}
}
