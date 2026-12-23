namespace Latiprimere.Documents.Elements;

/// <summary>
/// The lines a table draws on its cells' edges (ADR 0078's amendment of 2026-12-21): around it, between its rows,
/// between its columns and under its header, all of one thickness, colour and style.
/// </summary>
/// <remarks>
/// A line is centred on the edge it's drawn on and is never drawn across a cell that spans it. On each page a table
/// is on, the lines around it close at the foot of what's on that page, and the line under the header is drawn under
/// the header rows repeated there.
/// </remarks>
public sealed record TableLines
{
	/// <summary>
	/// Gets whether a line is drawn around the table.
	/// </summary>
	public bool Outer { get; init; }

	/// <summary>
	/// Gets whether a line is drawn between one row and the next, other than between the header and the body.
	/// </summary>
	public bool BetweenRows { get; init; }

	/// <summary>
	/// Gets whether a line is drawn between one column and the next.
	/// </summary>
	public bool BetweenColumns { get; init; }

	/// <summary>
	/// Gets whether a line is drawn between the header rows and the rows after them.
	/// </summary>
	public bool UnderHeader { get; init; }

	/// <summary>
	/// Gets the lines' thickness, more than zero: half a point unless given.
	/// </summary>
	public Length Thickness { get; init; } = Length.FromPoints(0.5);

	/// <summary>
	/// Gets the lines' colour: black unless given.
	/// </summary>
	public Color Color { get; init; } = Color.Black;

	/// <summary>
	/// Gets whether the lines are solid, dashed or dotted.
	/// </summary>
	public LineStyle Style { get; init; }

	/// <summary>
	/// Gets every line: around the table, between rows and columns, and under the header.
	/// </summary>
	public static TableLines Grid { get; } = new TableLines { Outer = true, BetweenRows = true, BetweenColumns = true, UnderHeader = true };
}
