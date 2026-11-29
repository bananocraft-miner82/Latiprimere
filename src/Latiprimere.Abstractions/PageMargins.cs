namespace Latiprimere;

/// <summary>
/// How far in from each edge of the paper a printer starts printing.
/// </summary>
/// <remarks>
/// Margins are given with the paper in portrait, as <see cref="MediaSize"/>'s dimensions are: the top is the short
/// edge at the top of a portrait page, whichever way the paper goes through the printer.
/// </remarks>
public sealed record PageMargins
{
	/// <summary>
	/// Gets margins of zero on every side: the printer prints to the edge.
	/// </summary>
	public static readonly PageMargins None = new PageMargins
	{
		TopMillimeters    = 0,
		BottomMillimeters = 0,
		LeftMillimeters   = 0,
		RightMillimeters  = 0
	};

	/// <summary>Gets the margin at the top, in millimetres.</summary>
	public required double TopMillimeters { get; init; }

	/// <summary>Gets the margin at the bottom, in millimetres.</summary>
	public required double BottomMillimeters { get; init; }

	/// <summary>Gets the margin on the left, in millimetres.</summary>
	public required double LeftMillimeters { get; init; }

	/// <summary>Gets the margin on the right, in millimetres.</summary>
	public required double RightMillimeters { get; init; }
}
