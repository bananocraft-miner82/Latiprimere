using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Layout;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The edits that add and take away a table's columns and rows (ADR 0081, VD-7h), anywhere in it: a cell that spans
/// where a column or a row goes in spans it too, and one that spans a column or a row taken away spans one less.
/// </summary>
internal static class TableEdits
{
	/// <summary>The most columns or rows the properties panel takes.</summary>
	public const int MostTyped = 100;

	/// <summary>
	/// Inserts a column of empty cells.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="table">The table.</param>
	/// <param name="at">The new column's place, from 0 to the number of columns.</param>
	/// <param name="beside">The column it's inserted beside, whose width it shares.</param>
	/// <returns>The document with the column, chosen.</returns>
	public static EditResult InsertColumn(DesignDocument document, ElementPath table, int at, int beside)
	{
		TableElement element = TableEdits.Table(document, table);
		ArgumentOutOfRangeException.ThrowIfNegative(at);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(at, element.Columns.Count);
		ArgumentOutOfRangeException.ThrowIfNegative(beside);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(beside, element.Columns.Count);

		List<TableColumn> columns = element.Columns.ToList();
		ItemWidth width = columns[beside].Width;

		if (!TableEdits.AreEqualShares(columns))
		{
			// The new column takes half of the one it's beside, so no other column moves
			switch (width.Sizing)
			{
				case ItemSizing.Relative:
					double half = Math.Round(width.Share / 2, 3);
					columns[beside] = columns[beside] with { Width = ItemWidth.Relative(width.Share - half) };
					width = ItemWidth.Relative(half);
					break;

				case ItemSizing.Fixed:
					width = ItemWidth.Fixed(Length.FromPoints(width.FixedWidth.Points / 2));
					columns[beside] = columns[beside] with { Width = width };
					break;
			}
		}

		columns.Insert(at, new TableColumn { Width = width });

		return new EditResult(document.With(table, TableEdits.Widened(element, columns, at)), OutlineTarget.TableColumn(table, at));
	}

	/// <summary>
	/// Deletes a column, with the cells in it. Its width goes to the column before it, or else after it, so no other
	/// column moves, unless the table's columns are equal shares, which stay equal.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="table">The table.</param>
	/// <param name="column">The column.</param>
	/// <returns>The document without the column, with the next column chosen, or the one before.</returns>
	/// <exception cref="InvalidOperationException">The table has one column.</exception>
	public static EditResult DeleteColumn(DesignDocument document, ElementPath table, int column)
	{
		TableElement element = TableEdits.Table(document, table);
		ArgumentOutOfRangeException.ThrowIfNegative(column);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, element.Columns.Count);

		TableElement narrower = TableEdits.WithoutColumn(element, column);

