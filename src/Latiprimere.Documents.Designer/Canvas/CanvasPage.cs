namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// A page as the canvas shows it: its size, where its elements landed, and its picture.
/// </summary>
/// <param name="Width">The page's width, in points.</param>
/// <param name="Height">Its height, in points.</param>
/// <param name="Boxes">Where each element on it landed, innermost last.</param>
internal sealed record CanvasPage(double Width, double Height, IReadOnlyList<ElementBox> Boxes)
{
	/// <summary>Gets where each table cell on it landed, its padding with it, by the path of what's in it.</summary>
	public IReadOnlyList<ElementBox> Cells { get; init; } = [];

	/// <summary>
	/// Finds the innermost table cell at a point.
	/// </summary>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <returns>The cell, or <see langword="null"/> when none is there.</returns>
	public ElementBox? CellAt(double x, double y)
	{
		return this.Cells.Where(cell => cell.Contains(x, y)).MaxBy(cell => cell.Path.Indexes.Length);
	}

	/// <summary>Gets the page's pixels, as BGRA, top row first, or <see langword="null"/> before it's drawn.</summary>
	public byte[]? Pixels { get; init; }

	/// <summary>Gets the picture's width, in pixels.</summary>
	public int PixelWidth { get; init; }

	/// <summary>Gets the picture's height, in pixels.</summary>
	public int PixelHeight { get; init; }
}
