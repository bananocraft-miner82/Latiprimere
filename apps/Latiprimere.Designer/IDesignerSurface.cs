using Latiprimere.Documents.Templates;

namespace Latiprimere.Designer;

/// <summary>
/// The designer as the main window's view model uses it: the public members of the designer control, so the view
/// model can be tested without one.
/// </summary>
internal interface IDesignerSurface
{
	/// <summary>Raised when the document changes.</summary>
	event EventHandler? DocumentChanged;

	/// <summary>Gets a value indicating whether the document has changed since it was opened or saved.</summary>
	bool IsModified { get; }

	/// <summary>
	/// Opens a template in place of the document open now.
	/// </summary>
	/// <param name="template">The template.</param>
	void Open(DocumentTemplate template);

	/// <summary>
	/// Gives the document as it now is, as a template.
	/// </summary>
	/// <returns>The template.</returns>
	DocumentTemplate ToTemplate();

	/// <summary>
	/// Records that the document has been saved.
	/// </summary>
	void MarkSaved();

	/// <summary>
	/// Gets a value indicating whether the pages are shown filled.
	/// </summary>
	bool IsFilled { get; }

	/// <summary>
	/// Makes the document as it now is, filled or with its placeholders.
	/// </summary>
	/// <param name="filled">Whether it's filled.</param>
	/// <returns>The document.</returns>
	/// <exception cref="Documents.Templates.DocumentTemplateException">Filled, the data doesn't fit.</exception>
	/// <exception cref="ArgumentException">Filled, a value can't be printed where it goes.</exception>
	Documents.Document ToDocument(bool filled);

	/// <summary>
	/// Designs for the model a model description describes.
	/// </summary>
	/// <param name="stream">The <c>.lpdm</c> file.</param>
	/// <param name="fileName">Its name.</param>
	/// <exception cref="InvalidDataException">It isn't a description the designer reads.</exception>
	void OpenModelDescription(Stream stream, string fileName);

	/// <summary>
	/// Goes back to the model the template's placeholders suggest, without sample data.
	/// </summary>
	void ClearModel();

	/// <summary>
	/// Fills the template with sample data.
	/// </summary>
	/// <param name="stream">The JSON file.</param>
	/// <param name="fileName">Its name.</param>
	/// <exception cref="InvalidDataException">It isn't a JSON object.</exception>
	void OpenSampleData(Stream stream, string fileName);
}
