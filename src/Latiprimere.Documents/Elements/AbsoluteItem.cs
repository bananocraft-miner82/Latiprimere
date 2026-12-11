namespace Latiprimere.Documents.Elements;

/// <summary>
/// An element placed in an <see cref="AbsoluteElement"/>.
/// </summary>
public sealed record AbsoluteItem
{
	/// <summary>
	/// Gets its left, from the area's left.
	/// </summary>
	public Length X { get; init; }

	/// <summary>
	/// Gets its top, from the area's top.
	/// </summary>
	public Length Y { get; init; }

	/// <summary>
	/// Gets its width, or <see langword="null"/> for the rest of the area's width.
	/// </summary>
	public Length? Width { get; init; }

	/// <summary>
	/// Gets its height, or <see langword="null"/> for as tall as its content. Text taller than a height given is cut
	/// at its last whole line.
	/// </summary>
	public Length? Height { get; init; }

	/// <summary>
	/// Gets the element.
	/// </summary>
	public required DocumentElement Content { get; init; }
}
