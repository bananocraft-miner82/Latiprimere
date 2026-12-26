using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// Where a drop on the canvas would put an element in the tree, and the line that shows it (ADR 0081, D7 as amended
/// on 2026-12-18).
/// </summary>
/// <param name="Page">The page the line is on, from 0.</param>
/// <param name="Into">The column or row whose list the element would go into, or the placed items or layers a new
/// element would.</param>
/// <param name="Index">Where in that list, counted before a moved element is taken from where it was.</param>
/// <param name="Container">Where that container is on the page, to outline it.</param>
/// <param name="X1">The line's start, in points from the page's left; for <see cref="CanvasDropKind.At"/>, where the
/// new element's top left goes.</param>
/// <param name="Y1">Its start, from the page's top.</param>
/// <param name="X2">Its end, from the page's left.</param>
/// <param name="Y2">Its end, from the page's top.</param>
/// <param name="Kind">How it goes in: between elements, at a point, or on top.</param>
internal sealed record CanvasDropTarget(int Page, ElementPath Into, int Index, ElementBox Container, double X1, double Y1, double X2, double Y2, CanvasDropKind Kind = CanvasDropKind.Between)
{
	/// <summary>Gets where elements dragged into placed items would be, or <see langword="null"/> for a new one, or one
	/// that goes elsewhere.</summary>
	public CanvasLanding? Landing { get; init; }

	/// <summary>Gets where in its container a new element dropped at a point goes, in points from its top left.</summary>
	public (double X, double Y) InContainer
	{
		get
		{
			return (Math.Max(0, this.X1 - this.Container.X), Math.Max(0, this.Y1 - this.Container.Y));
		}
	}

	/// <summary>
	/// Gets a value indicating whether another target puts an element in the same place, though its line or point
	/// may be drawn elsewhere.
	/// </summary>
	/// <param name="other">The other target.</param>
	/// <returns>Whether it's the same container, index and kind.</returns>
	public bool IsSamePlace(CanvasDropTarget? other)
	{
		return other is not null
			&& other.Into.Equals(this.Into)
			&& other.Index == this.Index
			&& other.Kind == this.Kind;
	}

	/// <summary>Gets a value indicating whether the line is upright, between the items of a row.</summary>
	public bool IsUpright
	{
		get
		{
			return this.X1 == this.X2;
		}
	}
}
