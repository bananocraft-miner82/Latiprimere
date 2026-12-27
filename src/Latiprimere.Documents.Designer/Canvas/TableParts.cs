using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// Finds where a table's row, column or cell is on a page, to outline it when it's chosen (ADR 0081, VD-7h).
/// </summary>
internal static class TableParts
{
	/// <summary>
	/// Finds a part of a table.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="part">The row, column or cell.</param>
	/// <param name="page">The page.</param>
	/// <returns>Its places: none when it isn't on the page, and several when a row is repeated.</returns>
	public static IReadOnlyList<ElementBox> On(TableElement table, OutlineTarget part, CanvasPage page)
	{
		ArgumentNullException.ThrowIfNull(table);
		ArgumentNullException.ThrowIfNull(part);
		ArgumentNullException.ThrowIfNull(page);

		if (part.Path is not ElementPath path)
		{
			return [];
		}

		switch (part.Kind)
		{
			case OutlineTargetKind.TableCell:
				return page.Cells.Where(cell => cell.Path.Equals(part.CellContent)).ToList();

			case OutlineTargetKind.TableRow:
				int first = ElementTree.FirstCellIndex(table, part.Section, part.Index);
				int count = ElementTree.Rows(table, part.Section)[part.Index].Cells.Count;

				// Each time the row is repeated, its cells start at one height
				return page.Cells
					.Where(cell => cell.Path.Parent().Equals(path) && cell.Path.Indexes[^1] >= first && cell.Path.Indexes[^1] < first + count)
					.GroupBy(cell => Math.Round(cell.Y, 2))
					.Select(row => TableParts.Around(path, row.ToList()))
					.ToList();

			case OutlineTargetKind.TableColumn when TableColumns.On(table, path, page.Cells) is { } columns && part.Index < columns.Count:
				(double left, double width) = columns[part.Index];

				return page.Boxes.Where(box => box.Path.Equals(path)).Select(box => new ElementBox(path, left, box.Y, width, box.Height)).ToList();

			default:
				return [];
		}
	}

	/// <summary>
	/// Makes the box around boxes, as high as the lowest of them, so a cell that spans into the next row doesn't make
	/// its own row look higher.
	/// </summary>
	/// <param name="path">The table.</param>
	/// <param name="cells">The boxes.</param>
	/// <returns>The box.</returns>
	private static ElementBox Around(ElementPath path, List<ElementBox> cells)
	{
		double left = cells.Min(cell => cell.X);

		return new ElementBox(path, left, cells[0].Y, cells.Max(cell => cell.X + cell.Width) - left, cells.Min(cell => cell.Height));
	}
}
