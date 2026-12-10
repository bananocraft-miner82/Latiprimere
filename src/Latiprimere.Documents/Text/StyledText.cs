namespace Latiprimere.Documents.Text;

/// <summary>
/// A run of text in one style, part of a paragraph.
/// </summary>
/// <param name="Text">The text. Line breaks, as <c>\n</c>, <c>\r\n</c>, <c>\r</c> or U+2028, start a new line.</param>
/// <param name="Style">Its style.</param>
internal sealed record StyledText(string Text, TextStyle Style);
