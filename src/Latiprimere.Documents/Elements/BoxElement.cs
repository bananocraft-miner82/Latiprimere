namespace Latiprimere.Documents.Elements;

/// <summary>
/// A rectangle, with rounded corners if asked (ADR 0078, D5).
/// </summary>
public sealed record BoxElement : ShapeElement
{
	/// <summary>
	/// Gets the corners' radius: square corners unless given. It is kept to half the box's shorter side.
	/// </summary>
	public Length CornerRadius { get; init; }
}
