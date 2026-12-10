namespace Latiprimere.Documents.Elements;

/// <summary>
/// A table's cell: an element, in the next column its row leaves free, across one or more columns and down one or
/// more rows (ADR 0078, D6).
/// </summary>
public sealed record TableCell
{
	/// <summary>
	/// Gets how many columns the cell spans: 1 unless given.
	/// </summary>
	public int ColumnSpan { get; init; } = 1;

	/// <summary>
	/// Gets how many rows the cell spans: 1 unless given. Rows a cell spans are kept on one page.
	/// </summary>
	public int RowSpan { get; init; } = 1;

	/// <summary>
	/// Gets what the cell holds. It is laid out in the cell's whole space, as tall as its rows, so a background or
	/// border around it fills the cell.
	/// </summary>
	public required DocumentElement Content { get; init; }
}
