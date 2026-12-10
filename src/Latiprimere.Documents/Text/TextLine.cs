namespace Latiprimere.Documents.Text;

/// <summary>
/// A line of text, laid out: its fragments and its measurements, in points.
/// </summary>
/// <param name="Fragments">Its parts, each in one style, in order; empty for a blank line.</param>
/// <param name="Width">Its width, without the spaces it ends with.</param>
/// <param name="Ascent">How far its tallest font rises above the baseline.</param>
/// <param name="Descent">How far its lowest font falls below the baseline, as a negative number.</param>
/// <param name="Height">The room it takes: its largest font size times that style's line height.</param>
/// <param name="EndsParagraph">Whether a line break or the end of the text ends it, rather than wrapping, so
/// justified text leaves it unstretched.</param>
internal sealed record TextLine
(
	IReadOnlyList<TextFragment> Fragments,
	double                      Width,
	double                      Ascent,
	double                      Descent,
	double                      Height,
	bool                        EndsParagraph
)
{
	/// <summary>
	/// Gets how far the baseline is below the line's top: its leading shared above and below, as CSS shares it.
	/// </summary>
	public double Baseline
	{
		get
		{
			return ((this.Height - (this.Ascent - this.Descent)) / 2) + this.Ascent;
		}
	}

	/// <summary>
	/// Gets how many spaces the line holds, without those it ends with.
	/// </summary>
	public int SpaceCount
	{
		get
		{
			return this.Fragments.Sum(fragment => fragment.SpaceCount);
		}
	}
}
