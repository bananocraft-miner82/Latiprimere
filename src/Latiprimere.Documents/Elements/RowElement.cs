namespace Latiprimere.Documents.Elements;

/// <summary>
/// Elements side by side, left to right, each in a width of its own: fixed, a share of what's left, or as wide as its
/// content (ADR 0078, D1). A row is as tall as its tallest item, and each item's space is that tall, so backgrounds
/// and borders line up. A row isn't split across pages: one that doesn't fit moves to the next.
/// </summary>
public sealed record RowElement : DocumentElement
{
	/// <summary>
	/// Gets the items, left first.
	/// </summary>
	public IReadOnlyList<RowItem> Items { get; init; } = [];

	/// <summary>
	/// Gets the space between one item and the next.
	/// </summary>
	public Length Spacing { get; init; }
}
