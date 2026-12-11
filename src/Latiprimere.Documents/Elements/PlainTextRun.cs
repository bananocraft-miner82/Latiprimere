namespace Latiprimere.Documents.Elements;

/// <summary>
/// Text, printed as it is.
/// </summary>
public sealed record PlainTextRun : TextRun
{
	/// <summary>
	/// Gets the text. A line break, as <c>\n</c>, <c>\r\n</c>, <c>\r</c> or U+2028, starts a new line.
	/// </summary>
	public required string Text { get; init; }
}
