namespace Latiprimere.Documents.Elements;

/// <summary>
/// A paragraph: runs of text, each in a style, wrapped to the width it's given (ADR 0078, D4). Text splits across
/// pages between lines, keeping at least <see cref="MinimumLinesAtPageBreak"/> lines on each side of the break. Where
/// it can't continue on another page, as in a box of a fixed height, it is cut at its last whole line.
/// </summary>
public sealed record TextElement : DocumentElement
{
	/// <summary>
	/// Gets the runs, in order. A line break in a run's text starts a new line.
	/// </summary>
	public IReadOnlyList<TextRun> Runs { get; init; } = [];

	/// <summary>
	/// Gets how the lines are aligned.
	/// </summary>
	public TextAlignment Alignment { get; init; }

	/// <summary>
	/// Gets the most lines shown, or <see langword="null"/> for all of them. Text with more is cut after that many.
	/// </summary>
	public int? MaxLines { get; init; }

	/// <summary>
	/// Gets whether text that is cut, by <see cref="MaxLines"/> or by the height of its box, ends its last line with
	/// an ellipsis.
	/// </summary>
	public bool Ellipsis { get; init; }

	/// <summary>
	/// Gets the fewest lines left at the bottom of a page or carried to the top of the next when the paragraph splits:
	/// 2, so neither a single first line nor a single last line is left alone. A paragraph with fewer lines than
	/// twice this moves to the next page whole.
	/// </summary>
	public int MinimumLinesAtPageBreak { get; init; } = 2;
}