		return new EditResult(document.With(table, narrower), OutlineTarget.TableColumn(table, Math.Min(column, narrower.Columns.Count - 1)));
	}

	/// <summary>
	/// Inserts a row of empty cells.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="table">The table.</param>
	/// <param name="section">The section.</param>
	/// <param name="at">The new row's place in the section, from 0 to its number of rows.</param>
	/// <returns>The document with the row, chosen.</returns>
	public static EditResult InsertRow(DesignDocument document, ElementPath table, TableSection section, int at)
	{
		TableElement element = TableEdits.Table(document, table);
		IReadOnlyList<TableRow> rows = ElementTree.Rows(element, section);
		ArgumentOutOfRangeException.ThrowIfNegative(at);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(at, rows.Count);

		List<List<TableCell>> cells = TableEdits.Cells(rows);
		int columns = element.Columns.Count;

		foreach (TableGrid.PlacedCell placed in TableGrid.Place(rows, columns).SelectMany(row => row))
		{
			if (placed.Row < at && at < placed.Row + placed.Cell.RowSpan)
			{
				TableEdits.Replace(cells[placed.Row], placed.Cell, placed.Cell with { RowSpan = placed.Cell.RowSpan + 1 });
				columns -= placed.Cell.ColumnSpan;
			}
		}

		List<TableRow> changed = TableEdits.WithCells(rows, cells);
		changed.Insert(at, NewElements.EmptyRow(columns));

		return new EditResult(document.With(table, TableEdits.WithRows(element, section, changed)), OutlineTarget.TableRow(table, section, at));
	}

	/// <summary>
	/// Deletes a row. A cell that starts in it and spans more goes on in the row below.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="table">The table.</param>
	/// <param name="section">The row's section.</param>
	/// <param name="row">The row.</param>
	/// <returns>The document without the row, with the next row chosen, or the one before, or the table.</returns>
	public static EditResult DeleteRow(DesignDocument document, ElementPath table, TableSection section, int row)
	{
		TableElement element = TableEdits.Table(document, table);
		IReadOnlyList<TableRow> rows = ElementTree.Rows(element, section);
		ArgumentOutOfRangeException.ThrowIfNegative(row);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, rows.Count);

		List<TableRow> changed = TableEdits.WithoutRow(rows, element.Columns.Count, row);
		OutlineTarget chosen = changed.Count == 0 ? OutlineTarget.Element(table) : OutlineTarget.TableRow(table, section, Math.Min(row, changed.Count - 1));

		return new EditResult(document.With(table, TableEdits.WithRows(element, section, changed)), chosen);
	}

	/// <summary>
	/// Gives a table a number of columns, adding or taking away the last ones. A new one is as wide as the others are on
	/// average.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="count">How many.</param>
	/// <returns>The new table.</returns>
	public static TableElement WithColumnCount(TableElement table, int count)
	{
		ArgumentNullException.ThrowIfNull(table);
		ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(count, TableEdits.MostTyped);

		while (table.Columns.Count > count)
		{
			table = TableEdits.WithoutColumn(table, table.Columns.Count - 1);
		}

		if (table.Columns.Count < count)
		{
			double share = Math.Round(table.Columns.Where(column => column.Width.Sizing == ItemSizing.Relative).Select(column => column.Width.Share).DefaultIfEmpty(1).Average(), 3);

			while (table.Columns.Count < count)
			{
				table = TableEdits.Widened(table, [.. table.Columns, TableColumn.Relative(share)], table.Columns.Count);
			}
		}

		return table;
	}

	/// <summary>
	/// Gives a table a number of body rows, adding or taking away the last ones.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="count">How many.</param>
	/// <returns>The new table.</returns>
	public static TableElement WithRowCount(TableElement table, int count)
	{
		ArgumentNullException.ThrowIfNull(table);
		ArgumentOutOfRangeException.ThrowIfNegative(count);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(count, TableEdits.MostTyped);

		List<TableRow> rows = table.Rows.ToList();

		while (rows.Count > count)
		{
			rows = TableEdits.WithoutRow(rows, table.Columns.Count, rows.Count - 1);
		}

		while (rows.Count < count)
		{
			rows.Add(NewElements.EmptyRow(table.Columns.Count));
		}

		return table with { Rows = rows };
	}

	/// <summary>
	/// Takes a column away.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="column">The column.</param>
	/// <returns>The new table.</returns>
	/// <exception cref="InvalidOperationException">The table has one column.</exception>
	private static TableElement WithoutColumn(TableElement table, int column)
	{
		int count = table.Columns.Count;

		if (count < 2)
		{
			throw new InvalidOperationException(DesignerStrings.EditLastColumn);
		}

		IReadOnlyList<TableRow> narrow(IReadOnlyList<TableRow> rows)
		{
			List<List<TableCell>> cells = TableEdits.Cells(rows);

			foreach (TableGrid.PlacedCell placed in TableGrid.Place(rows, count).SelectMany(row => row))
			{
				if (column >= placed.Column && column < placed.Column + placed.Cell.ColumnSpan)
				{
					TableEdits.Replace(cells[placed.Row], placed.Cell, placed.Cell.ColumnSpan > 1 ? placed.Cell with { ColumnSpan = placed.Cell.ColumnSpan - 1 } : null);
				}
			}

			return TableEdits.WithCells(rows, cells);
		}

		return table with
		{
			Columns = TableEdits.WidthsWithout(table.Columns, column),
			Header  = narrow(table.Header),
			Rows    = narrow(table.Rows),
			Footer  = narrow(table.Footer),
		};
	}

	/// <summary>
	/// Takes a column's width away, giving it to one beside it.
	/// </summary>
	/// <param name="columns">The columns.</param>
	/// <param name="column">The one taken away.</param>
	/// <returns>The others.</returns>
	private static List<TableColumn> WidthsWithout(IReadOnlyList<TableColumn> columns, int column)
	{
		ItemWidth leaving = columns[column].Width;
		List<TableColumn> left = columns.ToList();
		left.RemoveAt(column);

		if (leaving.Sizing == ItemSizing.Auto || TableEdits.AreEqualShares(columns))
		{
			return left;
		}

		// The nearest before it, or else after it, of its own kind; shares take up a fixed width by themselves
		int[] nearest = [.. Enumerable.Range(0, column).Reverse(), .. Enumerable.Range(column, left.Count - column)];
		bool hasShares = left.Any(other => other.Width.Sizing == ItemSizing.Relative);

		if (nearest.Cast<int?>().FirstOrDefault(at => left[at!.Value].Width.Sizing == leaving.Sizing) is not int taker || (leaving.Sizing == ItemSizing.Fixed && hasShares))
		{
			return left;
		}

		ItemWidth own = left[taker].Width;

		left[taker] = left[taker] with
		{
			Width = leaving.Sizing == ItemSizing.Relative
				? ItemWidth.Relative(Math.Round(own.Share + leaving.Share, 10))
				: ItemWidth.Fixed(Length.FromPoints(own.FixedWidth.Points + leaving.FixedWidth.Points)),
		};

		return left;
	}

	/// <summary>
	/// Puts empty cells in every row for a new column.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="columns">Its columns, with the new one.</param>
	/// <param name="at">The new one's place.</param>
	/// <returns>The new table.</returns>
	private static TableElement Widened(TableElement table, IReadOnlyList<TableColumn> columns, int at)
	{
		int count = table.Columns.Count;

		IReadOnlyList<TableRow> widen(IReadOnlyList<TableRow> rows)
		{
			List<List<TableCell>> cells = TableEdits.Cells(rows);
			List<TableGrid.PlacedCell>[] placed = TableGrid.Place(rows, count);
			int[] before = new int[rows.Count];
			bool[] spanned = new bool[rows.Count];

			foreach (TableGrid.PlacedCell cell in placed.SelectMany(row => row))
			{
				int end = cell.Column + cell.Cell.ColumnSpan;
				bool spans = cell.Column < at && at < end;

				if (spans)
				{
					TableEdits.Replace(cells[cell.Row], cell.Cell, cell.Cell with { ColumnSpan = cell.Cell.ColumnSpan + 1 });
				}

				for (int row = cell.Row; row < cell.Row + cell.Cell.RowSpan; row++)
				{
					spanned[row] |= spans;
					before[row] += end <= at ? cell.Cell.ColumnSpan : 0;
				}
			}

			for (int row = 0; row < rows.Count; row++)
			{
				// A row that ends before the new column stays as short as it is
				if (!spanned[row] && before[row] == at)
				{
					cells[row].Insert(placed[row].Count(cell => cell.Column < at), NewElements.EmptyCell());
				}
			}

			return TableEdits.WithCells(rows, cells);
		}

		return table with { Columns = columns, Header = widen(table.Header), Rows = widen(table.Rows), Footer = widen(table.Footer) };
	}

	/// <summary>
	/// Takes a row away.
	/// </summary>
	/// <param name="rows">The section's rows.</param>
	/// <param name="columns">How many columns the table has.</param>
	/// <param name="row">The row.</param>
	/// <returns>The others.</returns>
	private static List<TableRow> WithoutRow(IReadOnlyList<TableRow> rows, int columns, int row)
	{
		List<List<TableCell>> cells = TableEdits.Cells(rows);
		List<TableGrid.PlacedCell>[] placed = TableGrid.Place(rows, columns);
		int carried = 0;

		foreach (TableGrid.PlacedCell cell in placed.SelectMany(found => found))
		{
			if (row < cell.Row || row >= cell.Row + cell.Cell.RowSpan || cell.Cell.RowSpan == 1)
			{
				continue;
			}

			TableCell shorter = cell.Cell with { RowSpan = cell.Cell.RowSpan - 1 };

			if (cell.Row < row)
			{
				TableEdits.Replace(cells[cell.Row], cell.Cell, shorter);
			}
			else
			{
				cells[row + 1].Insert(placed[row + 1].Count(below => below.Column < cell.Column) + carried++, shorter);
			}
		}

		List<TableRow> left = TableEdits.WithCells(rows, cells);
		left.RemoveAt(row);

		return left;
	}

	/// <summary>
	/// Gets whether a table's columns are equal shares, as a new table's are, so they stay equal as it gains and loses
	/// columns.
	/// </summary>
	/// <param name="columns">The columns.</param>
	/// <returns>Whether they are.</returns>
	private static bool AreEqualShares(IReadOnlyList<TableColumn> columns)
	{
		return columns.All(column => column.Width.Sizing == ItemSizing.Relative && column.Width.Share == columns[0].Width.Share);
	}

	/// <summary>
	/// Copies rows' cells, to change them.
	/// </summary>
	/// <param name="rows">The rows.</param>
	/// <returns>Each row's cells.</returns>
	private static List<List<TableCell>> Cells(IReadOnlyList<TableRow> rows)
	{
		return rows.Select(row => row.Cells.ToList()).ToList();
	}

	/// <summary>
	/// Makes rows with the cells they have now, keeping each row whose cells are as they were.
	/// </summary>
	/// <param name="rows">The rows.</param>
	/// <param name="cells">Each row's cells.</param>
	/// <returns>The rows.</returns>
	private static List<TableRow> WithCells(IReadOnlyList<TableRow> rows, List<List<TableCell>> cells)
	{
		return rows.Select((row, index) => row.Cells.SequenceEqual(cells[index], ReferenceEqualityComparer.Instance) ? row : row with { Cells = cells[index] }).ToList();
	}

	/// <summary>
	/// Replaces a cell in a row, found by the object, as empty cells are equal to one another.
	/// </summary>
	/// <param name="cells">The row's cells.</param>
	/// <param name="cell">The cell.</param>
	/// <param name="with">The one in its place, or <see langword="null"/> to take it away.</param>
	private static void Replace(List<TableCell> cells, TableCell cell, TableCell? with)
	{
		int index = cells.FindIndex(found => ReferenceEquals(found, cell));

		if (with is null)
		{
			cells.RemoveAt(index);
		}
		else
		{
			cells[index] = with;
		}
	}

	/// <summary>
	/// Gets a table, checking it is one.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The table's path.</param>
	/// <returns>The table.</returns>
	/// <exception cref="InvalidOperationException">The element isn't a table.</exception>
	private static TableElement Table(DesignDocument document, ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		return document.Get(path) as TableElement ?? throw new InvalidOperationException(DesignerStrings.EditNotATable);
	}

	/// <summary>
	/// Makes a copy of a table with a section's rows replaced.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="section">The section.</param>
	/// <param name="rows">Its new rows.</param>
	/// <returns>The new table.</returns>
	private static TableElement WithRows(TableElement table, TableSection section, IReadOnlyList<TableRow> rows)
	{
		return section switch
		{
			TableSection.Header => table with { Header = rows },
			TableSection.Footer => table with { Footer = rows },
			_                   => table with { Rows = rows },
		};
	}
}
