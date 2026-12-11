namespace Latiprimere.Documents.Elements;

/// <summary>
/// Elements stacked top to bottom, each as wide as the column, flowing on to the next page when the page is full
/// (ADR 0078, D1). A column splits between its elements, and inside one that can split itself, such as text.
/// </summary>
public sealed record ColumnElement : DocumentElement
{
	/// <summary>
	/// Gets the elements, top first.
	/// </summary>
	public IReadOnlyList<DocumentElement> Children { get; init; } = [];

	/// <summary>
	/// Gets the space between one element and the next. None is added at the top of a page.
	/// </summary>
	public Length Spacing { get; init; }
}
