namespace Latiprimere.Documents.Elements;

/// <summary>
/// How a <see cref="PanelElement"/> places its items (ADR 0078, D1 as amended on 2026-12-20, one Panel, with modes).
/// </summary>
public enum PanelMode
{
	/// <summary>
	/// One under another, each as wide as the panel, flowing on to the next page when the page is full. The panel
	/// splits between its items, and inside one that can split itself, such as text.
	/// </summary>
	StackVertically = 0,

	/// <summary>
	/// Side by side, left to right, each in a width of its own: fixed, a share of what's left, or as wide as its
	/// content. The panel is as tall as its tallest item, and each item's space is that tall, so backgrounds and borders
	/// line up. It isn't split across pages: one that doesn't fit moves to the next.
	/// </summary>
	StackHorizontally = 1,

	/// <summary>
	/// Each at a position from the panel's top left, as on a label, rather than flowing. Items may overlap; later ones
	/// are drawn over earlier ones, and one that fills the panel covers all of it. The panel isn't split across pages.
	/// </summary>
	Absolute = 2,

	/// <summary>
	/// Along a line, left to right, each as wide as its content or at a fixed width, a new line starting when the next
	/// doesn't fit, as for cards or badges from a collection. Each line is as tall as its tallest item. The panel splits
	/// across pages between its lines, never inside an item.
	/// </summary>
	FlowHorizontally = 3,

	/// <summary>
	/// Down a column, a new one starting to the right when the next doesn't fit the height: the panel's where a
	/// <see cref="SizeElement"/> gives it one, and what's left of the page otherwise. Each column is as wide as its
	/// widest item. When the width runs out, the panel goes on on the next page, never splitting an item.
	/// </summary>
	FlowVertically = 4,
}
