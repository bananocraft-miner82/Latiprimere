namespace Latiprimere.Documents.Elements;

/// <summary>
/// Lines around an element, inside the space it's given, with the element inside them. On each page an element splits
/// across, its part is drawn with all four sides.
/// </summary>
public sealed record BorderElement : DecorationElement
{
	/// <summary>
	/// Gets each side's thickness; zero for none.
	/// </summary>
	public Edges Thickness { get; init; }

	/// <summary>
	/// Gets the lines' colour: black unless given.
	/// </summary>
	public Color Color { get; init; } = Color.Black;
}
