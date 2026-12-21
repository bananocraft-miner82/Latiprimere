using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents;

/// <summary>
/// Places elements in a panel at positions from its top left, later ones drawn over earlier ones (ADR 0078, D1 as
/// amended on 2026-12-20, one Panel, with modes).
/// </summary>
public sealed class AbsoluteBuilder
{
	/// <summary>The items, their elements once given; an item left empty holds nothing.</summary>
	private readonly List<(PanelItem Item, DocumentElement? Content)> items = new List<(PanelItem Item, DocumentElement? Content)>();

	/// <summary>
	/// Initialises a new instance of the <see cref="AbsoluteBuilder"/> class.
	/// </summary>
	internal AbsoluteBuilder()
	{
	}

	/// <summary>
	/// Places an element with its top left at a point, as wide as the rest of the panel and as tall as it is.
	/// </summary>
	/// <param name="x">Its left, from the panel's left.</param>
	/// <param name="y">Its top, from the panel's top.</param>
	/// <returns>The place for the element.</returns>
	public ElementSlot At(Length x, Length y)
	{
		return this.AddItem(new PanelItem { X = x, Y = y, Content = new PanelElement() });
	}

	/// <summary>
	/// Places an element in a box, from the panel's top left. Text taller than the box is cut at its last whole line.
	/// </summary>
	/// <param name="x">Its left, from the panel's left.</param>
	/// <param name="y">Its top, from the panel's top.</param>
	/// <param name="width">Its width.</param>
	/// <param name="height">Its height.</param>
	/// <returns>The place for the element.</returns>
	public ElementSlot At(Length x, Length y, Length width, Length height)
	{
		return this.AddItem(new PanelItem { X = x, Y = y, Width = ItemWidth.Fixed(width), Height = height, Content = new PanelElement() });
	}

	/// <summary>
	/// Places an element over the whole panel, such as a background behind what's placed after it, or a watermark over
	/// what's placed before. The panel is at least as tall as the element.
	/// </summary>
	/// <returns>The place for the element.</returns>
	public ElementSlot Fill()
	{
		return this.AddItem(new PanelItem { Fill = true, Content = new PanelElement() });
	}

	/// <summary>
	/// Makes the panel.
	/// </summary>
	/// <returns>The panel.</returns>
	internal PanelElement Build()
	{
		return new PanelElement
		{
			Mode = PanelMode.Absolute,
			Items = this.items.Select(item => item.Item with { Content = item.Content ?? new PanelElement() }).ToArray(),
		};
	}

	/// <summary>
	/// Adds an item.
	/// </summary>
	private ElementSlot AddItem(PanelItem item)
	{
		int index = this.items.Count;
		this.items.Add((item, null));

		return new ElementSlot(element => this.items[index] = (item, element));
	}
}
