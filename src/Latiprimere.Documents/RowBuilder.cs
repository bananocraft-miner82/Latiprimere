using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents;

/// <summary>
/// Adds items to a row, left to right, each a place for one element.
/// </summary>
public sealed class RowBuilder
{
	/// <summary>Each item's width, and its element once given; an item left empty holds nothing.</summary>
	private readonly List<(ItemWidth Width, DocumentElement? Content)> items = new List<(ItemWidth Width, DocumentElement? Content)>();

	/// <summary>
	/// Initialises a new instance of the <see cref="RowBuilder"/> class.
	/// </summary>
	internal RowBuilder()
	{
	}

	/// <summary>
	/// Adds an item that shares what's left of the width equally with the other items added this way.
	/// </summary>
	/// <returns>The place for its element.</returns>
	public ElementSlot Item()
	{
		return this.AddItem(ItemWidth.Relative(1));
	}

	/// <summary>
	/// Adds an item of a fixed width.
	/// </summary>
	/// <param name="width">The width.</param>
	/// <returns>The place for its element.</returns>
	public ElementSlot Item(Length width)
	{
		return this.AddItem(ItemWidth.Fixed(width));
	}

	/// <summary>
	/// Adds an item that takes a share of what's left of the width: one with 2 is twice as wide as one with 1.
	/// </summary>
	/// <param name="share">The share, more than 0.</param>
	/// <returns>The place for its element.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="share"/> isn't more than 0, or isn't
	/// finite.</exception>
	public ElementSlot RelativeItem(double share)
	{
		if (!double.IsFinite(share) || share <= 0)
		{
			throw new ArgumentOutOfRangeException(nameof(share), share, null);
		}

		return this.AddItem(ItemWidth.Relative(share));
	}

	/// <summary>
	/// Adds an item as wide as its content.
	/// </summary>
	/// <returns>The place for its element.</returns>
	public ElementSlot AutoItem()
	{
		return this.AddItem(ItemWidth.Auto());
	}

	/// <summary>
	/// Makes the row.
	/// </summary>
	/// <param name="spacing">The space between items.</param>
	/// <returns>The row.</returns>
	internal RowElement Build(Length spacing)
	{
		return new RowElement
		{
			Items = this.items.Select(item => new RowItem { Width = item.Width, Content = item.Content ?? new ColumnElement() }).ToArray(),
			Spacing = spacing,
		};
	}

	/// <summary>
	/// Adds an item.
	/// </summary>
	/// <param name="width">Its width.</param>
	/// <returns>The place for its element.</returns>
	private ElementSlot AddItem(ItemWidth width)
	{
		int index = this.items.Count;
		this.items.Add((width, null));

		return new ElementSlot(element => this.items[index] = (width, element));
	}
}
