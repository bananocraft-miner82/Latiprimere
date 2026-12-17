using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Models;

/// <summary>
/// A property of the model as the model panel lists it: the steps from the root to it.
/// </summary>
/// <param name="Steps">The properties from the root's, outermost first; never empty.</param>
internal sealed record ModelField(IReadOnlyList<DocumentModelProperty> Steps)
{
	/// <summary>Gets the property itself.</summary>
	public DocumentModelProperty Property
	{
		get
		{
			return this.Steps[^1];
		}
	}

	/// <summary>Gets its path from the root, such as <c>Lines.Product</c>, though a template may need another.</summary>
	public string FullPath
	{
		get
		{
			return string.Join('.', this.Steps.Select(step => step.Name));
		}
	}

	/// <summary>
	/// Gets the field for one of this one's type's properties.
	/// </summary>
	/// <param name="property">The property.</param>
	/// <returns>The field.</returns>
	public ModelField Child(DocumentModelProperty property)
	{
		return new ModelField([.. this.Steps, property]);
	}
}
