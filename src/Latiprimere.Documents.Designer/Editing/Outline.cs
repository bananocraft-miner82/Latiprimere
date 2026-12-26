using System.Globalization;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Makes the outline of a document: the document, then its header, content and footer, each element with the
/// elements it holds below it, and a table's rows between the table and its cells.
/// </summary>
internal static class Outline
{
	/// <summary>
	/// Makes the outline of a document.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>The outline's one top item, the document.</returns>
	public static OutlineItem For(DesignDocument document)
	{
		ArgumentNullException.ThrowIfNull(document);

		List<OutlineItem> parts = new List<OutlineItem>();

		foreach ((DesignPart part, string title) in new[] { (DesignPart.Header, DesignerStrings.PartHeader), (DesignPart.Content, DesignerStrings.PartContent), (DesignPart.Footer, DesignerStrings.PartFooter) })
		{
			if (document.Root(part) is DocumentElement root)
			{
				OutlineItem item = Outline.Element(root, ElementPath.Root(part));

				// A part's panel is the part itself; anything else at its top is an element in it
				parts.Add(document.Get(Decorations.ElementOf(document, ElementPath.Root(part))) is PanelElement panel
					? item with { Title = title, Summary = ElementDisplay.Mode(panel) + " · " + item.Summary }
					: item with { Title = title + ": " + item.Title });
			}
		}

		return new OutlineItem(DesignerStrings.OutlineDocument, DocumentProperties.PaperName(document.Page), OutlineTarget.Document, parts);
	}

	/// <summary>
	/// Makes the outline of an element and what it holds.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <param name="path">Where it is.</param>
	/// <returns>Its item.</returns>
	private static OutlineItem Element(DocumentElement element, ElementPath path)
	{
		// Decorations are the element's properties, never items of their own (ADR 0081, D7 as amended on 2026-12-20,
		// decorations as properties); what's repeated or shown on them is said with the element
		List<string> data = new List<string>();

		while (element is DecorationElement decoration)
		{
			if (ElementDisplay.Data(decoration.Repeat, decoration.When, decoration.Unless) is string said)
			{
				data.Add(said);
			}

			element = decoration.Content;
			path = path.Child(0);
		}

		IReadOnlyList<OutlineItem> children = element is TableElement table
			? [.. Outline.Columns(table, path), .. Outline.Rows(table, path)]
			: ElementTree.Children(element).Select((child, index) => Outline.Element(child, path.Child(index))).ToList();
		string summary = string.Join(" · ", new[] { ElementDisplay.Summary(element) }.Concat(data).Where(part => part.Length > 0));

		return new OutlineItem(ElementDisplay.Name(element), summary, OutlineTarget.Element(path), children);
	}

	/// <summary>
	/// Makes the items of a table's columns, each with its width and its alignment.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="path">Where it is.</param>
	/// <returns>Its columns' items.</returns>
	private static IEnumerable<OutlineItem> Columns(TableElement table, ElementPath path)
	{
		return table.Columns.Select((column, index) => new OutlineItem(
			DesignerStrings.FormatTableColumn(index + 1),
			ElementDisplay.Column(column),
			OutlineTarget.TableColumn(path, index),
			[]));
	}

	/// <summary>
	/// Makes a cell's item, named with what's in it, which is below it.
	/// </summary>
	/// <param name="cell">The cell.</param>
	/// <param name="content">Where what's in it is.</param>
	/// <param name="number">Its number in its row, from 1.</param>
	/// <returns>Its item.</returns>
	private static OutlineItem Cell(TableCell cell, ElementPath content, int number)
	{
		OutlineItem inside = Outline.Element(cell.Content, content);

		return new OutlineItem(DesignerStrings.FormatTableCell(number, inside.Title), inside.Summary, OutlineTarget.TableCell(content), [inside]);
	}

	/// <summary>
	/// Makes the outline of a table's rows, each with its cells' elements below it.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="path">Where it is.</param>
	/// <returns>Its rows' items.</returns>
	private static List<OutlineItem> Rows(TableElement table, ElementPath path)
	{
		List<OutlineItem> rows = new List<OutlineItem>();

		foreach ((TableSection section, string name) in new[] { (TableSection.Header, DesignerStrings.TableHeaderRow), (TableSection.Body, DesignerStrings.TableRow), (TableSection.Footer, DesignerStrings.TableFooterRow) })
		{
			IReadOnlyList<TableRow> sectionRows = ElementTree.Rows(table, section);

			for (int row = 0; row < sectionRows.Count; row++)
			{
				int first = ElementTree.FirstCellIndex(table, section, row);

				List<OutlineItem> cells = sectionRows[row].Cells
					.Select((cell, index) => Outline.Cell(cell, path.Child(first + index), index + 1))
					.ToList();

				string title = string.Format(CultureInfo.CurrentCulture, name, row + 1);
				TableRow current = sectionRows[row];

				rows.Add(new OutlineItem(title, ElementDisplay.Data(current.Repeat, current.When, current.Unless) ?? string.Empty, OutlineTarget.TableRow(path, section, row), cells));
			}
		}

		return rows;
	}
}
