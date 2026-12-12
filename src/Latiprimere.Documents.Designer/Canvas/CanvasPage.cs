namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// A page as the canvas shows it: its size, where its elements landed, and its picture.
/// </summary>
/// <param name="Width">The page's width, in points.</param>
/// <param name="Height">Its height, in points.</param>
/// <param name="Boxes">Where each element on it landed, innermost last.</param>
internal sealed record CanvasPage(double Width, double Height, IReadOnlyList<ElementBox> Boxes)
{
	/// <summary>Gets the page's pixels, as BGRA, top row first, or <see langword="null"/> before it's drawn.</summary>
	public byte[]? Pixels { get; init; }

	/// <summary>Gets the picture's width, in pixels.</summary>
	public int PixelWidth { get; init; }

	/// <summary>Gets the picture's height, in pixels.</summary>
	public int PixelHeight { get; init; }
}
