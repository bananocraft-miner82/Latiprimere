namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// What the properties panel asks the pages: how big things are there as they were last laid out, in points.
/// </summary>
internal sealed class PageMeasures
{
	/// <summary>Gets how wide a table's column is, by its index, or <see langword="null"/> where it isn't known.</summary>
	public Func<ElementPath, int, double?> ColumnWidth { get; init; } = (_, _) => null;

	/// <summary>Gets how wide an element's place in a row is, or <see langword="null"/> where it isn't known.</summary>
	public Func<ElementPath, double?> SlotWidth { get; init; } = _ => null;

	/// <summary>Gets an element's size, or <see langword="null"/> where it isn't known.</summary>
	public Func<ElementPath, (double Width, double Height)?> Size { get; init; } = _ => null;

	/// <summary>Gets where each of a panel's items is from the panel's top left, and its size, <see langword="null"/>
	/// for one on no page; or <see langword="null"/> where the panel isn't laid out, or not all on one page.</summary>
	public Func<ElementPath, IReadOnlyList<(double X, double Y, double Width, double Height)?>?> Places { get; init; } = _ => null;
}
