namespace Latiprimere.Documents.Elements;

/// <summary>
/// A run of a paragraph's text in one style: plain text, or a page number.
/// </summary>
public abstract record TextRun
{
	/// <summary>
	/// Initialises a new instance of the <see cref="TextRun"/> class.
	/// </summary>
	private protected TextRun()
	{
	}

	/// <summary>
	/// Gets the run's style, or <see langword="null"/> for the style around it: the document's default, or one a
	/// <see cref="DefaultTextStyleElement"/> gives.
	/// </summary>
	public TextStyle? Style { get; init; }
}
