namespace Latiprimere.Documents.Text;

/// <summary>
/// Text broken into lines for a width.
/// </summary>
/// <param name="Lines">The lines, top first.</param>
internal sealed record TextBlock(IReadOnlyList<TextLine> Lines)
{
	/// <summary>
	/// Gets the width of the widest line, in points.
	/// </summary>
	public double Width
	{
		get
		{
			return this.Lines.Count == 0 ? 0 : this.Lines.Max(line => line.Width);
		}
	}

	/// <summary>
	/// Gets the room the lines take, top to bottom, in points.
	/// </summary>
	public double Height
	{
		get
		{
			return this.Lines.Sum(line => line.Height);
		}
	}
}
