using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Models;

namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// What the canvas lays out: the design, with the model it's for, shown with its placeholders or filled with sample
/// data (ADR 0081, D10). Two are the same when they hold the same objects.
/// </summary>
/// <param name="Design">The design.</param>
/// <param name="Model">The model, or <see langword="null"/>.</param>
/// <param name="Filled">Whether it's filled with the model's data, rather than shown with its placeholders.</param>
internal sealed record CanvasView(DesignDocument Design, DesignModel? Model, bool Filled)
{
	/// <summary>Gets the text being typed in, or <see langword="null"/>.</summary>
	public TypedCopy? Typing { get; init; }

	/// <summary>
	/// Gets a value indicating whether another view holds the same objects, so its layout can be kept.
	/// </summary>
	/// <param name="other">The other view, or <see langword="null"/>.</param>
	/// <returns>Whether it does.</returns>
	public bool IsSameAs(CanvasView? other)
	{
		return other is not null
			&& ReferenceEquals(this.Design, other.Design)
			&& ReferenceEquals(this.Model, other.Model)
			&& this.Filled == other.Filled
			&& Equals(this.Typing, other.Typing);
	}
}
