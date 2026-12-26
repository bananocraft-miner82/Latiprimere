using Latiprimere.Documents.Designer;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Designer;

/// <summary>
/// The designer control, as the main window's view model uses it.
/// </summary>
/// <param name="designer">The control.</param>
internal sealed class DesignerSurface(DocumentDesigner designer) : IDesignerSurface
{
	/// <inheritdoc/>
	public event EventHandler? DocumentChanged
	{
		add
		{
			designer.DocumentChanged += value;
		}

		remove
		{
			designer.DocumentChanged -= value;
		}
	}

	/// <inheritdoc/>
	public bool IsModified
	{
		get
		{
			return designer.IsModified;
		}
	}

	/// <inheritdoc/>
	public void Open(DocumentTemplate template)
	{
		designer.Open(template);
	}

	/// <inheritdoc/>
	public DocumentTemplate ToTemplate()
	{
		return designer.ToTemplate();
	}

	/// <inheritdoc/>
	public void MarkSaved()
	{
		designer.MarkSaved();
	}

	/// <inheritdoc/>
	public bool IsFilled
	{
		get
		{
			return designer.IsFilled;
		}
	}

	/// <inheritdoc/>
	public Documents.Document ToDocument(bool filled)
	{
		return designer.ToDocument(filled);
	}

	/// <inheritdoc/>
	public void OpenModelDescription(Stream stream, string fileName)
	{
		designer.OpenModelDescription(stream, fileName);
	}

	/// <inheritdoc/>
	public void ClearModel()
	{
		designer.ClearModel();
	}

	/// <inheritdoc/>
	public void OpenSampleData(Stream stream, string fileName)
	{
		designer.OpenSampleData(stream, fileName);
	}
}
