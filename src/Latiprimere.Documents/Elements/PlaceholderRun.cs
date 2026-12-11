namespace Latiprimere.Documents.Elements;

/// <summary>
/// A run of text that a template fills from its model: a value, formatted, or its default where the value is missing
/// (ADR 0079, T3). Only a template fills it; a <see cref="Document"/> made with one is refused.
/// </summary>
public sealed record PlaceholderRun : TextRun
{
	/// <summary>
	/// Gets the placeholder.
	/// </summary>
	public required Placeholder Placeholder { get; init; }
}
