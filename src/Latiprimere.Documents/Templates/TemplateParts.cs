using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// A template's document, as <c>document.json</c> holds it.
/// </summary>
/// <param name="Content">The content.</param>
/// <param name="Header">The header, or <see langword="null"/>.</param>
/// <param name="Footer">The footer, or <see langword="null"/>.</param>
/// <param name="DefaultTextStyle">The default text style.</param>
/// <param name="Title">The title, or <see langword="null"/>.</param>
/// <param name="Author">The author, or <see langword="null"/>.</param>
/// <param name="Subject">The subject, or <see langword="null"/>.</param>
internal sealed record TemplateParts(DocumentElement Content, DocumentElement? Header, DocumentElement? Footer, TextStyle DefaultTextStyle, string? Title, string? Author, string? Subject)
{
	/// <summary>
	/// Gets the most elements, runs, rows and cells a document built from it may have: the limit it was loaded with,
	/// kept with the document so every copy of the template, such as one with another culture, keeps it too.
	/// </summary>
	public int MaxBuildElements { get; init; } = DocumentTemplateLimits.Default.MaxBuildElements;
}
