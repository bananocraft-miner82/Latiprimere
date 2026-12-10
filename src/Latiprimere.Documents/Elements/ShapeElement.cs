namespace Latiprimere.Documents.Elements;

/// <summary>
/// A shape filling its space, filled, outlined or both (ADR 0078, D5). It is as wide as its space, and as tall as the
/// space is made, such as by <see cref="SizeElement"/>, a row's height or a placed item's size; in a column with no
/// height given it has none.
/// </summary>
public abstract record ShapeElement : DocumentElement
{
	/// <summary>
	/// Initialises a new instance of the <see cref="ShapeElement"/> class.
	/// </summary>
	private protected ShapeElement()
	{
	}

	/// <summary>
	/// Gets the colour inside, or <see langword="null"/> for none.
	/// </summary>
	public Color? Fill { get; init; }

	/// <summary>
	/// Gets the outline's colour, or <see langword="null"/> for none.
	/// </summary>
	public Color? Stroke { get; init; }

	/// <summary>
	/// Gets how thick the outline is, drawn inside the shape's space: 1 point unless given.
	/// </summary>
	public Length StrokeThickness { get; init; } = Length.FromPoints(1);

	/// <summary>
	/// Gets how the outline is drawn: unbroken unless given.
	/// </summary>
	public LineStyle StrokeStyle { get; init; }
}
