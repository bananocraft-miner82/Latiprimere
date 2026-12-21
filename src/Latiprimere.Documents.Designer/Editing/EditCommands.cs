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

		// After the element is after its decorations
		ElementPath beside = EditCommands.Wrapped(document, path);

		if (!beside.IsRoot && EditCommands.IsList(document.Get(beside.Parent())))
		{
			ElementPath parent = beside.Parent();
			DocumentElement list = document.Get(parent);

			return EditCommands.Placed(document.With(parent, EditCommands.InsertChild(list, beside.Indexes[^1] + 1, element)), element);
		}

		PanelElement column = PanelElement.Stacked([document.Get(beside), element]);

		return EditCommands.Placed(document.With(beside, column), element);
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

		// Before or after an element is before or after its decorations
		DocumentElement target = document.Get(at);

		if (position != DropPosition.Into)
		{
			at = EditCommands.Wrapped(document, at);
			target = document.Get(at);
		}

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

		PanelElement column = PanelElement.Stacked(after == 1 ? [target, element] : [element, target]);

		return EditCommands.Placed(document.With(at, column), element);
	}

	/// <summary>
	/// Inserts an element into a list at an index, as a drop on the canvas or placing from the keyboard does.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="into">The column, layers, row or placed items.</param>
	/// <param name="index">Where in its list, from 0 to its count.</param>
	/// <param name="element">The element to insert.</param>
	/// <returns>The document with the element, chosen.</returns>
	/// <exception cref="InvalidOperationException">Into an element that doesn't hold a list.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The index is outside the list.</exception>
	public static EditResult InsertInto(DesignDocument document, ElementPath into, int index, DocumentElement element)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(into);
		ArgumentNullException.ThrowIfNull(element);

		DocumentElement list = document.Get(into);

		if (!EditCommands.IsList(list))
		{
			throw new InvalidOperationException(DesignerStrings.EditNotAList);
		}

		ArgumentOutOfRangeException.ThrowIfNegative(index);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(index, ElementTree.Children(list).Count);

		return EditCommands.Placed(document.With(into, EditCommands.InsertChild(list, index, element)), element);
	}

	/// <summary>
	/// Puts an element into placed items, last, at a position, as dropping a new one there does.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="into">The placed items.</param>
	/// <param name="element">The element to put there.</param>
	/// <param name="x">Its distance from the placed items' left, not less than 0.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <returns>The document with the element, chosen.</returns>
	/// <exception cref="InvalidOperationException">The element at <paramref name="into"/> isn't placed items.</exception>
	public static EditResult InsertPlaced(DesignDocument document, ElementPath into, DocumentElement element, Length x, Length y)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(into);
		ArgumentNullException.ThrowIfNull(element);

		if (document.Get(into) is not PanelElement { Mode: PanelMode.Absolute } absolute)
		{
			throw new InvalidOperationException(DesignerStrings.EditNotAList);
		}

		PanelItem item = new PanelItem
		{
			X       = EditCommands.NotNegative(x),
			Y       = EditCommands.NotNegative(y),
			Width   = ItemWidth.Fixed(Panels.PlacedWidth),
			Content = element,
		};

		return EditCommands.Placed(document.With(into, absolute with { Items = [.. absolute.Items, item] }), element);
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
		PanelElement root = PanelElement.Stacked([NewElements.Text(text)]);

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

		// The element goes with its decorations
		_ = document.Get(path);
		path = EditCommands.Wrapped(document, path);

		if (path.IsRoot)
		{
			DocumentElement? emptied = path.Part == DesignPart.Content ? new PanelElement() : null;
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

		// After the element, with its decorations, even when it holds a list, so the copy isn't put inside it
		path = EditCommands.Wrapped(document, path);
		DocumentElement copy = ElementTree.Copy(document.Get(path));

		if (!path.IsRoot && EditCommands.IsList(document.Get(path.Parent())))
		{
			ElementPath parent = path.Parent();

			return EditCommands.Placed(document.With(parent, EditCommands.InsertChild(document.Get(parent), path.Indexes[^1] + 1, copy)), copy);
		}

		return EditCommands.Placed(document.With(path, PanelElement.Stacked([document.Get(path), copy])), copy);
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
		return EditCommands.Carry(document, from, into, index, copy: false);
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
		return EditCommands.Carry(document, from, into, index, copy: true);
	}

	/// <summary>
	/// Gets what moves when an element does: the element with the unbroken run of decorations around it, such as its
	/// size, padding or border (ADR 0081, D7 as amended on 2026-12-19), so moving it never leaves them behind.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	/// <returns>The outermost of its decorations, or the element itself when it has none; a part's top element when
	/// the run reaches it.</returns>
	public static ElementPath Wrapped(DesignDocument document, ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		while (!path.IsRoot && document.Get(path.Parent()) is DecorationElement)
		{
			path = path.Parent();
		}

		return path;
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

		// A step in the list that holds the element's decorations
		ElementPath wrapped = EditCommands.Wrapped(document, path);

		if (wrapped.IsRoot || !EditCommands.IsList(document.Get(wrapped.Parent())))
		{
			throw new InvalidOperationException(DesignerStrings.EditNotInAList);
		}

		ElementPath parent = wrapped.Parent();
		int index = wrapped.Indexes[^1];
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
	/// <param name="height">Its height, or <see langword="null"/> for none, its content's own, as a fit-inside image's.</param>
	/// <param name="x">Where its left edge goes, or <see langword="null"/> to keep it.</param>
	/// <param name="y">Where its top edge goes, or <see langword="null"/> to keep it.</param>
	/// <returns>The document with the item sized, still chosen.</returns>
	public static EditResult SizeItem(DesignDocument document, ElementPath path, Length width, Length? height, Length? x = null, Length? y = null)
	{
		return EditCommands.WithItem(document, path, item => item with
		{
			X      = x ?? item.X,
			Y      = y ?? item.Y,
			Width  = ItemWidth.Fixed(EditCommands.AtLeastOne(width)),
			Height = height is Length given ? EditCommands.AtLeastOne(given) : null,
			Fill   = false,
		});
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
	/// Gets the size element that sizes an element: the element itself when it's one, or the nearest in the unbroken
	/// run of decorations around it (ADR 0081, D7 as amended on 2026-12-19).
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	/// <returns>The size element's path, or <see langword="null"/> when nothing sizes the element.</returns>
	public static ElementPath? SizedBy(DesignDocument document, ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		// A size chosen itself sizes itself, until only elements are chosen (VD-7f, step 2)
		return document.Get(path) is SizeElement ? path : Decorations.Read(document, path)[DecorationSlot.Size];
	}

	/// <summary>
	/// Sizes an element through the size element that sizes it, or wraps it in a new one when nothing does, as
	/// dragging its handles on the canvas does. The element stays chosen.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	/// <param name="width">The size element's new width, or <see langword="null"/> to keep it.</param>
	/// <param name="height">Its new height, or <see langword="null"/> to keep it.</param>
	/// <param name="least">Whether the height is the least it has, as a row's is, rather than all it has.</param>
	/// <param name="widthOnly">Whether the size keeps only a width, any height it had taken away, as a fit-inside
	/// image's does, its height following the picture.</param>
	/// <returns>The document with the element sized.</returns>
	public static EditResult SizeAround(DesignDocument document, ElementPath path, Length? width, Length? height, bool least = false, bool widthOnly = false)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		Length? newHeight = height is Length given ? EditCommands.AtLeastOne(given) : null;

		// The size in its slot of the run, made there when there's none
		return EditCommands.InSize(document, path, size =>
		{
			SizeElement sized = (size ?? new SizeElement { Content = Decorations.Nothing }) with
			{
				Width = width is Length newWidth ? EditCommands.AtLeastOne(newWidth) : size?.Width,
			};

			sized = least
				? sized with { Height = null, MinHeight = newHeight ?? sized.MinHeight }
				: sized with { Height = newHeight ?? sized.Height };

			return widthOnly ? sized with { Height = null, MinHeight = null, MaxHeight = null } : sized;
		});
	}

	/// <summary>
	/// Changes the size an element has: the size chosen, while a decoration can be, or the one in its run's slot.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element, or a size chosen itself.</param>
	/// <param name="change">Gives the size it's to have, from the one it has or <see langword="null"/>, or
	/// <see langword="null"/> for none.</param>
	/// <returns>The document, with the element chosen, or the size when it was chosen and kept.</returns>
	private static EditResult InSize(DesignDocument document, ElementPath path, Func<SizeElement?, SizeElement?> change)
	{
		if (document.Get(path) is SizeElement chosen)
		{
			return change(chosen) is SizeElement kept
				? new EditResult(document.With(path, kept with { Content = chosen.Content }), OutlineTarget.Element(path))
				: new EditResult(document.With(path, chosen.Content), OutlineTarget.Element(path));
		}

		return Decorations.Set(document, path, DecorationSlot.Size, decoration => change(decoration as SizeElement));
	}

	/// <summary>
	/// Takes an element's width or height away, as a double-click on a handle does: the size element that sizes it
	/// keeps none, nor a least height when the height goes, and goes itself when it keeps no size at all. The element stays chosen, or what's in the size element
	/// when it was chosen itself.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	/// <param name="width">Whether to take its width away.</param>
	/// <param name="height">Whether to take its height away.</param>
	/// <returns>The document with the size taken away, or as it was when nothing sizes the element.</returns>
	public static EditResult Unsize(DesignDocument document, ElementPath path, bool width, bool height)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		if (EditCommands.SizedBy(document, path) is null)
		{
			return new EditResult(document, OutlineTarget.Element(path));
		}

		// Nothing left to size: the size is taken away, what's in it in its place
		return EditCommands.InSize(document, path, size =>
		{
			SizeElement kept = size! with
			{
				Width     = width ? null : size.Width,
				Height    = height ? null : size.Height,
				MinHeight = height ? null : size.MinHeight,
			};

			return kept is { Width: null, MinWidth: null, MaxWidth: null, Height: null, MinHeight: null, MaxHeight: null } ? null : kept;
		});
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

		// Neither column narrower than its cells need, nor a millimetre
		(double left, double right) = WidthLimits.EdgeRange(widths, WidthLimits.OfColumns(element), edge);
		by = Math.Clamp(by, left, right);
		ItemWidth[] columns = element.Columns.ToArray();
		columns[edge] = EditCommands.Scaled(columns[edge], widths[edge], widths[edge] + by);
		columns[edge + 1] = EditCommands.Scaled(columns[edge + 1], widths[edge + 1], widths[edge + 1] - by);

		return new EditResult(document.With(table, element with { Columns = columns }), OutlineTarget.Element(table));
	}

	/// <summary>
	/// Moves the edge between two of a row's items, as dragging it on the canvas does: the item before it grows and
	/// the one after shrinks by as much, each kept as the kind of width it was, a share against its neighbour's, and
	/// an automatic width made fixed (ADR 0081, D7 as amended on 2026-12-19).
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="row">The row.</param>
	/// <param name="widths">Each item's width as laid out, in points.</param>
	/// <param name="edge">The edge, after the item of this index.</param>
	/// <param name="by">How far it moves, in points, to the right when positive.</param>
	/// <returns>The document with the items' widths set, the row still chosen.</returns>
	public static EditResult MoveItemEdge(DesignDocument document, ElementPath row, IReadOnlyList<double> widths, int edge, double by)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(row);
		ArgumentNullException.ThrowIfNull(widths);

		if (document.Get(row) is not PanelElement { Mode: PanelMode.StackHorizontally } element)
		{
			throw new InvalidOperationException(DesignerStrings.EditNotARow);
		}

		ArgumentOutOfRangeException.ThrowIfNotEqual(widths.Count, element.Items.Count, nameof(widths));
		ArgumentOutOfRangeException.ThrowIfNegative(edge);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(edge, widths.Count - 1);

		// Neither item narrower than its element needs, nor a millimetre
		(double left, double right) = WidthLimits.EdgeRange(widths, WidthLimits.OfItems(element), edge);
		by = Math.Clamp(by, left, right);
		PanelItem[] items = element.Items.ToArray();
		ItemWidth before = Panels.RowWidth(items[edge]);
		ItemWidth after = Panels.RowWidth(items[edge + 1]);

		if (before.Sizing == ItemSizing.Relative && after.Sizing == ItemSizing.Relative && widths[edge] + widths[edge + 1] > 0)
		{
			// Two shares split what they had between them, so the row's other shares keep their widths
			double shares = before.Share + after.Share;
			double share = Math.Round(shares * (widths[edge] + by) / (widths[edge] + widths[edge + 1]), 3);
			items[edge] = items[edge] with { Width = ItemWidth.Relative(share) };
			items[edge + 1] = items[edge + 1] with { Width = ItemWidth.Relative(Math.Round(shares - share, 3)) };
		}
		else
		{
			items[edge] = items[edge] with { Width = EditCommands.Scaled(before, widths[edge], widths[edge] + by) };
			items[edge + 1] = items[edge + 1] with { Width = EditCommands.Scaled(after, widths[edge + 1], widths[edge + 1] - by) };
		}

		return new EditResult(document.With(row, element with { Items = items }), OutlineTarget.Element(row));
	}

	/// <summary>
	/// Gets a value indicating whether an element holds a list of elements that can grow and shrink.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>Whether it's a panel.</returns>
	public static bool IsList(DocumentElement element)
	{
		return element is PanelElement;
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
	/// Puts an element into a list at an index, in the item its panel's mode gives it.
	/// </summary>
	/// <param name="list">The list's container.</param>
	/// <param name="index">Where.</param>
	/// <param name="element">The element.</param>
	/// <returns>The new container.</returns>
	private static DocumentElement InsertChild(DocumentElement list, int index, DocumentElement element)
	{
		return list is PanelElement panel
			? panel with { Items = EditCommands.Inserted(panel.Items, index, Panels.NewItem(panel, element)) }
			: throw new InvalidOperationException(DesignerStrings.EditNotAList);
	}

	/// <summary>
	/// Takes an element out of a list.
	/// </summary>
	/// <param name="list">The list's container.</param>
	/// <param name="index">The element's index.</param>
	/// <returns>The new container.</returns>
	private static DocumentElement RemoveChild(DocumentElement list, int index)
	{
		return list is PanelElement panel
			? panel with { Items = EditCommands.Removed(panel.Items, index) }
			: throw new InvalidOperationException(DesignerStrings.EditNotAList);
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
	/// Moves an element, or puts a copy of it, into a list at an index, with its decorations around it. An item moved
	/// from one row to another keeps its width; one moved out of a row with a fixed width keeps that width in a size
	/// element. The element itself stays chosen, inside its decorations.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="from">The element.</param>
	/// <param name="into">The container of the list.</param>
	/// <param name="index">Where in the list, counted before a moved element is taken from where it was.</param>
	/// <param name="copy">Whether to put a copy there, leaving the element where it is.</param>
	/// <returns>The document with the element moved or copied.</returns>
	/// <exception cref="InvalidOperationException">The element would go into itself, it's a part's top element, or the
	/// container holds no list.</exception>
	private static EditResult Carry(DesignDocument document, ElementPath from, ElementPath into, int index, bool copy)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(from);
		ArgumentNullException.ThrowIfNull(into);

		ElementPath unit = EditCommands.Wrapped(document, from);

		if (!copy && EditCommands.IsWithin(into, unit))
		{
			throw new InvalidOperationException(DesignerStrings.EditMoveIntoItself);
		}

		if (!copy && unit.IsRoot)
		{
			throw new InvalidOperationException(DesignerStrings.EditCantMoveTop);
		}

		DocumentElement container = document.Get(into);

		if (!EditCommands.IsList(container))
		{
			throw new InvalidOperationException(DesignerStrings.EditNotAList);
		}

		ArgumentOutOfRangeException.ThrowIfNegative(index);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(index, ElementTree.Children(container).Count);

		// A new object, so it's found by itself, not as the element it came from; a copy is new all through, so what's in
		// it is found as itself too
		DocumentElement carried = copy ? ElementTree.Copy(document.Get(unit)) : document.Get(unit) with { };
		int depth = from.Indexes.Length - unit.Indexes.Length;
		PanelItem? item = !unit.IsRoot && document.Get(unit.Parent()) is PanelElement { Mode: PanelMode.StackHorizontally } row ? row.Items[unit.Indexes[^1]] : null;

		if (item is { Width: { Sizing: ItemSizing.Fixed } fixedWidth } && (Panels.IsStack(container) || Panels.IsLayers(container)))
		{
			// Out of a row, a fixed width would be lost: a size element keeps it
			if (carried is SizeElement size)
			{
				carried = size with { Width = size.Width ?? fixedWidth.FixedWidth };
			}
			else
			{
				carried = new SizeElement { Width = fixedWidth.FixedWidth, Content = carried };
				depth++;
			}
		}

		DocumentElement insert(DocumentElement list)
		{
			return list is PanelElement { Mode: PanelMode.StackHorizontally } target && item is not null
				? target with { Items = EditCommands.Inserted(target.Items, index, item with { Content = carried }) }
				: EditCommands.InsertChild(list, index, carried);
		}

		DesignDocument done;

		if (copy)
		{
			done = document.With(into, insert(container));
		}
		else
		{
			// A stand-in keeps the element's place while it's put in its new one, so neither path moves; then the
			// stand-in is deleted as the element would be
			SpacerElement standIn = new SpacerElement();
			DesignDocument held = document.With(unit, standIn);
			held = held.With(into, insert(held.Get(into)));
			done = EditCommands.Delete(held, held.Find(standIn)!).Document;
		}

		ElementPath chosen = done.Find(carried) ?? throw new InvalidOperationException("The element put in the document can't be found in it.");

		for (int level = 0; level < depth; level++)
		{
			chosen = chosen.Child(0);
		}

		return new EditResult(done, OutlineTarget.Element(chosen));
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
	private static EditResult WithItem(DesignDocument document, ElementPath path, Func<PanelItem, PanelItem> change)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		if (path.IsRoot || document.Get(path.Parent()) is not PanelElement { Mode: PanelMode.Absolute } absolute)
		{
			throw new InvalidOperationException(DesignerStrings.EditNotPlaced);
		}

		int index = path.Indexes[^1];
		List<PanelItem> items = absolute.Items.ToList();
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
