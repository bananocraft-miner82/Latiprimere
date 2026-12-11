using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents;

/// <summary>
/// Adds a table row's cells, left to right, each a place for one element; a cell left empty holds nothing.
/// </summary>
public sealed class TableRowBuilder
{
	/// <summary>Each cell's spans, and its element once given.</summary>
	private readonly List<(int ColumnSpan, int RowSpan, DocumentElement? Content)> cells = new List<(int ColumnSpan, int RowSpan, DocumentElement? Content)>();

	/// <summary>
	/// Initialises a new instance of the <see cref="TableRowBuilder"/> class.
	/// </summary>
	internal TableRowBuilder()
	{
	}

	/// <summary>
	/// Adds a cell in the next free column.
	/// </summary>
	/// <returns>The place for its element.</returns>
	public ElementSlot Cell()
	{
		return this.Cell(1);
	}

	/// <summary>
	/// Adds a cell in the next free column, across columns and down rows.
	/// </summary>
	/// <param name="columnSpan">How many columns it spans, at least 1.</param>
	/// <param name="rowSpan">How many rows it spans, at least 1; the rows are kept on one page.</param>
	/// <returns>The place for its element.</returns>
	/// <exception cref="ArgumentOutOfRangeException">A span is less than 1.</exception>
	public ElementSlot Cell(int columnSpan, int rowSpan = 1)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(columnSpan, 1);
		ArgumentOutOfRangeException.ThrowIfLessThan(rowSpan, 1);

		int index = this.cells.Count;
		this.cells.Add((columnSpan, rowSpan, null));

		return new ElementSlot(element => this.cells[index] = (columnSpan, rowSpan, element));
	}

	/// <summary>
	/// Adds a cell for each value from the model, in a template (ADR 0079).
	/// </summary>
	/// <param name="values">Each cell's placeholder.</param>
	/// <exception cref="ArgumentNullException"><paramref name="values"/>, or a placeholder, is
	/// <see langword="null"/>.</exception>
	public void Cells(params Placeholder[] values)
	{
		ArgumentNullException.ThrowIfNull(values);

		foreach (Placeholder value in values)
		{
			ArgumentNullException.ThrowIfNull(value, nameof(values));
			this.Cell().Text(value);
		}
	}

	/// <summary>
	/// Makes the row.
	/// </summary>
	/// <returns>The row.</returns>
	internal TableRow Build()
	{
		return new TableRow
		{
			Cells = this.cells.Select(cell => new TableCell { ColumnSpan = cell.ColumnSpan, RowSpan = cell.RowSpan, Content = cell.Content ?? new ColumnElement() }).ToArray(),
		};
	}
}
