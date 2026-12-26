namespace Latiprimere.Documents.Elements;

/// <summary>
/// An item of a <see cref="PanelElement"/>: an element and where it goes, with only what the panel's mode uses (ADR
/// 0078, D1 as amended on 2026-12-20, one Panel, with modes). A placement the mode doesn't use is refused when the
/// document is checked, rather than ignored.
/// </summary>
public sealed record PanelItem
{
	/// <summary>
	/// Gets how wide the item's space is, or <see langword="null"/> for the mode's own: a share of 1 when stacking
	/// horizontally, as wide as its content when flowing, and the rest of the panel's width from <see cref="X"/> when
	/// placed absolutely. A share is only for
	/// stacking horizontally, and nothing is given when stacking vertically, where an item
	/// is as wide as the panel.
	/// </summary>
	public ItemWidth? Width { get; init; }

	/// <summary>
	/// Gets its left, from the panel's left, when placed absolutely; <see langword="null"/> is the panel's left.
	/// </summary>
	public Length? X { get; init; }

	/// <summary>
	/// Gets its top, from the panel's top, when placed absolutely; <see langword="null"/> is the panel's top.
	/// </summary>
	public Length? Y { get; init; }

	/// <summary>
	/// Gets its height when placed absolutely, or <see langword="null"/> for as tall as its content. Text taller than a
	/// height given is cut at its last whole line.
	/// </summary>
	public Length? Height { get; init; }

	/// <summary>
	/// Gets a value indicating whether, placed absolutely, the item covers the whole panel, whatever its position and
	/// size, such as a background behind text; the panel is then at least as tall as the tallest item that fills it.
	/// </summary>
	public bool Fill { get; init; }

	/// <summary>
	/// Gets the element.
	/// </summary>
	public required DocumentElement Content { get; init; }
}
