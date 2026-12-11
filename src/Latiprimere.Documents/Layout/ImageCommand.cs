namespace Latiprimere.Documents.Layout;

/// <summary>
/// An image drawn in a rectangle, cut at another if it covers more than its space.
/// </summary>
/// <param name="Image">The image.</param>
/// <param name="X">Its left.</param>
/// <param name="Y">Its top.</param>
/// <param name="Width">Its width, as shown.</param>
/// <param name="Height">Its height, as shown.</param>
/// <param name="Clip">The rectangle it is cut at, its left, top, width and height, or <see langword="null"/> for
/// none.</param>
internal sealed record ImageCommand(DocumentImage Image, double X, double Y, double Width, double Height, (double X, double Y, double Width, double Height)? Clip) : DrawCommand
{
	/// <inheritdoc/>
	public override DrawCommand MovedDown(double dy)
	{
		return this with { Y = this.Y + dy, Clip = this.Clip is { } clip ? clip with { Y = clip.Y + dy } : null };
	}
}
