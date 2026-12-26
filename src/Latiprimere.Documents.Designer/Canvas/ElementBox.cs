using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// Where an element landed on a page, in points from the page's top left.
/// </summary>
/// <param name="Path">The element's path in the design.</param>
/// <param name="X">The left of the space it was given.</param>
/// <param name="Y">Its top.</param>
/// <param name="Width">The width of the space it was given.</param>
/// <param name="Height">The height it took on the page.</param>
internal sealed record ElementBox(ElementPath Path, double X, double Y, double Width, double Height)
{
	/// <summary>Gets which of the element's copies this is, from 0: a filled list has one for each of its items. The
	/// parts of one split over pages are the same copy.</summary>
	public int Copy { get; init; }

	/// <summary>
	/// Gets a value indicating whether a point is in the box.
	/// </summary>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <returns>Whether it's in the box, edges included.</returns>
	public bool Contains(double x, double y)
	{
		return x >= this.X && x <= this.X + this.Width && y >= this.Y && y <= this.Y + this.Height;
	}
}
