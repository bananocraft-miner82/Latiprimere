namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Where a table's cell is: its section, its row in that section, and its place in the row.
/// </summary>
/// <param name="Section">The section.</param>
/// <param name="Row">The row's index within the section.</param>
/// <param name="Cell">The cell's index within the row.</param>
internal readonly record struct TableCellLocation(TableSection Section, int Row, int Cell);
