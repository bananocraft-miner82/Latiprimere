namespace Latiprimere.Documents.Elements;

/// <summary>
/// An element given only the width its content needs, and placed across its space, or up and down a space taller than
/// it, such as a row's item or a box of a fixed height.
/// </summary>
public sealed record AlignElement : DecorationElement
{
	/// <summary>
	/// Gets where it sits across, or <see langword="null"/> to keep the whole width.
	/// </summary>
	public HorizontalAlignment? Horizontal { get; init; }

	/// <summary>
	/// Gets where it sits up and down, or <see langword="null"/> for the top.
	/// </summary>
	public VerticalAlignment? Vertical { get; init; }
}
