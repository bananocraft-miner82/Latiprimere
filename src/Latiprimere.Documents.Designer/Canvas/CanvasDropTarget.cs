using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// Where a drop on the canvas would put an element in the tree, and the line that shows it (ADR 0081, D7 as amended
/// on 2026-12-18).
/// </summary>
/// <param name="Page">The page the line is on, from 0.</param>
/// <param name="Into">The column or row whose list the element would go into.</param>
/// <param name="Index">Where in that list, counted before a moved element is taken from where it was.</param>
/// <param name="Container">Where that column or row is on the page, to outline it.</param>
/// <param name="X1">The line's start, in points from the page's left.</param>
/// <param name="Y1">Its start, from the page's top.</param>
/// <param name="X2">Its end, from the page's left.</param>
/// <param name="Y2">Its end, from the page's top.</param>
internal sealed record CanvasDropTarget(int Page, ElementPath Into, int Index, ElementBox Container, double X1, double Y1, double X2, double Y2)
{
	/// <summary>Gets a value indicating whether the line is upright, between the items of a row.</summary>
	public bool IsUpright
	{
		get
		{
			return this.X1 == this.X2;
		}
	}
}
