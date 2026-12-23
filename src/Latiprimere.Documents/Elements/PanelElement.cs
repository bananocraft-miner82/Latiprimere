namespace Latiprimere.Documents.Elements;

/// <summary>
/// A holder of elements, placing them as its <see cref="Mode"/> says: stacked vertically or horizontally,
/// flowing on to new lines or columns, or at positions (ADR 0078, D1 as amended on 2026-12-20, one Panel, with modes). A panel has no size of its own: a
/// <see cref="SizeElement"/> around it gives it one.
/// </summary>
public sealed record PanelElement : DocumentElement
{
	/// <summary>
	/// Gets how the items are placed. Stacked vertically unless given.
	/// </summary>
	public PanelMode Mode { get; init; }

	/// <summary>
	/// Gets the items, in reading order when stacked or flowing, and in drawing order, the last on top, when they
	/// overlap.
	/// </summary>
	public IReadOnlyList<PanelItem> Items { get; init; } = [];

	/// <summary>
	/// Gets the space between one item and the next, along the way they go. None is added at the top of a page.
	/// </summary>
	public Length Spacing { get; init; }

	/// <summary>
	/// Gets the space between the lines of a panel that flows horizontally, or the columns of one that flows vertically.
	/// None is added at the top of a page. The other modes don't use it.
	/// </summary>
	public Length LineSpacing { get; init; }

	/// <summary>
	/// Makes a panel stacked vertically of elements, each an item with no placement of its own.
	/// </summary>
	/// <param name="elements">The elements, top first.</param>
	/// <param name="spacing">The space between one and the next.</param>
	/// <returns>The panel.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="elements"/> is <see langword="null"/>.</exception>
	public static PanelElement Stacked(IEnumerable<DocumentElement> elements, Length spacing = default)
	{
		ArgumentNullException.ThrowIfNull(elements);

		return new PanelElement { Items = elements.Select(element => new PanelItem { Content = element }).ToArray(), Spacing = spacing };
	}
}
