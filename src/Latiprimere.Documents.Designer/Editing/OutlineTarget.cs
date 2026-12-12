using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// What an item in the outline stands for, so the properties panel knows what to show and the selection can be found
/// again after an edit.
/// </summary>
/// <param name="Kind">What it stands for.</param>
/// <param name="Path">The element's path, or for a row its table's; <see langword="null"/> for the document.</param>
/// <param name="Section">For a row, its section.</param>
/// <param name="Row">For a row, its index in its section.</param>
internal sealed record OutlineTarget(OutlineTargetKind Kind, ElementPath? Path, TableSection Section, int Row)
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
	/// Gets the properties of what it stands for.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>The properties, or an empty list if it's no longer in the document.</returns>
	public IReadOnlyList<DesignProperty> Properties(DesignDocument document)
	{
		ArgumentNullException.ThrowIfNull(document);

		if (!this.Exists(document))
		{
			return [];
		}

		return this.Kind switch
		{
			OutlineTargetKind.Element  => ElementProperties.For(document, this.Path!),
			OutlineTargetKind.TableRow => TableRowProperties.For(this.Path!, this.Section, this.Row),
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

			return this.Kind == OutlineTargetKind.Element || (element is TableElement table && this.Row < ElementTree.Rows(table, this.Section).Count);
		}
		catch (ArgumentException)
		{
			return false;
		}
	}
}
