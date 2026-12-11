namespace Latiprimere.Documents.Elements;

/// <summary>
/// A table's row of cells (ADR 0078, D6). It is as tall as its tallest cell, and never split across pages.
/// </summary>
public sealed record TableRow
{
	/// <summary>
	/// Gets the row's cells, each placed in the next column left free by the cells before it and by cells spanning
	/// down from rows above.
	/// </summary>
	public IReadOnlyList<TableCell> Cells { get; init; } = [];

	/// <summary>
	/// Gets the path of a collection in a template's model to repeat the row for, once for each item, or
	/// <see langword="null"/> to show it once (ADR 0079, T3). Paths inside it, and in its <see cref="When"/> and <see cref="Unless"/>, start from the item.
	/// </summary>
	/// <remarks>
	/// Only a template fills this; a <see cref="Document"/> made with it set is refused.
	/// </remarks>
	public string? Repeat { get; init; }

	/// <summary>
	/// Gets the path of a value in a template's model that shows the row only when it is <see langword="true"/>, not
	/// <see langword="null"/>, or not an empty string or collection; or <see langword="null"/> to show it always. A
	/// repeated row checks it for each item.
	/// </summary>
	public string? When { get; init; }

	/// <summary>
	/// Gets the path of a value in a template's model that hides the row when it is <see langword="true"/>, not
	/// <see langword="null"/>, or not an empty string or collection; or <see langword="null"/> to show it always.
	/// </summary>
	public string? Unless { get; init; }
}
