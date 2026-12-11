namespace Latiprimere.Documents.Elements;

/// <summary>
/// An item of a row: an element and how wide its space is.
/// </summary>
public sealed record RowItem
{
	/// <summary>
	/// Gets how wide the item's space is. A share of what's left, 1, unless given.
	/// </summary>
	public ItemWidth Width { get; init; } = ItemWidth.Relative(1);

	/// <summary>
	/// Gets the element.
	/// </summary>
	public required DocumentElement Content { get; init; }
}
