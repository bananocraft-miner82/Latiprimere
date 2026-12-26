using Latiprimere.Documents;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Designer.Tests.Fakes;

/// <summary>
/// A designer that keeps the template it was given, and can be told it has changes.
/// </summary>
internal sealed class FakeDesignerSurface : IDesignerSurface
{
	public event EventHandler? DocumentChanged;

	public bool IsModified { get; set; }

	public DocumentTemplate Template { get; private set; } = DocumentTemplate.Create(PageSettings.For(MediaSize.A4), document => document.Content(content => content.Text("Start")));

	public int Opened { get; private set; }

	public void Open(DocumentTemplate template)
	{
		this.Template = template;
		this.IsModified = false;
		this.Opened++;
		this.DocumentChanged?.Invoke(this, EventArgs.Empty);
	}

	public DocumentTemplate ToTemplate()
	{
		return this.Template;
	}

	public List<string> Read { get; } = new List<string>();

	public void OpenModelDescription(Stream stream, string fileName)
	{
		this.Read.Add("model " + fileName);
	}

	/// <inheritdoc/>
	public void ClearModel()
	{
		this.Read.Add("clear");
	}

	public void OpenSampleData(Stream stream, string fileName)
	{
		using StreamReader reader = new StreamReader(stream);

		if (!reader.ReadToEnd().TrimStart().StartsWith('{'))
		{
			throw new InvalidDataException("Not an object.");
		}

		this.Read.Add("sample " + fileName);
	}

	/// <inheritdoc/>
	public bool IsFilled { get; set; }

	/// <summary>Gets or sets why filling fails, or <see langword="null"/> when it doesn't.</summary>
	public string? FillFails { get; set; }

	/// <summary>Gets or sets the page the documents made are on.</summary>
	public PageSettings Page { get; set; } = PageSettings.For(MediaSize.A4);

	/// <summary>Gets whether each document made was filled.</summary>
	public List<bool> Made { get; } = new List<bool>();

	/// <inheritdoc/>
	public Document ToDocument(bool filled)
	{
		if (filled && this.FillFails is string why)
		{
			throw new DocumentTemplateException(why);
		}

		this.Made.Add(filled);

		return Document.Create(this.Page, document => document.Content(content => content.Text(filled ? "Filled" : "Designed")));
	}

	/// <inheritdoc/>
	public void MarkSaved()
	{
		this.IsModified = false;
	}

	public void Change()
	{
		this.IsModified = true;
		this.DocumentChanged?.Invoke(this, EventArgs.Empty);
	}
}
