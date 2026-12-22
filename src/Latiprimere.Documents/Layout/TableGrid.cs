using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents.Layout;

/// <summary>
/// Places a table's cells in its columns: each in the next column its row leaves free, past cells spanning down from
/// rows above (ADR 0078, D6).
/// </summary>
internal static class TableGrid
{
	/// <summary>
	/// Places the cells of a part of a table: its header, rows or footer.
	/// </summary>
	/// <param name="rows">The part's rows.</param>
	/// <param name="columns">The table's columns.</param>
	/// <returns>The cells starting in each row, with where they are.</returns>
	/// <exception cref="ArgumentException">A row needs more columns than the table has, or a cell spans past the
	/// part's last row.</exception>
	internal static List<PlacedCell>[] Place(IReadOnlyList<TableRow> rows, int columns)
	{
		List<PlacedCell>[] placed = new List<PlacedCell>[rows.Count];
		List<bool[]> taken = new List<bool[]>();

		for (int row = 0; row < rows.Count; row++)
		{
			placed[row] = new List<PlacedCell>();

			while (taken.Count <= row)
			{
				taken.Add(new bool[columns]);
			}

			int column = 0;

			foreach (TableCell cell in rows[row].Cells)
			{
				while (column < columns && taken[row][column])
				{
					column++;
				}

				// Compared by subtraction, as a span from a template can be large enough to overflow a sum
				if (cell.RowSpan > rows.Count - row)
				{
					throw new ArgumentException(ExceptionMessages.FormatTableRowSpanTooFar(row + 1, cell.RowSpan, rows.Count), nameof(rows));
				}

				int end = row + cell.RowSpan;

				while (taken.Count < end)
				{
					taken.Add(new bool[columns]);
				}

				if (cell.ColumnSpan > columns - column || Enumerable.Range(row, cell.RowSpan).Any(spanned => taken[spanned].AsSpan(column, cell.ColumnSpan).Contains(true)))
				{
					throw new ArgumentException(ExceptionMessages.FormatTableRowTooWide(row + 1, (long)column + cell.ColumnSpan, columns), nameof(rows));
				}

				for (int spanned = row; spanned < end; spanned++)
				{
					taken[spanned].AsSpan(column, cell.ColumnSpan).Fill(true);
				}

				placed[row].Add(new PlacedCell(cell, row, column));
				column += cell.ColumnSpan;
			}
		}

		return placed;
	}

	/// <summary>
	/// A cell, placed.
	/// </summary>
	/// <param name="Cell">The cell.</param>
	/// <param name="Row">Its first row, in its part.</param>
	/// <param name="Column">Its first column.</param>
	internal sealed record PlacedCell(TableCell Cell, int Row, int Column)
	{
		/// <summary>Gets the cell as the table holds it, where <see cref="Cell"/> is laid out another way, such as in its
		/// column's alignment.</summary>
		public TableCell Own { get; init; } = Cell;
	}
}
