namespace Latiprimere.Documents.Elements;

/// <summary>
/// A straight line across or down its space (ADR 0078, D5), such as a rule under a heading or between columns.
/// </summary>
public sealed record LineElement : DocumentElement
{
	/// <summary>
	/// Gets which way the line runs: across unless given.
	/// </summary>
	public LineDirection Direction { get; init; }

	/// <summary>
	/// Gets how thick the line is: 1 point unless given.
	/// </summary>
	public Length Thickness { get; init; } = Length.FromPoints(1);

	/// <summary>
	/// Gets the line's colour: black unless given.
	/// </summary>
	public Color Color { get; init; } = Color.Black;

	/// <summary>
	/// Gets how the line is drawn: unbroken unless given.
	/// </summary>
	public LineStyle Style { get; init; }

	/// <summary>
	/// Gets how its ends are drawn: cut square unless given.
	/// </summary>
	public LineCap Cap { get; init; }
}
