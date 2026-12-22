using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Layout;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Where in a table something is, for the table's commands to work against (ADR 0081, VD-7h): the table around what's
/// chosen, and the row and the column it's in, where it's in one.
/// </summary>
/// <param name="Table">The table.</param>
/// <param name="Section">The section the row is in.</param>
/// <param name="Row">The row, or <see langword="null"/> when the table or a column is chosen.</param>
/// <param name="RowSpan">How many rows the cell spans.</param>
/// <param name="Column">The column, or <see langword="null"/> when the table or a row is chosen.</param>
/// <param name="ColumnSpan">How many columns the cell spans.</param>
internal sealed record TablePlace(ElementPath Table, TableSection Section, int? Row, int RowSpan, int? Column, int ColumnSpan)
{
	/// <summary>
	/// Finds where something is in the table nearest around it, which is itself when it's a table.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="target">What's chosen.</param>
	/// <returns>The place, or <see langword="null"/> when it isn't in a table.</returns>
	public static TablePlace? Of(DesignDocument document, OutlineTarget target)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(target);

		if (target.Path is not ElementPath path || !target.Exists(document))
		{
			return null;
		}

		switch (target.Kind)
		{
			case OutlineTargetKind.TableRow:
				return new TablePlace(path, target.Section, target.Index, 1, null, 1);

			case OutlineTargetKind.TableColumn:
				return new TablePlace(path, TableSection.Body, null, 1, target.Index, 1);

			case OutlineTargetKind.TableCell:
				return TablePlace.OfCell((TableElement)document.Get(path), path, target.Index);
		}

		if (document.Get(path) is TableElement)
		{
			return new TablePlace(path, TableSection.Body, null, 1, null, 1);
		}

		for (ElementPath at = path; !at.IsRoot; at = at.Parent())
		{
			if (document.Get(at.Parent()) is TableElement table)
			{
				return TablePlace.OfCell(table, at.Parent(), at.Indexes[^1]);
			}
		}

		return null;
	}

	/// <summary>
	/// Finds a cell's row and column.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="path">Its path.</param>
	/// <param name="cell">The cell's number among the table's children.</param>
	/// <returns>The place.</returns>
	private static TablePlace OfCell(TableElement table, ElementPath path, int cell)
	{
		TableCellLocation location = ElementTree.Locate(table, cell);
		TableGrid.PlacedCell placed = TableGrid.Place(ElementTree.Rows(table, location.Section), table.Columns.Count)[location.Row][location.Cell];

		return new TablePlace(path, location.Section, location.Row, placed.Cell.RowSpan, placed.Column, placed.Cell.ColumnSpan);
	}
}
