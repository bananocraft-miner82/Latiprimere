namespace Latiprimere.Documents.Elements;

/// <summary>
/// A colour filling the space of an element, behind it: as wide as its space, and as tall as the element, or as its
/// row.
/// </summary>
public sealed record BackgroundElement : DecorationElement
{
	/// <summary>
	/// Gets the colour.
	/// </summary>
	public Color Color { get; init; }
}
