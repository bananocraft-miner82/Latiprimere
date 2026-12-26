using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer;

/// <summary>
/// A block in the designer's toolbox under <b>Your blocks</b>: elements to put in any document, saved by the user, or
/// given by the application that hosts the designer.
/// </summary>
public sealed class SavedBlock
{
	/// <summary>
	/// Initialises a new instance of the <see cref="SavedBlock"/> class.
	/// </summary>
	/// <param name="name">Its name, as the toolbox shows it.</param>
	/// <param name="template">What it puts in a document: the template's <see cref="DocumentTemplate.Content"/>, with its
	/// pictures and fonts. Its page, header, footer, model and culture aren't used.</param>
	/// <exception cref="ArgumentException"><paramref name="name"/> is empty or white space.</exception>
	public SavedBlock(string name, DocumentTemplate template)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(name);
		ArgumentNullException.ThrowIfNull(template);

		this.Name = name;
		this.Template = template;
	}

	/// <summary>Gets its name. The names of a designer's blocks differ, whatever their case.</summary>
	public string Name { get; }

	/// <summary>Gets the template whose content it puts in a document.</summary>
	public DocumentTemplate Template { get; }

	/// <summary>
	/// Gets a value indicating whether the user can place it, but not rename, delete or replace it, as for a company's
	/// letterhead. <see langword="false"/> unless it's set.
	/// </summary>
	public bool IsReadOnly { get; init; }
}
