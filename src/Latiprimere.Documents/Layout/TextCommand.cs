using Latiprimere.Documents.Text;

namespace Latiprimere.Documents.Layout;

/// <summary>
/// Lines of text, aligned in a width.
/// </summary>
/// <param name="Block">The lines.</param>
/// <param name="X">The left of their space.</param>
/// <param name="Y">The top of the first line.</param>
/// <param name="Width">The width they're aligned in.</param>
/// <param name="Alignment">How.</param>
internal sealed record TextCommand(TextBlock Block, double X, double Y, double Width, TextAlignment Alignment) : DrawCommand
{
	/// <inheritdoc/>
	public override DrawCommand MovedDown(double dy)
	{
		return this with { Y = this.Y + dy };
	}
}
