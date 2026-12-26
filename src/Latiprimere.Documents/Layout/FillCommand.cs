namespace Latiprimere.Documents.Layout;

/// <summary>
/// A rectangle filled with a colour.
/// </summary>
/// <param name="X">Its left.</param>
/// <param name="Y">Its top.</param>
/// <param name="Width">Its width.</param>
/// <param name="Height">Its height.</param>
/// <param name="Color">The colour.</param>
internal sealed record FillCommand(double X, double Y, double Width, double Height, Color Color) : DrawCommand
{
	/// <summary>
	/// Gets a value indicating whether the rectangle is a line, such as a side of a border, rather than an area. A page
	/// drawn in black and white keeps a grey line but not a pale area (ADR 0090, D3).
	/// </summary>
	public bool IsLine { get; init; }

	/// <inheritdoc/>
	public override DrawCommand MovedDown(double dy)
	{
		return this with { Y = this.Y + dy };
	}
}
