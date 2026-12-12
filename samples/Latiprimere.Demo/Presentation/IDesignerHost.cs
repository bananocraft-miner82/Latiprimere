using Latiprimere.Documents.Templates;

namespace Latiprimere.Demo.Presentation;

/// <summary>
/// The designer control on the Designer page, as its view model uses it, so the view model is tested without a
/// window.
/// </summary>
internal interface IDesignerHost
{
	/// <summary>
	/// Opens a template.
	/// </summary>
	/// <param name="template">The template.</param>
	void Open(DocumentTemplate template);

	/// <summary>
	/// Fills the template with sample data, and shows it filled.
	/// </summary>
	/// <param name="json">The data, a JSON object.</param>
	/// <param name="name">Where it came from.</param>
	void OpenSampleData(string json, string name);

	/// <summary>
	/// Gives the template as it now is.
	/// </summary>
	/// <returns>The template.</returns>
	DocumentTemplate ToTemplate();
}
