using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents;

/// <summary>
/// Describes a paragraph: its runs, each in a style, and how it is aligned, cut and split.
/// </summary>
public sealed class TextBuilder
{
	/// <summary>The runs.</summary>
	private readonly List<TextRun> runs = new List<TextRun>();

	/// <summary>The paragraph's options.</summary>
	private TextAlignment alignment;
	private int? maxLines;
	private bool ellipsis;
	private int minimumLinesAtPageBreak = 2;

	/// <summary>
	/// Initialises a new instance of the <see cref="TextBuilder"/> class.
	/// </summary>
	internal TextBuilder()
	{
	}

	/// <summary>
	/// Adds a run of text.
	/// </summary>
	/// <param name="text">The text. A line break starts a new line.</param>
	/// <param name="style">Its style, or <see langword="null"/> for the style around the paragraph.</param>
	/// <returns>The builder, to add more.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
	public TextBuilder Span(string text, TextStyle? style = null)
	{
		ArgumentNullException.ThrowIfNull(text);

		this.runs.Add(new PlainTextRun { Text = text, Style = style });

		return this;
	}

	/// <summary>
	/// Adds a value from the model, in a template (ADR 0079).
	/// </summary>
	/// <param name="value">The value's placeholder.</param>
	/// <param name="style">Its style, or <see langword="null"/> for the style around the paragraph.</param>
	/// <returns>The builder, to add more.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
	public TextBuilder Value(Placeholder value, TextStyle? style = null)
	{
		ArgumentNullException.ThrowIfNull(value);

		this.runs.Add(new PlaceholderRun { Placeholder = value, Style = style });

		return this;
	}

	/// <summary>
	/// Adds the page's number.
	/// </summary>
	/// <param name="format"><c>{0}</c> for the page's number and <c>{1}</c> for how many pages there are.</param>
	/// <param name="style">Its style, or <see langword="null"/> for the style around the paragraph.</param>
	/// <returns>The builder, to add more.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="format"/> is <see langword="null"/>.</exception>
	public TextBuilder PageNumber(string format = "{0}", TextStyle? style = null)
	{
		ArgumentNullException.ThrowIfNull(format);

		this.runs.Add(new PageNumberRun { Format = format, Style = style });

		return this;
	}

	/// <summary>
	/// Aligns the paragraph's lines.
	/// </summary>
	/// <param name="alignment">How.</param>
	/// <returns>The builder.</returns>
	public TextBuilder Align(TextAlignment alignment)
	{
		this.alignment = alignment;

		return this;
	}

	/// <summary>
	/// Shows at most a number of lines, cutting the rest.
	/// </summary>
	/// <param name="lines">The most lines, at least 1.</param>
	/// <param name="ellipsis">Whether a cut paragraph ends with an ellipsis.</param>
	/// <returns>The builder.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="lines"/> is less than 1.</exception>
	public TextBuilder MaxLines(int lines, bool ellipsis = true)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(lines, 1);

		this.maxLines = lines;
		this.ellipsis = ellipsis;

		return this;
	}

	/// <summary>
	/// Ends the paragraph with an ellipsis where it is cut by the height of its box.
	/// </summary>
	/// <returns>The builder.</returns>
	public TextBuilder Ellipsis()
	{
		this.ellipsis = true;

		return this;
	}

	/// <summary>
	/// Sets the fewest lines left at the bottom of a page, or carried to the top of the next, when the paragraph
	/// splits: 2 unless set.
	/// </summary>
	/// <param name="lines">The fewest lines, at least 1.</param>
	/// <returns>The builder.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="lines"/> is less than 1.</exception>
	public TextBuilder MinimumLinesAtPageBreak(int lines)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(lines, 1);

		this.minimumLinesAtPageBreak = lines;

		return this;
	}

	/// <summary>
	/// Makes the paragraph.
	/// </summary>
	/// <returns>The paragraph.</returns>
	internal TextElement Build()
	{
		return new TextElement
		{
			Runs = this.runs.ToArray(),
			Alignment = this.alignment,
			MaxLines = this.maxLines,
			Ellipsis = this.ellipsis,
			MinimumLinesAtPageBreak = this.minimumLinesAtPageBreak,
		};
	}
}
