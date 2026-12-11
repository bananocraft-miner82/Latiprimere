namespace Latiprimere.Documents.Elements;

/// <summary>
/// A box of a fixed size, or between a minimum and a maximum, around an element. A box narrower than its space sits
/// at its left; use an <see cref="AlignElement"/> to place it elsewhere.
/// </summary>
/// <remarks>
/// A box with a <see cref="Height"/> or a <see cref="MaxHeight"/> isn't split across pages, and text taller than it is
/// cut at its last whole line. A box wider than its space throws <see cref="DocumentLayoutException"/>.
/// </remarks>
public sealed record SizeElement : DecorationElement
{
	/// <summary>
	/// Gets the width, or <see langword="null"/> for the width of the space, within <see cref="MinWidth"/> and
	/// <see cref="MaxWidth"/>.
	/// </summary>
	public Length? Width { get; init; }

	/// <summary>
	/// Gets the least width, or <see langword="null"/> for none.
	/// </summary>
	public Length? MinWidth { get; init; }

	/// <summary>
	/// Gets the most width, or <see langword="null"/> for none.
	/// </summary>
	public Length? MaxWidth { get; init; }

	/// <summary>
	/// Gets the height, or <see langword="null"/> for the content's, within <see cref="MinHeight"/> and
	/// <see cref="MaxHeight"/>.
	/// </summary>
	public Length? Height { get; init; }

	/// <summary>
	/// Gets the least height, or <see langword="null"/> for none.
	/// </summary>
	public Length? MinHeight { get; init; }

	/// <summary>
	/// Gets the most height, or <see langword="null"/> for none.
	/// </summary>
	public Length? MaxHeight { get; init; }
}
