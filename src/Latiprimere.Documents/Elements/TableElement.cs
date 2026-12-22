namespace Latiprimere.Documents.Elements;

/// <summary>
/// A table (ADR 0078, D6): columns of fixed, relative or automatic widths; header rows, repeated at the top of each
/// page the table continues on; its rows, each moved to the next page whole; and footer rows, at its end.
/// </summary>
/// <remarks>
/// A table splits between rows across pages, unless it is inside something that doesn't split, such as a row, a cell
/// or a box of fixed height, where it is cut at its last whole row.
/// </remarks>
public sealed record TableElement : DocumentElement
{
	/// <summary>
	/// Gets the columns: their widths, and how their cells' content is placed across them.
	/// </summary>
	public IReadOnlyList<TableColumn> Columns { get; init; } = [];

	/// <summary>
	/// Gets the header rows, at the top of the table and of each page it continues on.
	/// </summary>
	public IReadOnlyList<TableRow> Header { get; init; } = [];

	/// <summary>
	/// Gets the table's rows.
	/// </summary>
	public IReadOnlyList<TableRow> Rows { get; init; } = [];

	/// <summary>
	/// Gets the footer rows, at the end of the table.
	/// </summary>
	public IReadOnlyList<TableRow> Footer { get; init; } = [];

	/// <summary>
	/// Gets the space inside every cell, around what it holds: none unless given.
	/// </summary>
	public Edges CellPadding { get; init; }

	/// <summary>
	/// Gets the background of every second row of <see cref="Rows"/>, starting with the second, or
	/// <see langword="null"/> for none.
	/// </summary>
	public Color? AlternateRowBackground { get; init; }

	/// <summary>
	/// Gets the text style of the header rows' text that gives none, or <see langword="null"/> to inherit it.
	/// </summary>
	public TextStyle? HeaderStyle { get; init; }

	/// <summary>
	/// Gets the colour behind the header rows, or <see langword="null"/> for none.
	/// </summary>
	public Color? HeaderBackground { get; init; }

	/// <summary>
	/// Gets the lines drawn on the cells' edges, or <see langword="null"/> for none.
	/// </summary>
	public TableLines? Lines { get; init; }
}
