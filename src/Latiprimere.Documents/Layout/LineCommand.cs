using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Layout;

/// <summary>
/// A straight line, from one point to another through the middle of its thickness.
/// </summary>
/// <param name="X1">Where it starts, across.</param>
/// <param name="Y1">Where it starts, down.</param>
/// <param name="X2">Where it ends, across.</param>
/// <param name="Y2">Where it ends, down.</param>
/// <param name="Thickness">How thick it is.</param>
/// <param name="Color">Its colour.</param>
/// <param name="Style">How it is drawn.</param>
/// <param name="Cap">How its ends are drawn.</param>
internal sealed record LineCommand(double X1, double Y1, double X2, double Y2, double Thickness, Color Color, LineStyle Style, LineCap Cap) : DrawCommand
{
	/// <inheritdoc/>
	public override DrawCommand MovedDown(double dy)
	{
		return this with { Y1 = this.Y1 + dy, Y2 = this.Y2 + dy };
	}
}
