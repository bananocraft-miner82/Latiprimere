using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Layout;

namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// Where a table's columns are on a page, from where its cells landed, so their edges can be dragged (ADR 0081, D7).
/// </summary>
internal static class TableColumns
{
	/// <summary>
	/// Finds each of a table's columns on a page.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="path">Its path.</param>
	/// <param name="boxes">Where the page's elements landed.</param>
	/// <returns>Each column's left and width, in points, or <see langword="null"/> when a column has no cell of its
	/// own on the page, as when every cell in it spans others.</returns>
	public static IReadOnlyList<(double Left, double Width)>? On(TableElement table, ElementPath path, IReadOnlyList<ElementBox> boxes)
	{
		ArgumentNullException.ThrowIfNull(table);
		ArgumentNullException.ThrowIfNull(path);
		ArgumentNullException.ThrowIfNull(boxes);

		int columns = table.Columns.Count;
		double[] lefts = Enumerable.Repeat(double.PositiveInfinity, columns).ToArray();
		double[] rights = Enumerable.Repeat(double.NegativeInfinity, columns).ToArray();
		double padLeft = table.CellPadding.Left.Points;
		double padRight = table.CellPadding.Right.Points;
		int child = 0;

		foreach (IReadOnlyList<TableRow> rows in new[] { table.Header, table.Rows, table.Footer })
		{
			// Cells are numbered as the table's children are: by section, row, then place in the row
			foreach (TableGrid.PlacedCell placed in TableGrid.Place(rows, columns).SelectMany(row => row))
			{
				ElementPath cell = path.Child(child++);

				if (placed.Cell.ColumnSpan != 1)
				{
					continue;
				}

				foreach (ElementBox box in boxes.Where(box => box.Path.Equals(cell)))
				{
					lefts[placed.Column] = Math.Min(lefts[placed.Column], box.X - padLeft);
					rights[placed.Column] = Math.Max(rights[placed.Column], box.X + box.Width + padRight);
				}
			}
		}

		if (lefts.Any(double.IsInfinity))
		{
			return null;
		}

		return lefts.Select((left, column) => (left, rights[column] - left)).ToList();
	}
}
