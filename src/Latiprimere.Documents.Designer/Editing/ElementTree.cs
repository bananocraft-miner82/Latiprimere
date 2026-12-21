using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Walks and rebuilds the element tree (ADR 0081, D5). Every element is an immutable record, so changing one makes a
/// new element in its place, and a new parent for that, up to the root; the branches not on that path are shared.
/// </summary>
/// <remarks>
/// A container's children are numbered as follows: a column's children and a layers element's layers in order; a
/// row's and an absolute element's items' contents in order; a decoration's content as 0; and a table's cells' contents
/// in order, the header rows' first, then the body's, then the footer's, each row's cells left to right.
/// </remarks>
internal static class ElementTree
{
	/// <summary>
	/// Gets an element's children.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>Its children, numbered as the class's remarks say; empty for an element that holds none.</returns>
	public static IReadOnlyList<DocumentElement> Children(DocumentElement element)
	{
		ArgumentNullException.ThrowIfNull(element);

		return element switch
		{
			PanelElement panel       => panel.Items.Select(item => item.Content).ToList(),
			DecorationElement decor  => [decor.Content],
			TableElement table       => ElementTree.Cells(table).Select(cell => cell.Content).ToList(),
			_                        => [],
		};
	}

	/// <summary>
	/// Gets whether an element can hold other elements.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns><see langword="true"/> for a container or a decoration.</returns>
	public static bool IsContainer(DocumentElement element)
	{
		return element is PanelElement or DecorationElement or TableElement;
	}

	/// <summary>
	/// Gets the element at a path below a root.
	/// </summary>
	/// <param name="root">The root.</param>
	/// <param name="indexes">The child indexes from the root.</param>
	/// <returns>The element.</returns>
	/// <exception cref="ArgumentOutOfRangeException">An index is past the children an element has.</exception>
	public static DocumentElement Get(DocumentElement root, IReadOnlyList<int> indexes)
	{
		ArgumentNullException.ThrowIfNull(root);
		ArgumentNullException.ThrowIfNull(indexes);

		DocumentElement element = root;

		foreach (int index in indexes)
		{
			IReadOnlyList<DocumentElement> children = ElementTree.Children(element);
			ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, children.Count, nameof(indexes));
			element = children[index];
		}

