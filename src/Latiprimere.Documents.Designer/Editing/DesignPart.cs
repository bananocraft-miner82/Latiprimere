namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// One of the three trees a document has: what repeats at the top of each page, what flows from page to page, and
/// what repeats at the bottom.
/// </summary>
internal enum DesignPart
{
	/// <summary>The header, on every page.</summary>
	Header = 0,

	/// <summary>The content, which flows from page to page.</summary>
	Content = 1,

	/// <summary>The footer, on every page.</summary>
	Footer = 2,
}
