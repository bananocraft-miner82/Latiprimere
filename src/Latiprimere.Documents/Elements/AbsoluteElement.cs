namespace Latiprimere.Documents.Elements;

/// <summary>
/// An area whose elements are placed at positions from its top left, as on a label, rather than flowing (ADR 0078,
/// D1). Items may overlap; later ones are drawn over earlier ones. The area isn't split across pages.
/// </summary>
public sealed record AbsoluteElement : DocumentElement
{
	/// <summary>
	/// Gets the items.
	/// </summary>
	public IReadOnlyList<AbsoluteItem> Items { get; init; } = [];

	/// <summary>
	/// Gets the area's width, or <see langword="null"/> for the width it is given.
	/// </summary>
	public Length? Width { get; init; }

	/// <summary>
	/// Gets the area's height, or <see langword="null"/> for as tall as its items reach.
	/// </summary>
	public Length? Height { get; init; }
}
