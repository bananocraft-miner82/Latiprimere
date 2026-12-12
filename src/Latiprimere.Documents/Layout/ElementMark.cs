using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Layout;

/// <summary>
/// Where an element landed on a page: recorded only when the designer lays a document out (ADR 0081, D6), so it can
/// select an element by a click and outline it. Nothing is drawn for it.
/// </summary>
/// <param name="Element">The element, the same object the document holds.</param>
/// <param name="X">The left of the space it was given.</param>
/// <param name="Y">Its top.</param>
/// <param name="Width">The width of the space it was given.</param>
/// <param name="Height">The height it took on this page.</param>
internal sealed record ElementMark(DocumentElement Element, double X, double Y, double Width, double Height) : DrawCommand
{
	/// <inheritdoc/>
	public override DrawCommand MovedDown(double dy)
	{
		return this with { Y = this.Y + dy };
	}
}