		return element;
	}

	/// <summary>
	/// Replaces the element at a path below a root, rebuilding each element above it.
	/// </summary>
	/// <param name="root">The root.</param>
	/// <param name="indexes">The child indexes from the root.</param>
	/// <param name="replacement">The element to put there.</param>
	/// <returns>The new root.</returns>
	/// <exception cref="ArgumentOutOfRangeException">An index is past the children an element has.</exception>
	public static DocumentElement Replace(DocumentElement root, IReadOnlyList<int> indexes, DocumentElement replacement)
	{
		ArgumentNullException.ThrowIfNull(root);
		ArgumentNullException.ThrowIfNull(indexes);
		ArgumentNullException.ThrowIfNull(replacement);

		return ElementTree.Replace(root, indexes, 0, replacement);
	}

	/// <summary>
	/// Makes a copy of a container with one child changed.
	/// </summary>
	/// <param name="parent">The container.</param>
	/// <param name="index">The child's index.</param>
	/// <param name="child">The new child.</param>
	/// <returns>The new container.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The container has no child at the index.</exception>
	public static DocumentElement WithChild(DocumentElement parent, int index, DocumentElement child)
	{
		ArgumentNullException.ThrowIfNull(parent);
		ArgumentNullException.ThrowIfNull(child);
		ArgumentOutOfRangeException.ThrowIfNegative(index);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, ElementTree.Children(parent).Count);

		return parent switch
		{
			PanelElement panel       => panel with { Items = ElementTree.WithItem(panel.Items, index, panel.Items[index] with { Content = child }) },
			DecorationElement decor  => decor with { Content = child },
			TableElement table       => ElementTree.WithCell(table, ElementTree.Locate(table, index), cell => cell with { Content = child }),
			_                        => throw new ArgumentOutOfRangeException(nameof(index)),
		};
	}

	/// <summary>
	/// Copies an element and everything in it, each a new object, as a pasted or duplicated element is: the designer
	/// finds an element again by its object, so a copy sharing elements with what it was copied from could be taken for
	/// it.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>The copy, equal to the element and sharing no element with it.</returns>
	public static DocumentElement Copy(DocumentElement element)
	{
		ArgumentNullException.ThrowIfNull(element);

		DocumentElement copy = element with { };
		IReadOnlyList<DocumentElement> children = ElementTree.Children(element);

		for (int index = 0; index < children.Count; index++)
		{
			copy = ElementTree.WithChild(copy, index, ElementTree.Copy(children[index]));
		}

		return copy;
	}

	/// <summary>
	/// Finds where a table's cell is, by its number among the table's children.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="index">The cell's number, as <see cref="Children"/> gives it.</param>
	/// <returns>Its section, row and place in the row.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The table has no cell with that number.</exception>
	public static TableCellLocation Locate(TableElement table, int index)
	{
		ArgumentNullException.ThrowIfNull(table);
		ArgumentOutOfRangeException.ThrowIfNegative(index);

		int remaining = index;

		foreach (TableSection section in ElementTree.Sections)
		{
			IReadOnlyList<TableRow> rows = ElementTree.Rows(table, section);

			for (int row = 0; row < rows.Count; row++)
			{
				if (remaining < rows[row].Cells.Count)
				{
					return new TableCellLocation(section, row, remaining);
				}

				remaining -= rows[row].Cells.Count;
			}
		}

		throw new ArgumentOutOfRangeException(nameof(index));
	}

	/// <summary>
	/// Gets the number among a table's children of the first cell of a row.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="section">The row's section.</param>
	/// <param name="row">The row's index in its section.</param>
	/// <returns>The number its first cell has, as <see cref="Children"/> gives it.</returns>
	public static int FirstCellIndex(TableElement table, TableSection section, int row)
	{
		ArgumentNullException.ThrowIfNull(table);

		int index = 0;

		foreach (TableSection current in ElementTree.Sections)
		{
			IReadOnlyList<TableRow> rows = ElementTree.Rows(table, current);

			for (int i = 0; i < rows.Count; i++)
			{
				if (current == section && i == row)
				{
					return index;
				}

				index += rows[i].Cells.Count;
			}
		}

		throw new ArgumentOutOfRangeException(nameof(row));
	}

	/// <summary>
	/// Gets a table's rows in one section.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="section">The section.</param>
	/// <returns>Its rows.</returns>
	public static IReadOnlyList<TableRow> Rows(TableElement table, TableSection section)
	{
		ArgumentNullException.ThrowIfNull(table);

		return section switch
		{
			TableSection.Header => table.Header,
			TableSection.Footer => table.Footer,
			_                   => table.Rows,
		};
	}

	/// <summary>
	/// Makes a copy of a table with one row changed.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="section">The row's section.</param>
	/// <param name="row">The row's index in its section.</param>
	/// <param name="change">Makes the new row from the old.</param>
	/// <returns>The new table.</returns>
	public static TableElement WithRow(TableElement table, TableSection section, int row, Func<TableRow, TableRow> change)
	{
		ArgumentNullException.ThrowIfNull(table);
		ArgumentNullException.ThrowIfNull(change);

		IReadOnlyList<TableRow> rows = ElementTree.Rows(table, section);
		IReadOnlyList<TableRow> changed = ElementTree.WithItem(rows, row, change(rows[row]));

		return section switch
		{
			TableSection.Header => table with { Header = changed },
			TableSection.Footer => table with { Footer = changed },
			_                   => table with { Rows = changed },
		};
	}

	/// <summary>
	/// Makes a copy of a table with one cell changed.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="location">Where the cell is.</param>
	/// <param name="change">Makes the new cell from the old.</param>
	/// <returns>The new table.</returns>
	public static TableElement WithCell(TableElement table, TableCellLocation location, Func<TableCell, TableCell> change)
	{
		ArgumentNullException.ThrowIfNull(table);
		ArgumentNullException.ThrowIfNull(change);

		return ElementTree.WithRow(table, location.Section, location.Row, row => row with
		{
			Cells = ElementTree.WithItem(row.Cells, location.Cell, change(row.Cells[location.Cell])),
		});
	}

	/// <summary>
	/// Gets a table's cells in the order <see cref="Children"/> numbers them.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <returns>Its cells.</returns>
	public static IEnumerable<TableCell> Cells(TableElement table)
	{
		ArgumentNullException.ThrowIfNull(table);

		return ElementTree.Sections.SelectMany(section => ElementTree.Rows(table, section)).SelectMany(row => row.Cells);
	}

	/// <summary>Gets a table's sections, in the order their cells are numbered.</summary>
	private static TableSection[] Sections { get; } = [TableSection.Header, TableSection.Body, TableSection.Footer];

	/// <summary>
	/// Replaces the element at a path below an element, from a given depth.
	/// </summary>
	/// <param name="element">The element at the depth.</param>
	/// <param name="indexes">The whole path's child indexes.</param>
	/// <param name="depth">How far along the path the element is.</param>
	/// <param name="replacement">The element to put at the path's end.</param>
	/// <returns>The new element at the depth.</returns>
	private static DocumentElement Replace(DocumentElement element, IReadOnlyList<int> indexes, int depth, DocumentElement replacement)
	{
		if (depth == indexes.Count)
		{
			return replacement;
		}

		IReadOnlyList<DocumentElement> children = ElementTree.Children(element);
		int index = indexes[depth];

		if (index >= children.Count)
		{
			throw new ArgumentOutOfRangeException(nameof(indexes));
		}

		return ElementTree.WithChild(element, index, ElementTree.Replace(children[index], indexes, depth + 1, replacement));
	}

	/// <summary>
	/// Makes a copy of a list with one item changed.
	/// </summary>
	/// <typeparam name="T">The items' type.</typeparam>
	/// <param name="items">The list.</param>
	/// <param name="index">The item's index.</param>
	/// <param name="item">The new item.</param>
	/// <returns>The new list.</returns>
	private static T[] WithItem<T>(IReadOnlyList<T> items, int index, T item)
	{
		T[] copy = items.ToArray();
		copy[index] = item;

		return copy;
	}
}
