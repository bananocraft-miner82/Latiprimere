namespace Latiprimere.Documents.Elements;

/// <summary>
/// Space around an element, inside any border or background around it. On each page an element splits across, the
/// padding is kept at the top and bottom of its part.
/// </summary>
public sealed record PaddingElement : DecorationElement
{
	/// <summary>
	/// Gets the space on each side.
	/// </summary>
	public Edges Padding { get; init; }
}
