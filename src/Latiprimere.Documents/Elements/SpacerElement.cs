namespace Latiprimere.Documents.Elements;

/// <summary>
/// Empty space (ADR 0078, D1). At the bottom of a page, a spacer taller than the room left takes only that room, and
/// isn't carried to the next page.
/// </summary>
public sealed record SpacerElement : DocumentElement
{
	/// <summary>
	/// Gets its width, which matters in a row's automatic item.
	/// </summary>
	public Length Width { get; init; }

	/// <summary>
	/// Gets its height.
	/// </summary>
	public Length Height { get; init; }
}
