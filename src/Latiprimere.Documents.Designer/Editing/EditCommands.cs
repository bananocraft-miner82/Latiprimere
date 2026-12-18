using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Layout;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The edits that change a document's structure (ADR 0081, D5): each makes a new document from the one given, with
/// what's chosen afterwards, and none needs the UI, so they're tested alone and a second UI could use them.
/// </summary>
/// <remarks>
/// A column, layers, a row and placed items hold a list of elements, which can grow and shrink. A decoration and a
/// table's cell hold one, which can't be taken away: deleting a decoration's content deletes the decoration, and
/// deleting a cell's leaves it empty text.
/// </remarks>
internal static class EditCommands
{
	/// <summary>
	/// Inserts an element: into what's chosen when it holds a list, last; otherwise after it. After an element that
	/// isn't in a list, such as a part's top element or a cell's, the two are put in a column.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="at">What's chosen.</param>
	/// <param name="element">The element to insert.</param>
	/// <returns>The document with the element, chosen.</returns>
	public static EditResult Insert(DesignDocument document, OutlineTarget at, DocumentElement element)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(at);
		ArgumentNullException.ThrowIfNull(element);

		// The document, or a table's row, insert into the content, or after the table
		ElementPath path = at.Path ?? ElementPath.Root(DesignPart.Content);
		DocumentElement chosen = document.Get(path);

		if (at.Kind != OutlineTargetKind.TableRow && EditCommands.IsList(chosen))
		{
			int count = ElementTree.Children(chosen).Count;

			return EditCommands.Placed(document.With(path, EditCommands.InsertChild(chosen, count, element)), element);
		}

		if (!path.IsRoot && EditCommands.IsList(document.Get(path.Parent())))
		{
			ElementPath parent = path.Parent();
			DocumentElement list = document.Get(parent);

			return EditCommands.Placed(document.With(parent, EditCommands.InsertChild(list, path.Indexes[^1] + 1, element)), element);
		}

		ColumnElement column = new ColumnElement { Children = [chosen, element] };

