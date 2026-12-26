using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Layout;

/// <summary>
/// Where a table's cell landed on a page, its padding with it: recorded as an <see cref="ElementMark"/> is, as what's in
/// a cell may be smaller than the cell, such as text at the right of its column. Nothing is drawn for it.
/// </summary>
/// <param name="Content">What's in the cell, the same object the table holds.</param>
/// <param name="X">The cell's left.</param>
/// <param name="Y">Its top.</param>
/// <param name="Width">Its width.</param>
/// <param name="Height">Its height.</param>
internal sealed record CellMark(DocumentElement Content, double X, double Y, double Width, double Height) : DrawCommand
{
	/// <inheritdoc/>
	public override DrawCommand MovedDown(double dy)
	{
		return this with { Y = this.Y + dy };
	}
}
