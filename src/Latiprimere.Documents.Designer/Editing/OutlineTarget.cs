using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// What an item in the outline stands for, so the properties panel knows what to show and the selection can be found
/// again after an edit.
/// </summary>
/// <param name="Kind">What it stands for.</param>
/// <param name="Path">The element's path, or for a row, a cell or a column its table's; <see langword="null"/> for the document.</param>
/// <param name="Section">For a row, its section.</param>
/// <param name="Index">For a row, its index in its section; for a cell, its number among the table's children; for a
/// column, its index.</param>
internal sealed record OutlineTarget(OutlineTargetKind Kind, ElementPath? Path, TableSection Section, int Index)
{
	/// <summary>Gets the document itself.</summary>
	public static OutlineTarget Document { get; } = new OutlineTarget(OutlineTargetKind.Document, null, TableSection.Body, 0);

	/// <summary>
	/// Gets an element.
	/// </summary>
	/// <param name="path">Where it is.</param>
	/// <returns>The target.</returns>
	public static OutlineTarget Element(ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(path);

		return new OutlineTarget(OutlineTargetKind.Element, path, TableSection.Body, 0);
	}

	/// <summary>
	/// Gets a table's row.
	/// </summary>
	/// <param name="table">Where the table is.</param>
	/// <param name="section">The row's section.</param>
	/// <param name="row">The row's index in its section.</param>
	/// <returns>The target.</returns>
	public static OutlineTarget TableRow(ElementPath table, TableSection section, int row)
	{
		ArgumentNullException.ThrowIfNull(table);

		return new OutlineTarget(OutlineTargetKind.TableRow, table, section, row);
	}

	/// <summary>
	/// Gets a table's cell.
	/// </summary>
	/// <param name="content">Where what's in the cell is, with its decorations.</param>
	/// <returns>The target.</returns>
	public static OutlineTarget TableCell(ElementPath content)
	{
		ArgumentNullException.ThrowIfNull(content);

		return new OutlineTarget(OutlineTargetKind.TableCell, content.Parent(), TableSection.Body, content.Indexes[^1]);
	}

	/// <summary>
	/// Gets a table's column.
	/// </summary>
	/// <param name="table">Where the table is.</param>
	/// <param name="column">The column's index.</param>
	/// <returns>The target.</returns>
	public static OutlineTarget TableColumn(ElementPath table, int column)
	{
		ArgumentNullException.ThrowIfNull(table);

		return new OutlineTarget(OutlineTargetKind.TableColumn, table, TableSection.Body, column);
	}

	/// <summary>Gets where what's in the cell is, with its decorations, or <see langword="null"/> when it isn't a
	/// cell.</summary>
	public ElementPath? CellContent
	{
		get
		{
			return this.Kind == OutlineTargetKind.TableCell ? this.Path!.Child(this.Index) : null;
		}
	}

	/// <summary>
	/// Gets the properties of what it stands for.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="page">Measures things on the pages, or <see langword="null"/> where there are none.</param>
	/// <returns>The properties, or an empty list if it's no longer in the document.</returns>
	public IReadOnlyList<DesignProperty> Properties(DesignDocument document, PageMeasures? page = null)
	{
		ArgumentNullException.ThrowIfNull(document);

		if (!this.Exists(document))
		{
			return [];
		}

		return this.Kind switch
		{
			OutlineTargetKind.Element  => ElementProperties.For(document, this.Path!, page),
			OutlineTargetKind.TableRow => TableRowProperties.For(this.Path!, this.Section, this.Index),
			OutlineTargetKind.TableCell   => ElementProperties.ForCell(this.CellContent!),
			OutlineTargetKind.TableColumn => ElementProperties.ForColumn(document, this.Path!, this.Index, page),
			_                          => DocumentProperties.For(document),
		};
	}

	/// <summary>
	/// Gets whether what it stands for is in a document.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns><see langword="true"/> if it is.</returns>
	public bool Exists(DesignDocument document)
	{
		ArgumentNullException.ThrowIfNull(document);

		if (this.Kind == OutlineTargetKind.Document)
		{
			return true;
		}

		try
		{
			DocumentElement element = document.Get(this.Path!);

			return this.Kind == OutlineTargetKind.Element || (element is TableElement table && this.Index < this.Kind switch
			{
				OutlineTargetKind.TableCell   => ElementTree.Cells(table).Count(),
				OutlineTargetKind.TableColumn => table.Columns.Count,
				_                             => ElementTree.Rows(table, this.Section).Count,
			});
		}
		catch (ArgumentException)
		{
			return false;
		}
	}
}
