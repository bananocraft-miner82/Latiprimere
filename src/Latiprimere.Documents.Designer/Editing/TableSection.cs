namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The rows of a table a row belongs to.
/// </summary>
internal enum TableSection
{
	/// <summary>The header rows, repeated on each page.</summary>
	Header = 0,

	/// <summary>The body's rows.</summary>
	Body = 1,

	/// <summary>The footer rows, after the last body row.</summary>
	Footer = 2,
}
