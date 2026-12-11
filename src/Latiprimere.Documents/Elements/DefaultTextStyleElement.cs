namespace Latiprimere.Documents.Elements;

/// <summary>
/// A style for the text inside an element whose runs give none, in place of the document's default (ADR 0078, D4).
/// </summary>
public sealed record DefaultTextStyleElement : DecorationElement
{
	/// <summary>
	/// Gets the style.
	/// </summary>
	public required TextStyle Style { get; init; }
}
