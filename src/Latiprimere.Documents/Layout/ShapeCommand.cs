using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Layout;

/// <summary>
/// A box or an ellipse in a rectangle, filled, outlined or both.
/// </summary>
/// <param name="IsEllipse">Whether it is an ellipse rather than a box.</param>
/// <param name="X">The rectangle's left.</param>
/// <param name="Y">Its top.</param>
/// <param name="Width">Its width.</param>
/// <param name="Height">Its height.</param>
/// <param name="Fill">The colour inside, or <see langword="null"/>.</param>
/// <param name="Stroke">The outline's colour, or <see langword="null"/>.</param>
/// <param name="StrokeThickness">How thick the outline is, inside the rectangle.</param>
/// <param name="StrokeStyle">How the outline is drawn.</param>
/// <param name="CornerRadius">A box's corners' radius, kept to half its shorter side.</param>
internal sealed record ShapeCommand(bool IsEllipse, double X, double Y, double Width, double Height, Color? Fill, Color? Stroke, double StrokeThickness, LineStyle StrokeStyle, double CornerRadius) : DrawCommand
{
	/// <inheritdoc/>
	public override DrawCommand MovedDown(double dy)
	{
		return this with { Y = this.Y + dy };
	}
}