		return EditCommands.Placed(document.With(path, column), element);
	}

	/// <summary>
	/// Inserts an element against another: before or after it in its list, or into it, last, as the menu on the
	/// canvas and the outline does (ADR 0081, D7 as amended). Before or after an element that isn't in a list, such as
	/// a part's top element or a cell's, the two are put in a column.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="at">The element it goes against.</param>
	/// <param name="position">Where, against it.</param>
	/// <param name="element">The element to insert.</param>
	/// <returns>The document with the element, chosen.</returns>
	/// <exception cref="InvalidOperationException">Into an element that doesn't hold a list.</exception>
	public static EditResult InsertAt(DesignDocument document, ElementPath at, DropPosition position, DocumentElement element)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(at);
		ArgumentNullException.ThrowIfNull(element);

		DocumentElement target = document.Get(at);

		if (position == DropPosition.Into)
		{
			return EditCommands.IsList(target)
				? EditCommands.Placed(document.With(at, EditCommands.InsertChild(target, ElementTree.Children(target).Count, element)), element)
				: throw new InvalidOperationException(DesignerStrings.EditNotAList);
		}

		int after = position == DropPosition.After ? 1 : 0;

		if (!at.IsRoot && EditCommands.IsList(document.Get(at.Parent())))
		{
			ElementPath parent = at.Parent();

			return EditCommands.Placed(document.With(parent, EditCommands.InsertChild(document.Get(parent), at.Indexes[^1] + after, element)), element);
		}

		ColumnElement column = new ColumnElement { Children = after == 1 ? [target, element] : [element, target] };

		return EditCommands.Placed(document.With(at, column), element);
	}

	/// <summary>
	/// Gives the document a header or a footer, of one line of text, if it has none.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="part">The header or the footer.</param>
	/// <returns>The document with the part, its top element chosen.</returns>
	/// <exception cref="InvalidOperationException">The document has the part already.</exception>
	public static EditResult AddPart(DesignDocument document, DesignPart part)
	{
		ArgumentNullException.ThrowIfNull(document);

		if (document.Root(part) is not null)
		{
			throw new InvalidOperationException(DesignerStrings.EditPartExists);
		}

		string text = part == DesignPart.Header ? DesignerStrings.PartHeader : DesignerStrings.PartFooter;
		ColumnElement root = new ColumnElement { Children = [NewElements.Text(text)] };

		return new EditResult(document.WithRoot(part, root), OutlineTarget.Element(ElementPath.Root(part)));
	}

	/// <summary>
	/// Deletes an element. A part's top element empties the content, or takes the header or footer away; one in a
	/// decoration deletes the decoration; one in a table's cell leaves it empty text.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	/// <returns>The document without it, with its next sibling chosen, or the one before, or its container.</returns>
	public static EditResult Delete(DesignDocument document, ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		_ = document.Get(path);

		if (path.IsRoot)
		{
			DocumentElement? emptied = path.Part == DesignPart.Content ? new ColumnElement() : null;
			OutlineTarget chosen = emptied is null ? OutlineTarget.Document : OutlineTarget.Element(path);

			return new EditResult(document.WithRoot(path.Part, emptied), chosen);
		}

		ElementPath parentPath = path.Parent();
		DocumentElement parent = document.Get(parentPath);
		int index = path.Indexes[^1];

		if (EditCommands.IsList(parent))
		{
			DocumentElement shorter = EditCommands.RemoveChild(parent, index);
			int left = ElementTree.Children(shorter).Count;
			OutlineTarget chosen = left == 0
				? OutlineTarget.Element(parentPath)
				: OutlineTarget.Element(parentPath.Child(Math.Min(index, left - 1)));

			return new EditResult(document.With(parentPath, shorter), chosen);
		}

		if (parent is TableElement)
		{
			return new EditResult(document.With(path, NewElements.Text(string.Empty)), OutlineTarget.Element(path));
		}

		// A decoration with nothing in it is nothing
		return EditCommands.Delete(document, parentPath);
	}

	/// <summary>
	/// Puts a copy of an element after it.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	/// <returns>The document with the copy, chosen.</returns>
	public static EditResult Duplicate(DesignDocument document, ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		// After the element, even when it holds a list, so the copy isn't put inside it
		DocumentElement copy = document.Get(path) with { };

		if (!path.IsRoot && EditCommands.IsList(document.Get(path.Parent())))
		{
			ElementPath parent = path.Parent();

			return EditCommands.Placed(document.With(parent, EditCommands.InsertChild(document.Get(parent), path.Indexes[^1] + 1, copy)), copy);
		}

		return EditCommands.Placed(document.With(path, new ColumnElement { Children = [document.Get(path), copy] }), copy);
	}

	/// <summary>
	/// Moves an element into a list, at an index, as dragging it in the outline does.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="from">The element.</param>
	/// <param name="into">The container of the list to move it into.</param>
	/// <param name="index">Where in the list, counted before the element is taken from where it was.</param>
	/// <returns>The document with the element moved, chosen.</returns>
	/// <exception cref="InvalidOperationException">The element would go into itself, or the container holds no
	/// list.</exception>
	public static EditResult Move(DesignDocument document, ElementPath from, ElementPath into, int index)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(from);
		ArgumentNullException.ThrowIfNull(into);

		if (EditCommands.IsWithin(into, from))
		{
			throw new InvalidOperationException(DesignerStrings.EditMoveIntoItself);
		}

		DocumentElement container = document.Get(into);

		if (!EditCommands.IsList(container))
		{
			throw new InvalidOperationException(DesignerStrings.EditNotAList);
		}

		ArgumentOutOfRangeException.ThrowIfNegative(index);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(index, ElementTree.Children(container).Count);

		// A stand-in keeps the element's place while the element is put in its new one, so neither path moves; then
		// the stand-in is deleted as the element would be
		DocumentElement moved = document.Get(from) with { };
		SpacerElement standIn = new SpacerElement();
		DesignDocument held = document.With(from, standIn);
		held = held.With(into, EditCommands.InsertChild(held.Get(into), index, moved));
		DesignDocument done = EditCommands.Delete(held, held.Find(standIn)!).Document;

		return EditCommands.Placed(done, moved);
	}

	/// <summary>
	/// Puts a copy of an element into a list, at an index, as dragging it with Ctrl does (ADR 0081, D7 as amended on
	/// 2026-12-18).
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="from">The element.</param>
	/// <param name="into">The container of the list to put the copy into.</param>
	/// <param name="index">Where in the list.</param>
	/// <returns>The document with the copy, chosen.</returns>
	/// <exception cref="InvalidOperationException">The container holds no list.</exception>
	public static EditResult CopyTo(DesignDocument document, ElementPath from, ElementPath into, int index)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(from);
		ArgumentNullException.ThrowIfNull(into);

		DocumentElement container = document.Get(into);

		if (!EditCommands.IsList(container))
		{
			throw new InvalidOperationException(DesignerStrings.EditNotAList);
		}

		ArgumentOutOfRangeException.ThrowIfNegative(index);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(index, ElementTree.Children(container).Count);

		// A new object, so the copy is found by itself, not as the element it was copied from
		DocumentElement copy = document.Get(from) with { };

		return EditCommands.Placed(document.With(into, EditCommands.InsertChild(container, index, copy)), copy);
	}

	/// <summary>
	/// Moves an element one place up or down its list, as Alt with the arrow keys does.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	/// <param name="step">-1 for up, 1 for down.</param>
	/// <returns>The document with the element moved, chosen; unchanged at the list's end.</returns>
	/// <exception cref="InvalidOperationException">The element isn't in a list.</exception>
	public static EditResult MoveBy(DesignDocument document, ElementPath path, int step)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		if (path.IsRoot || !EditCommands.IsList(document.Get(path.Parent())))
		{
			throw new InvalidOperationException(DesignerStrings.EditNotInAList);
		}

		ElementPath parent = path.Parent();
		int index = path.Indexes[^1];
		int count = ElementTree.Children(document.Get(parent)).Count;
		int target = index + step;

		if (target < 0 || target >= count)
		{
			return new EditResult(document, OutlineTarget.Element(path));
		}

		// Counted before the element is taken out: down one is past the next element
		return EditCommands.Move(document, path, parent, step > 0 ? target + 1 : target);
	}

	/// <summary>
	/// Wraps an element in a decoration, such as padding or a border.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	/// <param name="kind">The decoration.</param>
	/// <returns>The document with the decoration in the element's place, chosen.</returns>
	public static EditResult Wrap(DesignDocument document, ElementPath path, WrapKind kind)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		DecorationElement wrapper = NewElements.Wrap(kind, document.Get(path), document.DefaultTextStyle);

		return new EditResult(document.With(path, wrapper), OutlineTarget.Element(path));
	}

	/// <summary>
	/// Takes a decoration away, leaving what it wrapped in its place.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The decoration.</param>
	/// <returns>The document with the content in the decoration's place, chosen.</returns>
	/// <exception cref="InvalidOperationException">The element isn't a decoration.</exception>
	public static EditResult Unwrap(DesignDocument document, ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		if (document.Get(path) is not DecorationElement decoration)
		{
			throw new InvalidOperationException(DesignerStrings.EditNotADecoration);
		}

		return new EditResult(document.With(path, decoration.Content), OutlineTarget.Element(path));
	}

	/// <summary>
	/// Inserts an empty row in a table, after a row, or first in a section with none.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="table">The table.</param>
	/// <param name="section">The section.</param>
	/// <param name="after">The row it goes after, or -1 for first.</param>
	/// <returns>The document with the row, chosen.</returns>
	public static EditResult InsertRow(DesignDocument document, ElementPath table, TableSection section, int after)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(table);

		TableElement element = EditCommands.Table(document, table);
		List<TableRow> rows = ElementTree.Rows(element, section).ToList();
		ArgumentOutOfRangeException.ThrowIfLessThan(after, -1);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(after, rows.Count);
		rows.Insert(after + 1, NewElements.EmptyRow(element.Columns.Count));

		return new EditResult(document.With(table, EditCommands.WithRows(element, section, rows)), OutlineTarget.TableRow(table, section, after + 1));
	}

	/// <summary>
	/// Deletes a table's row.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="table">The table.</param>
	/// <param name="section">The row's section.</param>
	/// <param name="row">The row.</param>
	/// <returns>The document without the row, with the next row chosen, or the one before, or the table.</returns>
	public static EditResult DeleteRow(DesignDocument document, ElementPath table, TableSection section, int row)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(table);

		TableElement element = EditCommands.Table(document, table);
		List<TableRow> rows = ElementTree.Rows(element, section).ToList();
		ArgumentOutOfRangeException.ThrowIfNegative(row);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, rows.Count);
		rows.RemoveAt(row);
		OutlineTarget chosen = rows.Count == 0 ? OutlineTarget.Element(table) : OutlineTarget.TableRow(table, section, Math.Min(row, rows.Count - 1));

		return new EditResult(document.With(table, EditCommands.WithRows(element, section, rows)), chosen);
	}

	/// <summary>
	/// Adds a column to a table, last, a share of the width as the others are, with empty text in each row.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="table">The table.</param>
	/// <returns>The document with the column, the table chosen.</returns>
	public static EditResult AddColumn(DesignDocument document, ElementPath table)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(table);

		TableElement element = EditCommands.Table(document, table);

		// Every row ends where the last column did, so one more cell fills the new column whatever spans above it
		static IReadOnlyList<TableRow> widen(IReadOnlyList<TableRow> rows)
		{
			return rows.Select(row => row with { Cells = row.Cells.Append(NewElements.EmptyCell()).ToList() }).ToList();
		}

		TableElement wider = element with
		{
			Columns = element.Columns.Append(ItemWidth.Relative(1)).ToList(),
			Header  = widen(element.Header),
			Rows    = widen(element.Rows),
			Footer  = widen(element.Footer),
		};

		return new EditResult(document.With(table, wider), OutlineTarget.Element(table));
	}

	/// <summary>
	/// Takes a table's last column away, with the cells in it; a cell that spans into it spans one column less.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="table">The table.</param>
	/// <returns>The document without the column, the table chosen.</returns>
	/// <exception cref="InvalidOperationException">The table has one column.</exception>
	public static EditResult RemoveColumn(DesignDocument document, ElementPath table)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(table);

		TableElement element = EditCommands.Table(document, table);
		int last = element.Columns.Count - 1;

		if (last < 1)
		{
			throw new InvalidOperationException(DesignerStrings.EditLastColumn);
		}

		IReadOnlyList<TableRow> narrow(IReadOnlyList<TableRow> rows)
		{
			List<TableCell>[] cells = rows.Select(row => row.Cells.ToList()).ToArray();

			foreach (TableGrid.PlacedCell placed in TableGrid.Place(rows, element.Columns.Count).SelectMany(row => row))
			{
				if (placed.Column + placed.Cell.ColumnSpan - 1 < last)
				{
					continue;
				}

				int index = cells[placed.Row].IndexOf(placed.Cell);

				if (placed.Cell.ColumnSpan > 1)
				{
					cells[placed.Row][index] = placed.Cell with { ColumnSpan = placed.Cell.ColumnSpan - 1 };
				}
				else
				{
					cells[placed.Row].RemoveAt(index);
				}
			}

			return rows.Select((row, index) => row with { Cells = cells[index] }).ToList();
		}

		TableElement narrower = element with
		{
			Columns = element.Columns.Take(last).ToList(),
			Header  = narrow(element.Header),
			Rows    = narrow(element.Rows),
			Footer  = narrow(element.Footer),
		};

		return new EditResult(document.With(table, narrower), OutlineTarget.Element(table));
	}

	/// <summary>
	/// Places an item of placed items at a position, as dragging it on the canvas does.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The item's content.</param>
	/// <param name="x">Its distance from its container's left, not less than 0.</param>
	/// <param name="y">Its distance from the top, not less than 0.</param>
	/// <returns>The document with the item moved, still chosen.</returns>
	public static EditResult PlaceItem(DesignDocument document, ElementPath path, Length x, Length y)
	{
		return EditCommands.WithItem(document, path, item => item with { X = EditCommands.NotNegative(x), Y = EditCommands.NotNegative(y) });
	}

	/// <summary>
	/// Sizes an item of placed items, as dragging its corner on the canvas does.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The item's content.</param>
	/// <param name="width">Its width.</param>
	/// <param name="height">Its height.</param>
	/// <returns>The document with the item sized, still chosen.</returns>
	public static EditResult SizeItem(DesignDocument document, ElementPath path, Length width, Length height)
	{
		return EditCommands.WithItem(document, path, item => item with { Width = EditCommands.AtLeastOne(width), Height = EditCommands.AtLeastOne(height) });
	}

	/// <summary>
	/// Sets a size element's width or height, as dragging its edge on the canvas does.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The size element.</param>
	/// <param name="width">Its new width, or <see langword="null"/> to keep the width it has.</param>
	/// <param name="height">Its new height, or <see langword="null"/> to keep the height it has.</param>
	/// <returns>The document with the size set, still chosen.</returns>
	/// <exception cref="InvalidOperationException">The element isn't a size element.</exception>
	public static EditResult Resize(DesignDocument document, ElementPath path, Length? width, Length? height)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		if (document.Get(path) is not SizeElement size)
		{
			throw new InvalidOperationException(DesignerStrings.EditNotASize);
		}

		SizeElement sized = size with
		{
			Width  = width is Length newWidth ? EditCommands.AtLeastOne(newWidth) : size.Width,
			Height = height is Length newHeight ? EditCommands.AtLeastOne(newHeight) : size.Height,
		};

		return new EditResult(document.With(path, sized), OutlineTarget.Element(path));
	}

	/// <summary>
	/// Moves the edge between two of a table's columns, as dragging it on the canvas does: the column before it
	/// grows and the one after shrinks by as much, each kept as the kind of width it was.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="table">The table.</param>
	/// <param name="widths">Each column's width as laid out, in points.</param>
	/// <param name="edge">The edge, after the column of this index.</param>
	/// <param name="by">How far it moves, in points, to the right when positive.</param>
	/// <returns>The document with the columns' widths set, the table still chosen.</returns>
	public static EditResult MoveColumnEdge(DesignDocument document, ElementPath table, IReadOnlyList<double> widths, int edge, double by)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(table);
		ArgumentNullException.ThrowIfNull(widths);

		TableElement element = EditCommands.Table(document, table);
		ArgumentOutOfRangeException.ThrowIfNotEqual(widths.Count, element.Columns.Count, nameof(widths));
		ArgumentOutOfRangeException.ThrowIfNegative(edge);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(edge, widths.Count - 1);

		// Neither column narrower than a millimetre
		double least = Length.FromMillimeters(1).Points;
		by = Math.Clamp(by, least - widths[edge], widths[edge + 1] - least);
		ItemWidth[] columns = element.Columns.ToArray();
		columns[edge] = EditCommands.Scaled(columns[edge], widths[edge], widths[edge] + by);
		columns[edge + 1] = EditCommands.Scaled(columns[edge + 1], widths[edge + 1], widths[edge + 1] - by);

		return new EditResult(document.With(table, element with { Columns = columns }), OutlineTarget.Element(table));
	}

	/// <summary>
	/// Gets a value indicating whether an element holds a list of elements that can grow and shrink.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>Whether it's a column, layers, a row or placed items.</returns>
	public static bool IsList(DocumentElement element)
	{
		return element is ColumnElement or LayersElement or RowElement or AbsoluteElement;
	}

	/// <summary>
	/// Gets a value indicating whether a path is an element's own or one below it.
	/// </summary>
	/// <param name="path">The path.</param>
	/// <param name="ancestor">The element's path.</param>
	/// <returns>Whether the path is within the element.</returns>
	public static bool IsWithin(ElementPath path, ElementPath ancestor)
	{
		ArgumentNullException.ThrowIfNull(path);
		ArgumentNullException.ThrowIfNull(ancestor);

		return path.Part == ancestor.Part
			&& path.Indexes.Length >= ancestor.Indexes.Length
			&& path.Indexes.AsSpan(0, ancestor.Indexes.Length).SequenceEqual(ancestor.Indexes.AsSpan());
	}

	/// <summary>
	/// Puts an element into a list at an index: a row's as a share of the width, placed items' at the top left.
	/// </summary>
	/// <param name="list">The list's container.</param>
	/// <param name="index">Where.</param>
	/// <param name="element">The element.</param>
	/// <returns>The new container.</returns>
	private static DocumentElement InsertChild(DocumentElement list, int index, DocumentElement element)
	{
		return list switch
		{
			ColumnElement column     => column with { Children = EditCommands.Inserted(column.Children, index, element) },
			LayersElement layers     => layers with { Layers = EditCommands.Inserted(layers.Layers, index, element) },
			RowElement row           => row with { Items = EditCommands.Inserted(row.Items, index, new RowItem { Content = element }) },
			AbsoluteElement absolute => absolute with
			{
				Items = EditCommands.Inserted(absolute.Items, index, new AbsoluteItem { Width = Length.FromMillimeters(30), Content = element }),
			},
			_ => throw new InvalidOperationException(DesignerStrings.EditNotAList),
		};
	}

	/// <summary>
	/// Takes an element out of a list.
	/// </summary>
	/// <param name="list">The list's container.</param>
	/// <param name="index">The element's index.</param>
	/// <returns>The new container.</returns>
	private static DocumentElement RemoveChild(DocumentElement list, int index)
	{
		return list switch
		{
			ColumnElement column     => column with { Children = EditCommands.Removed(column.Children, index) },
			LayersElement layers     => layers with { Layers = EditCommands.Removed(layers.Layers, index) },
			RowElement row           => row with { Items = EditCommands.Removed(row.Items, index) },
			AbsoluteElement absolute => absolute with { Items = EditCommands.Removed(absolute.Items, index) },
			_                        => throw new InvalidOperationException(DesignerStrings.EditNotAList),
		};
	}

	/// <summary>
	/// Makes a copy of a list with an item put in.
	/// </summary>
	/// <typeparam name="T">The items' type.</typeparam>
	/// <param name="items">The list.</param>
	/// <param name="index">Where.</param>
	/// <param name="item">The item.</param>
	/// <returns>The new list.</returns>
	private static List<T> Inserted<T>(IReadOnlyList<T> items, int index, T item)
	{
		List<T> copy = items.ToList();
		copy.Insert(index, item);

		return copy;
	}

	/// <summary>
	/// Makes a copy of a list with an item taken out.
	/// </summary>
	/// <typeparam name="T">The items' type.</typeparam>
	/// <param name="items">The list.</param>
	/// <param name="index">The item's index.</param>
	/// <returns>The new list.</returns>
	private static List<T> Removed<T>(IReadOnlyList<T> items, int index)
	{
		List<T> copy = items.ToList();
		copy.RemoveAt(index);

		return copy;
	}

	/// <summary>
	/// Chooses an element just put in a document, found by the object.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="element">The element.</param>
	/// <returns>The document, with the element chosen.</returns>
	private static EditResult Placed(DesignDocument document, DocumentElement element)
	{
		ElementPath path = document.Find(element) ?? throw new InvalidOperationException("The element put in the document can't be found in it.");

		return new EditResult(document, OutlineTarget.Element(path));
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

	/// <summary>
	/// Changes an item of placed items.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The item's content.</param>
	/// <param name="change">Makes the new item.</param>
	/// <returns>The document with the item changed, still chosen.</returns>
	/// <exception cref="InvalidOperationException">The element isn't placed.</exception>
	private static EditResult WithItem(DesignDocument document, ElementPath path, Func<AbsoluteItem, AbsoluteItem> change)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		if (path.IsRoot || document.Get(path.Parent()) is not AbsoluteElement absolute)
		{
			throw new InvalidOperationException(DesignerStrings.EditNotPlaced);
		}

		int index = path.Indexes[^1];
		List<AbsoluteItem> items = absolute.Items.ToList();
		items[index] = change(items[index]);

		return new EditResult(document.With(path.Parent(), absolute with { Items = items }), OutlineTarget.Element(path));
	}

	/// <summary>
	/// Scales a column's width, keeping its kind: a share stays a share, in proportion, and a fixed or automatic
	/// width becomes the width given.
	/// </summary>
	/// <param name="width">The column's width.</param>
	/// <param name="from">Its width as laid out, in points.</param>
	/// <param name="to">Its new width, in points.</param>
	/// <returns>The new width.</returns>
	private static ItemWidth Scaled(ItemWidth width, double from, double to)
	{
		if (width.Sizing == ItemSizing.Relative && from > 0)
		{
			return ItemWidth.Relative(Math.Round(width.Share * to / from, 3));
		}

		return ItemWidth.Fixed(Length.FromMillimeters(Math.Round(Length.FromPoints(to).Millimeters, 1)));
	}

	/// <summary>
	/// Keeps a length from being negative.
	/// </summary>
	/// <param name="length">The length.</param>
	/// <returns>It, or zero.</returns>
	private static Length NotNegative(Length length)
	{
		return length.Points < 0 ? Length.Zero : length;
	}

	/// <summary>
	/// Keeps a size at least a millimetre.
	/// </summary>
	/// <param name="length">The size.</param>
	/// <returns>It, or a millimetre.</returns>
	private static Length AtLeastOne(Length length)
	{
		return length.Millimeters < 1 ? Length.FromMillimeters(1) : length;
	}
}
